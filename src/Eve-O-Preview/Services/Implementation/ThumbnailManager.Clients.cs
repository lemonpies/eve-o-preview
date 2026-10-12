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

        // A new window's preview, under its name (key): an EVE client's title, or the name another program's window goes by
        // (other: that window, see AddOtherProgramWindow). firstFound: the window was just found, which is when a window
        // layout is applied (an EVE client's, or an entry's "Restore this window's position"); never when a window gets a
        // preview at a title change or a settings change
        private IThumbnailView AddClientView(IProcessInfo process, string key, OtherWindow other, List<string> viewsAdded, bool firstFound, WindowName? eveName = null)
        {
                Size initialSize = this._configuration.ThumbnailSize;
                if (this._configuration.PerClientThumbnailSize.Any(x => x.Key == key))
                {
                    initialSize = this._configuration.PerClientThumbnailSize[key];
                }

                IThumbnailView view = this._thumbnailViewFactory.Create(process.Handle, key, this._configuration.ThumbnailSize, process.Id);
                view.IsOverlayEnabled = this._configuration.ShowThumbnailOverlays;
                this.ApplyExclusion(view, key, "from the profile", opened: true);
                // The factory set the title, which draws the marker, before the exclusion was known: draw it now (a preview
                // left out by the profile showed no marker after a restart of EVE-O; 8.0.2.68)
                view.SetCycleGroupIndicator(view.IsExcludedFromCycleGroup, this._configuration.CycleGroupIndicatorAnchor);
                view.SetFrames(this._configuration.ShowThumbnailFrames);
                // Max/Min size limitations should be set AFTER the frames are disabled
                // Otherwise thumbnail window will be unnecessary resized
                view.SetSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
                view.SetTopMost(this._configuration.ShowThumbnailsAlwaysOnTop);

                // A program's windows without an entry (a shared name) start where Windows puts a new window, one apart
                // from the other, and are neither placed nor saved from then on, like the login screens (IsManageableThumbnail)
                if ((other == null) || !other.Name.IsShared)
                {
                    Point savedLocation = this.IsManageableThumbnail(view)
                                                ? this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation)
                                                : this._configuration.LoginThumbnailLocation;
                    Point clamped = this.GetClampedThumbnailLocation(view, savedLocation, initialSize);
                    this._clampedThumbnailLocations[this.GetLocationKey(view.Title, this._activeClient.Title)] = clamped;
                    view.ThumbnailLocation = clamped;
                }

                this._thumbnailViews.Add(view.Id, view);
                this.InvalidatePredictionsCache();
                if (!process.IsEveClient)
                {
                    this._otherProgramWindows.Add(view.Id);
                }
                if (other != null)
                {
                    view.WindowTitle = other.Title;
                    view.LabelsWindowTitle = other.Name.IsShared;
                }
                else if (process.IsEveClient)
                {
                    // The title the window shows; the key is its character's while the window is logged off
                    view.WindowTitle = process.Title ?? key;
                    view.IsLoggedOff = (eveName?.Kind == WindowNameKind.Remembered) || (eveName?.Kind == WindowNameKind.Launched);
                    view.IsAccountStandIn = (eveName?.Kind == WindowNameKind.Launched) && eveName.Value.ByAccount;
                }

                this.AttachViewEvents(view);

                this.RegisterClientHotkey(view);

				// For another program's window only its entry's "Restore this window's position" applies, and only when the
				// window is first found (see RestoresPosition); caption and affinity never
				if (firstFound)
				{
					this.ApplyClientLayout(view);
				}
				this.ApplyCaptionBar(view);
				this.ApplyCoreAffinity(view);

                // TODO Add extension filter here later
                if (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE)
                {
                    viewsAdded.Add(view.Title);
                }

                return view;
        }

        // A preview's name changes (an EVE client's log-in, log-off or rename; another program's window taking or leaving
        // an entry): its settings rows, own hotkey and place follow the new name
        private void RenameClientView(IThumbnailView view, string key, List<string> viewsAdded, List<string> viewsRemoved)
        {
                    string oldKey = view.Title;
                    viewsRemoved.Add(view.Title);
                    view.Title = key;
                    viewsAdded.Add(view.Title);
                    this.InvalidatePredictionsCache();

                    // The window in front changed its title to a name (a login "EVE" to "EVE - Name", a rename, a browser's
                    // tab): the client in front goes by the new title from now on. It kept the old one until the next
                    // switch: a priority client that logged in while in front was minimized once when the player switched
                    // away, and per-client thumbnail places were looked up and saved under the old title (e.g. "EVE").
                    // A log-off (back to "EVE") keeps the character's title, as before: a priority character that logs off
                    // while in front stays up when the player switches away, and "Unique layout for each EVE client" keeps
                    // its layout rather than switching to the login screens' one
                    if ((view.Id == this._activeClient.Handle) && (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE))
                    {
                        this._activeClient = (view.Id, view.Title);
                    }

                    this.RegisterClientHotkey(view, oldKey);
                    this.ApplyExclusion(view, view.Title, "title change");
                    view.SetCycleGroupIndicator(view.IsExcludedFromCycleGroup, this._configuration.CycleGroupIndicatorAnchor);

                    // A client that just logged in goes from the login spot to its own place now, not only on the next
                    // refresh with no thumbnail hovered (the hovered one itself stays under the pointer until it leaves)
                    if (this.IsManageableThumbnail(view) && (view.Id != this._hoveredThumbnail))
                    {
                        this.DisableViewEvents();
                        Size size = this._configuration.GetThumbnailSize(view.Title, this._activeClient.Title, view.ThumbnailSize);
                        Point savedLocation = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation);
                        Point clamped = this.GetClampedThumbnailLocation(view, savedLocation, size);
                        this._clampedThumbnailLocations[this.GetLocationKey(view.Title, this._activeClient.Title)] = clamped;
                        view.ThumbnailLocation = clamped;
                        view.ThumbnailSize = size;
                        this.EnableViewEvents();
                    }
        }

        // A window is gone (or, another program's, gets no preview any more): its preview goes
        private void RemoveClientView(IThumbnailView view, List<string> viewsRemoved)
        {
                if (view.Id == this._activeClient.Handle)
                {
                    // The client a hit landed on is gone: no prewarm from it
                    this.CancelPrewarmAfterHit();
                }
                this._thumbnailViews.Remove(view.Id);
                this.InvalidatePredictionsCache();
                this._otherProgramWindows.Remove(view.Id);
                // A layout kept pending for it goes too, unless another window has the title (a new one is placed anyway)
                if (!this._thumbnailViews.Values.Any(other => other.Title == view.Title))
                {
                    this._layoutsPending.Remove(view.Title);
                    this._layoutShowTries.Remove(view.Title);
                    this._layoutMoveFrom.Remove(view.Title);
                }
                // The window's binding goes with it: its character is free (rule R6)
                foreach (long affected in this._identity.ForgetEve(view.Id.ToInt64()))
                {
                    // A window whose launch names the character this one held: named again at the end of the refresh
                    this._launchRenamePending.Add(affected);
                }
                if (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE)
                {
                    viewsRemoved.Add(view.Title);
                }

                view.UnregisterHotkey();
                this.HandOnSharedHotkey(view);

                this.DetachViewEvents(view);

                view.Close();
        }

        // Another program's window, just found: its name, and a preview unless it gets none (only windows with an entry,
        // none matched). Kept either way, so a later title can bind it
        private void AddOtherProgramWindow(IProcessInfo process, List<string> viewsAdded, List<string> viewsRemoved)
        {
            if (this._otherWindows.TryGetValue(process.Handle, out OtherWindow known) && this._thumbnailViews.ContainsKey(process.Handle))
            {
                // Known already, with its preview (not expected: see ProcessMonitor.Forget): named again, as at a title change
                known.Title = process.Title ?? "";
                this.UpdateOtherProgramWindow(process.Handle, known, viewsAdded, viewsRemoved, null);
                return;
            }

            OtherWindow other = new OtherWindow { Program = process.ProgramName ?? "", Title = process.Title ?? "", ProcessId = process.Id };
            this._otherWindows[process.Handle] = other;
            other.Name = this.ResolveOtherWindow(process.Handle, other);
            if (!other.Name.IsNone)
            {
                this.AddClientView(process, other.Name.Key, other, viewsAdded, true);
            }
        }

        // Another program's window's name, again: its title changed, or the other programs' settings did. The thrash fix:
        // a window whose name stays (bound to its entry whatever tab it shows, or one of the program's windows without an
        // entry) only gets its new title for its label; no settings rows, hotkey, place, layout, caption or affinity. A new
        // name goes through the re-key path as an EVE client's log-in does (without re-applying its window layout, caption
        // or affinity); no name any more (no entry, only windows with an entry): its preview goes
        private void UpdateOtherProgramWindow(IntPtr handle, OtherWindow other, List<string> viewsAdded, List<string> viewsRemoved, HashSet<string> freedPrograms)
        {
            WindowName before = other.Name;
            other.Name = this.ResolveOtherWindow(handle, other);
            if ((before.Kind == WindowNameKind.Entry) && (other.Name.Entry != before.Entry))
            {
                freedPrograms?.Add(other.Program);
            }

            bool hasView = this._thumbnailViews.TryGetValue(handle, out IThumbnailView view);
            if (other.Name.IsNone)
            {
                if (hasView)
                {
                    this.RemoveClientView(view, viewsRemoved);
                }
                return;
            }

            if (!hasView)
            {
                if (other.Name.Kind == WindowNameKind.Title)
                {
                    // Its program went back to "main window only (as before)", which shows one window per process, and
                    // this may not be it: ProcessMonitor reports it again as new if it is (no preview flashes up for the
                    // others until the next refresh drops them)
                    this._otherWindows.Remove(handle);
                    this._identity.Forget(handle.ToInt64());
                    this._processMonitor.Forget(handle);
                    return;
                }

                // A preview at a title or settings change: no window layout (see AddClientView)
                this.AddClientView(new Implementation.ProcessInfo(handle, other.Title, other.ProcessId, false, other.Program), other.Name.Key, other, viewsAdded, false);
                return;
            }

            view.WindowTitle = other.Title;
            if (other.Name.Key != view.Title)
            {
                this.RenameClientView(view, other.Name.Key, viewsAdded, viewsRemoved);
            }
            view.LabelsWindowTitle = other.Name.IsShared;
        }

        // Every window of a program (or of all programs: null) again; onlyUnbound: those not holding an entry (an entry
        // was freed). Returns nothing; the settings window's rows are in viewsAdded / viewsRemoved
        private void UpdateOtherProgramWindows(string program, bool onlyUnbound, List<string> viewsAdded, List<string> viewsRemoved)
        {
            HashSet<string> freedPrograms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<IntPtr, OtherWindow> window in this._otherWindows.ToList())
            {
                // A program taken off the list: its windows go at the next refresh, as they are
                if (((program != null) && !string.Equals(window.Value.Program, program, StringComparison.OrdinalIgnoreCase))
                    || (onlyUnbound && (window.Value.Name.Kind == WindowNameKind.Entry))
                    || !this._configuration.IsExecutableToPreview(window.Value.Program))
                {
                    continue;
                }

                this.UpdateOtherProgramWindow(window.Key, window.Value, viewsAdded, viewsRemoved, freedPrograms);
            }

            // An entry that moved from one window to another in this pass: once more for the windows left without one
            if (!onlyUnbound)
            {
                foreach (string freed in freedPrograms)
                {
                    this.UpdateOtherProgramWindows(freed, true, viewsAdded, viewsRemoved);
                }
            }
        }

        // The name another program's window goes by now (see WindowIdentity.Resolve; an entry whose preview is hidden keeps
        // its window). Its AppUserModelID is read only when one of its program's entries matches by it: while none has been
        // read, at most APP_ID_READS times (at its discovery, title changes and settings changes), only while the handle
        // still belongs to the window's process, and never for an EVE client's window
        private WindowName ResolveOtherWindow(IntPtr handle, OtherWindow other)
        {
            List<OtherProgramConfiguration> programs = this._configuration.OtherPrograms;
            if ((other.AppId == null) && (other.AppIdReads < ThumbnailManager.APP_ID_READS) && !Implementation.ProcessMonitor.IsEveProcessName(other.Program)
                && WindowIdentity.UsableEntries(programs).Any(usable => string.Equals(usable.Program, other.Program, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(usable.Entry.AppWindow)))
            {
                other.AppId = Shell32NativeMethods.GetAppUserModelId(handle, other.ProcessId);
                other.AppIdReads++;
            }

            return this._identity.Resolve(handle.ToInt64(), false, other.Program, other.Title, other.AppId, programs,
                entry => this._configuration.IsThumbnailDisabled(entry));
        }

        // The other programs' settings changed (the Other programs tab, a profile switch, a reset, an edit of the file):
        // every window of theirs is named again. The program list itself (which windows are found) follows at the next
        // refresh (ProcessMonitor reads it every time)
        public async void RefreshOtherPrograms()
        {
            List<string> viewsAdded = new List<string>();
            List<string> viewsRemoved = new List<string>();
            HashSet<string> listedBefore = this.ListedNames();
            this.UpdateOtherProgramWindows(null, false, viewsAdded, viewsRemoved);

            if ((viewsAdded.Count > 0) || (viewsRemoved.Count > 0))
            {
                this.UpdatePriorityBoost();
                await this.PublishRowChanges(listedBefore, viewsAdded, viewsRemoved);
            }
        }

        // A name that stands for several windows at once (a program's windows without an entry)
        private bool IsSharedName(string key)
        {
            return this._otherWindows.Values.Any(other => other.Name.IsShared && (other.Name.Key == key));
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

        // We shouldn't manage some thumbnails (like thumbnail of the EVE client sitting on the login screen), nor the ones of a
        // program's windows without an entry, which share its name: one saved place would pile them all on one spot
        // TODO Move to a service (?)
        private bool IsManageableThumbnail(IThumbnailView view)
        {
            return (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE) && !this.IsSharedView(view);
        }

        // A preview under a name several windows share (a program's windows without an entry)
        private bool IsSharedView(IThumbnailView view)
        {
            return this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && other.Name.IsShared;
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
