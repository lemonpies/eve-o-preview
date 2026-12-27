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
		// An eighth of the preview's height, kept between these, times the size percentage, and no taller than the preview holds
		public const int IconMinHeight = 16;
		public const int IconMaxHeight = 32;
		public const int MinSizePercent = ThumbnailLimits.GameLogIconSizePercentMin;
		public const int MaxSizePercent = ThumbnailLimits.GameLogIconSizePercentMax;
		// The size an icon has before the player's Size setting (whose own default is GameLogIconSizePercentDefault): the DPS meter's text
		// follows it, and the Dummy preview's symbols are drawn at it
		public const int DefaultSizePercent = 100;

		// Below this an icon is a plain coloured dot
		public const int DotBelow = 12;

		public const int IconGap = 3;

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
			return OverlayLayout.HeightCapped(((baseSize * percent) + 50) / 100, previewHeight, IconMargin(1));
		}

		// No taller than the room between the margins, so a large size stays on a small preview; never under a dot's limit
		private static int HeightCapped(int size, int previewHeight, int margin)
		{
			return Math.Min(size, Math.Max(previewHeight - (2 * margin), DotBelow));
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
		// labels', and the aggression dot's while it is painted. Every one of the nine places is offered: the four
		// corners, W (middle of left edge, growing right), E (middle of right edge, growing left), and N, C and S, a row centred across the
		// top edge, the middle or the bottom edge, its most urgent icon first from the left. When the anchor's place has no room for all
		// of them, the row falls back to the free corners: N, C and S to their right side's (C and S to the bottom, N to the top). maxSize is
		// the most an icon may take where something else needs the height
		public static IconRowPlan IconRow(ZoomAnchor anchor, int count, int width, int height, int borderWidth, int sizePercent, IReadOnlyList<Rectangle> labels,
			int maxSize = int.MaxValue)
		{
			int margin = IconMargin(borderWidth);
			int size = Math.Min(OverlayLayout.HeightCapped(IconSize(height, sizePercent), height, margin), maxSize);
			bool right = OverlayLayout.IsRightSide(anchor);
			bool bottom = OverlayLayout.IsBottomSide(anchor);
			ZoomAnchor firstPlace = OverlayLayout.IconCorner(anchor);
			if (count <= 0)
			{
				return new IconRowPlan(new Rectangle[0], false, Rectangle.Empty, 0, size, firstPlace);
			}

			if (OverlayLayout.IsCentred(anchor))
			{
				int y = (anchor == ZoomAnchor.N) ? margin : (anchor == ZoomAnchor.S) ? height - margin - size : (height - size) / 2;
				IconRowPlan? centred = OverlayLayout.Centred(anchor, count, width, margin, size, y, labels);
				if (centred.HasValue)
				{
					return centred.Value;
				}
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

		// The row at a place anywhere on the overlay (PartPlace). At one of the nine anchors it is the anchor's row above. At any other place
		// the player put it there: the row stands at the share of its room, as far from the edge as an anchor's, and keeps off nothing (no
		// corner it falls back to, no label it moves for). Its most urgent icon is at its left end left of the middle, at its right end from
		// the middle on; more icons than the width holds end in the "+N" cell, as an anchor's row does
		public static IconRowPlan IconRow(PartPlace place, int count, int width, int height, int borderWidth, int sizePercent, IReadOnlyList<Rectangle> labels,
			int maxSize = int.MaxValue)
		{
			PartPlace clamped = place.Clamp();
			if (clamped.TryAsAnchor(out ZoomAnchor anchor))
			{
				return OverlayLayout.IconRow(anchor, count, width, height, borderWidth, sizePercent, labels, maxSize);
			}

			ZoomAnchor nearest = clamped.NearestAnchor();
			int margin = IconMargin(borderWidth);
			int size = Math.Min(OverlayLayout.HeightCapped(IconSize(height, sizePercent), height, margin), maxSize);
			int room = width - (2 * margin);
			int capacity = (room < size) ? 0 : (room + IconGap) / (size + IconGap);
			if ((count <= 0) || (capacity == 0))
			{
				return new IconRowPlan(new Rectangle[0], false, Rectangle.Empty, Math.Max(count, 0), size, nearest);
			}

			bool all = capacity >= count;
			int shown = all ? count : ((capacity >= 2) ? capacity - 1 : capacity);
			bool hasMore = !all && (capacity >= 2);
			int cells = shown + (hasMore ? 1 : 0);
			int span = (cells * size) + ((cells - 1) * IconGap);
			int left = OverlayLayout.FreeOffset(clamped.X, margin, width, span);
			int top = OverlayLayout.FreeOffset(clamped.Y, margin, height, size);
			bool fromRight = clamped.X >= 0.5;
			Rectangle CellAt(int index) => new Rectangle(fromRight ? left + span - size - (index * (size + IconGap)) : left + (index * (size + IconGap)), top, size, size);
			List<Rectangle> icons = new List<Rectangle>();
			for (int i = 0; i < shown; i++)
			{
				icons.Add(CellAt(i));
			}

			return new IconRowPlan(icons, hasMore, hasMore ? CellAt(shown) : Rectangle.Empty, count - shown, size, nearest);
		}

		// The row for count symbols, live of them still on and the others ending (row plans it for a number of symbols). Where they
		// don't all fit in the place the live ones take alone, the live ones come first (liveFirst), only the ending ones that still
		// fit follow them, and "+N" counts live ones alone
		public static IconRowPlan IconRowLiveFirst(int count, int live, Func<int, IconRowPlan> row, out bool liveFirst)
		{
			liveFirst = false;
			IconRowPlan all = row(count);
			if (live >= count)
			{
				return all;
			}

			IconRowPlan best = row(live);
			if ((all.Hidden == 0) && ((live == 0) || (all.Corner == best.Corner)))
			{
				return all;
			}

			liveFirst = true;
			if (best.Hidden > 0)
			{
				return best;
			}

			for (int more = live + 1; more < count; more++)
			{
				IconRowPlan plan = row(more);
				if ((plan.Hidden > 0) || ((live > 0) && (plan.Corner != best.Corner)))
				{
					break;
				}

				best = plan;
			}

			return best;
		}

		// Where a row at a place anywhere on the overlay stands (IconRow's), as one rectangle: empty when it shows nothing
		public static Rectangle IconRowBounds(IconRowPlan plan)
		{
			Rectangle bounds = Rectangle.Empty;
			IEnumerable<Rectangle> cells = plan.HasMore ? new List<Rectangle>(plan.Icons) { plan.More } : plan.Icons;
			foreach (Rectangle cell in cells)
			{
				bounds = bounds.IsEmpty ? cell : Rectangle.Union(bounds, cell);
			}

			return bounds;
		}

		// The offered place an anchor stands for: W, E, N, C and S stay where they are, the corners stay; the corner a centred place falls
		// back to is the one on its right and bottom side
		public static ZoomAnchor IconCorner(ZoomAnchor anchor)
		{
			if ((anchor == ZoomAnchor.W) || (anchor == ZoomAnchor.E) || OverlayLayout.IsCentred(anchor))
			{
				return anchor;
			}

			return OverlayLayout.CornerOf(OverlayLayout.IsRightSide(anchor), OverlayLayout.IsBottomSide(anchor));
		}

		private static bool IsCentred(ZoomAnchor anchor)
		{
			return (anchor == ZoomAnchor.N) || (anchor == ZoomAnchor.C) || (anchor == ZoomAnchor.S);
		}

		// A row centred across the preview at height y: all the icons where they fit between the edges and no label crosses the band they
		// take; null when they don't (the corners are tried then)
		private static IconRowPlan? Centred(ZoomAnchor place, int count, int width, int margin, int size, int y, IReadOnlyList<Rectangle> labels)
		{
			int span = (count * size) + ((count - 1) * IconGap);
			if (span > width - (2 * margin))
			{
				return null;
			}

			int left = (width - span) / 2;
			Rectangle band = new Rectangle(left, y, span, size);
			foreach (Rectangle label in labels)
			{
				if ((label.Width > 0) && (label.Height > 0) && label.IntersectsWith(band))
				{
					return null;
				}
			}

			List<Rectangle> icons = new List<Rectangle>();
			for (int i = 0; i < count; i++)
			{
				icons.Add(new Rectangle(left + (i * (size + IconGap)), y, size, size));
			}

			return new IconRowPlan(icons, false, Rectangle.Empty, 0, size, place);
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
