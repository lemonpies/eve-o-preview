using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Interop;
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
	sealed partial class ThumbnailManager
	{

		// Another program's window, just found: named at the end of the refresh with the others (NameOtherWindows). Kept whether it
		// gets a preview or not, as a later title or place in the z-order can give it an entry
		private void AddOtherProgramWindow(ProcessInfo process, HashSet<IntPtr> found)
		{
			this._otherWindows[process.Handle] = new OtherWindow { Program = process.ProgramName ?? "", Title = process.Title ?? "", ProcessId = process.Id };
			found.Add(process.Handle);
		}

		// The other programs' windows' names, again: at every refresh (their titles and their order on the screen decide them) and when
		// the settings changed. A window whose name stays only gets its new title for its label: no settings rows, hotkey, place, layout,
		// caption or affinity. A new name goes through the re-key path as an EVE client's log-in does (without re-applying its window
		// layout, caption or affinity); a window that no entry takes any more loses its preview. The windows that lose a name go first, so
		// that its hotkey and place are free for the one that takes it. found: the windows this refresh found (see AddClientView).
		// Returns whether a preview came, went or was renamed
		private bool NameOtherWindows(HashSet<IntPtr> found, List<string> viewsAdded, List<string> viewsRemoved)
		{
			List<(IntPtr Handle, OtherWindow Window, WindowName Name)> named = this.OtherWindowNames();
			bool changed = false;
			foreach ((IntPtr handle, OtherWindow other, WindowName name) in named.Where(window => window.Name.IsNone))
			{
				other.Name = name;
				if (this._thumbnailViews.TryGetValue(handle, out IThumbnailView view))
				{
					this.RemoveClientView(view, viewsRemoved);
					changed = true;
				}
			}

			foreach ((IntPtr handle, OtherWindow other, WindowName name) in named.Where(window => !window.Name.IsNone && this._thumbnailViews.ContainsKey(window.Handle)))
			{
				IThumbnailView view = this._thumbnailViews[handle];
				other.Name = name;
				view.WindowTitle = other.Title;
				// An entry that stands for one window now and for all of them the next moment keeps its name, but not whose hotkey and place it is
				if ((name.Key != view.Title) || (name.IsShared != view.LabelsWindowTitle))
				{
					this.RenameClientView(view, name.Key, viewsAdded, viewsRemoved);
					changed = true;
				}
				view.LabelsWindowTitle = name.IsShared;
			}

			foreach ((IntPtr handle, OtherWindow other, WindowName name) in named.Where(window => !window.Name.IsNone && !this._thumbnailViews.ContainsKey(window.Handle)))
			{
				other.Name = name;
				this.AddClientView(new ProcessInfo(handle, other.Title, other.ProcessId, false, other.Program), name.Key, other, viewsAdded, found.Contains(handle));
				changed = true;
			}

			return changed;
		}

		// The name each window of the listed programs goes by now (WindowIdentity.ResolveProgram), in the order EVE-O found them. The windows of
		// a program taken off the list go at the next refresh, as they are
		private List<(IntPtr Handle, OtherWindow Window, WindowName Name)> OtherWindowNames()
		{
			Dictionary<IntPtr, (int Place, bool IsTopMost, bool IsCloaked)> order = this._processMonitor.OtherProgramWindows
				.Select((window, place) => (window.Handle, Place: place, window.IsTopMost, window.IsCloaked))
				.ToDictionary(window => window.Handle, window => (window.Place, window.IsTopMost, window.IsCloaked));
			(int Place, bool IsTopMost, bool IsCloaked) PlaceOf(IntPtr handle) => order.TryGetValue(handle, out (int Place, bool IsTopMost, bool IsCloaked) place) ? place : (int.MaxValue, false, false);

			List<(IntPtr Handle, OtherWindow Window, WindowName Name)> named = new List<(IntPtr Handle, OtherWindow Window, WindowName Name)>();
			foreach (IGrouping<string, KeyValuePair<IntPtr, OtherWindow>> program in this._otherWindows
				.Where(window => this._configuration.IsExecutableToPreview(window.Value.Program))
				.GroupBy(window => window.Value.Program, StringComparer.OrdinalIgnoreCase))
			{
				bool byAppWindow = WindowIdentity.EntriesOf(this._configuration.OtherPrograms, program.Key).Any(entry => entry.IsByProcess && !entry.IsWholeProgram);
				List<ProgramWindow> windows = program.OrderBy(window => PlaceOf(window.Key).Place)
					.Select(window => new ProgramWindow(window.Key.ToInt64(), window.Value.Title, byAppWindow ? this.ReadAppId(window.Key, window.Value) : null, PlaceOf(window.Key).IsTopMost, PlaceOf(window.Key).IsCloaked))
					.ToList();
				IReadOnlyDictionary<long, WindowName> names = this._identity.ResolveProgram(program.Key, windows, this._configuration.OtherPrograms);
				named.AddRange(program.Select(window => (window.Key, window.Value, names[window.Key.ToInt64()])));
			}

			return named;
		}

		// The window's AppUserModelID, asked for only when an entry of its program matches by it: while none has been read, at most
		// APP_ID_READS times, only while the handle still belongs to the window's process, and never for an EVE client's window
		private string ReadAppId(IntPtr handle, OtherWindow other)
		{
			if ((other.AppId == null) && (other.AppIdReads < ThumbnailManager.APP_ID_READS) && !Implementation.ProcessMonitor.IsEveProcessName(other.Program))
			{
				other.AppId = Shell32NativeMethods.GetAppUserModelId(handle, other.ProcessId, this.IsKnownEveClientProcess);
				other.AppIdReads++;
			}

			return other.AppId;
		}

		// Whether a preview's window may be switched to by its name: not one that goes by a title entry and shows another title since the last
		// refresh (a browser with another tab in front)
		private bool IsNameCurrent(IntPtr handle)
		{
			return this._identity.IsTitleCurrent(handle.ToInt64(), () => Implementation.ProcessMonitor.GetLiveTitle(handle));
		}

		// The windows whose name isn't current, as the predictions were worked out with them
		private readonly HashSet<long> _staleNames = new HashSet<long>();

		// The predictions are worked out again once a title entry's window stops showing its title, or shows it again, so that they always
		// say where the keys go
		private void FollowLiveTitles()
		{
			List<long> stale = this._identity.TitleWindows.Where(handle => !this.IsNameCurrent(new IntPtr(handle))).ToList();
			if (!this._staleNames.SetEquals(stale))
			{
				this._staleNames.Clear();
				this._staleNames.UnionWith(stale);
				this.InvalidatePredictionsCache();
			}
		}

		// The name of the client whose window is in front, for the hotkey hold (HotkeyHold): another program's window only when it has a
		// preview itself, as the previews' hiding goes by; an EVE client's by its process, whichever of its windows it is
		private string ClientInFront(IntPtr window, int processId)
		{
			return this._thumbnailViews.TryGetValue(window, out IThumbnailView view) ? view.Title
				: this._thumbnailViews.Values.FirstOrDefault(client => (client.ProcessId == processId) && !this.IsOtherProgramWindow(client))?.Title;
		}

		// A process id of an EVE client EVE-O previews (an EVE client's view, not another program's): the app-ID read never
		// reaches its windows (see Shell32NativeMethods.GetAppUserModelId)
		private bool IsKnownEveClientProcess(int processId)
		{
			return this._thumbnailViews.Values.Any(view => (view.ProcessId == processId) && !this.IsOtherProgramWindow(view));
		}

		// The other programs' settings changed (the Other programs tab, a profile switch, a reset, an edit of the file):
		// every window of theirs is named again. The program list itself (which windows are found) follows at the next
		// refresh (ProcessMonitor reads it every time)
		public async void RefreshOtherPrograms()
		{
			List<string> viewsAdded = new List<string>();
			List<string> viewsRemoved = new List<string>();
			HashSet<string> listedBefore = this.ListedNames();
			if (this.NameOtherWindows(new HashSet<IntPtr>(), viewsAdded, viewsRemoved))
			{
				this.UpdatePriorityBoost();
				await this.PublishRowChanges(listedBefore, viewsAdded, viewsRemoved);
			}
		}

		// A name that stands for several windows at once (an entry for every window of its program)
		private bool IsSharedName(string key)
		{
			return this._otherWindows.Values.Any(other => other.Name.IsShared && (other.Name.Key == key));
		}

		// A preview under a name several windows share (an entry for every window of its program)
		private bool IsSharedView(IThumbnailView view)
		{
			return this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && other.Name.IsShared;
		}
	}
}
