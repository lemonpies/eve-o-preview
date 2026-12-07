using System;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// Where a drag under way would drop (00-shared-states-and-pickers.html section 5, CSS 541 and 774-780): a row moved inside its own list
	/// shows the 2 px drop line on the border between the rows where it would land (margin -1: centred on that border), with its 6 x 6 marker 2
	/// px in and 2 px above the line (radius 1), drawn at 3994 (light 4049); a box that takes a drop from elsewhere shows a 2 px border in the
	/// accent (.tbox.drop-active, drawn at 3834, light 3900). The dragged row's own looks (its place left behind, the row that follows the
	/// pointer) are its page's rows'
	/// </summary>
	public partial class Canvas
	{
		public const float DropLineHeight = 2f;
		public const float DropMarkerSize = 6f;
		public const float DropMarkerInset = 2f;
		public const float DropMarkerRadius = 1f;
		public const float DropBorder = 2f;

		private PointF _dragPoint;

		/// <summary>The drop line's place while a row would move inside its list (logical px; empty: none).</summary>
		public RectangleF DropLineBounds
		{
			get
			{
				if (!(this._drag is ListRowElement row) || !(this._dropTarget is ListBoxElement list) || !ReferenceEquals(row.Parent, list))
				{
					return RectangleF.Empty;
				}

				int from = list.Rows.ToList().IndexOf(row);
				int to = list.DropIndex(this._dragPoint);
				if (to == from)
				{
					return RectangleF.Empty;
				}

				// Below the row it lands on when it moves down, above it when it moves up
				RectangleF target = list.Rows[to].Bounds;
				float border = to > from ? target.Bottom : target.Top;
				return new RectangleF(target.Left, border - (DropLineHeight / 2f), target.Width, DropLineHeight);
			}
		}

		private void PaintDrop(PaintContext context)
		{
			if (this._drag == null || this._dropTarget == null)
			{
				return;
			}

			RectangleF line = this.DropLineBounds;
			if (!line.IsEmpty)
			{
				Ink ink = Palette.Look(ElementKind.ListBox, "Reorder", StateSlot.DropPlace).Fill.Value;
				context.FillRect(line, ink);
				context.Box(new RectangleF(line.Left + DropMarkerInset, line.Top - DropMarkerInset, DropMarkerSize, DropMarkerSize), DropMarkerRadius, ink, null);
				return;
			}

			if (this._drag.Parent is ListBoxElement source && ReferenceEquals(source, this._dropTarget))
			{
				return;
			}

			// A box that takes the row from elsewhere: its 2 px border in the accent, at its radius
			Ink border = Palette.Look(ElementKind.ListBox, "Target", StateSlot.DropPlace).Border.Value;
			Rectangle device = context.Device(this._dropTarget.Bounds);
			int radius = context.Px(this._dropTarget.FocusTarget?.Radius ?? 0f);
			int width = context.Px(DropBorder);
			context.RingDevice(device, radius, Rectangle.Inflate(device, -width, -width), Math.Max(0, radius - width), context.Palette[border]);
		}
	}
}
