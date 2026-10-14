using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using MediatR;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Rectangle = System.Drawing.Rectangle;

namespace EveOPreview.Services
{
	// Window list updates, client names, restart record, add/rename/remove and shared window helpers
	sealed partial class ThumbnailManager
	{
private async void UpdateThumbnailsList()
        {
            this._processMonitor.GetUpdatedProcesses(out ICollection<IProcessInfo> addedProcesses, out ICollection<IProcessInfo> updatedProcesses, out ICollection<IProcessInfo> removedProcesses);

            List<string> viewsAdded = new List<string>();
            List<string> viewsRemoved = new List<string>();
            // The names with a row in the settings window now: the rows change by the net change (see PublishRowChanges)
            HashSet<string> listedBefore = this.ListedNames();
            // Programs whose entry a window let go of this round (closed, or no longer matching): their other windows may
            // take it now
            HashSet<string> freedPrograms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            this.SyncKeepCharacters(viewsAdded, viewsRemoved);
            this.SyncLaunchRoute(viewsAdded, viewsRemoved);
            bool firstPass = !this._recordHandled;
            this.HandleRestartRecord();
            // Vanished windows whose grace is over count as closed, before a window with the same handle is looked at
            this.ExpireVanished(viewsRemoved);

            // The windows that closed in this pass: a new window of the same process replaces one (see AddEveClient)
            HashSet<IntPtr> closedHandles = new HashSet<IntPtr>(removedProcesses.Select(closed => closed.Handle));

            foreach (IProcessInfo process in addedProcesses)
            {
                if (!process.IsEveClient)
                {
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

            foreach (IProcessInfo process in updatedProcesses)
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
                    // entries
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
                    WindowName name = this._identity.ResolveEve(process.Handle.ToInt64(), process.Id, process.Title, this._keepCharacters, out IReadOnlyList<long> released, this.StartTicksFor(process.Id));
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

            foreach (IProcessInfo process in removedProcesses)
            {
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

            // The launch lines of the clients that wait for theirs are looked for (the setting "Tell login screens apart by the
            // EVE launcher's log"; nothing happens with it off)
            this.TickLaunchRoute(viewsAdded, viewsRemoved);

            // A window's character changed, or a window that had one closed: the restart record is written (not for a log-off)
            if (this._identity.TakeRecordChanged() && !this._configurationStorage.SaveClientRecord(this._identity.Record()))
            {
                // Not written (a locked or read-only folder): it is still to be written, at the next refresh
                this._identity.KeepRecordChanged();
            }

            await this.PublishRowChanges(listedBefore, viewsAdded, viewsRemoved);
        }

        // The profile's "Clients keep their character after logging off", looked at once per refresh. A change names every
        // EVE client again: on, each goes by the character its title shows (a window at the login screen has none yet and
        // goes by "EVE"); off, every binding goes and each window goes by its title, as before
        private void SyncKeepCharacters(List<string> viewsAdded, List<string> viewsRemoved)
        {
            bool keep = this._configuration.KeepCharacterAfterLogOff;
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
                this._identity.ForgetAllEve();
            }

            foreach (IThumbnailView view in this._thumbnailViews.Values.Where(view => !this.IsOtherProgramWindow(view)).ToList())
            {
                WindowName name = this._identity.ResolveEve(view.Id.ToInt64(), view.ProcessId, view.WindowTitle, keep, out IReadOnlyList<long> released, this.StartTicksFor(view.ProcessId));
                this.RenameReleasedClients(released, viewsAdded, viewsRemoved);
                this.ApplyEveName(view, name, view.WindowTitle, viewsAdded, viewsRemoved);
            }
        }

        // At EVE-O's start the restart record is offered to the windows found in the first pass (rule R8); with the setting
        // off it is not used, and a record left from an earlier session is emptied, so it can't come back stale later
        private void HandleRestartRecord()
        {
            if (this._recordHandled)
            {
                return;
            }

            this._recordHandled = true;
            IReadOnlyList<ClientRecordEntry> record = this._configurationStorage.LoadClientRecord();
            if (this._keepCharacters)
            {
                this._identity.OfferRecord(record);
            }
            else if ((record != null) && (record.Count > 0))
            {
                this._configurationStorage.SaveClientRecord(new List<ClientRecordEntry>());
            }
        }

        // A new EVE client window, named as WindowIdentity.ResolveEve says
        // The windows that gave the character up (rule R4) go by "EVE" again, and a window of the same process that closed in
        // this very pass (EVE replaced its main window, rule R6) loses its preview, before the new window takes its name: a
        // hotkey is held by one preview at a time, and the old holder would refuse it to the new one
        private void AddEveClient(IProcessInfo process, ICollection<IntPtr> closedHandles, List<string> viewsAdded, List<string> viewsRemoved)
        {
            WindowName name = this._identity.ResolveEve(process.Handle.ToInt64(), process.Id, process.Title, this._keepCharacters, out IReadOnlyList<long> released, this.StartTicksFor(process.Id));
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

            view.WindowTitle = liveTitle;
            view.IsAccountStandIn = standIn;
            view.IsLoggedOff = loggedOff;
            if (name.Key == view.Title)
            {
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
                WindowName name = this._identity.ResolveEve(handle, view.ProcessId, view.WindowTitle, this._keepCharacters, out IReadOnlyList<long> none, this.StartTicksFor(view.ProcessId));
                this.ApplyEveName(view, name, view.WindowTitle, viewsAdded, viewsRemoved);
                if ((view.Title != oldKey) && (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) && (view.Id != this._hoveredThumbnail))
                {
                    // The character's preview is now the other window's, at the character's place: this one goes to the
                    // login screens' place, as any window at the login screen starts
                    this.DisableViewEvents();
                    view.ThumbnailLocation = this.GetClampedThumbnailLocation(view, this._configuration.LoginThumbnailLocation, view.ThumbnailSize);
                    this.EnableViewEvents();
                }
                if (view.Id == this._activeClient.Handle)
                {
                    this._activeClient = (view.Id, view.Title);
                }
            }
        }

        // The names with a row in the settings window (Active Clients, the Hotkeys tab): every preview's name but the login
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
