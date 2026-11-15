using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.Services.Implementation.Intel
{
	// Where the intel button's window goes when it is shown: where the player dragged it (the profile's IntelButtonLocation), moved
	// fully onto the nearest monitor's work area when it is not on one (a monitor unplugged, the resolution changed), as
	// MonitorClamping.ClampPreview does for a preview; never placed yet, the top centre of the main monitor's work area
	public static class IntelButtonPlacement
	{
		// The profile's value before the player ever placed the button, and after its position was reset
		public static readonly Point Unplaced = new Point(-32000, -32000);

		// How far below the work area's top edge a button never placed sits
		private const int TopGap = 8;

		// slot: the place of a button never placed, counted from the top centre: 0 for the intel button, 1 for the Dotlan button,
		// which goes just right of it so the two never start one on the other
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
