using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.View
{
	// Where the ISK counter's text sits (game-log design 4), worked out without WinForms
	public static partial class OverlayLayout
	{
		// The bottom left, as far from the edge as the icon row is. Moved when a label is there: to the top left, then the bottom right,
		// then the top right. With a label in every corner it stays at the bottom left
		public static Rectangle IskText(Size size, int width, int height, int borderWidth, IReadOnlyList<Rectangle> labels)
		{
			int margin = IconMargin(borderWidth);
			int right = width - margin - size.Width;
			int bottom = height - margin - size.Height;
			Rectangle[] corners =
			{
				new Rectangle(margin, bottom, size.Width, size.Height),
				new Rectangle(margin, margin, size.Width, size.Height),
				new Rectangle(right, bottom, size.Width, size.Height),
				new Rectangle(right, margin, size.Width, size.Height)
			};

			foreach (Rectangle corner in corners)
			{
				if (!OverlayLayout.IsCovered(corner, labels))
				{
					return corner;
				}
			}

			return corners[0];
		}

		// The text's size at wanted px height, made smaller where it is taller than the room left for it (not under IconMinHeight for
		// that) or wider than the preview between its margins
		public static Size FitIskText(int wanted, int room, int maxWidth, Func<int, Size> measure)
		{
			int textHeight = Math.Min(wanted, Math.Max(room, IconMinHeight));
			Size size = measure(textHeight);
			while ((size.Width > maxWidth) && (textHeight > DotBelow))
			{
				textHeight = Math.Max(DotBelow, Math.Min(textHeight - 1, textHeight * maxWidth / size.Width));
				size = measure(textHeight);
			}

			return size;
		}

		private static bool IsCovered(Rectangle spot, IReadOnlyList<Rectangle> labels)
		{
			foreach (Rectangle label in labels)
			{
				if ((label.Width > 0) && (label.Height > 0) && label.IntersectsWith(spot))
				{
					return true;
				}
			}

			return false;
		}
	}
}
