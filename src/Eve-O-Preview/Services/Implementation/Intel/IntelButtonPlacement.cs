using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.Services.Implementation.Intel
{
	// Where the intel button's window goes when it is shown: where the player dragged it or the settings put it (the profile's
	// IntelButtonLocation), moved fully onto the nearest monitor's work area when it is not on one (a monitor unplugged, the resolution
	// changed), as MonitorClamping.ClampPreview does for a preview; never placed yet, the top centre of the main monitor's work area. the
	// button's sizes, and the place of a button put on a point (Reset position and the first switch-on put it there, and a button dragged
	// out of its spawn slot takes its own size about its centre)
	public static class IntelButtonPlacement
	{
		// The profile's value before the player ever placed the button. Reset position no longer writes it
		public static readonly Point Unplaced = new Point(-32000, -32000);

		// The drawn button at 100 % (00 E6.8): a 22 x 22 icon in a 26 x 26 window, the 2 px round the icon holding the hover and pressed
		// ring and see-through at rest. The window at a size in percent is 26 logical pixels times the percent, the icon in it 22 times it
		public const int LogicalIcon = 22;
		public const int LogicalWindow = 26;

		public static int WindowSideAt(int scalePercent)
		{
			return (IntelButtonPlacement.LogicalWindow * scalePercent) / 100;
		}

		// The top left of a window of this size whose centre is the point, and the centre of a window: each the other's inverse
		public static Point CentredOn(Point centre, Size size)
		{
			return new Point(centre.X - (size.Width / 2), centre.Y - (size.Height / 2));
		}

		public static Point CentreOf(Rectangle window)
		{
			return new Point(window.X + (window.Width / 2), window.Y + (window.Height / 2));
		}

		// A button of this size put on a point: centred on it, and moved onto a work area as a saved place is (Place). What Reset position
		// saves, exactly as a drag saves where it ended
		public static Point PlaceOn(Point centre, Size size, IReadOnlyList<Rectangle> workAreas, Rectangle primaryWorkArea)
		{
			return IntelButtonPlacement.Place(IntelButtonPlacement.CentredOn(centre, size), size, workAreas, primaryWorkArea);
		}

		// How far below the work area's top edge a button never placed sits
		private const int TopGap = 8;

		// slot: the place of a button never placed, counted from the top centre: 0 for the intel button, 1 for the Dotlan button, which
		// goes just right of it so the two never start one on the other. by design the settings put a button next to Reset position when it
		// is switched on while never placed, so the top centre is left only for a profile that holds no place and is loaded while no
		// settings page with the button's card is open (from the code before)
		public static Point Place(Point saved, Size size, IReadOnlyList<Rectangle> workAreas, Rectangle primaryWorkArea, int slot = 0)
		{
			if (saved == IntelButtonPlacement.Unplaced)
			{
				return new Point(primaryWorkArea.Left + ((primaryWorkArea.Width - size.Width) / 2) + (slot * (size.Width + IntelButtonPlacement.TopGap)),
					primaryWorkArea.Top + IntelButtonPlacement.TopGap);
			}

			Rectangle button = new Rectangle(saved, size);
			Rectangle nearest = primaryWorkArea;
			long nearestDistance = long.MaxValue;
			foreach (Rectangle area in workAreas ?? Array.Empty<Rectangle>())
			{
				if (area.Contains(button))
				{
					return saved;
				}

				long distance = IntelButtonPlacement.Distance(button, area);
				if (distance < nearestDistance)
				{
					nearest = area;
					nearestDistance = distance;
				}
			}

			return MonitorClamping.ClampPreview(button, nearest);
		}

		// The squared distance from the button's centre to the nearest point of the area (0 inside it)
		private static long Distance(Rectangle button, Rectangle area)
		{
			long x = button.Left + (button.Width / 2);
			long y = button.Top + (button.Height / 2);
			long dx = (x < area.Left) ? area.Left - x : ((x > area.Right) ? x - area.Right : 0);
			long dy = (y < area.Top) ? area.Top - y : ((y > area.Bottom) ? y - area.Bottom : 0);
			return (dx * dx) + (dy * dy);
		}
	}
}
