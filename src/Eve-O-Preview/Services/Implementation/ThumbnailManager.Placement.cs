using EveOPreview.Configuration.Implementation;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.Services
{
	// Where a preview with no saved place goes: the first free spot next to the previews already placed (PreviewPlacement),
	// saved as if the player had moved it there. Before, every such preview stood at the top left of the main monitor, on
	// top of each other (a new window), or stayed at the login screens' spot (a login screen's client that logged in)
	sealed partial class ThumbnailManager
	{
		// What GetThumbnailLocation answers when nothing is saved for a preview: no saved place is that far off every screen
		private static readonly Point NO_SAVED_LOCATION = new Point(int.MinValue, int.MinValue);

		// No space between a placed preview and its neighbours: the edge snap docks a dragged preview flush against the one
		// it is dropped by, so a player's own row looks like that, and the most previews fit on the monitor (with snap to
		// grid on, the grid spaces them)
		private const int PREVIEW_PLACEMENT_GAP = 0;

		// The previews placed in the batch of window changes handled now (one window-list pass, or one renaming of other
		// programs' windows), under the names they were placed for, and that batch: the list its adds and renames write
		// their names to, a new one for each (UpdateThumbnailsList, RefreshOtherPrograms). Its windows come in no set order,
		// so a window with a saved place may come after a preview was placed, on that place or on the monitor the saved
		// one changes: those placed before it are placed again (PlaceBatchAgain). A new window's preview has not been shown
		// yet; one that got a name of its own in this pass (a login screen's client that logged in, a program's window that
		// took an entry) had been, but is moving anyway
		private List<string> _placementBatch;
		private readonly List<(IThumbnailView View, string Title)> _placedInBatch = new List<(IThumbnailView View, string Title)>();

		// Where a hovered preview goes once none is hovered, when it left its entry's place for a shared name (LeaveEntryPlace), which
		// has no place in the layout for the refresh to find. A drag lets it go
		private readonly Dictionary<IntPtr, Point> _placesAfterHover = new Dictionary<IntPtr, Point>();

		// The place of a preview that just got a name of its own (a new window, a login screen's client that logged in, or
		// another program's window that took an entry):
		// its saved place, kept on a monitor; with none, the first free spot next to the other previews, saved (on a first start
		// before its Default is touched, only kept: KeepPlacedLocation). With no free
		// spot left (the monitor is full) it goes where it went before (fallback, kept on a monitor) and nothing is saved, so
		// it is placed again the next time it comes; so does another program's window that finds only the places of its program's
		// other entries free (EntryPlaces), on one of those. fromSaved: the place is a saved one
		private Point PlaceNamedPreview(IThumbnailView view, Size size, Point fallback, List<string> batch, out bool fromSaved)
		{
			Point saved = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, ThumbnailManager.NO_SAVED_LOCATION);
			fromSaved = saved != ThumbnailManager.NO_SAVED_LOCATION;
			if (fromSaved)
			{
				return this.GetClampedThumbnailLocation(saved, size);
			}

			Point? spot = this.FindPreviewSpot(view, size, null);
			if (!spot.HasValue)
			{
				return this.FindPreviewSpot(view, size, null, false) ?? this.GetClampedThumbnailLocation(fallback, size);
			}

			this.KeepPlacedLocation(view, spot.Value);
			if (!ReferenceEquals(batch, this._placementBatch))
			{
				this._placementBatch = batch;
				this._placedInBatch.Clear();
			}
			this._placedInBatch.Add((view, view.Title));
			return spot.Value;
		}

		// A renamed preview is placed as a new window's (RenameClientView) when it brings no place along to its new name:
		// - a login screen's ("EVE") had none, nor had one under a name a program's windows share, which its label tells
		//   (LabelsWindowTitle, still as it was under that name): neither is placed nor saved (IsManageableThumbnail)
		// - another program's window that goes to another entry leaves its place to the entry it had, whose next window comes up there:
		// two previews stood on one spot when it stayed
		private bool IsPlacedAsNew(IThumbnailView view, string oldKey)
		{
			return (oldKey == ThumbnailManager.DEFAULT_CLIENT_TITLE) || view.LabelsWindowTitle || (this.IsOtherProgramWindow(view) && (view.Title != oldKey));
		}

		// Another program's window went from an entry with a place of its own to a name its program's windows share: it leaves that place
		// too, for a free spot, which isn't saved. With no free spot it stays where it is. The hovered one goes when the pointer has left it
		private void LeaveEntryPlace(IThumbnailView view, Size size)
		{
			Point? spot = this.FindPreviewSpot(view, size, null);
			if (!spot.HasValue)
			{
				return;
			}

			if (view.Id == this._hoveredThumbnail)
			{
				this._placesAfterHover[view.Id] = spot.Value;
			}
			else
			{
				view.ThumbnailLocation = spot.Value;
			}
		}

		// A preview at its saved place joined the batch: the previews placed in it so far are placed again, in the order
		// they came, as if it had come first (the free spots, and the monitor that holds the most previews, may differ)
		private void PlaceBatchAgain(List<string> batch)
		{
			if (!ReferenceEquals(batch, this._placementBatch))
			{
				// Another batch: what an earlier one placed has been shown there, and stays
				this._placementBatch = null;
				this._placedInBatch.Clear();
				return;
			}

			// Still the same preview under the name it was placed for (a window closed or renamed since keeps its place)
			List<IThumbnailView> placed = this._placedInBatch
				.Where(entry => this._thumbnailViews.TryGetValue(entry.View.Id, out IThumbnailView current) && ReferenceEquals(current, entry.View)
					&& (entry.View.Title == entry.Title))
				.Select(entry => entry.View)
				.ToList();
			for (int i = 0; i < placed.Count; i++)
			{
				IThumbnailView view = placed[i];
				// The hovered one (a client that logged in under the pointer) stays under it, at its zoom's size: its new
				// spot is kept (KeepPlacedLocation), and the next refresh with none hovered moves it there, as RenameClientView does
				bool hovered = view.Id == this._hoveredThumbnail;
				Size size = hovered ? this._configuration.GetThumbnailSize(view.Title, this._configuration.ThumbnailSize) : view.ThumbnailSize;
				// The ones not placed again yet are left out, as if they had not come yet
				Point? spot = this.FindPreviewSpot(view, size, placed.Skip(i + 1).ToList());
				if (!spot.HasValue || (!hovered && (spot.Value == view.ThumbnailLocation)))
				{
					// No spot any more (the monitor is full now): it stays where it was placed
					continue;
				}

				this.KeepPlacedLocation(view, spot.Value);
				if (hovered)
				{
					continue;
				}
				// Moved by EVE-O, not dragged: no move event (a drag's edge snap would pull it off the grid)
				bool ignoring = this._ignoreViewEvents;
				this.DisableViewEvents();
				view.ThumbnailLocation = spot.Value;
				if (!ignoring)
				{
					this.EnableViewEvents();
				}
			}
		}

		// The first free spot for a preview of this size (its picture: ThumbnailSize), or null with none: next to the other
		// previews (but those in leftOut), on the monitor that holds the most previews with a place of their own, never over
		// another preview (shown or hidden, one of a window in its vanish grace included) nor, while the login screens'
		// previews are shown, over the login screens' strip: its first spot, where every client starts, and every spot of it
		// a login screen's preview holds. Another program's window keeps clear of its program's other entries' places too
		// (EntryPlaces), but with clearOfEntries false
		private Point? FindPreviewSpot(IThumbnailView view, Size size, ICollection<IThumbnailView> leftOut, bool clearOfEntries = true)
		{
			List<Rectangle> taken = new List<Rectangle>();
			List<Rectangle> placed = new List<Rectangle>();
			this.CollectOtherPreviews(view, leftOut, taken, placed, null);
			if (clearOfEntries)
			{
				taken.AddRange(this.EntryPlaces(view, leftOut));
			}

			if (!this._configuration.HideLoginClientThumbnail)
			{
				Size loginSize = this.LoginPreviewSize();
				Point loginPlace = this.GetClampedThumbnailLocation(this._configuration.LoginThumbnailLocation, loginSize);
				taken.Add(new Rectangle(loginPlace, loginSize));
				// Where each stands is taken already; its spot too, where a hovered one goes back to from its zoom
				taken.AddRange(this.HeldLoginSpots(view, loginSize));
			}

			List<(Rectangle Bounds, Rectangle WorkArea)> monitors = this._windowManager.GetAllMonitorBounds()
				.Select(bounds => (Bounds: bounds, WorkArea: this._windowManager.GetNearestMonitor(bounds).WorkArea))
				.ToList();
			Rectangle workArea = PreviewPlacement.ChooseWorkArea(monitors, placed);
			Size grid = this._configuration.ThumbnailSnapToGrid
				? new Size(ThumbnailLimits.SnapToGridDistanceX, ThumbnailLimits.SnapToGridDistanceY)
				: Size.Empty;

			// The grid of the monitor's top-left, as a dropped preview snaps to it
			Point gridOrigin = PreviewMoveAll.GridOrigin(workArea, monitors.Select(monitor => monitor.Bounds).ToList());

			return PreviewPlacement.FindSpot(size, placed, taken, workArea, ThumbnailManager.PREVIEW_PLACEMENT_GAP, grid, gridOrigin);
		}

		// The places saved for the other entries of another program's window's program (none for an EVE client), and for the titles an older
		// profile has settings under (WindowIdentity.LegacyEntriesOf), but those of the previews in leftOut: its windows go from one
		// name to another as their titles and their order change, so a place no preview stands on now is where the entry's or the
		// title's next window comes up. An entry for every window has none
		private IEnumerable<Rectangle> EntryPlaces(IThumbnailView view, ICollection<IThumbnailView> leftOut)
		{
			if (!this._otherWindows.TryGetValue(view.Id, out OtherWindow window))
			{
				return Enumerable.Empty<Rectangle>();
			}

			return WindowIdentity.EntriesOf(this._configuration.OtherPrograms, window.Program)
				.Concat(WindowIdentity.LegacyEntriesOf(this._configuration.OtherPrograms, window.Program, title => this._configuration.GetThumbnailLocations(title).Count > 0))
				.Where(entry => !WindowIdentity.IsForEveryWindow(entry) && (entry.Name != view.Title) && (leftOut?.Any(other => other.Title == entry.Name) != true))
				.SelectMany(entry =>
				{
					Size size = this._configuration.GetThumbnailSize(entry.Name, this._configuration.ThumbnailSize);
					return this._configuration.GetThumbnailLocations(entry.Name).Select(place => new Rectangle(this.GetClampedThumbnailLocation(place, size), size));
				});
		}

		// Where the other previews stand (shown or hidden, one of a window in its vanish grace included), but view and those in
		// leftOut, into taken; placed (if given) gets those with a place of their own. With strip given (the login screens'
		// strip, TakeLoginSpot), a login screen's preview and the hovered one go there instead of into taken. With "No preview
		// for a client at the login screen" on, a login screen's preview that holds a spot of the strip (it took it while the
		// setting was off, and stays there, hidden) counts as standing on the login spot, where the hidden ones go
		// (TakeLoginSpot): new previews keep clear of that one rectangle, as before, not of a strip of spots nobody sees, and
		// their places are saved where they went before
		private void CollectOtherPreviews(IThumbnailView view, ICollection<IThumbnailView> leftOut, List<Rectangle> taken, List<Rectangle> placed, List<Rectangle> strip)
		{
			Point? hiddenLoginSpot = null;
			if (this._configuration.HideLoginClientThumbnail)
			{
				hiddenLoginSpot = this.GetClampedThumbnailLocation(this._configuration.LoginThumbnailLocation, this.LoginPreviewSize());
			}

			foreach (IThumbnailView other in this._thumbnailViews.Values.Concat(this._vanishedViews.Values))
			{
				if (ReferenceEquals(other, view) || ((leftOut != null) && leftOut.Contains(other)))
				{
					continue;
				}

				Rectangle rect = new Rectangle(other.ThumbnailLocation, other.ThumbnailSize);
				if (hiddenLoginSpot.HasValue && (other.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) && this._loginSpots.ContainsKey(other.Id))
				{
					rect = new Rectangle(hiddenLoginSpot.Value, other.ThumbnailSize);
				}
				bool hovered = other.Id == this._hoveredThumbnail;
				if ((strip != null) && (hovered || (other.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE)))
				{
					strip.Add(rect);
				}
				else
				{
					taken.Add(rect);
				}

				if (this.IsManageableThumbnail(other))
				{
					// The hovered one stays under the pointer, and the first refresh with none hovered moves it to its own place:
					// that place is kept clear too, and is where it counts among the others. Else a preview placed meanwhile
					// could get the spot chosen for a client that logged in under the pointer, and the two would overlap once the
					// pointer left (review, finding 2)
					Point? afterHover = hovered ? this.PlaceAfterHover(other) : null;
					if (afterHover.HasValue)
					{
						rect = new Rectangle(afterHover.Value, this._configuration.GetThumbnailSize(other.Title, this._configuration.ThumbnailSize));
						taken.Add(rect);
					}
					placed?.Add(rect);
				}
				else if (this._placesAfterHover.TryGetValue(other.Id, out Point placeAfterHover))
				{
					taken.Add(new Rectangle(placeAfterHover, this._configuration.GetThumbnailSize(other.Title, this._configuration.ThumbnailSize)));
				}
			}
		}

		// The login screens' strip: a login screen's preview ("EVE") has a spot of its own, side by side from
		// LoginThumbnailLocation, where it goes when it comes and where "Lock preview positions" puts it back. Kept by window for
		// this run and never saved: under their one name ("EVE", which the cycle groups' entry, the exclusions and the hotkeys
		// read) every one had the same place in the clamp cache, so they piled up on one spot. A spot is held while its window's
		// preview goes by "EVE" (HeldLoginSpots): a log-in, the window closing or a drag with the lock off lets it go
		private readonly Dictionary<IntPtr, Point> _loginSpots = new Dictionary<IntPtr, Point>();

		// A login screen's preview at the login screen takes the first free spot of the strip (PreviewPlacement.FindStripSpot),
		// on the monitor of the login screens' spot: never over another login screen's preview (where it stands, and its spot)
		// nor under the hovered preview (the pointer rests on it until it leaves), and but for the first spot never over any
		// other preview, as FindPreviewSpot keeps clear of them. The first spot is LoginThumbnailLocation kept on a monitor, as
		// before: one login screen's preview stands where it always did. With "No preview for a client at the login screen" on,
		// it holds no spot and goes on the first one, hidden, as before: FindPreviewSpot counts hidden previews too, so a strip
		// of hidden ones would keep new previews off spots nobody sees (review, finding 1)
		private Point TakeLoginSpot(IThumbnailView view)
		{
			Size size = this.LoginPreviewSize();
			Point start = this.GetClampedThumbnailLocation(this._configuration.LoginThumbnailLocation, size);

			if (this._configuration.HideLoginClientThumbnail)
			{
				this._loginSpots.Remove(view.Id);
				return start;
			}

			List<Rectangle> strip = this.HeldLoginSpots(view, size);
			List<Rectangle> others = new List<Rectangle>();
			this.CollectOtherPreviews(view, null, others, null, strip);

			Rectangle workArea = this._windowManager.GetNearestWorkArea(new Rectangle(start, size));
			Point spot = PreviewPlacement.FindStripSpot(size, start, strip, others, workArea, ThumbnailManager.PREVIEW_PLACEMENT_GAP);
			this._loginSpots[view.Id] = spot;
			return spot;
		}

		// Where "Lock preview positions" puts a login screen's preview back: its spot of the strip, kept on a monitor (they may
		// have changed since). One with none (a client logged off where its character's preview stood, or one dragged off its
		// spot with the lock off) takes the first free spot now, as the lock put every one back on the login screens' spot before
		private Point LoginSpotOf(IThumbnailView view)
		{
			if (!this._loginSpots.TryGetValue(view.Id, out Point spot))
			{
				return this.TakeLoginSpot(view);
			}

			spot = this.GetClampedThumbnailLocation(spot, this.LoginPreviewSize());
			this._loginSpots[view.Id] = spot;
			return spot;
		}

		// The spots the other login screens' previews hold, as rectangles of this size. One whose window is gone, or whose
		// preview goes by another name now, is let go here (a log-in lets it go at once: RenameClientView)
		private List<Rectangle> HeldLoginSpots(IThumbnailView view, Size size)
		{
			List<Rectangle> held = new List<Rectangle>();
			foreach (KeyValuePair<IntPtr, Point> entry in this._loginSpots.ToList())
			{
				bool known = this._thumbnailViews.TryGetValue(entry.Key, out IThumbnailView holder) || this._vanishedViews.TryGetValue(entry.Key, out holder);
				if (!known || (holder.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE))
				{
					this._loginSpots.Remove(entry.Key);
					continue;
				}

				if (entry.Key != view.Id)
				{
					held.Add(new Rectangle(entry.Value, size));
				}
			}

			return held;
		}

		// A login screen's preview's size: its own ("EVE" may have one), or everyone's
		private Size LoginPreviewSize()
		{
			return this._configuration.GetThumbnailSize(ThumbnailManager.DEFAULT_CLIENT_TITLE, this._configuration.ThumbnailSize);
		}

		// Where the refresh puts the hovered preview once none is hovered (RefreshThumbnails): its place in the clamp cache
		// (one chosen while it was hovered is there, SavePlacedLocation, KeepPlacedLocation), or else its saved one, kept on a
		// monitor at its size unzoomed (its own, or everyone's); null with neither (it stays where it is)
		private Point? PlaceAfterHover(IThumbnailView view)
		{
			if (this._clampedThumbnailLocations.TryGetValue(this.GetLocationKey(view.Title, this._activeClient.Title), out Point cached))
			{
				return cached;
			}

			Point saved = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, ThumbnailManager.NO_SAVED_LOCATION);
			if (saved == ThumbnailManager.NO_SAVED_LOCATION)
			{
				return null;
			}

			return this.GetClampedThumbnailLocation(saved, this._configuration.GetThumbnailSize(view.Title, this._configuration.ThumbnailSize));
		}

		// A placed preview's place, kept: saved (SavePlacedLocation), but only for this run, in the clamp cache, where the
		// refresh puts it, on a first start while the Default it made is untouched (IsFirstStartDefaultUntouched). That is replaced when
		// the wizard's offer of a found config is answered "Use it", and removed when the wizard is closed without a choice;
		// a saved spot made it touched, so "Use it" kept it and brought the found one in under a free name, and the offer was
		// not made again (follow-up). It is placed again the next time it comes, as on a full monitor; a drag still saves
		// it, as before
		private void KeepPlacedLocation(IThumbnailView view, Point location)
		{
			if (this._configurationStorage.IsFirstStartDefaultUntouched())
			{
				this._clampedThumbnailLocations[this.GetLocationKey(view.Title, this._activeClient.Title)] = location;
				return;
			}

			this.SavePlacedLocation(view.Title, location);
		}

		// A placed preview's place, saved as a drag saves it (SaveThumbnailLocation): under the client in front with "Unique
		// layout for each EVE client" on, in the one layout otherwise, and the profile written at once, as at the end of a drag
		// (RaiseThumbnailLocationUpdatedNotification). Not posted for later: one more work item on the UI thread moved the
		// timing of what follows (the L1 Gate)
		private void SavePlacedLocation(string title, Point location)
		{
			this._configuration.SetThumbnailLocation(title, this._activeClient.Title, location);
			this._clampedThumbnailLocations[this.GetLocationKey(title, this._activeClient.Title)] = location;
			this.RaiseThumbnailLocationUpdatedNotification(title);
		}
	}
}
