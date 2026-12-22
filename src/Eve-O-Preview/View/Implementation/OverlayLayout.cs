using System.Drawing;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// Where the overlay's marks (the icon row) sit for an overlay of a given size, without
	// WinForms. The overlay works them out each time it paints, so a preview that was resized keeps them at their anchor
	public static partial class OverlayLayout
	{
		// Which side of its box a label's text sits on, per direction
		public enum LabelSide
		{
			Start,
			Middle,
			End
		}

		// Where a label (the character label, the system label, the character's own label) sits and where its text sits in it
		public readonly struct LabelSpot
		{
			public LabelSpot(Point origin, LabelSide horizontal, LabelSide vertical)
			{
				this.Origin = origin;
				this.Horizontal = horizontal;
				this.Vertical = vertical;
			}

			public Point Origin { get; }
			public LabelSide Horizontal { get; }
			public LabelSide Vertical { get; }
		}

		// The top left corner of a label labelWidth by labelHeight at an anchor of an overlay width by height, margin in from the
		// edge, never left of or above the overlay; null for an anchor the profile has out of range (the label stays where it is)
		public static LabelSpot? LabelPlace(ZoomAnchor anchor, int width, int height, int labelWidth, int labelHeight, int margin)
		{
			LabelSide horizontal;
			LabelSide vertical;
			switch (anchor)
			{
				case ZoomAnchor.NW:
				case ZoomAnchor.W:
				case ZoomAnchor.SW:
					horizontal = LabelSide.Start;
					break;
				case ZoomAnchor.N:
				case ZoomAnchor.C:
				case ZoomAnchor.S:
					horizontal = LabelSide.Middle;
					break;
				case ZoomAnchor.NE:
				case ZoomAnchor.E:
				case ZoomAnchor.SE:
					horizontal = LabelSide.End;
					break;
				default:
					return null;
			}

			switch (anchor)
			{
				case ZoomAnchor.NW:
				case ZoomAnchor.N:
				case ZoomAnchor.NE:
					vertical = LabelSide.Start;
					break;
				case ZoomAnchor.W:
				case ZoomAnchor.C:
				case ZoomAnchor.E:
					vertical = LabelSide.Middle;
					break;
				default:
					vertical = LabelSide.End;
					break;
			}

			int x = (horizontal == LabelSide.Start) ? margin : (horizontal == LabelSide.Middle) ? (width / 2) - (labelWidth / 2) : width - labelWidth - margin;
			int y = (vertical == LabelSide.Start) ? margin : (vertical == LabelSide.Middle) ? (height / 2) - (labelHeight / 2) : height - labelHeight - margin;
			return new LabelSpot(new Point(System.Math.Max(x, 0), System.Math.Max(y, 0)), horizontal, vertical);
		}

		// A label at a place anywhere on the overlay (PartPlace): at one of the nine anchors as LabelPlace puts it, at any other place the
		// share of its room, margin in from the edge (its text side: the side of the middle it is on)
		public static LabelSpot? LabelPlaceFree(PartPlace place, int width, int height, int labelWidth, int labelHeight, int margin)
		{
			PartPlace clamped = place.Clamp();
			if (clamped.TryAsAnchor(out ZoomAnchor anchor))
			{
				return OverlayLayout.LabelPlace(anchor, width, height, labelWidth, labelHeight, margin);
			}

			Point origin = new Point(OverlayLayout.FreeOffset(clamped.X, margin, width, labelWidth), OverlayLayout.FreeOffset(clamped.Y, margin, height, labelHeight));
			return new LabelSpot(origin, OverlayLayout.FreeSide(clamped.X), OverlayLayout.FreeSide(clamped.Y));
		}

		// Where a part length long stands along a side length long at a share of its room (PartPlace.Along), in whole px, never before the
		// margin
		public static int FreeOffset(double share, int margin, int length, int partLength)
		{
			return (int)System.Math.Floor(PartPlace.Along(share, margin, length, partLength));
		}

		private static LabelSide FreeSide(double share)
		{
			return (share < 0.5) ? LabelSide.Start : (share > 0.5) ? LabelSide.End : LabelSide.Middle;
		}

		// How far in from the overlay's edge a label sits (LabelPlace's margin)
		public const int LabelMargin = 5;

		// What the shared paint buffer's limit is raised to for an overlay of this size: never smaller than it is, and grown no further
		// than the largest preview
		public static Size BufferCovering(Size buffer, Size overlay, Size largest)
		{
			return new Size(System.Math.Max(buffer.Width, System.Math.Min(overlay.Width, largest.Width)),
				System.Math.Max(buffer.Height, System.Math.Min(overlay.Height, largest.Height)));
		}

		// The size a still overwrite picture is kept at: no side longer than the largest preview's. It is stretched over the whole
		// preview, so each side is cut on its own
		public static Size StillPictureSize(Size picture, Size largest)
		{
			return new Size(System.Math.Min(picture.Width, largest.Width), System.Math.Min(picture.Height, largest.Height));
		}

		// Whether the marks the character refuses are no longer the ones taken out: the sets are compared, as one refusal swapped for
		// another leaves their number as it was
		public static bool RefusalsDiffer<T>(System.Collections.Generic.IEnumerable<T> handed, System.Collections.Generic.ICollection<T> takenOut, System.Func<T, bool> refused)
		{
			foreach (T mark in handed)
			{
				if (refused(mark) != takenOut.Contains(mark))
				{
					return true;
				}
			}

			return false;
		}

		// The rectangle a label's text is drawn in: the label's own while it fits on the overlay. One wider than the overlay (a
		// long name on a small preview, LabelPlace put it at the left edge) is cut at the right edge less the margin and the
		// outline, which is stamped up to outline px to the right of the text, and its text ends in an ellipsis there (the
		// painter, ThumbnailOverlay.PaintDrawText). The label itself keeps its size: the icon row and the ISK counter are
		// placed by it (review bin 3, p06, finding 6)
		public static Rectangle LabelTextBounds(Rectangle label, int overlayWidth, int outline)
		{
			if (label.Right <= overlayWidth)
			{
				return label;
			}

			int width = overlayWidth - label.Left - LabelMargin - System.Math.Max(outline, 0);
			return new Rectangle(label.Left, label.Top, System.Math.Max(width, 0), label.Height);
		}
	}
}
