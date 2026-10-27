using EveOPreview.View;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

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

		// The place of a preview that just got a name of its own (a new window, a login screen's client that logged in, or
		// another program's window that took an entry):
		// its saved place, kept on a monitor; with none, the first free spot next to the other previews, saved (for a window
		// named by its title, or on a first start before its Default is touched, only kept: KeepPlacedLocation). With no free spot left (the monitor is full) it goes where it went
		// before (fallback, kept on a monitor) and nothing is saved, so it is placed again the next time it comes. fromSaved:
		// the place is a saved one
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
				return this.GetClampedThumbnailLocation(fallback, size);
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

		// The name a preview had gave it no place of its own: a login screen's ("EVE"), or the name a program's windows
		// without an entry share (WindowIdentity.ProgramKey); neither is placed nor saved (IsManageableThumbnail). Its new
		// name is the first it has a place under, as for a new window (RenameClientView)
		private bool HadNoPlaceOfItsOwn(IThumbnailView view, string oldKey)
		{
			return (oldKey == ThumbnailManager.DEFAULT_CLIENT_TITLE)
				|| (this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && (oldKey == WindowIdentity.ProgramKey(other.Program)));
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
		// another preview (shown or hidden, one of a window in its vanish grace included) nor over the login screens' spot,
		// where every client starts, while their previews are shown
		private Point? FindPreviewSpot(IThumbnailView view, Size size, ICollection<IThumbnailView> leftOut)
		{
			Size frame = this.PreviewFrameSize();
			List<Rectangle> taken = new List<Rectangle>();
			List<Rectangle> placed = new List<Rectangle>();
			foreach (IThumbnailView other in this._thumbnailViews.Values.Concat(this._vanishedViews.Values))
			{
				if (ReferenceEquals(other, view) || ((leftOut != null) && leftOut.Contains(other)))
				{
					continue;
				}

				Rectangle rect = new Rectangle(other.ThumbnailLocation, other.ThumbnailSize + frame);
				taken.Add(rect);
				if (this.IsManageableThumbnail(other))
				{
					// The hovered one stays under the pointer, and the first refresh with none hovered moves it to its own place:
					// that place is kept clear too, and is where it counts among the others. Else a preview placed meanwhile
					// could get the spot chosen for a client that logged in under the pointer, and the two would overlap once the
					// pointer left (review, finding 2)
					Point? afterHover = (other.Id == this._hoveredThumbnail) ? this.PlaceAfterHover(other) : null;
					if (afterHover.HasValue)
					{
						rect = new Rectangle(afterHover.Value, this._configuration.GetThumbnailSize(other.Title, this._configuration.ThumbnailSize) + frame);
						taken.Add(rect);
					}
					placed.Add(rect);
				}
			}

			if (!this._configuration.HideLoginClientThumbnail)
			{
				Size loginSize = this._configuration.GetThumbnailSize(ThumbnailManager.DEFAULT_CLIENT_TITLE, this._configuration.ThumbnailSize);
				Point loginPlace = this.GetClampedThumbnailLocation(this._configuration.LoginThumbnailLocation, loginSize);
				taken.Add(new Rectangle(loginPlace, loginSize + frame));
			}

			List<(Rectangle Bounds, Rectangle WorkArea)> monitors = this._windowManager.GetAllMonitorBounds()
				.Select(bounds => (Bounds: bounds, WorkArea: this._windowManager.GetNearestMonitor(bounds).WorkArea))
				.ToList();
			Rectangle workArea = PreviewPlacement.ChooseWorkArea(monitors, placed);
			Size grid = this._configuration.ThumbnailSnapToGrid
				? new Size(this._configuration.ThumbnailSnapToGridSizeX, this._configuration.ThumbnailSnapToGridSizeY)
				: Size.Empty;

			return PreviewPlacement.FindSpot(size + frame, placed, taken, workArea, ThumbnailManager.PREVIEW_PLACEMENT_GAP, grid);
		}

		// With frames on, a preview's window is larger than its picture (ThumbnailSize is its client area, its place the
		// window's top left): the sizing border on each side and the tool window's caption on top
		private Size PreviewFrameSize()
		{
			if (!this._configuration.ShowThumbnailFrames)
			{
				return Size.Empty;
			}

			return new Size(2 * SystemInformation.HorizontalResizeBorderThickness,
				SystemInformation.ToolWindowCaptionHeight + (2 * SystemInformation.VerticalResizeBorderThickness));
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
		// refresh puts it, for another program's window named by its title ("Main window only (as before)", no entry matched)
		// and on a first start while the Default it made is untouched (IsFirstStartDefaultUntouched). Such a window's title
		// changes: a place saved under the title it first showed would stay in the profile, with a row on the Characters
		// page, for every title it ever starts with (review, finding 1). A first start's untouched Default is replaced when
		// the wizard's offer of a found config is answered "Use it", and removed when the wizard is closed without a choice;
		// a saved spot made it touched, so "Use it" kept it and brought the found one in under a free name, and the offer was
		// not made again (follow-up). Either is placed again the next time it comes, as on a full monitor; a drag still saves
		// it, as before
		private void KeepPlacedLocation(IThumbnailView view, Point location)
		{
			if (this.IsNamedByItsTitle(view) || this._configurationStorage.IsFirstStartDefaultUntouched())
			{
				this._clampedThumbnailLocations[this.GetLocationKey(view.Title, this._activeClient.Title)] = location;
				return;
			}

			this.SavePlacedLocation(view.Title, location);
		}

		// Another program's window named by its title (WindowNameKind.Title). An EVE client goes by its title too, but is no
		// other program's window (_otherWindows)
		private bool IsNamedByItsTitle(IThumbnailView view)
		{
			return this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && (other.Name.Kind == WindowNameKind.Title);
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
