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

        // We shouldn't manage some thumbnails (like thumbnail of the EVE client sitting on the login screen), nor the ones of a
        // program's windows without an entry, which share its name: one saved place would pile them all on one spot
        // TODO Move to a service (?)
        private bool IsManageableThumbnail(IThumbnailView view)
        {
            return (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE) && !this.IsSharedView(view);
        }
	}
}
