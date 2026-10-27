using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.Services
{
	// The steps of a drag that moves every preview of the layout (IThumbnailView.ThumbnailMoveAll): Begin with the first
	// move of the pointer, Move for each one after it, End when the button is up
	public enum MoveAllStep
	{
		Begin,
		Move,
		End
	}

	// Ctrl + right-button drag on a preview moves every preview of the layout by the dragged preview's offset, so they keep
	// their arrangement. The rules, with no Windows calls: the grid snap of a single drag, and the clamp that keeps a
	// preview from ending on no monitor
	public static class PreviewMoveAll
	{
		// How often the other previews follow the drag at most: about one frame at 60 Hz. The dragged preview follows the
		// pointer on every mouse move, as in a single drag; the others are moved in steps, and the last step is the release
		public const int STEP_MS = 16;

		// A single drag's grid snap on release (ThumbnailView.MouseUp_Handler): the nearest grid point. A grid size below 1
		// (never in a profile: ThumbnailConfiguration's restrictions keep it at 1 or more) leaves that coordinate as it is
		public static Point SnapToGrid(Point location, int gridX, int gridY)
		{
			int x = (gridX >= 1) ? (int)Math.Round((double)location.X / (double)gridX) * gridX : location.X;
			int y = (gridY >= 1) ? (int)Math.Round((double)location.Y / (double)gridY) * gridY : location.Y;
			return new Point(x, y);
		}

		// The offset every preview moves by: from where the dragged preview began (draggedStart) to where it ends. That is
		// the drag's offset, snapped to the grid when the grid snap is on, and moved inside the nearest work area when the
		// dragged preview would end on no monitor at all
		public static Point FinalOffset(Rectangle draggedStart, Point offset, bool snapToGrid, int gridX, int gridY,
			IReadOnlyList<Rectangle> monitors, Func<Rectangle, Rectangle> nearestWorkArea)
		{
			Point end = new Point(draggedStart.X + offset.X, draggedStart.Y + offset.Y);
			if (snapToGrid)
			{
				end = PreviewMoveAll.SnapToGrid(end, gridX, gridY);
			}

			Point placed = PreviewMoveAll.KeepOnMonitor(new Rectangle(end, draggedStart.Size), monitors, nearestWorkArea);
			return new Point(placed.X - draggedStart.X, placed.Y - draggedStart.Y);
		}

		// Where a preview that began at start ends: moved by the offset. One that would then be on no monitor at all goes
		// inside its nearest work area, where the next start of EVE-O would put it (ThumbnailManager.GetClampedThumbnailLocation);
		// one still partly on a monitor stays where the offset puts it, as a single drag leaves it
		public static Point Place(Rectangle start, Point offset, IReadOnlyList<Rectangle> monitors, Func<Rectangle, Rectangle> nearestWorkArea)
		{
			Rectangle moved = new Rectangle(start.X + offset.X, start.Y + offset.Y, start.Width, start.Height);
			return PreviewMoveAll.KeepOnMonitor(moved, monitors, nearestWorkArea);
		}

		// The rectangle's place, or inside its nearest work area when no part of it is on a monitor. Without a list of
		// monitors nothing can be told, and the place is kept
		public static Point KeepOnMonitor(Rectangle rect, IReadOnlyList<Rectangle> monitors, Func<Rectangle, Rectangle> nearestWorkArea)
		{
			if ((monitors == null) || (monitors.Count == 0) || (nearestWorkArea == null) || (MonitorClamping.CalculateVisibleArea(rect, monitors) > 0))
			{
				return rect.Location;
			}

			return MonitorClamping.ClampPreview(rect, nearestWorkArea(rect));
		}
	}
}
