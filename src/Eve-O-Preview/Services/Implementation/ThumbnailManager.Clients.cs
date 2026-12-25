using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Implementation;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Window list updates, client names, restart record, add/rename/remove and shared window helpers
	sealed partial class ThumbnailManager
	{
		private async void UpdateThumbnailsList()
		{
			this._processMonitor.GetUpdatedProcesses(out ICollection<ProcessInfo> addedProcesses, out ICollection<ProcessInfo> updatedProcesses, out ICollection<ProcessInfo> removedProcesses);

			List<string> viewsAdded = new List<string>();
			List<string> viewsRemoved = new List<string>();
			// The names with a row in the settings window now: the rows change by the net change (see PublishRowChanges)
			HashSet<string> listedBefore = this.ListedNames();
			// Programs whose entry a window let go of this round (closed, or no longer matching): their other windows may
			// take it now
			HashSet<string> freedPrograms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			this.SyncKeepCharacters(viewsAdded, viewsRemoved);
			this.SyncLoginOptOuts(viewsAdded, viewsRemoved);
			this.SyncLaunchRoute(viewsAdded, viewsRemoved);
			bool firstPass = !this._recordHandled;
			this.HandleRestartRecord();
			// Vanished windows whose grace is over count as closed, before a window with the same handle is looked at
			this.ExpireVanished(viewsRemoved);

			// The windows that closed in this pass: a new window of the same process replaces one (see AddEveClient)
			HashSet<IntPtr> closedHandles = new HashSet<IntPtr>(removedProcesses.Select(closed => closed.Handle));

			foreach (ProcessInfo process in addedProcesses)
			{
				if (!process.IsEveClient)
				{
					// A vanished EVE client window whose handle this is now counts as closed first, before this window takes the slot
					this.FreeVanishedHandleTaken(process, viewsRemoved);
					this.AddOtherProgramWindow(process, viewsAdded, viewsRemoved);
					continue;
				}

				// A window that vanished a moment ago (see VanishGrace) and is back goes on as it was
				if (this.TryResumeVanished(process, viewsAdded, viewsRemoved))
				{
					continue;
				}

				// An EVE client goes by its title, or by its last character after a log-off (see WindowIdentity.ResolveEve)
				this.AddEveClient(process, closedHandles, viewsAdded, viewsRemoved);
			}

			// A vanished window whose process exited is closed now, not after its grace
			this.FreeVanishedWithoutProcess(viewsRemoved);

			if (firstPass)
			{
				// The windows EVE-O started with are all found now: what the restart record holds of others is dropped
				this._identity.EndRecordOffer();
			}

			foreach (ProcessInfo process in updatedProcesses)
			{
				bool knownAsOther = this._otherWindows.TryGetValue(process.Handle, out OtherWindow other);
				// The same window: known as an EVE client and still one, or known as another program's window of this very
				// process
				bool sameWindow = knownAsOther ? (!process.IsEveClient && (other.ProcessId == process.Id)) : process.IsEveClient;
				if (sameWindow && !knownAsOther && (process.Id != 0)
					&& this._thumbnailViews.TryGetValue(process.Handle, out IThumbnailView known) && (known.ProcessId != 0) && (known.ProcessId != process.Id))
				{
					// Windows gave the handle of a client that closed to a client of another process within one refresh (the
					// title may be the same, e.g. two login screens): a new window, that keeps nothing of the old one
					sameWindow = false;
				}

				if (knownAsOther && sameWindow)
				{
					other.Title = process.Title;
					this.UpdateOtherProgramWindow(process.Handle, other, viewsAdded, viewsRemoved, freedPrograms);
					continue;
				}

				if (!sameWindow)
				{
					// Windows gave the handle of a window that closed to a new window of the other kind, or of another
					// program, within one refresh: the old one is gone, and the new one comes as new, so an EVE client never
					// takes another program's path, nor the other way round, and a window never takes another program's
					// entries. Nor does a call the client worker still holds for the old one reach the new one
					this.DropClientWindowCalls(process.Handle);
					// The launch-line route forgets the old window's launch before the new one's first title is seen
					this._launchRoute?.Forget(process.Handle.ToInt64());
					if (knownAsOther)
					{
						this._otherWindows.Remove(process.Handle);
						string freed = this._identity.Forget(process.Handle.ToInt64());
						if (freed != null)
						{
							freedPrograms.Add(freed);
						}
					}

					if (this._thumbnailViews.TryGetValue(process.Handle, out IThumbnailView previous))
					{
						this.RemoveClientView(previous, viewsRemoved);
					}

					if (process.IsEveClient)
					{
						this.AddEveClient(process, closedHandles, viewsAdded, viewsRemoved);
					}
					else
					{
						this.AddOtherProgramWindow(process, viewsAdded, viewsRemoved);
					}
					continue;
				}

				this._thumbnailViews.TryGetValue(process.Handle, out IThumbnailView view);

				if (view == null)
				{
					// Something went terribly wrong
					continue;
				}

				if (process.Title != view.WindowTitle) // update thumbnail title
				{
					// A log-in or a rename is a new name for the window; a log-off keeps its character's (WindowIdentity.ResolveEve)
					WindowName name = this.ResolveEveWindow(process.Handle.ToInt64(), process.Id, process.Title, this._keepCharacters, out IReadOnlyList<long> released, this.StartTicksFor(process.Id));
					if (process.Id != 0)
					{
						// The registry knows this process now (it takes a window of another process as a new one)
						view.ProcessId = process.Id;
					}

					this.OnEveTitle(process.Handle, process.Title);

					this.RenameReleasedClients(released, viewsAdded, viewsRemoved);
					this.ApplyEveName(view, name, process.Title, viewsAdded, viewsRemoved);
				}
			}

			foreach (ProcessInfo process in removedProcesses)
			{
				// The window is gone either way: no call waits for it on the client worker any longer
				this.DropClientWindowCalls(process.Handle);

				// An EVE client window whose process still runs waits for a moment instead (see VanishGrace)
				if (this.TryEnterVanishGrace(process))
				{
					continue;
				}

				if (this._otherWindows.Remove(process.Handle))
				{
					string freed = this._identity.Forget(process.Handle.ToInt64());
					if (freed != null)
					{
						freedPrograms.Add(freed);
					}

					if (!this._thumbnailViews.ContainsKey(process.Handle))
					{
						// It had no preview (no entry matched it)
						continue;
					}
				}

				if (!this._thumbnailViews.TryGetValue(process.Handle, out IThumbnailView view))
				{
					// Gone already: a new window of its process took its place in this pass (see AddEveClient)
					continue;
				}

				this.RemoveClientView(view, viewsRemoved);
			}

			// An entry let go: the next matching window of its program, not bound yet, takes it
			foreach (string program in freedPrograms)
			{
				this.UpdateOtherProgramWindows(program, true, viewsAdded, viewsRemoved);
			}

			// Clients logged in, renamed or closed: the next client in the cycle may have changed
			if ((addedProcesses.Count > 0) || (updatedProcesses.Count > 0) || (removedProcesses.Count > 0))
			{
				this.UpdatePriorityBoost();
			}

			// The launch lines of the clients that wait for theirs are looked for (the setting "Tell login screens apart by
			// character IDs found in the launcher log"; nothing happens with it off)
			this.TickLaunchRoute(viewsAdded, viewsRemoved);

			// A window's character changed, or a window that had one closed: the restart record is written (not for a log-off), off
			// this thread (ClientRecordWriter)
			if (this._identity.TakeRecordChanged())
			{
				this.RecordWriter.Save(this._identity.Record(), true);
			}

			if (this.RecordWriter.TakeFailed())
			{
				// Not written (a locked or read-only folder): it is still to be written, at the next refresh
				this._identity.KeepRecordChanged();
			}

			await this.PublishRowChanges(listedBefore, viewsAdded, viewsRemoved);
		}

		// The profile's "Clients keep their character after logging off", looked at once per refresh. A change names every EVE
		// client again: on, each goes by the character its title shows (a window at the login screen has none yet and goes by
		// "EVE"); off, every binding goes and each window goes by its title, as before. It is login-screen support, so while
		// the player has refused the game log features (AppSettings.DisableGameLogFeatures) it is off whatever the profile
		// says, and the profile's value is left as the player set it. This is the one place: _keepCharacters feeds every
		// ResolveEve, the restart record and the launcher route The refusal left the restart record alone (not offered at the
		// start, or kept in the file when the refusal came while characters were kept): when characters are kept again, it is
		// offered to the windows then, as at a start
		private bool _recordHeldByRefusal;

		private void SyncKeepCharacters(List<string> viewsAdded, List<string> viewsRemoved)
		{
			bool keep = this._configuration.KeepCharacterAfterLogOff && !this._configurationStorage.AppSettings.DisableGameLogFeatures;
			if (keep == this._keepCharacters)
			{
				return;
			}

			this._keepCharacters = keep;
			this.InvalidatePredictionsCache();
			// The vanished windows were kept as the setting had them
			this.FreeAllVanished("a setting changed", viewsRemoved);
			if (!keep)
			{
				if (this._configurationStorage.AppSettings.DisableGameLogFeatures)
				{
					// The refusal came while characters were kept: what the record holds so far is written, and the forgetting does
					// not rewrite it (a failed write is not tried again: nothing is held to write). Turning the setting off by hand
					// is the other branch, which does drop the record. A write that failed and was not tried again yet counts as held
					if (this.RecordWriter.TakeFailed())
					{
						this._identity.KeepRecordChanged();
					}

					if (this._identity.TakeRecordChanged())
					{
						this.RecordWriter.Save(this._identity.Record(), false);
					}

					this._identity.ForgetAllEve();
					this._identity.TakeRecordChanged();
					this._recordHeldByRefusal = true;
				}
				else
				{
					this._identity.ForgetAllEve();
				}
			}

			// Kept again after the refusal (it was lifted, or the profile's setting came back on): the record it left alone is
			// offered to the windows there are now (R8: handle, process and start time must match, and a live title wins), so a
			// window at the login screen gets its character back and the next write keeps its entry. At the first refresh the
			// record is not handled yet: HandleRestartRecord offers it then
			bool offered = keep && this._recordHeldByRefusal;
			if (offered)
			{
				this._recordHeldByRefusal = false;
				this._identity.OfferRecord(this._configurationStorage.LoadClientRecord());
			}

			foreach (IThumbnailView view in this._thumbnailViews.Values.Where(view => !this.IsOtherProgramWindow(view)).ToList())
			{
				WindowName name = this.ResolveEveWindow(view.Id.ToInt64(), view.ProcessId, view.WindowTitle, keep, out IReadOnlyList<long> released, this.StartTicksFor(view.ProcessId));
				this.RenameReleasedClients(released, viewsAdded, viewsRemoved);
				this.ApplyEveName(view, name, view.WindowTitle, viewsAdded, viewsRemoved);
			}

			if (offered)
			{
				// Every window there is now was offered the record: what it still holds is of windows that are gone
				this._identity.EndRecordOffer();
			}
		}

		// At EVE-O's start the restart record is offered to the windows found in the first pass (rule R8); with the setting
		// off (the player's own choice, KeepCharacterAfterLogOff) it is not used, and a record left from an earlier session is
		// emptied, so it can't come back stale later. With the game log features refused (AppSettings.DisableGameLogFeatures)
		// it is not used either, but it is left alone, not read, not rewritten and not emptied: the refusal gates the reading,
		// never what was learned. When characters are kept again in this session, SyncKeepCharacters offers it then; otherwise
		// it comes back at the next start
		private void HandleRestartRecord()
		{
			if (this._recordHandled)
			{
				return;
			}

			this._recordHandled = true;
			if (this._configurationStorage.AppSettings.DisableGameLogFeatures)
			{
				this._recordHeldByRefusal = true;
				return;
			}

			IReadOnlyList<ClientRecordEntry> record = this._configurationStorage.LoadClientRecord();
			if (this._keepCharacters)
			{
				this._identity.OfferRecord(record);
			}
			else if ((record != null) && (record.Count > 0))
			{
				this.RecordWriter.Save(new List<ClientRecordEntry>(), false);
			}
		}

		// The restart record's writer (ClientRecordWriter), made at its first use: on the real platform it writes on a pool thread;
		// on the simulated desktop on this thread, as an extra pool item would shift the scenario's timing draws
		private ClientRecordWriter _recordWriter;

		private ClientRecordWriter RecordWriter => this._recordWriter ??= new ClientRecordWriter(
			record => this._configurationStorage.SaveClientRecord(record),
			(this._platform is WindowsPlatform) ? (Action<Action>)(work => this._platform.Run(work)) : null);

		// EVE-O stops: the restart record handed over last is on disk before it ends
		private void EndClientRecord()
		{
			this._recordWriter?.Flush();
		}

		// WindowIdentity.ResolveEve for an EVE client, with the character's own opt out of login screen support (the Characters page's
		// setting; IThumbnailConfiguration.IsLoginSupportOn), as LoginSupportGate.ResolveEve says: a character that opted out is bound to
		// no window, and its window goes by its title as with the setting off. It sits under the app-wide permission and the profile's
		// setting, as it only matters while keep is on; the other characters are not touched
		private WindowName ResolveEveWindow(long handle, int processId, string liveTitle, bool keep, out IReadOnlyList<long> released, long startTicks)
		{
			return LoginSupportGate.ResolveEve(this._identity, this._configuration.IsLoginSupportOn, handle, processId, liveTitle, keep, out released, startTicks);
		}

		// The characters opted out of login screen support as of the last look, once per refresh as SyncKeepCharacters does for its
		// setting. A change (an edit, a profile switch, a reload of the file) names again every EVE client that goes by a character
		// whose answer changed: a window that remembers a character who opted out since, or goes by its launch line, goes by "EVE"
		// at once, and a character who opted back in is kept again from its window's title
		private readonly HashSet<string> _loginOptOuts = new HashSet<string>(StringComparer.Ordinal);

		private void SyncLoginOptOuts(List<string> viewsAdded, List<string> viewsRemoved)
		{
			HashSet<string> optedOut = new HashSet<string>(this._configuration.PerClientNoLoginSupport.Where(pair => pair.Value).Select(pair => pair.Key), StringComparer.Ordinal);
			if (optedOut.SetEquals(this._loginOptOuts))
			{
				return;
			}

			HashSet<string> changed = new HashSet<string>(optedOut, StringComparer.Ordinal);
			changed.SymmetricExceptWith(this._loginOptOuts);
			this._loginOptOuts.Clear();
			this._loginOptOuts.UnionWith(optedOut);
			if (!this._keepCharacters)
			{
				// Nobody is bound with characters not kept: the windows go by their titles whatever the set says
				return;
			}

			foreach (IThumbnailView view in this._thumbnailViews.Values.Where(view => !this.IsOtherProgramWindow(view) && (changed.Contains(view.Title) || changed.Contains(view.WindowTitle))).ToList())
			{
				WindowName name = this.ResolveEveWindow(view.Id.ToInt64(), view.ProcessId, view.WindowTitle, true, out IReadOnlyList<long> released, this.StartTicksFor(view.ProcessId));
				this.RenameReleasedClients(released, viewsAdded, viewsRemoved);
				this.ApplyEveName(view, name, view.WindowTitle, viewsAdded, viewsRemoved);
			}
		}

		// A new EVE client window, named as WindowIdentity.ResolveEve says
		// The windows that gave the character up (rule R4) go by "EVE" again, and a window of the same process that closed in
		// this very pass (EVE replaced its main window, rule R6) loses its preview, before the new window takes its name: a
		// hotkey is held by one preview at a time, and the old holder would refuse it to the new one
		private void AddEveClient(ProcessInfo process, ICollection<IntPtr> closedHandles, List<string> viewsAdded, List<string> viewsRemoved)
		{
			WindowName name = this.ResolveEveWindow(process.Handle.ToInt64(), process.Id, process.Title, this._keepCharacters, out IReadOnlyList<long> released, this.StartTicksFor(process.Id));
			this.OnEveTitle(process.Handle, process.Title);
			this.RenameReleasedClients(released, viewsAdded, viewsRemoved);
			if (process.Id != 0)
			{
				List<IThumbnailView> replaced = this._thumbnailViews.Values
					.Where(view => (view.Id != process.Handle) && (view.ProcessId == process.Id) && closedHandles.Contains(view.Id) && !this.IsOtherProgramWindow(view))
					.ToList();
				foreach (IThumbnailView view in replaced)
				{
					this.RemoveClientView(view, viewsRemoved);
				}

				// A vanished window of this process (see VanishGrace) is replaced the same way, though it did not close in
				// this pass
				foreach (VanishedWindow gone in this._vanishGrace.TakeOfProcess(process.Id, process.Handle.ToInt64()))
				{
					this.FreeVanished(gone, "the process has a new main window", viewsRemoved);
				}
			}

			this.AddClientView(process, name.Key, null, viewsAdded, true, name);
		}

		// An EVE client's name (key) and live title now: the label and the key follow. Only a new key goes through the re-key
		// path (hotkey, row, place, layout, caption, affinity), as a log-in always did; a log-off with the character kept
		// changes nothing but the window's title
		private void ApplyEveName(IThumbnailView view, WindowName name, string liveTitle, List<string> viewsAdded, List<string> viewsRemoved)
		{
			// A log-off changes which windows the "EVE" entry stands for (a window shows the login screen now), though the key
			// stays: the cycle predictions are worked out again
			bool loggedOff = (name.Kind == WindowNameKind.Remembered) || (name.Kind == WindowNameKind.Launched);
			bool standIn = (name.Kind == WindowNameKind.Launched) && name.ByAccount;
			if ((view.WindowTitle != liveTitle) || (view.IsLoggedOff != loggedOff) || (view.IsAccountStandIn != standIn))
			{
				this.InvalidatePredictionsCache();
			}

			bool logInChanged = view.IsLoggedOff != loggedOff;
			view.WindowTitle = liveTitle;
			view.IsAccountStandIn = standIn;
			view.IsLoggedOff = loggedOff;
			if (name.Key == view.Title)
			{
				if (logInChanged)
				{
					this.FollowLogInWithHotkey(view);
				}

				return;
			}

			this.RenameClientView(view, name.Key, viewsAdded, viewsRemoved);

			// Another program's window (a browser shows another tab, a page changes its title) is left as it is: its
			// window isn't moved or maximized for the new title, nor its caption or affinity touched
			if (!this.IsOtherProgramWindow(view))
			{
				this.ApplyClientLayout(view);
				this.ApplyCaptionBar(view);
				this.ApplyCoreAffinity(view);
			}
		}

		// Windows that remembered a character another window logged in as (rule R4) go by "EVE" again: no swap or other
		// guess follows. One of them in front keeps no character's title as the client in front. They move off the
		// character's place, where the character's preview now stands
		private void RenameReleasedClients(IReadOnlyList<long> released, List<string> viewsAdded, List<string> viewsRemoved)
		{
			foreach (long handle in released)
			{
				if (!this._thumbnailViews.TryGetValue(new IntPtr(handle), out IThumbnailView view))
				{
					continue;
				}

				string oldKey = view.Title;
				WindowName name = this.ResolveEveWindow(handle, view.ProcessId, view.WindowTitle, this._keepCharacters, out _, this.StartTicksFor(view.ProcessId));
				this.ApplyEveName(view, name, view.WindowTitle, viewsAdded, viewsRemoved);
				if ((view.Title != oldKey) && (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) && (view.Id != this._hoveredThumbnail))
				{
					// The character's preview is now the other window's, at the character's place: this one goes to the
					// first free spot of the login screens' strip, as any window at the login screen starts (TakeLoginSpot)
					this.DisableViewEvents();
					view.ThumbnailLocation = this.TakeLoginSpot(view);
					this.EnableViewEvents();
				}
				if (view.Id == this._activeClient.Handle)
				{
					this._activeClient = (view.Id, view.Title);
				}
			}
		}

		// The names with a row in the settings window (the Characters page): every preview's name but the login
		// title's, which keeps its own handling (see ClientRowChanges)
		private HashSet<string> ListedNames()
		{
			// A vanished window keeps its row for its grace (see VanishGrace)
			return new HashSet<string>(this._thumbnailViews.Values.Concat(this._vanishedViews.Values).Select(view => view.Title).Where(title => title != ThumbnailManager.DEFAULT_CLIENT_TITLE), StringComparer.Ordinal);
		}

		// The settings window's rows change by the net change of the listed names: a name held before and after keeps its
		// row, even when one window let it go and another took it in this update (an entry handed on at a close)
		private async Task PublishRowChanges(HashSet<string> listedBefore, List<string> viewsAdded, List<string> viewsRemoved)
		{
			(List<string> added, List<string> removed) = ClientRowChanges.Net(listedBefore, this.ListedNames(), viewsAdded, viewsRemoved, ThumbnailManager.DEFAULT_CLIENT_TITLE);
			if ((added.Count > 0) || (removed.Count > 0))
			{
				await this._mediator.Publish(new ThumbnailListUpdated(added, removed));
			}
		}

		private bool IsTitleExcluded(string title)
		{
			if (string.IsNullOrEmpty(title) || this.IsSharedName(title))
			{
				return false;
			}

			if (title == ThumbnailManager.DEFAULT_CLIENT_TITLE)
			{
				if (!this._configuration.ExcludeLoginScreensTogether)
				{
					return false;
				}
			}

			return this._configuration.CycleGroupExclusions != null
				&& this._configuration.CycleGroupExclusions.TryGetValue(title, out bool isExcluded)
				&& isExcluded;
		}

		// Windows places minimized windows at (-32000, -32000). A multi-monitor desktop with three 3440 px
		// monitors left of the primary reaches x = -10,320, which the old -10,000 threshold rejected as
		// "minimized". -30,000 accommodates multi-monitor setups while still filtering minimized windows.
		private const int WINDOW_POSITION_THRESHOLD_MINIMIZED = -30_000;

		// Quick sanity check that the window is not minimized
		private bool IsValidWindowPosition(int left, int top, int width, int height)
		{
			return (left > WINDOW_POSITION_THRESHOLD_MINIMIZED) && (left < ThumbnailManager.WINDOW_POSITION_THRESHOLD_HIGH)
					&& (top > WINDOW_POSITION_THRESHOLD_MINIMIZED) && (top < ThumbnailManager.WINDOW_POSITION_THRESHOLD_HIGH)
					&& (width > ThumbnailManager.WINDOW_SIZE_THRESHOLD) && (height > ThumbnailManager.WINDOW_SIZE_THRESHOLD);
		}
	}
}
