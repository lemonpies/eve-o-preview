using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// The vanish grace in the thumbnail manager (see VanishGrace). An EVE client window that drops out of a process scan
	// while its process still runs (ProcessMonitor: the main window read 0, ProcessInfo.MainWindowLost) is not closed at
	// once. For VanishGrace.GRACE_SECONDS it is "vanished":
	// - its preview is hidden and taken out of the list of previews (_vanishedViews instead of _thumbnailViews), so every
	//   part of EVE-O that works on the previews (the cycle keys and their predictions, minimize all, the refresh of minimized
	//   clients, the stack order, the prewarm, the priority boost, the settings rows' hotkeys) treats the window as absent, and
	//   the window's own hotkey is let go, as if it had closed. A preview of a window Windows says isn't there is not shown;
	// - everything else it is known by is kept: its WindowIdentity entry (the character it keeps after a log-off, its place
	//   in the order, its launch-line match), the settings rows (ListedNames), the restart record, its place in the cycle
	//   group (KeepPlace), the launch-line route's view of it (TickLaunchRoute), and the preview itself, with its place and
	//   size. Its process stays a client for ProcessMonitor's bookkeeping too (the cache entry goes, so the window comes back
	//   as "added" with the same handle).
	// The same handle found again from the same process within the grace (VanishGrace.Return) takes its preview back as it
	// was; the title is worked out again (ResolveEveWindow), as for a title change. After the grace, when the process exited, when
	// another window of the process takes its place, or when the handle belongs to another process, the window is closed as
	// it was before the grace existed: its preview, identity entry and character are freed (FreeVanished).
	// Another program's windows are not in this: they close at once. Every step is logged to EVE-O-Preview-windows.csv.
	sealed partial class ThumbnailManager
	{
		// The window log, created at its first line (a window vanishing): what happened to a window, with names, never an id
		private static readonly Lazy<CsvLog> WindowLog = new Lazy<CsvLog>(() => new CsvLog(DiagnosticLogs.Windows,"time,event,detail", "WindowLog"));

		// The vanished windows' handles, processes and times
		private readonly VanishGrace _vanishGrace = new VanishGrace();
		// Their previews: hidden, off the list of live previews, and kept until the window returns or is closed
		private readonly Dictionary<IntPtr, IThumbnailView> _vanishedViews = new Dictionary<IntPtr, IThumbnailView>();

		private void WriteWindowLog(string eventName, string detail)
		{
			ThumbnailManager.WindowLog.Value.Write(string.Join(",", this._clock.Now.ToString("HH:mm:ss.fff"), eventName, CsvLog.Quote(detail)));
		}

		// The window is vanished (waits for its grace): there is no live preview for it
		internal bool IsVanished(IntPtr handle)
		{
			return this._vanishedViews.ContainsKey(handle);
		}

		// The preview of a window that is shown or vanished (an EVE client's identity work reaches both)
		private bool TryGetClientView(IntPtr handle, out IThumbnailView view)
		{
			return this._thumbnailViews.TryGetValue(handle, out view) || this._vanishedViews.TryGetValue(handle, out view);
		}

		// A removed window: an EVE client whose process still runs with no main window starts its grace (true). Its preview
		// is hidden and leaves the live previews, its window's hotkey is let go; nothing of its identity is touched
		private bool TryEnterVanishGrace(ProcessInfo process)
		{
			if (!process.IsEveClient || !process.MainWindowLost || (process.Id == 0) || this._otherWindows.ContainsKey(process.Handle)
				|| !this._thumbnailViews.TryGetValue(process.Handle, out IThumbnailView view) || this.IsOtherProgramWindow(view))
			{
				return false;
			}

			if (!this._vanishGrace.Enter(process.Handle.ToInt64(), process.Id, this.StartTicksFor(process.Id), this._clock.UtcNow))
			{
				return false;
			}

			if (view.Id == this._hoveredThumbnail)
			{
				// The hover effect (a zoomed preview) ends with the preview
				this.EndHoverEffect();
			}

			if (view.Id == this._activeClient.Handle)
			{
				// As for a closed client: no prewarm from it
				this.CancelPrewarmAfterHit();
			}

			this._thumbnailViews.Remove(view.Id);
			this._vanishedViews[view.Id] = view;
			this.InvalidatePredictionsCache();
			ThumbnailManager.DetachViewEvents(view);
			view.UnregisterHotkey();
			if (this._registeredClientHotkeys.Remove(view.Id, out Keys freed))
			{
				this.HandOnClientHotkey(freed);
			}
			this.DisableViewEvents();
			view.Hide();
			this.EnableViewEvents();

			this.WriteWindowLog("vanished", CsvLog.Cut(view.Title) + ": main window not found while the process runs; preview hidden, kept for " + VanishGrace.GRACE_SECONDS + " s");
			return true;
		}

		// An EVE client window was found, and it vanished a moment ago: true when it is the same window and takes its preview
		// back. false: not a vanished window, or one that is closed now (the grace is over, or the handle belongs to another
		// process now): the window is a new one, for the caller to add
		private bool TryResumeVanished(ProcessInfo process, List<string> viewsAdded, List<string> viewsRemoved)
		{
			long handle = process.Handle.ToInt64();
			if (!this._vanishGrace.Contains(handle))
			{
				return false;
			}

			VanishReturn result = this._vanishGrace.Return(handle, process.Id, this.StartTicksFor(process.Id), this._clock.UtcNow, out VanishedWindow window);
			if (result == VanishReturn.Same)
			{
				this.ResumeVanished(process, window, viewsAdded, viewsRemoved);
				return true;
			}

			this.FreeVanished(window, (result == VanishReturn.Expired) ? "grace over" : "the handle belongs to another process now", viewsRemoved);
			return false;
		}

		// Another program's window was found with the handle of a vanished EVE client window (Windows gave the handle away
		// within the grace): the vanished window counts as closed now. Closed later, at its grace's end, it would take the
		// handle's preview, entry and identity from the other program's window
		private void FreeVanishedHandleTaken(ProcessInfo process, List<string> viewsRemoved)
		{
			long handle = process.Handle.ToInt64();
			if (!this._vanishGrace.Contains(handle))
			{
				return;
			}

			// Process id 0 is never the same process (VanishGrace.SameProcess), so the answer is OtherProcess or Expired
			VanishReturn result = this._vanishGrace.Return(handle, 0, 0, this._clock.UtcNow, out VanishedWindow window);
			this.FreeVanished(window, (result == VanishReturn.Expired) ? "grace over" : "the handle belongs to another program now", viewsRemoved);
		}

		// The window is back: the same handle from the same process, within its grace. The preview returns to the live ones,
		// the title is taken as at a title change, and its hotkey is registered again. The next refresh shows the preview. Its
		// window layout is not applied again (it is not a window found for the first time). Named through ResolveEveWindow, so a
		// character left out of login screen support while its window was out of the list (SyncLoginOptOuts looks at the live
		// previews only) is let go of here
		private void ResumeVanished(ProcessInfo process, VanishedWindow window, List<string> viewsAdded, List<string> viewsRemoved)
		{
			if (!this._vanishedViews.TryGetValue(process.Handle, out IThumbnailView view))
			{
				return;
			}

			this._vanishedViews.Remove(process.Handle);
			this._thumbnailViews.Add(view.Id, view);
			// A preview back starts the 25 ms timers at once, as a new one does (ThumbnailManager.IdleTimers.cs)
			this.SyncIdleTimers();
			this.InvalidatePredictionsCache();
			this.AttachViewEvents(view);
			this.ReapplyViewSettings(view);
			this.WriteWindowLog("returned", CsvLog.Cut(view.Title) + ": the same window is back after " + (int)(this._clock.UtcNow - window.Since).TotalMilliseconds + " ms; nothing forgotten");

			WindowName name = this.ResolveEveWindow(process.Handle.ToInt64(), process.Id, process.Title, this._keepCharacters, out IReadOnlyList<long> released, this.StartTicksFor(process.Id));
			if (process.Title != view.WindowTitle)
			{
				this.OnEveTitle(process.Handle, process.Title);
			}

			this.RenameReleasedClients(released, viewsAdded, viewsRemoved);
			string titleBefore = view.Title;
			this.ApplyEveName(view, name, process.Title, viewsAdded, viewsRemoved);
			// Only now, by the name and the log-in state it came back with: of the characters that share a key the logged-in one has it
			// (RegisterClientHotkey), and the state it vanished with could take the key from another window. A new name registered its own
			// key already (RenameClientView)
			if (view.Title == titleBefore)
			{
				this.RegisterClientHotkey(view);
			}

			// A window that was recreated may have lost the caption bar setting (a no-op when the style is right)
			this.ApplyCaptionBar(view);
		}

		// The settings that are applied to the live previews as they change (a profile switch, a settings change), which a
		// preview that was out of the list missed
		private void ReapplyViewSettings(IThumbnailView view)
		{
			this.ApplyExclusion(view, view.Title, "settings changed while it was out of the list");
			view.SetSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
			view.SetPreventPreviews();
			view.SetOverlayLabel();
			this.ShowCycleGroupIndicator(view);
		}

		// A vanished window counts as closed: its preview closes, and its identity entry, character and hotkey are freed,
		// exactly as for a window that closed before the grace existed
		private void FreeVanished(VanishedWindow window, string reason, List<string> viewsRemoved)
		{
			IntPtr handle = new IntPtr(window.Handle);
			if (!this._vanishedViews.TryGetValue(handle, out IThumbnailView view))
			{
				return;
			}

			this._vanishedViews.Remove(handle);
			this.WriteWindowLog("freed", CsvLog.Cut(view.Title) + ": " + reason + " (" + (int)(this._clock.UtcNow - window.Since).TotalMilliseconds + " ms after it vanished); closed");
			this.RemoveClientView(view, viewsRemoved);
		}

		// Every vanished window counts as closed (a setting changed what they would come back as)
		private void FreeAllVanished(string reason, List<string> viewsRemoved)
		{
			foreach (VanishedWindow window in this._vanishGrace.TakeAll())
			{
				this.FreeVanished(window, reason, viewsRemoved);
			}
		}

		// At the start of a refresh: the windows whose grace is over count as closed
		private void ExpireVanished(List<string> viewsRemoved)
		{
			if (this._vanishGrace.Count == 0)
			{
				return;
			}

			foreach (VanishedWindow window in this._vanishGrace.TakeExpired(this._clock.UtcNow))
			{
				this.FreeVanished(window, "grace over", viewsRemoved);
			}
		}

		// After the windows found this round were dealt with: a vanished window whose process no longer runs without a window
		// (it exited) counts as closed at once, not after the grace
		private void FreeVanishedWithoutProcess(List<string> viewsRemoved)
		{
			if (this._vanishGrace.Count == 0)
			{
				return;
			}

			HashSet<int> running = new HashSet<int>(this._processMonitor.EveProcessesWithoutWindow);
			foreach (VanishedWindow window in this._vanishGrace.TakeWithoutProcess(running))
			{
				this.FreeVanished(window, "the process is gone", viewsRemoved);
			}
		}

		// The callbacks a live preview has (AddClientView), and none for a preview that is closed or vanished
		private void AttachViewEvents(IThumbnailView view)
		{
			view.ThumbnailResized = this.ThumbnailViewResized;
			view.ThumbnailResizeEnded = this.ThumbnailViewResizeEnded;
			view.ThumbnailMoved = this.ThumbnailViewMoved;
			view.ThumbnailFocused = this.ThumbnailViewFocused;
			view.ThumbnailLostFocus = this.ThumbnailViewLostFocus;
			view.ThumbnailActivated = this.ThumbnailActivated;
			view.ThumbnailDeactivated = this.ThumbnailDeactivated;
			view.ThumbnailToggleCycleGroup = this.ThumbnailToggleCycleGroup;
			view.ThumbnailMoveAll = this.ThumbnailViewMoveAll;
		}

		private static void DetachViewEvents(IThumbnailView view)
		{
			view.ThumbnailResized = null;
			view.ThumbnailResizeEnded = null;
			view.ThumbnailMoved = null;
			view.ThumbnailFocused = null;
			view.ThumbnailLostFocus = null;
			view.ThumbnailActivated = null;
			view.ThumbnailDeactivated = null;
			view.ThumbnailToggleCycleGroup = null;
			view.ThumbnailMoveAll = null;
		}
	}
}
