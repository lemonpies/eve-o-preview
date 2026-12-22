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
		// row is moved right and down to the next grid line, as a dropped preview lines up on the grid: the lines start at
		// gridOrigin, the monitor's top-left (PreviewMoveAll.SnapToGrid)
		public static Point? FindSpot(Size size, IEnumerable<Rectangle> placed, IReadOnlyCollection<Rectangle> taken, Rectangle workArea, int gap, Size grid, Point gridOrigin)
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

			int top = PreviewPlacement.AlignUp(workArea.Top, grid.Height, gridOrigin.Y);
			int left = PreviewPlacement.AlignUp(workArea.Left, grid.Width, gridOrigin.X);
			if (layoutTop == int.MaxValue)
			{
				return PreviewPlacement.ScanRows(size, taken, workArea, gap, grid, gridOrigin, top, left);
			}

			int rowsFrom = PreviewPlacement.AlignUp(Math.Max(layoutTop, workArea.Top), grid.Height, gridOrigin.Y);
			int rowStart = PreviewPlacement.AlignUp(Math.Max(layoutLeft, workArea.Left), grid.Width, gridOrigin.X);
			return PreviewPlacement.ScanRows(size, taken, workArea, gap, grid, gridOrigin, rowsFrom, rowStart)
				?? PreviewPlacement.ScanRows(size, taken, workArea, gap, grid, gridOrigin, top, left);
		}

		// The rows from y down to the bottom of the work area; a row's spot is at least at x
		private static Point? ScanRows(Size size, IReadOnlyCollection<Rectangle> taken, Rectangle workArea, int gap, Size grid, Point gridOrigin, int y, int x)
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

				int spotX = any ? PreviewPlacement.AlignUp(Math.Max(x, rightmost + gap), grid.Width, gridOrigin.X) : x;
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
				y = PreviewPlacement.AlignUp(lowest + gap, grid.Height, gridOrigin.Y);
			}

			return null;
		}

		// The first free spot of the login screens' strip, or start (its first spot) when none is free: the work area is full,
		// and they pile up there, as every login screen's preview did before. The strip's spots are of this size (a preview's
		// whole window), the gap apart, in rows from start to the right edge of the work area (start's own column stays in it, a
		// preview wider than the work area included); a full row gives the next one below, and when the rows below are full, the
		// rows above start are tried, the nearest first. A spot is free when it overlaps none of the strip's rectangles (where
		// the other login screens' previews stand, and the hovered preview) and, but for the first spot, none of the others
		// either (every other preview): the other previews keep clear of the first spot (the login screens' spot), so a login
		// screen's preview always goes there first, whatever the player put there, as before. Unlike FindSpot's, a spot of the
		// strip freed in the middle of a row (a login screen that logged) is taken again
		public static Point FindStripSpot(Size size, Point start, IReadOnlyCollection<Rectangle> strip, IReadOnlyCollection<Rectangle> others, Rectangle workArea, int gap)
		{
			if ((size.Width <= 0) || (size.Height <= 0))
			{
				return start;
			}

			strip = strip ?? Array.Empty<Rectangle>();
			others = others ?? Array.Empty<Rectangle>();
			gap = Math.Max(0, gap);
			int stepY = size.Height + gap;

			// The rows below, start's own first; start's own is tried even if it reaches past the work area's bottom
			for (int y = start.Y; (y == start.Y) || (y + size.Height <= workArea.Bottom); y += stepY)
			{
				Point? spot = PreviewPlacement.FreeStripSpotInRow(size, start, y, strip, others, workArea, gap);
				if (spot.HasValue)
				{
					return spot.Value;
				}
			}

			for (int y = start.Y - stepY; y >= workArea.Top; y -= stepY)
			{
				Point? spot = PreviewPlacement.FreeStripSpotInRow(size, start, y, strip, others, workArea, gap);
				if (spot.HasValue)
				{
					return spot.Value;
				}
			}

			return start;
		}

		// The first free spot of the strip's row at y, from start's column to the right edge of the work area
		private static Point? FreeStripSpotInRow(Size size, Point start, int y, IReadOnlyCollection<Rectangle> strip, IReadOnlyCollection<Rectangle> others, Rectangle workArea, int gap)
		{
			int stepX = size.Width + gap;
			for (int x = start.X; (x == start.X) || (x + size.Width <= workArea.Right); x += stepX)
			{
				Rectangle spot = new Rectangle(x, y, size.Width, size.Height);
				bool first = (x == start.X) && (y == start.Y);
				if (!PreviewPlacement.OverlapsAny(spot, strip) && (first || !PreviewPlacement.OverlapsAny(spot, others)))
				{
					return spot.Location;
				}
			}

			return null;
		}

		private static bool OverlapsAny(Rectangle spot, IReadOnlyCollection<Rectangle> rects)
		{
			foreach (Rectangle rect in rects)
			{
				if (rect.IntersectsWith(spot))
				{
					return true;
				}
			}

			return false;
		}

		private static int AlignUp(int value, int cell, int origin)
		{
			return origin + PreviewPlacement.AlignUp(value - origin, cell);
		}

		// The next grid line at or after value, the lines at every multiple of cell from 0; value itself without a grid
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
