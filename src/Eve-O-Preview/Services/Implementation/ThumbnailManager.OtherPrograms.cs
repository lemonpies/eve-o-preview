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
	sealed partial class ThumbnailManager
	{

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

        // A preview under a name several windows share (a program's windows without an entry)
        private bool IsSharedView(IThumbnailView view)
        {
            return this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && other.Name.IsShared;
        }
	}
}
