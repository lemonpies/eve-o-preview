using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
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
	sealed partial class ThumbnailManager
	{

		// A new window's preview, under its name (key): an EVE client's title, or the name another program's window goes by
		// (other: that window, see NameOtherWindows). firstFound: the window was just found, which is when a window
		// layout is applied (an EVE client's, or an entry's "Restore this window's position"); never when a window gets a
		// preview at a title change, a settings change or as the program's last used one
		private IThumbnailView AddClientView(ProcessInfo process, string key, OtherWindow other, List<string> viewsAdded, bool firstFound, WindowName? eveName = null)
		{
			Size initialSize = this._configuration.GetThumbnailSize(key, this._configuration.ThumbnailSize);

			IThumbnailView view = this._thumbnailViewFactory.Create(process.Handle, key, initialSize, process.Id);
			view.IsOverlayEnabled = this._configuration.ShowThumbnailOverlays;
			this.ApplyExclusion(view, key, "from the profile", opened: true);
			// The factory set the title, which draws the marker, before the exclusion was known: draw it now (a preview
			// left out by the profile showed no marker after a restart of EVE-O; 8.0.2.68)
			this.ShowCycleGroupIndicator(view);
			view.SetSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
			view.SetTopMost(this._configuration.ShowThumbnailsAlwaysOnTop);
			// The refresh sets it too, but not while a preview is hovered: one that came meanwhile was shown at the window's
			// creation opacity (10%) until the pointer left (review bin 3, p06, finding 10)
			view.SetOpacity(this._configuration.GetThumbnailOpacity(view.Title));

			// A program's windows that share an entry's name start where Windows puts a new window, one apart
			// from the other, and are neither placed nor saved from then on, like the login screens (IsManageableThumbnail).
			// A login screen's goes to the first free spot of the login screens' strip, its own by window (TakeLoginSpot), not
			// under "EVE" in the clamp cache, where every one had the same spot.
			// Any other preview goes to its saved place, or with none to a free spot next to the others (PlaceNamedPreview)
			bool fromSaved = false;
			if ((other == null) || !other.Name.IsShared)
			{
				Point clamped;
				if (this.IsManageableThumbnail(view))
				{
					clamped = this.PlaceNamedPreview(view, initialSize, view.ThumbnailLocation, viewsAdded, out fromSaved);
					this._clampedThumbnailLocations[this.GetLocationKey(view.Title, this._activeClient.Title)] = clamped;
				}
				else
				{
					clamped = this.TakeLoginSpot(view);
				}
				view.ThumbnailLocation = clamped;
			}

			this._thumbnailViews.Add(view.Id, view);
			// The first preview starts the 25 ms timers at once (ThumbnailManager.IdleTimers.cs)
			this.SyncIdleTimers();
			if (fromSaved)
			{
				this.PlaceBatchAgain(viewsAdded);
			}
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

			// A login screen's preview that goes by a name now (a log-) lets its spot of the login screens' strip go at once.
			// HeldLoginSpots let it go only the next time it ran, and a log-in to a saved place doesn't run it: one that logged
			// off again with "Clients keep their character after logging off" off before anything else was placed went on
			// holding the spot from its character's place, and the next login screen skipped the empty login spot
			if ((oldKey == ThumbnailManager.DEFAULT_CLIENT_TITLE) && (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE))
			{
				this._loginSpots.Remove(view.Id);
			}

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
			this.ShowCycleGroupIndicator(view);

			// A client that just logged in goes from the login spot to its own place now, not only on the next
			// refresh with no thumbnail hovered (the hovered one itself stays under the pointer until it leaves).
			// Its own place: its saved one, or with none a free spot next to the others (PlaceNamedPreview); the same for
			// another program's window that goes by another entry now (IsPlacedAsNew). A renamed character with none saved
			// stays where it is
			bool placedAsNew = this.IsPlacedAsNew(view, oldKey);
			this._placesAfterHover.Remove(view.Id);
			if (view.Id != this._hoveredThumbnail)
			{
				this.DisableViewEvents();
				Size size = this._configuration.GetThumbnailSize(view.Title, this._configuration.ThumbnailSize);
				bool fromSaved = false;
				if (this.IsManageableThumbnail(view))
				{
					Point clamped;
					if (placedAsNew)
					{
						clamped = this.PlaceNamedPreview(view, size, view.ThumbnailLocation, viewsAdded, out fromSaved);
					}
					else
					{
						Point savedLocation = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation);
						clamped = this.GetClampedThumbnailLocation(savedLocation, size);
					}
					this._clampedThumbnailLocations[this.GetLocationKey(view.Title, this._activeClient.Title)] = clamped;
					view.ThumbnailLocation = clamped;
				}
				view.ThumbnailSize = size;
				this.EnableViewEvents();
				if (fromSaved)
				{
					this.PlaceBatchAgain(viewsAdded);
				}
			}
			else if (placedAsNew && this.IsManageableThumbnail(view))
			{
				// The hovered one: its free spot is chosen and kept now (KeepPlacedLocation), and the next refresh with none
				// hovered moves it there (a saved place it has already is found by that refresh); a preview placed meanwhile
				// keeps clear of it (FindPreviewSpot). Its size unzoomed: its own, or everyone's
				Size size = this._configuration.GetThumbnailSize(view.Title, this._configuration.ThumbnailSize);
				this.PlaceNamedPreview(view, size, view.ThumbnailLocation, viewsAdded, out _);
			}

			// From an entry's place to a shared name, which has none: another entry's, or the same one's that now stands for every window. The
			// label still tells whether the old name was shared too
			if (this.IsSharedView(view) && !view.LabelsWindowTitle)
			{
				this.DisableViewEvents();
				this.LeaveEntryPlace(view, this._configuration.GetThumbnailSize(view.Title, this._configuration.ThumbnailSize));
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
				// Windows may give the handle to another window: no client is in front until one is followed. The title stays,
				// so the cycle keys and the per-client layouts go on from it
				this._activeClient = (IntPtr.Zero, this._activeClient.Title);
			}
			this._thumbnailViews.Remove(view.Id);
			// The window's caption bar record goes, not restored: the window is gone, and Windows may give its handle to a new
			// client, whose own bits a stale record would take for EVE-O's change (a restore wrote to a window EVE-O never changed)
			this._captionStylesChanged.Remove(view.Id);
			this._gameLog?.WindowGone(view.Id);
			this.InvalidatePredictionsCache();
			this._otherProgramWindows.Remove(view.Id);
			this._placesAfterHover.Remove(view.Id);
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
			if (this._registeredClientHotkeys.Remove(view.Id, out Keys freed))
			{
				this.HandOnClientHotkey(freed);
			}

			ThumbnailManager.DetachViewEvents(view);

			view.Close();
		}

		// We shouldn't manage some thumbnails (like thumbnail of the EVE client sitting on the login screen), nor the ones of a
		// program's windows that share an entry's name: one saved place would pile them all on one spot
		private bool IsManageableThumbnail(IThumbnailView view)
		{
			return (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE) && !this.IsSharedView(view);
		}
	}
}
