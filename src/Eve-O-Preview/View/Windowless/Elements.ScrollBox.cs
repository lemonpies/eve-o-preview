using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A body that scrolls past the window's ceiling (03's More settings window, .ms-body): it shows its children inside it only, moved up by
	/// its scroll. The wheel over it scrolls it (WheelStep per notch), the keyboard focus moving to an element inside it scrolls that element
	/// into view, and its scroll bar, where the mock-up draws one (ScrollBarElement), follows it. A layout lays its children out unscrolled;
	/// the scroll is put back on them after each pass (LaidOut)
	/// </summary>
	public sealed class ScrollBoxElement : BoxElement
	{
		/// <summary>The scroll of one wheel notch in logical px (three 14 px body lines; no drawing settles it: the task's log, 2026-12-08).</summary>
		public const float WheelStep = 42f;

		private float _scroll;
		private float _applied;
		private (float Drawn, bool AtEnd)? _drawn;

		public ScrollBoxElement(string name, float paddingBottom)
			: base(name)
		{
			this.PaddingBottom = paddingBottom;
			this.Clips = true;
		}

		/// <summary>The body's padding below its last child (its content ends there).</summary>
		public float PaddingBottom { get; }

		/// <summary>Raised when the scroll changes (its bar repaints).</summary>
		public event EventHandler Scrolled;

		/// <summary>The scroll in logical px.</summary>
		public float ScrollOffset => this._scroll;

		/// <summary>The content's height, unscrolled: from the body's top to its lowest child's bottom and its padding.</summary>
		public float ContentHeight
		{
			get
			{
				float bottom = this.Children.Where(c => c.Visible).Select(c => c.Bounds.Bottom + this._applied).DefaultIfEmpty(this.Bounds.Top).Max();
				return Math.Max(0f, bottom + this.PaddingBottom - this.Bounds.Top);
			}
		}

		/// <summary>
		/// How far the body can scroll: its whole overflow, so a body drawn scrolled to its end (03's More settings, 101.39 px) ends with its
		/// content's end. A part of a px scrolls too (drift C12: no rule drops it); the thumb a drawing draws filling its track over such a body
		/// (06's empty table, 100.5 px in 100) is drawn from its record (ScrollBarElement.FullAtRestGap, DrawFullUntilScrolled)
		/// </summary>
		public float MaxScroll => Math.Max(0f, this.ContentHeight - this.Bounds.Height);

		/// <summary>Scrolls to an offset, kept between 0 and MaxScroll.</summary>
		public void ScrollTo(float offset)
		{
			float next = Math.Max(0f, Math.Min(this.MaxScroll, offset));
			float move = this._applied - next;
			if (Math.Abs(move) > 0.001f)
			{
				// Every child moved first, the real controls inside them put in place once after the last
				foreach (Element child in this.Children.ToList())
				{
					RectangleF b = child.Bounds;
					child.MoveTo(new RectangleF(b.X, b.Y + move, b.Width, b.Height), false);
				}

				this.Canvas?.LayoutHiddenControls();
			}

			this._applied = next;
			if (Math.Abs(next - this._scroll) > 0.001f || Math.Abs(move) > 0.001f)
			{
				this._scroll = next;
				// Only the body repaints (it shows its children inside it only); its bar repaints itself as it hears of the scroll
				this.Invalidate();
				this.Scrolled?.Invoke(this, EventArgs.Empty);
			}
		}

		/// <summary>
		/// The scroll the view draws (PageFromData.TakeDrawnScroll): taken after the first layout pass, when the content's height is known; at
		/// the end (atEnd) or by the drawn px, kept between 0 and MaxScroll
		/// </summary>
		public void StartScrolled(float drawn, bool atEnd)
		{
			this._drawn = (drawn, atEnd);
		}

		// The pass put the children back unscrolled: the scroll goes on again (the drawn one after the first pass)
		internal override void LaidOut()
		{
			this._applied = 0f;
			if (this._drawn is (float drawn, bool atEnd))
			{
				this._drawn = null;
				this.ScrollTo(atEnd ? this.MaxScroll : drawn);
				return;
			}

			this.ScrollTo(this._scroll);
		}

		public override bool Wheel(int delta)
		{
			float before = this._scroll;
			this.ScrollTo(this._scroll - (delta / 120f * WheelStep));
			return Math.Abs(before - this._scroll) > 0.01f;
		}

		/// <summary>Scrolls an element inside the body into view (the keyboard focus came to it).</summary>
		internal override void ShowDescendant(Element element)
		{
			RectangleF target = element.FocusTarget?.Bounds ?? element.Bounds;
			if (target.Top < this.Bounds.Top)
			{
				this.ScrollTo(this._scroll - (this.Bounds.Top - target.Top));
			}
			else if (target.Bottom > this.Bounds.Bottom)
			{
				this.ScrollTo(this._scroll + (target.Bottom - this.Bounds.Bottom));
			}
		}
	}

	/// <summary>
	/// The scroll bar a mock-up draws beside a scrolling body (03-characters-more-settings-window.html .ms-scroll-wrap .vsb .thumb): the
	/// recorded gutter (its fill and its left line) and the thumb, inset as drawn (2 px after the line, 4 px from the ends), as long as drawn
	/// (03 draws it 246 px in both its states, whatever the content: the drawing settles it) and where the scroll is; dragging the thumb scrolls, a press beside it scrolls a page. The thumb's hover and dragged looks are 00's
	/// (3524, 3528). Drawn only while the body scrolls, unless the drawing draws its thumb at rest (FullAtRestGap)
	/// </summary>
	public sealed class ScrollBarElement : Element
	{
		private readonly ScrollBoxElement _body;
		private readonly Token _track;
		private readonly Token? _line;
		private readonly Token _thumb;
		private float _thumbLeft;
		private float _thumbInset;
		private float _thumbWidth;
		private float _thumbLength;
		private float _thumbRadius;
		private float? _grab;
		private bool _hot;

		public ScrollBarElement(string name, ScrollBoxElement body, Token track, Token? line, Token thumb, float thumbLeft, float thumbInset, float thumbWidth, float thumbLength, float thumbRadius)
			: base(name)
		{
			this._body = body;
			this._track = track;
			this._line = line;
			this._thumb = thumb;
			this._thumbLeft = thumbLeft;
			this._thumbInset = thumbInset;
			this._thumbWidth = thumbWidth;
			this._thumbLength = thumbLength;
			this._thumbRadius = thumbRadius;
			body.Scrolled += (sender, e) =>
			{
				this._drawnFull = false;
				this._drawnAsRecorded = false;
				this.FollowBoxes();
				this.Invalidate();
			};
		}

		/// <summary>The end of a bar's name over a scroll bar drawn as boxes (OverBoxes): the gutter's name and this.</summary>
		internal const string OverBoxesSuffix = "~bar";

		/// <summary>
		/// The gutter box of a scroll bar its frame draws as boxes of its own (07's wizard tables: .sb-v with its .sb-thumb; PageFromData), or
		/// null. Set, the bar stands over the gutter after each layout and shows only while its body's rows run past it, drawing the track and
		/// the thumb by the scroll over the boxes; while nothing scrolls it is hidden, and the boxes show as drawn
		/// </summary>
		internal Element OverBoxes { get; set; }

		// Over a bar drawn as boxes: the gutter's place, shown while the body scrolls
		private void FollowBoxes()
		{
			if (this.OverBoxes == null)
			{
				return;
			}

			if (this.Bounds != this.OverBoxes.Bounds)
			{
				this.Bounds = this.OverBoxes.Bounds;
			}

			bool scrolls = this._body.MaxScroll > 0f;
			if (this.Visible != scrolls)
			{
				this.Visible = scrolls;
			}
		}

		internal override void LaidOut()
		{
			base.LaidOut();
			this.FollowBoxes();
		}

		/// <summary>
		/// The gap under a thumb that fills its track while a table's rows all fit (BesideRows): as 06's import preview draws its .thumb.full
		/// (bottom: 2px), the thumb's top where the record draws it
		/// </summary>
		public const float FullThumbGap = 2f;

		// The full thumb the sample data draws, held until the body first scrolls (DrawFullUntilScrolled)
		private bool _drawnFull;

		// The thumb where the record draws it, with the sample data, held until the body first scrolls (DrawAsRecordedUntilScrolled)
		private bool _drawnAsRecorded;

		public override ElementKind Kind => ElementKind.Box;

		public override bool TakesPointer => true;

		public override AccessibleRole Role => AccessibleRole.ScrollBar;

		public ScrollBoxElement Body => this._body;

		/// <summary>
		/// Where the drawing draws the bar while nothing scrolls, its thumb filling the track (06's import preview table, .vsb .thumb.full: top
		/// 24px, bottom 2px; its note: "scrollbar thumb fills track"): the gap under that thumb. Null: no bar while nothing scrolls
		/// </summary>
		public float? FullAtRestGap { get; set; }

		/// <summary>
		/// Draws the full thumb (FullAtRestGap) until the body first scrolls, also over a body whose content overflows it by part of a px
		/// (06's empty table, 100.5 px in 100: the drawing's .thumb.full, "scrollbar thumb fills track"). Fed with the mock-up's sample data
		/// only (PageFromData, README 8 point 8): a live bar draws its thumb by the scroll (drift C12)
		/// </summary>
		public void DrawFullUntilScrolled()
		{
			this._drawnFull = true;
		}

		/// <summary>
		/// The bar stands beside a table's runtime rows and the table has rows (TableRows sets it): its 12 px gutter is drawn whether or not the
		/// rows overflow. Rows that all fit draw the thumb filling the track (from where the record draws the thumb's top to FullThumbGap above the
		/// gutter's foot), never the record's partial thumb; with the mock-up's sample data the thumb is drawn where the record draws it
		/// (DrawAsRecordedUntilScrolled); rows that overflow draw it by the scroll, as before. A table with no rows, and a bar beside no runtime
		/// rows, are drawn as before
		/// </summary>
		public bool BesideRows
		{
			get => this._besideRows;
			set
			{
				if (value != this._besideRows)
				{
					this._besideRows = value;
					this.Invalidate();
				}
			}
		}

		private bool _besideRows;

		/// <summary>
		/// Draws the thumb where the record draws it (its top, its length) beside a table's rows (BesideRows) until the body first scrolls: fed
		/// with the mock-up's sample data only (the layout tools' pictures, ViewStates.ShowsSampleData); a live bar never draws the recorded
		/// partial thumb
		/// </summary>
		public void DrawAsRecordedUntilScrolled()
		{
			this._drawnAsRecorded = true;
			this.Invalidate();
		}

		/// <summary>
		/// The thumb as the state its window shows draws it (ViewStates,: 06's import preview draws its table's thumb 142, 176 or 132 px long, or
		/// filling the track while nothing scrolls, view by view): its place in the gutter, its size and corner, and the gap under it where it
		/// fills the track at rest (FullAtRestGap; null: no bar while nothing scrolls)
		/// </summary>
		internal void TakeThumb((float Left, float Inset, float Width, float Length, float Radius, float? FullAtRestGap) thumb)
		{
			this._thumbLeft = thumb.Left;
			this._thumbInset = thumb.Inset;
			this._thumbWidth = thumb.Width;
			this._thumbLength = thumb.Length;
			this._thumbRadius = thumb.Radius;
			this.FullAtRestGap = thumb.FullAtRestGap;
			this.Invalidate();
		}

		/// <summary>The thumb in logical px (empty while the body doesn't scroll).</summary>
		public RectangleF ThumbBounds
		{
			get
			{
				float max = this._body.MaxScroll;
				RectangleF b = this.Bounds;
				if (max <= 0f && this.OverBoxes != null)
				{
					// the boxes under it show the bar as drawn
					return RectangleF.Empty;
				}

				if (max <= 0f || (this._drawnFull && this.FullAtRestGap.HasValue))
				{
					return this.FullAtRestGap is float gap
						? new RectangleF(b.Left + this._thumbLeft, b.Top + this._thumbInset, this._thumbWidth, Math.Max(0f, b.Height - this._thumbInset - gap))
						: this._besideRows ? this.BesideRowsThumb(b)
						: RectangleF.Empty;
				}

				if (this._besideRows && this._drawnAsRecorded)
				{
					return this.BesideRowsThumb(b);
				}

				float track = Math.Max(0f, b.Height - (2f * this._thumbInset));
				float length = Math.Min(track, this._thumbLength);
				float top = b.Top + this._thumbInset + ((track - length) * this._body.ScrollOffset / max);
				return new RectangleF(b.Left + this._thumbLeft, top, this._thumbWidth, length);
			}
		}

		// The thumb beside a table's rows that don't scroll (BesideRows): where the record draws it with the sample data, else filling the track
		private RectangleF BesideRowsThumb(RectangleF b)
		{
			float room = Math.Max(0f, b.Height - this._thumbInset);
			float length = this._drawnAsRecorded ? Math.Min(this._thumbLength, room) : Math.Max(0f, room - ScrollBarElement.FullThumbGap);
			return new RectangleF(b.Left + this._thumbLeft, b.Top + this._thumbInset, this._thumbWidth, length);
		}

		public override void PointerDown(PointF point, MouseButtons button, bool shift)
		{
			this._grab = null;
			RectangleF thumb = this.ThumbBounds;
			if (button != MouseButtons.Left || thumb.IsEmpty)
			{
				return;
			}

			if (thumb.Contains(point))
			{
				this._grab = point.Y - thumb.Top;
				this.Invalidate();
				return;
			}

			this._body.ScrollTo(this._body.ScrollOffset + (point.Y < thumb.Top ? -this._body.Bounds.Height : this._body.Bounds.Height));
		}

		public override void PointerDrag(PointF point, MouseButtons button)
		{
			if (this._grab == null)
			{
				return;
			}

			RectangleF b = this.Bounds;
			float travel = b.Height - (2f * this._thumbInset) - this.ThumbBounds.Height;
			float top = point.Y - this._grab.Value - b.Top - this._thumbInset;
			this._body.ScrollTo(travel > 0f ? this._body.MaxScroll * top / travel : 0f);
		}

		public override void PointerReleased()
		{
			if (this._grab != null)
			{
				this._grab = null;
				this.Invalidate();
			}
		}

		public override void PointerHover(PointF point)
		{
			bool hot = this.ThumbBounds.Contains(point);
			if (hot != this._hot)
			{
				this._hot = hot;
				this.Invalidate();
			}
		}

		public override bool Wheel(int delta)
		{
			return this._body.Wheel(delta);
		}

		public override void Paint(PaintContext context)
		{
			RectangleF thumb = this.ThumbBounds;
			if (thumb.IsEmpty)
			{
				return;
			}

			RectangleF b = this.Bounds;
			context.FillRect(b, this._track);
			if (this._line is Token line)
			{
				context.FillRect(new RectangleF(b.Left, b.Top, 1f, b.Height), line);
			}

			StateLook look = this._grab != null ? Palette.Look(ElementKind.ListBox, "Plain", StateSlot.ScrollThumbDragged)
				: this._hot && (this.State & ElementStates.Hovered) != 0 ? Palette.Look(ElementKind.ListBox, "Plain", StateSlot.ScrollThumbHover) : null;
			context.Box(thumb, this._thumbRadius, look?.Fill ?? this._thumb, null);
		}
	}
}
