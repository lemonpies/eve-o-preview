using EveOPreview.Mediator.Messages;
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
		// one changes: those placed before it, not shown yet, are placed again (PlaceBatchAgain)
		private List<string> _placementBatch;
		private readonly List<(IThumbnailView View, string Title)> _placedInBatch = new List<(IThumbnailView View, string Title)>();
		// A save of the profile for the places just given, posted once for all of them (SavePlacedPreviews)
		private bool _placementSavePending;

		// The place of a preview that just got a name of its own (a new window, or a login screen's client that logged in):
		// its saved place, kept on a monitor; with none, the first free spot next to the other previews, saved. With no free
		// spot left (the monitor is full) it goes where it went before (fallback, kept on a monitor) and nothing is saved, so
		// it is placed again the next time it comes. fromSaved: the place is a saved one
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

			this.SavePlacedLocation(view.Title, spot.Value);
			if (!ReferenceEquals(batch, this._placementBatch))
			{
				this._placementBatch = batch;
				this._placedInBatch.Clear();
			}
			this._placedInBatch.Add((view, view.Title));
			return spot.Value;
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
				// The ones not placed again yet are left out, as if they had not come yet
				Point? spot = this.FindPreviewSpot(view, view.ThumbnailSize, placed.Skip(i + 1).ToList());
				if (!spot.HasValue || (spot.Value == view.ThumbnailLocation))
				{
					// No spot any more (the monitor is full now): it stays where it was placed
					continue;
				}

				this.SavePlacedLocation(view.Title, spot.Value);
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

		// A placed preview's place, saved as a drag saves it (SaveThumbnailLocation): under the client in front with "Unique
		// layout for each EVE client" on, in the one layout otherwise; the profile is written once the batch is done
		private void SavePlacedLocation(string title, Point location)
		{
			this._configuration.SetThumbnailLocation(title, this._activeClient.Title, location);
			this._clampedThumbnailLocations[this.GetLocationKey(title, this._activeClient.Title)] = location;

			if (!this._placementSavePending)
			{
				this._placementSavePending = true;
				this._platform.Post(this.SavePlacedPreviews);
			}
		}

		private async void SavePlacedPreviews()
		{
			this._placementSavePending = false;
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
