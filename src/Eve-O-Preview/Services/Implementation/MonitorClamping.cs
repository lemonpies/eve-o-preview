using System;
using System.Collections.Generic;
using System.Drawing;
using EveOPreview.View;

namespace EveOPreview.Services
{
	public static class MonitorClamping
	{
		// Moves a preview rectangle fully inside a monitor's work area, keeping its size where it fits.
		// If the preview is already fully inside, returns its current location.
		public static Point ClampPreview(Rectangle previewRect, Rectangle workArea)
		{
			if (workArea.IsEmpty || workArea.Width <= 0 || workArea.Height <= 0)
			{
				return previewRect.Location;
			}

			int x;
			if (previewRect.Width <= workArea.Width)
			{
				if (previewRect.X < workArea.Left)
				{
					x = workArea.Left;
				}
				else if (previewRect.Right > workArea.Right)
				{
					x = workArea.Right - previewRect.Width;
				}
				else
				{
					x = previewRect.X;
				}
			}
			else
			{
				x = workArea.Left;
			}

			int y;
			if (previewRect.Height <= workArea.Height)
			{
				if (previewRect.Y < workArea.Top)
				{
					y = workArea.Top;
				}
				else if (previewRect.Bottom > workArea.Bottom)
				{
					y = workArea.Bottom - previewRect.Height;
				}
				else
				{
					y = previewRect.Y;
				}
			}
			else
			{
				y = workArea.Top;
			}

			return new Point(x, y);
		}

		// A preview's saved place, kept: unchanged while the whole preview is on the monitors (over the taskbar too: the work
		// area is not asked), else moved inside its nearest work area (ClampPreview), where #163 puts a preview a monitor change
		// left off-screen. Counted over every monitor, as EnsureClientLayoutOnMonitor counts a client, so a preview across two
		// monitors stays. Without a list of monitors nothing can be told, and ClampPreview decides as before
		public static Point KeepPreviewOnMonitor(Rectangle previewRect, IEnumerable<Rectangle> monitorBounds, Rectangle workArea)
		{
			if ((monitorBounds != null) && MonitorClamping.IsWhollyOnMonitors(previewRect, monitorBounds))
			{
				return previewRect.Location;
			}

			return MonitorClamping.ClampPreview(previewRect, workArea);
		}

		// True when every pixel of the rectangle is on a monitor. The monitors' union is counted, not the sum of their parts:
		// cloned or overlapping monitors would count their shared part twice and make up for a part on none. The rectangle is
		// cut at every monitor edge that crosses it, and each cell must lie on a monitor
		private static bool IsWhollyOnMonitors(Rectangle rect, IEnumerable<Rectangle> monitorBounds)
		{
			if ((rect.Width <= 0) || (rect.Height <= 0))
			{
				return false;
			}

			List<Rectangle> parts = new List<Rectangle>();
			SortedSet<int> xs = new SortedSet<int> { rect.Left, rect.Right };
			SortedSet<int> ys = new SortedSet<int> { rect.Top, rect.Bottom };
			foreach (Rectangle monitor in monitorBounds)
			{
				Rectangle part = Rectangle.Intersect(rect, monitor);
				if ((part.Width > 0) && (part.Height > 0))
				{
					parts.Add(part);
					xs.Add(part.Left);
					xs.Add(part.Right);
					ys.Add(part.Top);
					ys.Add(part.Bottom);
				}
			}

			int[] xEdges = new int[xs.Count];
			int[] yEdges = new int[ys.Count];
			xs.CopyTo(xEdges);
			ys.CopyTo(yEdges);
			for (int i = 0; i + 1 < xEdges.Length; i++)
			{
				for (int j = 0; j + 1 < yEdges.Length; j++)
				{
					Rectangle cell = Rectangle.FromLTRB(xEdges[i], yEdges[j], xEdges[i + 1], yEdges[j + 1]);
					if (!parts.Exists(part => part.Contains(cell)))
					{
						return false;
					}
				}
			}

			return true;
		}

		// Computes the zoomed preview size and location, keeping it inside the monitor's work area
		// by shifting it, not cutting it. If the zoomed size exceeds the work area, shrinks the zoom factor to fit.
		public static (Point Location, Size Size, int ZoomFactor) CalculateZoomedPreview(
			Rectangle currentRect,
			Size clientSize,
			ViewZoomAnchor anchor,
			int zoomFactor,
			Rectangle workArea)
		{
			if (zoomFactor < 1)
			{
				zoomFactor = 1;
			}

			if (workArea.IsEmpty || workArea.Width <= 0 || workArea.Height <= 0)
			{
				return (currentRect.Location, currentRect.Size, zoomFactor);
			}

			int borderWidth = Math.Max(0, currentRect.Width - clientSize.Width);
			int borderHeight = Math.Max(0, currentRect.Height - clientSize.Height);

			// Shrink zoom factor to fit inside work area if too big
			while (zoomFactor > 1)
			{
				int testWidth = (zoomFactor * clientSize.Width) + borderWidth;
				int testHeight = (zoomFactor * clientSize.Height) + borderHeight;
				if (testWidth <= workArea.Width && testHeight <= workArea.Height)
				{
					break;
				}

				zoomFactor--;
			}

			int newWidth = (zoomFactor * clientSize.Width) + borderWidth;
			int newHeight = (zoomFactor * clientSize.Height) + borderHeight;

			if (newWidth > workArea.Width)
			{
				newWidth = workArea.Width;
			}

			if (newHeight > workArea.Height)
			{
				newHeight = workArea.Height;
			}

			int oldWidth = currentRect.Width;
			int oldHeight = currentRect.Height;
			int locationX = currentRect.X;
			int locationY = currentRect.Y;

			int x = locationX;
			int y = locationY;

			switch (anchor)
			{
				case ViewZoomAnchor.NW:
					break;
				case ViewZoomAnchor.N:
					x = locationX - newWidth / 2 + oldWidth / 2;
					break;
				case ViewZoomAnchor.NE:
					x = locationX - newWidth + oldWidth;
					break;
				case ViewZoomAnchor.W:
					y = locationY - newHeight / 2 + oldHeight / 2;
					break;
				case ViewZoomAnchor.C:
					x = locationX - newWidth / 2 + oldWidth / 2;
					y = locationY - newHeight / 2 + oldHeight / 2;
					break;
				case ViewZoomAnchor.E:
					x = locationX - newWidth + oldWidth;
					y = locationY - newHeight / 2 + oldHeight / 2;
					break;
				case ViewZoomAnchor.SW:
					y = locationY - newHeight + oldHeight;
					break;
				case ViewZoomAnchor.S:
					x = locationX - newWidth / 2 + oldWidth / 2;
					y = locationY - newHeight + oldHeight;
					break;
				case ViewZoomAnchor.SE:
					x = locationX - newWidth + oldWidth;
					y = locationY - newHeight + oldHeight;
					break;
			}

			// Keep inside the work area by shifting, not cutting
			if (newWidth <= workArea.Width)
			{
				if (x + newWidth > workArea.Right)
				{
					x = workArea.Right - newWidth;
				}

				if (x < workArea.Left)
				{
					x = workArea.Left;
				}
			}
			else
			{
				x = workArea.Left;
			}

			if (newHeight <= workArea.Height)
			{
				if (y + newHeight > workArea.Bottom)
				{
					y = workArea.Bottom - newHeight;
				}

				if (y < workArea.Top)
				{
					y = workArea.Top;
				}
			}
			else
			{
				y = workArea.Top;
			}

			return (new Point(x, y), new Size(newWidth, newHeight), zoomFactor);
		}

		// The hover zoom of CalculateZoomedPreview, or null when the zoomed preview would not be under the pointer. Shifted
		// into the work area, the zoomed preview can leave a pointer that is over the preview: one left across the work
		// area's edge by a drag, or over the taskbar. The pointer would then leave it at once, the zoom end, the pointer be
		// over the preview again and the zoom start again, a loop; such a preview isn't zoomed
		public static (Point Location, Size Size, int ZoomFactor)? CalculateZoomedPreviewUnderPointer(
			Rectangle currentRect,
			Size clientSize,
			ViewZoomAnchor anchor,
			int zoomFactor,
			Rectangle workArea,
			Point pointer)
		{
			var zoomed = MonitorClamping.CalculateZoomedPreview(currentRect, clientSize, anchor, zoomFactor, workArea);
			if (!new Rectangle(zoomed.Location, zoomed.Size).Contains(pointer))
			{
				return null;
			}

			return zoomed;
		}

		// Computes the total visible area of a client rectangle across the specified monitors
		public static long CalculateVisibleArea(Rectangle clientRect, IEnumerable<Rectangle> monitorBounds)
		{
			if (monitorBounds == null)
			{
				return 0;
			}

			long visibleArea = 0;
			foreach (Rectangle monitor in monitorBounds)
			{
				Rectangle intersect = Rectangle.Intersect(clientRect, monitor);
				if (!intersect.IsEmpty && intersect.Width > 0 && intersect.Height > 0)
				{
					visibleArea += (long)intersect.Width * intersect.Height;
				}
			}

			return visibleArea;
		}

		// Returns true if the saved client rectangle is on no monitor, or less than about a third is visible
		public static bool NeedsClientLayoutClamping(Rectangle clientRect, Rectangle monitorBounds)
		{
			long totalArea = (long)clientRect.Width * clientRect.Height;
			if (totalArea <= 0 || monitorBounds.IsEmpty)
			{
				return true;
			}

			Rectangle intersect = Rectangle.Intersect(clientRect, monitorBounds);
			long visibleArea = (!intersect.IsEmpty && intersect.Width > 0 && intersect.Height > 0)
				? (long)intersect.Width * intersect.Height
				: 0;

			return visibleArea * 3 < totalArea;
		}

		// Returns true if the saved client rectangle is on no monitor, or less than about a third is visible
		public static bool NeedsClientLayoutClamping(Rectangle clientRect, IEnumerable<Rectangle> monitorBounds)
		{
			long totalArea = (long)clientRect.Width * clientRect.Height;
			if (totalArea <= 0)
			{
				return true;
			}

			long visibleArea = CalculateVisibleArea(clientRect, monitorBounds);
			return visibleArea * 3 < totalArea;
		}

		// Clamps client layout into the nearest monitor's work area, keeping its size where it fits
		public static Rectangle ClampClientLayout(Rectangle clientRect, Rectangle workArea)
		{
			if (workArea.IsEmpty || workArea.Width <= 0 || workArea.Height <= 0)
			{
				return clientRect;
			}

			int width = (clientRect.Width <= workArea.Width) ? clientRect.Width : workArea.Width;
			int height = (clientRect.Height <= workArea.Height) ? clientRect.Height : workArea.Height;

			int x;
			if (clientRect.Width <= workArea.Width)
			{
				x = Math.Max(workArea.Left, Math.Min(clientRect.X, workArea.Right - width));
			}
			else
			{
				x = workArea.Left;
			}

			int y;
			if (clientRect.Height <= workArea.Height)
			{
				y = Math.Max(workArea.Top, Math.Min(clientRect.Y, workArea.Bottom - height));
			}
			else
			{
				y = workArea.Top;
			}

			return new Rectangle(x, y, width, height);
		}

		// Ensures a restored client layout is on a monitor: if on no monitor or < 1/3 visible, places it on the nearest work area
		public static Rectangle EnsureClientLayoutOnMonitor(Rectangle clientRect, Rectangle monitorBounds, Rectangle workArea)
		{
			if (NeedsClientLayoutClamping(clientRect, monitorBounds))
			{
				return ClampClientLayout(clientRect, workArea);
			}

			return clientRect;
		}

		// Ensures a restored client layout is on a monitor: if on no monitor or < 1/3 visible, places it on the nearest work area
		public static Rectangle EnsureClientLayoutOnMonitor(Rectangle clientRect, IEnumerable<Rectangle> monitorBounds, Rectangle workArea)
		{
			if (NeedsClientLayoutClamping(clientRect, monitorBounds))
			{
				return ClampClientLayout(clientRect, workArea);
			}

			return clientRect;
		}
	}
}
