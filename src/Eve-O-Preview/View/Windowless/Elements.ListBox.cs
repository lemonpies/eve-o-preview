using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A list box's scroll bar (moved unchanged from Elements.Lists.cs; which the 1,000-line cap had reached): its gutter while the rows don't
	/// fit, the thumb, the wheel, a press, a drag and the hover on the thumb, and its paint
	/// </summary>
	public partial class ListBoxElement
	{
		public const float ScrollBarWidth = 12f;
		public const float ThumbWidth = 7f;
		public const float ThumbLeft = 2f;
		public const float ThumbRadius = 3f;
		// The shortest thumb, so a long list's stays something to take (no drawing settles it: the task's log)
		public const float MinThumbLength = 16f;

		private float? _thumbGrab;
		private bool _thumbHot;

		// How far the rows must pass the inside before the list scrolls (E6): the record's two decimals round 04's four 43.27 px rows to 173.08 px
		// in a 173.06 px inside, which the browser shows without a scroll bar
		public const float ScrollSlack = 0.5f;

		/// <summary>Whether the rows don't fit, by ScrollSlack or more, so the scroll bar shows.</summary>
		public bool Scrolls => this.ContentHeightAt(this.RowsWidth(this.DrawnGutter)) - this.InnerHeight >= ScrollSlack;

		/// <summary>
		/// The record draws the list's gutter (its .vsb part: 04's src-box; E4): the gutter stays while the list has rows, also when they all
		/// fit, and the rows keep the width beside it the record draws. Set from the record in every build, the live one too
		/// </summary>
		public bool DrawnGutter { get; set; }

		/// <summary>Whether the gutter shows: while the rows don't fit, or while a list whose record draws its gutter has rows.</summary>
		public bool ShowsGutter => this.Scrolls || (this.DrawnGutter && this.Rows.Count > 0);

		// Nothing to scroll while the rows fit by the same rule
		private float MaxScroll => this.Scrolls ? Math.Max(0f, this.ContentHeight - this.InnerHeight) : 0f;

		// Whether an element inside the list stands wholly in its view
		private bool IsInView(Element element)
		{
			return element.Bounds.Top >= this.InnerTop - ScrollSlack && element.Bounds.Bottom <= this.InnerTop + this.InnerHeight + ScrollSlack;
		}

		/// <summary>Brings a row into view, also one already selected or one that can't be selected.</summary>
		internal void ShowRow(int index) => this.ScrollIntoView(index);

		/// <summary>
		/// Scrolls a row's focused part into view (Tab reached it) by the part's own bounds, not the row's: a press on a part cut at an edge
		/// keeps it under the pointer, so the click is not lost
		/// </summary>
		internal override void ShowDescendant(Element element)
		{
			if (this.IsInView(element))
			{
				return;
			}

			RectangleF target = element.Bounds;
			float move = target.Top < this.InnerTop ? target.Top - this.InnerTop : target.Bottom - (this.InnerTop + this.InnerHeight);
			float next = Math.Min(Math.Max(0f, this.Scroll + move), this.MaxScroll);
			if (next != this.Scroll)
			{
				this.Scroll = next;
				this.LayoutRows();
			}
		}

		/// <summary>The scroll bar's gutter in logical px (empty while it doesn't show: ShowsGutter).</summary>
		public RectangleF ScrollBarBounds => this.ShowsGutter
			? new RectangleF(this.Bounds.Right - this.Edge - ScrollBarWidth, this.Bounds.Top + this.Edge, ScrollBarWidth, Math.Max(0f, this.Bounds.Height - (2f * this.Edge)))
			: RectangleF.Empty;

		/// <summary>
		/// The thumb in logical px (empty without a gutter): where the record draws it with the sample data, else as long as the part shown and
		/// where it is, filling the track while the rows fit
		/// </summary>
		public RectangleF ThumbBounds
		{
			get
			{
				RectangleF gutter = this.ScrollBarBounds;
				if (gutter.IsEmpty)
				{
					return RectangleF.Empty;
				}

				if (this.DrawnThumbIn(gutter) is RectangleF drawn)
				{
					return drawn;
				}

				float length = !this.Scrolls ? gutter.Height : Math.Min(gutter.Height, Math.Max(MinThumbLength, gutter.Height * this.InnerHeight / this.ContentHeight));
				float top = gutter.Top + ((gutter.Height - length) * (this.MaxScroll > 0f ? this.Scroll / this.MaxScroll : 0f));
				return new RectangleF(gutter.Left + 1f + ThumbLeft, top, ThumbWidth, length);
			}
		}

		public override bool Wheel(int delta)
		{
			// A row per notch, a fine wheel's smaller delta a part of one; no relayout at an end (W5)
			float target = Math.Min(Math.Max(0f, this.Scroll - (delta / 120f * this.RowHeight)), this.MaxScroll);
			if (Math.Abs(target - this.Scroll) <= 0.01f)
			{
				return false;
			}

			this.Scroll = target;
			this.LayoutRows();
			return true;
		}

		/// <summary>A press on the scroll bar: on the thumb it takes it, beside it a page up or down.</summary>
		public override void PointerDown(PointF point, MouseButtons button, bool shift)
		{
			this._thumbGrab = null;
			RectangleF thumb = this.ThumbBounds;
			if (button != MouseButtons.Left || !this.ScrollBarBounds.Contains(point))
			{
				return;
			}

			if (thumb.Contains(point))
			{
				this._thumbGrab = point.Y - thumb.Top;
				return;
			}

			this.Scroll += point.Y < thumb.Top ? -this.InnerHeight : this.InnerHeight;
			this.LayoutRows();
		}

		/// <summary>A drag of the thumb scrolls the rows with it.</summary>
		public override void PointerDrag(PointF point, MouseButtons button)
		{
			if (this._thumbGrab == null)
			{
				return;
			}

			RectangleF gutter = this.ScrollBarBounds;
			float travel = gutter.Height - this.ThumbBounds.Height;
			float top = point.Y - this._thumbGrab.Value - gutter.Top;
			this.Scroll = travel > 0f ? this.MaxScroll * top / travel : 0f;
			this.LayoutRows();
		}

		public override void Click(PointF point)
		{
			this._thumbGrab = null;
		}

		/// <summary>The thumb lets go however the press ends (its dragged look ends with it).</summary>
		public override void PointerReleased()
		{
			if (this._thumbGrab != null)
			{
				this._thumbGrab = null;
				this.Invalidate();
			}
		}

		/// <summary>The pointer over the thumb gives it its hover look (00 3524).</summary>
		public override void PointerHover(PointF point)
		{
			bool hot = this.ShowsGutter && this.ThumbBounds.Contains(point);
			if (hot != this._thumbHot)
			{
				this._thumbHot = hot;
				this.Invalidate();
			}
		}

		/// <summary>The scroll bar, while it shows (ShowsGutter).</summary>
		protected void PaintScrollBar(PaintContext context)
		{
			if (!this.ShowsGutter)
			{
				return;
			}

			// The gutter inside the list's rounded border (the mock-up's box clips it: "overflow: hidden" with radius 6)
			Rectangle inside = Rectangle.Inflate(context.Device(this.Bounds), -context.Hairline, -context.Hairline);
			RoundedClip round = new RoundedClip(inside, Math.Max(0, context.Px(BoxRadius) - context.Hairline), System.Drawing.Drawing2D.CombineMode.Intersect);
			context.Clipped(round, inside, (c, _) =>
			{
				Rectangle gutter = c.Device(this.ScrollBarBounds);
				c.FillDevice(gutter, Token.ScrollTrack);
				c.VerticalHairline(gutter, true, Token.ScrollLine);
				// Held: the dragged look (00 3528); under the pointer: the hover look (00 3524)
				StateLook look = this._thumbGrab != null ? Palette.Look(ElementKind.ListBox, "Plain", StateSlot.ScrollThumbDragged)
					: this._thumbHot && (this.State & ElementStates.Hovered) != 0 ? Palette.Look(ElementKind.ListBox, "Plain", StateSlot.ScrollThumbHover) : null;
				c.Box(this.ThumbBounds, ThumbRadius, look?.Fill ?? Token.ScrollThumb, null);
			});
		}
	}
}
