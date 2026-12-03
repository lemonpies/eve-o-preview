using System;
using System.Collections.Generic;
using System.Drawing;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The game log markers' icon row (game-log design, section 4), worked out without WinForms: how big the icons are, where the row
	// sits, how far it reaches before a label, and what the "+N" cell stands for
	public static partial class OverlayLayout
	{
		// An eighth of the preview's height, kept between these, times the size percentage
		public const int IconMinHeight = 16;
		public const int IconMaxHeight = 32;
		public const int MinSizePercent = ThumbnailLimits.GameLogIconSizePercentMin;
		public const int MaxSizePercent = ThumbnailLimits.GameLogIconSizePercentMax;
		public const int DefaultSizePercent = ThumbnailLimits.GameLogIconSizePercentDefault;

		// Below this an icon is a plain coloured dot
		public const int DotBelow = 12;

		public const int IconGap = 3;

		// The row sits at the middle of the left edge unless the anchor setting (GameLogIconAnchor) says otherwise
		public const ZoomAnchor DefaultIconAnchor = ThumbnailLimits.GameLogIconAnchorDefault;

		// Where the row ended up and what it holds. Icons[0] is the most urgent, nearest the anchor; More is the "+N" cell behind the
		// last icon, only when Hidden markers had no room and there was room for the cell
		public readonly struct IconRowPlan
		{
			public IconRowPlan(IReadOnlyList<Rectangle> icons, bool hasMore, Rectangle more, int hidden, int iconSize, ZoomAnchor corner)
			{
				this.Icons = icons;
				this.HasMore = hasMore;
				this.More = more;
				this.Hidden = hidden;
				this.IconSize = iconSize;
				this.Corner = corner;
			}

			public IReadOnlyList<Rectangle> Icons { get; }
			public bool HasMore { get; }
			public Rectangle More { get; }
			// Markers that were given and have no icon (with or without a "+N" cell)
			public int Hidden { get; }
			public int IconSize { get; }
			// The place the row sits at: W, E, the anchor's corner, or the next free corner
			public ZoomAnchor Corner { get; }
			public bool AsDots => OverlayLayout.IsDot(this.IconSize);
		}

		public static int IconSize(int previewHeight, int sizePercent)
		{
			int baseSize = Math.Max(IconMinHeight, Math.Min(IconMaxHeight, previewHeight / 8));
			int percent = Math.Max(MinSizePercent, Math.Min(MaxSizePercent, sizePercent));
			return ((baseSize * percent) + 50) / 100;
		}

		public static bool IsDot(int iconSize)
		{
			return iconSize < DotBelow;
		}

		// As far from the edge as the aggression dot
		public static int IconMargin(int borderWidth)
		{
			return borderWidth + 5;
		}

		// The row for count markers (most urgent first) in an overlay width by height. labels are the rectangles the row keeps off: the
		// labels', and the aggression dot's and the cycle group X's while they are painted. Offered places are the four corners plus W
		// (middle of left edge, growing right) and E (middle of right edge, growing left); N, C and S are read as the corner on their right
		// and bottom side (N as NE, C and S as SE). When W or E has no room, the row falls back to the free corners in the same order
		public static IconRowPlan IconRow(ZoomAnchor anchor, int count, int width, int height, int borderWidth, int sizePercent, IReadOnlyList<Rectangle> labels)
		{
			int size = IconSize(height, sizePercent);
			int margin = IconMargin(borderWidth);
			bool right = OverlayLayout.IsRightSide(anchor);
			bool bottom = OverlayLayout.IsBottomSide(anchor);
			ZoomAnchor firstPlace = OverlayLayout.IconCorner(anchor);
			if (count <= 0)
			{
				return new IconRowPlan(new Rectangle[0], false, Rectangle.Empty, 0, size, firstPlace);
			}

			List<(ZoomAnchor Place, bool Right, int Y)> candidates = new List<(ZoomAnchor, bool, int)>(5);
			if ((firstPlace == ZoomAnchor.W) || (firstPlace == ZoomAnchor.E))
			{
				candidates.Add((firstPlace, right, (height - size) / 2));
			}

			bool[] rights = { right, !right, right, !right };
			bool[] bottoms = { bottom, bottom, !bottom, !bottom };
			for (int i = 0; i < rights.Length; i++)
			{
				candidates.Add((OverlayLayout.CornerOf(rights[i], bottoms[i]), rights[i], bottoms[i] ? height - margin - size : margin));
			}

			IconRowPlan? crowded = null;
			foreach ((ZoomAnchor place, bool candidateRight, int y) in candidates)
			{
				int capacity = OverlayLayout.Capacity(candidateRight, width, margin, size, y, labels, out int edge);
				// All of them, or at least one icon and the "+N" cell
				if ((capacity >= count) || (capacity >= 2))
				{
					return OverlayLayout.Build(place, candidateRight, capacity, count, width, edge, y, size);
				}

				if ((capacity == 1) && !crowded.HasValue)
				{
					crowded = OverlayLayout.Build(place, candidateRight, capacity, count, width, edge, y, size);
				}
			}

			// No place has room for the "+N" cell: the most urgent icon alone, where it fits
			return crowded ?? new IconRowPlan(new Rectangle[0], false, Rectangle.Empty, count, size, firstPlace);
		}

		// The offered place an anchor stands for: W and E stay at the left/right edge, corners stay, N/C/S map to their corner
		public static ZoomAnchor IconCorner(ZoomAnchor anchor)
		{
			if ((anchor == ZoomAnchor.W) || (anchor == ZoomAnchor.E))
			{
				return anchor;
			}

			return OverlayLayout.CornerOf(OverlayLayout.IsRightSide(anchor), OverlayLayout.IsBottomSide(anchor));
		}

		private static bool IsRightSide(ZoomAnchor anchor)
		{
			return (anchor != ZoomAnchor.NW) && (anchor != ZoomAnchor.W) && (anchor != ZoomAnchor.SW);
		}

		private static bool IsBottomSide(ZoomAnchor anchor)
		{
			return (anchor != ZoomAnchor.NW) && (anchor != ZoomAnchor.N) && (anchor != ZoomAnchor.NE);
		}

		private static ZoomAnchor CornerOf(bool right, bool bottom)
		{
			if (bottom)
			{
				return right ? ZoomAnchor.SE : ZoomAnchor.SW;
			}

			return right ? ZoomAnchor.NE : ZoomAnchor.NW;
		}

		// How many icons fit in a row that starts at the right (or left) edge at height y, and the edge it starts from: moved beside a
		// label that sits on the corner's first cell, and stopped by the nearest label further in. The left corners are worked out
		// mirrored, as the right ones
		private static int Capacity(bool right, int width, int margin, int size, int y, IReadOnlyList<Rectangle> labels, out int edge)
		{
			edge = width - margin;
			int inner = margin;
			List<Rectangle> inBand = new List<Rectangle>();
			foreach (Rectangle label in labels)
			{
				if ((label.Width > 0) && (label.Height > 0) && (label.Bottom > y) && (label.Top < y + size))
				{
					inBand.Add(right ? label : OverlayLayout.Mirror(label, width));
				}
			}

			bool moved = true;
			while (moved)
			{
				moved = false;
				foreach (Rectangle label in inBand)
				{
					if ((label.Left < edge) && (label.Right > edge - size))
					{
						edge = label.Left - IconGap;
						moved = true;
					}
				}
			}

			foreach (Rectangle label in inBand)
			{
				if (label.Right <= edge)
				{
					inner = Math.Max(inner, label.Right + IconGap);
				}
			}

			int span = edge - inner;
			return (span < size) ? 0 : (span + IconGap) / (size + IconGap);
		}

		private static Rectangle Mirror(Rectangle rect, int width)
		{
			return new Rectangle(width - rect.Right, rect.Y, rect.Width, rect.Height);
		}

		private static IconRowPlan Build(ZoomAnchor place, bool right, int capacity, int count, int width, int edge, int y, int size)
		{
			bool all = capacity >= count;
			int shown = all ? count : ((capacity >= 2) ? capacity - 1 : capacity);
			bool hasMore = !all && (capacity >= 2);
			List<Rectangle> icons = new List<Rectangle>();
			for (int i = 0; i < shown; i++)
			{
				icons.Add(OverlayLayout.Cell(right, width, edge - size - (i * (size + IconGap)), y, size));
			}

			Rectangle more = hasMore ? OverlayLayout.Cell(right, width, edge - size - (shown * (size + IconGap)), y, size) : Rectangle.Empty;
			return new IconRowPlan(icons, hasMore, more, count - shown, size, place);
		}

		// A cell worked out right-aligned (x from the left in that frame) goes back to the real frame for a left corner
		private static Rectangle Cell(bool right, int width, int x, int y, int size)
		{
			Rectangle cell = new Rectangle(x, y, size, size);
			return right ? cell : OverlayLayout.Mirror(cell, width);
		}
	}
}
