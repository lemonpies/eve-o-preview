using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.Services
{
	// Where a preview with no saved place of its own goes (ThumbnailManager.Placement.cs): the first free spot next to the
	// previews already placed, in rows inside one monitor's work area. Pure: the monitors and the previews come in as
	// rectangles (a preview's rectangle is its whole window)
	public static class PreviewPlacement
	{
		// The work area of the monitor that holds the most of the previews already placed (a preview is held by the monitor
		// it overlaps most; one on no monitor is not counted). On a tie, and with none placed, the main monitor (the one at
		// 0, 0, where Windows puts the primary monitor), else the first one listed. Rectangle.Empty without monitors
		public static Rectangle ChooseWorkArea(IReadOnlyList<(Rectangle Bounds, Rectangle WorkArea)> monitors, IEnumerable<Rectangle> placed)
		{
			if ((monitors == null) || (monitors.Count == 0))
			{
				return Rectangle.Empty;
			}

			int[] held = new int[monitors.Count];
			foreach (Rectangle preview in placed ?? Array.Empty<Rectangle>())
			{
				int holder = -1;
				long most = 0;
				for (int i = 0; i < monitors.Count; i++)
				{
					long overlap = PreviewPlacement.Area(Rectangle.Intersect(preview, monitors[i].Bounds));
					if (overlap > most)
					{
						most = overlap;
						holder = i;
					}
				}

				if (holder >= 0)
				{
					held[holder]++;
				}
			}

			int main = 0;
			for (int i = 0; i < monitors.Count; i++)
			{
				if (monitors[i].Bounds.Contains(0, 0))
				{
					main = i;
					break;
				}
			}

			int chosen = main;
			for (int i = 0; i < monitors.Count; i++)
			{
				if (held[i] > held[chosen])
				{
					chosen = i;
				}
			}

			return monitors[chosen].WorkArea;
		}

		// The first free spot for a preview of this size inside the work area, never overlapping a taken rectangle, or null
		// when there is none (the work area is full). The rows start at the first row of the previews already placed in
		// the work area (the top of the work area with none): in a row, the spot is to the right of the rightmost preview
		// in it (all that reach into the row's height), at least at the placed previews' left edge; a row with no room
		// gives the next one below, which starts under its lowest preview (a row of top-aligned previews: its tallest
		// preview) plus the gap. When the rows below are full, the rows above the placed previews are tried, from the top
		// of the work area and its left edge. With a grid (snap to grid on: its cell size, else Size.Empty) every spot and
		// row is moved right and down to the next grid line, as a dropped preview lines up on the grid
		public static Point? FindSpot(Size size, IEnumerable<Rectangle> placed, IReadOnlyCollection<Rectangle> taken, Rectangle workArea, int gap, Size grid)
		{
			if ((size.Width <= 0) || (size.Height <= 0) || (workArea.Width <= 0) || (workArea.Height <= 0))
			{
				return null;
			}

			taken = taken ?? Array.Empty<Rectangle>();
			gap = Math.Max(0, gap);

			// The placed previews' first row and left edge, inside the work area
			int layoutTop = int.MaxValue;
			int layoutLeft = int.MaxValue;
			foreach (Rectangle preview in placed ?? Array.Empty<Rectangle>())
			{
				if (preview.IntersectsWith(workArea))
				{
					layoutTop = Math.Min(layoutTop, preview.Top);
					layoutLeft = Math.Min(layoutLeft, preview.Left);
				}
			}

			int top = PreviewPlacement.AlignUp(workArea.Top, grid.Height);
			int left = PreviewPlacement.AlignUp(workArea.Left, grid.Width);
			if (layoutTop == int.MaxValue)
			{
				return PreviewPlacement.ScanRows(size, taken, workArea, gap, grid, top, left);
			}

			int rowsFrom = PreviewPlacement.AlignUp(Math.Max(layoutTop, workArea.Top), grid.Height);
			int rowStart = PreviewPlacement.AlignUp(Math.Max(layoutLeft, workArea.Left), grid.Width);
			return PreviewPlacement.ScanRows(size, taken, workArea, gap, grid, rowsFrom, rowStart)
				?? PreviewPlacement.ScanRows(size, taken, workArea, gap, grid, top, left);
		}

		// The rows from y down to the bottom of the work area; a row's spot is at least at x
		private static Point? ScanRows(Size size, IReadOnlyCollection<Rectangle> taken, Rectangle workArea, int gap, Size grid, int y, int x)
		{
			while (y + size.Height <= workArea.Bottom)
			{
				bool any = false;
				int rightmost = int.MinValue;
				int lowest = int.MinValue;
				foreach (Rectangle rect in taken)
				{
					// In the row: reaches into its height, inside the work area's width (a preview on another monitor
					// beside this one is no part of it)
					if ((rect.Top < y + size.Height) && (rect.Bottom > y) && (rect.Left < workArea.Right) && (rect.Right > workArea.Left))
					{
						any = true;
						rightmost = Math.Max(rightmost, rect.Right);
						lowest = Math.Max(lowest, rect.Bottom);
					}
				}

				int spotX = any ? PreviewPlacement.AlignUp(Math.Max(x, rightmost + gap), grid.Width) : x;
				if (spotX + size.Width <= workArea.Right)
				{
					return new Point(spotX, y);
				}

				if (!any)
				{
					// An empty row with no room: the preview is wider than the work area from x, in every row
					return null;
				}

				// Below the row's lowest preview: further down than y, as every preview in the row ends below y
				y = PreviewPlacement.AlignUp(lowest + gap, grid.Height);
			}

			return null;
		}

		// The next grid line at or after value (grid lines at every multiple of cell, as a dropped preview snaps to them);
		// value itself without a grid
		public static int AlignUp(int value, int cell)
		{
			if (cell <= 1)
			{
				return value;
			}

			int rest = value % cell;
			if (rest == 0)
			{
				return value;
			}

			return (rest > 0) ? value + (cell - rest) : value - rest;
		}

		private static long Area(Rectangle rect)
		{
			return rect.IsEmpty ? 0 : (long)rect.Width * rect.Height;
		}
	}
}
