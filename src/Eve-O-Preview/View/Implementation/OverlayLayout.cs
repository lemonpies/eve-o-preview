using System.Drawing;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// Where the overlay's marks (the aggression dot, the cycle group's X) sit for an overlay of a given size, without
	// WinForms. The overlay works them out each time it paints, so a preview that was resized keeps them at their anchor
	public static class OverlayLayout
	{
		// The aggression dot's anchor point: x and y as the dot is drawn from (the dot's own size and the glow around it
		// are added by the painter)
		public static Point AggressionDot(ZoomAnchor anchor, int size, int borderWidth, int width, int height)
		{
			int margin = borderWidth + 5;
			int halfSize = size / 2;

			switch (anchor)
			{
				case ZoomAnchor.NW:
					return new Point(margin + halfSize, margin + halfSize);
				case ZoomAnchor.N:
					return new Point(width / 2, margin + halfSize);
				case ZoomAnchor.NE:
					return new Point(width - halfSize - margin, margin + halfSize);
				case ZoomAnchor.W:
					return new Point(margin + halfSize, (height / 2) - halfSize);
				case ZoomAnchor.C:
					return new Point((width / 2) - halfSize, (height / 2) - halfSize);
				case ZoomAnchor.E:
					return new Point(width - halfSize - margin, (height / 2) - halfSize);
				case ZoomAnchor.SW:
					return new Point(margin + halfSize, height - size - margin);
				case ZoomAnchor.S:
					return new Point((width / 2) - halfSize, height - size - margin);
				case ZoomAnchor.SE:
					return new Point(width - halfSize - margin, height - size - margin);
				default:
					return Point.Empty;
			}
		}

		// The top left corner of the cycle group's X (a circle with a cross, 40 px across)
		public static Point CycleGroupIndicator(ZoomAnchor anchor, int borderWidth, int width, int height)
		{
			int margin = borderWidth + 4;
			int size = System.Math.Min(System.Math.Min(height - margin, width - margin), 40);

			switch (anchor)
			{
				case ZoomAnchor.NW:
					return new Point(margin, margin);
				case ZoomAnchor.N:
					return new Point((width / 2) - (size / 2), margin);
				case ZoomAnchor.W:
					return new Point(margin, (height / 2) - (size / 2));
				case ZoomAnchor.C:
					return new Point((width / 2) - (size / 2), (height / 2) - (size / 2));
				case ZoomAnchor.E:
					return new Point(width - size - margin, (height / 2) - (size / 2));
				case ZoomAnchor.SW:
					return new Point(margin, height - size - margin);
				case ZoomAnchor.S:
					return new Point((width / 2) - (size / 2), height - size - margin);
				case ZoomAnchor.SE:
					return new Point(width - size - margin, height - size - margin);
				default:
					// NE, and an anchor the profile has out of range
					return new Point(width - size - margin, margin);
			}
		}
	}
}
