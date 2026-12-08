using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A box's shadow as the layout data records it (CSS box-shadow, one per element; E21): its offset, spread and token, outside the box or
	/// inside its border (inset). Only a hard shadow is drawn: none the mock-ups record has a blur (the popups' 2 px PopupShadow, the rows' 2
	/// px inset bar), and PageFromData refuses one that has. Outside, it is the box's shape moved and grown by the spread at the box's
	/// radius, hidden where the box stands over it; inside, it is the part of the padding box that the padding box, moved and shrunk by the
	/// spread, leaves uncovered, as CSS draws them. The canvas paints an outer shadow before its element and an inset one over the element's
	/// own paint, before its children
	/// </summary>
	public sealed class BoxShadow
	{
		public BoxShadow(float x, float y, float spread, bool inset, Ink ink)
		{
			this.X = x;
			this.Y = y;
			this.Spread = spread;
			this.Inset = inset;
			this.Ink = ink;
		}

		public float X { get; }

		public float Y { get; }

		public float Spread { get; }

		public bool Inset { get; }

		public Ink Ink { get; }

		/// <summary>The box's corner radius: the shape the shadow follows.</summary>
		public float Radius { get; set; }

		/// <summary>The box's border widths as the layout data gives them (top, right, bottom, left): an inset shadow stands inside them.</summary>
		public float[] Border { get; set; }

		internal void PaintOuter(PaintContext context, RectangleF box)
		{
			RectangleF shape = RectangleF.Inflate(new RectangleF(box.X + this.X, box.Y + this.Y, box.Width, box.Height), this.Spread, this.Spread);
			float radius = this.Radius > 0f ? Math.Max(0f, this.Radius + this.Spread) : 0f;
			GraphicsState state = context.Graphics.Save();
			using (GraphicsPath own = PaintContext.RoundedPath(context.Device(box), context.Px(this.Radius)))
			{
				// The box hides its own shadow (CSS draws an outer shadow outside the border box only)
				context.Graphics.SetClip(own, CombineMode.Exclude);
			}

			context.Box(shape, radius, this.Ink, null);
			context.Graphics.Restore(state);
		}

		internal void PaintInset(PaintContext context, RectangleF box)
		{
			float[] border = this.Border ?? new float[4];
			RectangleF padding = RectangleF.FromLTRB(box.Left + border[3], box.Top + border[0], box.Right - border[1], box.Bottom - border[2]);
			if (padding.Width <= 0f || padding.Height <= 0f)
			{
				return;
			}

			RectangleF hole = RectangleF.Intersect(RectangleF.Inflate(new RectangleF(padding.X + this.X, padding.Y + this.Y, padding.Width, padding.Height), -this.Spread, -this.Spread), padding);
			GraphicsState state = context.Graphics.Save();
			float inner = Math.Max(0f, this.Radius - Math.Max(Math.Max(border[0], border[1]), Math.Max(border[2], border[3])));
			using (GraphicsPath round = PaintContext.RoundedPath(context.Device(padding), context.Px(inner)))
			{
				context.Graphics.SetClip(round, CombineMode.Intersect);
			}

			if (hole.Width <= 0f || hole.Height <= 0f)
			{
				context.FillRect(padding, this.Ink);
			}
			else
			{
				// The bands round the hole: above, below, and beside it
				context.FillRect(RectangleF.FromLTRB(padding.Left, padding.Top, padding.Right, hole.Top), this.Ink);
				context.FillRect(RectangleF.FromLTRB(padding.Left, hole.Bottom, padding.Right, padding.Bottom), this.Ink);
				context.FillRect(RectangleF.FromLTRB(padding.Left, hole.Top, hole.Left, hole.Bottom), this.Ink);
				context.FillRect(RectangleF.FromLTRB(hole.Right, hole.Top, padding.Right, hole.Bottom), this.Ink);
			}

			context.Graphics.Restore(state);
		}
	}
}
