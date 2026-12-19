using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A number box's look: Wide the box of 01, 02 and 07 (.num with .nsp: 22 high, the value 6 px from its sides in the body font, a filled
	/// arrow column 15 wide, 14 on 07), Compact 03's (.num with .ud: 20 high, the value 4 px in at 11 px, a 13 px column with no back)
	/// </summary>
	public enum NumberBoxStyle
	{
		Wide,
		Compact,
	}

	/// <summary>
	/// A number box with up and down arrows (01 462-478, 02 366-385, 03 163-173, 07 318-328; mockup-v14): the input's box, radius 5, its value
	/// at the right of its room, and at its right the arrow column, a 1 px line at its left and "▲" over "▼" (6 px, 7 px lines) centred in it.
	/// The value is typed through the text box's hidden box (point 3); a click on the upper or lower half of the column, Up or Down steps it by
	/// Increment, kept between Minimum and Maximum; what was typed is taken when the box loses the focus or steps (a text that is no number puts
	/// the value back). Its focus ring (the inset one), its own hover and pressed looks and its arrows' are 00's
	/// </summary>
	public class NumberBoxElement : TextFieldElement
	{
		public const float WideHeight = 22f;
		public const float CompactHeight = 20f;
		public const float WidePadding = 6f;
		public const float CompactPadding = 4f;
		public const float WideColumn = 15f;
		public const float NarrowColumn = 14f;
		public const float CompactColumn = 13f;
		public const float GlyphSize = 6f;
		public const float GlyphLine = 7f;
		public const string Up = "▲";
		public const string Down = "▼";

		private decimal _minimum;
		private decimal _maximum = 100m;
		private decimal _number;
		private int _decimals;

		public NumberBoxElement(string name, NumberBoxStyle style = NumberBoxStyle.Wide)
			: base(name, "0", string.Empty)
		{
			this.Style = style;
			this.ArrowColumn = style == NumberBoxStyle.Compact ? CompactColumn : WideColumn;
			this.Box.KeyPress += (sender, e) => e.Handled = !this.Accepts(e.KeyChar);
			this.Box.KeyDown += (sender, e) =>
			{
				if ((e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) && this.Arrow(e.KeyCode))
				{
					e.Handled = true;
					e.SuppressKeyPress = true;
				}
			};
		}

		/// <summary>Raised when the value changes (by a step, a typed value taken, or the page).</summary>
		public event EventHandler NumberChanged;

		public override ElementKind Kind => ElementKind.NumberBox;

		public override AccessibleRole Role => AccessibleRole.SpinButton;

		public NumberBoxStyle Style { get; }

		/// <summary>The arrow column's width: 15 (01, 02), 14 (07), 13 (03); 0 for a box drawn with no arrows (02's size boxes).</summary>
		public float ArrowColumn { get; set; }

		/// <summary>
		/// The arrow column's fill, line and glyph its record names while the box is enabled (00's and 02's .nsp: PreviewsNumNsp*, light
		/// 244,244,246, 204,204,208 and 80,80,86); null: the number box's own (NumberArrow*, 01's and 07's)
		/// </summary>
		public (Token Back, Token Line, Token Glyph)? RecordedArrows { get; set; }

		public decimal Increment { get; set; } = 1m;

		public decimal Minimum
		{
			get => this._minimum;
			set
			{
				this._minimum = value;
				this._maximum = Math.Max(this._maximum, value);
				this.Number = this._number;
			}
		}

		public decimal Maximum
		{
			get => this._maximum;
			set
			{
				this._maximum = Math.Max(value, this._minimum);
				this.Number = this._number;
			}
		}

		/// <summary>The digits after the point ("2.0": 1).</summary>
		public int DecimalPlaces
		{
			get => this._decimals;
			set
			{
				this._decimals = Math.Max(0, value);
				this.TextValue = this.Format(this._number);
			}
		}

		/// <summary>The value, kept between Minimum and Maximum and rounded to DecimalPlaces; its text is the box's.</summary>
		public decimal Number
		{
			get => this._number;
			set
			{
				decimal next = Math.Round(Math.Max(this._minimum, Math.Min(this._maximum, value)), this._decimals, MidpointRounding.AwayFromZero);
				bool changed = next != this._number;
				this._number = next;
				if (this.TextValue != this.Format(next))
				{
					this.TextValue = this.Format(next);
				}

				if (changed)
				{
					this.NumberChanged?.Invoke(this, EventArgs.Empty);
				}
			}
		}

		public override string Value => this.Format(this._number);

		protected override FontRole TextRole => this.Style == NumberBoxStyle.Compact ? FontRole.Value : FontRole.Body;

		protected override bool RightAligned => true;

		private float Padding => this.Style == NumberBoxStyle.Compact ? CompactPadding : WidePadding;

		/// <summary>The arrow column's bounds in logical px (inside the box's border, its 1 px line included).</summary>
		public RectangleF ArrowBounds => new RectangleF(this.Bounds.Right - 1f - this.ArrowColumn, this.Bounds.Top + 1f, this.ArrowColumn, Math.Max(0f, this.Bounds.Height - 2f));

		protected override (float Left, float Right) TextRoom => (this.Bounds.Left + 1f + this.Padding, this.ArrowBounds.Left - this.Padding);

		protected override Rectangle TextClip(PaintContext context)
		{
			RectangleF value = new RectangleF(this.Bounds.Left + 1f, this.Bounds.Top + 1f, Math.Max(0f, this.ArrowBounds.Left - this.Bounds.Left - 1f), Math.Max(0f, this.Bounds.Height - 2f));
			return context.Device(value);
		}

		private string Format(decimal value)
		{
			return value.ToString("F" + this._decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
		}

		// Digits, the editing keys, and the point or the minus where the value can have them
		private bool Accepts(char key)
		{
			return char.IsDigit(key) || char.IsControl(key) || (key == '.' && this._decimals > 0) || (key == '-' && this._minimum < 0m);
		}

		/// <summary>Takes what was typed: a number becomes the value (kept in bounds), anything else puts the value's text back.</summary>
		public void Commit()
		{
			if (decimal.TryParse(this.TextValue, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal typed))
			{
				this.Number = typed;
			}

			this.TextValue = this.Format(this._number);
		}

		/// <summary>One step up (+1) or down (-1) from what is typed.</summary>
		public void Step(int direction)
		{
			if (!this.IsLive)
			{
				return;
			}

			this.Commit();
			this.Number = this._number + (direction * this.Increment);
		}

		public override bool Arrow(Keys key)
		{
			switch (key)
			{
				case Keys.Up:
					this.Step(1);
					return true;
				case Keys.Down:
					this.Step(-1);
					return true;
				default:
					return false;
			}
		}

		public override void FocusChanged(bool focused)
		{
			base.FocusChanged(focused);
			if (!focused)
			{
				this.Commit();
			}
		}

		// Enter takes what was typed, then goes on to the window's accept (a typed number was lost on Enter), unless the page takes it
		internal override bool EnterKey()
		{
			this.Commit();
			return base.EnterKey();
		}

		// The arrow under the pointer and the one held (+1 up, -1 down, 0 none): their hover and pressed looks (00 2599-2600, .nsp span.hov/.prs)
		private int _arrowHot;
		private int _arrowDown;

		private int ArrowAt(PointF point)
		{
			RectangleF arrows = this.ArrowBounds;
			return !arrows.Contains(point) ? 0 : point.Y < arrows.Top + (arrows.Height / 2f) ? 1 : -1;
		}

		public override void PointerHover(PointF point)
		{
			int hot = this.ArrowAt(point);
			if (hot != this._arrowHot)
			{
				this._arrowHot = hot;
				this.Invalidate();
			}
		}

		public override void PointerReleased()
		{
			if (this._arrowDown != 0)
			{
				this._arrowDown = 0;
				this.Invalidate();
			}
		}

		// A double-click on an arrow is two steps (each press steps), not a word selected
		public override void DoubleClick(PointF point)
		{
			if (this.ArrowAt(point) == 0)
			{
				base.DoubleClick(point);
			}
		}

		public override void PointerDown(PointF point, MouseButtons button, bool shift)
		{
			int arrow = this.ArrowAt(point);
			if (arrow != 0)
			{
				if (button == MouseButtons.Left)
				{
					this._arrowDown = arrow;
					this.Step(arrow);
				}

				return;
			}

			base.PointerDown(point, button, shift);
		}

		protected override Ink PaintFrame(PaintContext context, ElementStates states, bool disabled)
		{
			bool compact = this.Style == NumberBoxStyle.Compact;
			(Ink back, Ink border, Ink text) = disabled
				? (Token.NumberDisabledBack, Token.NumberDisabledBorder, compact ? Token.CompactNumberDisabledText : Token.NumberDisabledText)
				: (Token.InputBack, Token.InputBorder, Token.InputText);
			// The box hovered and pressed (00 10.3, 5098-5099: .num.hov, .num.prs); an arrow under the pointer or held leaves the box at rest
			// (5100-5103, 2599-2600: the lit arrow in a box at rest)
			ElementStates box = states;
			if (this._arrowHot != 0)
			{
				box &= ~ElementStates.Hovered;
			}

			if (this._arrowDown != 0)
			{
				box &= ~ElementStates.Pressed;
			}

			(back, border, text) = Palette.Resolve(ElementKind.NumberBox, "Plain", box, back, border, text);
			// 03's compact box keeps its rest arrow column when disabled, as 03 draws it (no .num.dis .ud rule; 00's .n03 .ud rule wins over
			// .num.dis .ud too: the batch 1 review's finding 3)
			(Token? column, Token line, Token glyph) = compact
				? ((Token?)null, Token.CompactArrowLine, Token.CompactArrowGlyph)
				: disabled
					? (Token.NumberArrowDisabledBack, Token.NumberArrowDisabledLine, Token.NumberArrowDisabledGlyph)
					: this.RecordedArrows ?? (Token.NumberArrowBack, Token.NumberArrowLine, Token.NumberArrowGlyph);
			context.Box(this.Bounds, FieldRadius, back, border);
			if (this.ArrowColumn <= 0f)
			{
				// a box drawn with no arrow column (02's size boxes: .num with its .nv alone) has no arrows to draw
				return text;
			}

			// The column inside the box's rounded border (the mock-up's "overflow: hidden" with radius 5)
			Rectangle inside = Rectangle.Inflate(context.Device(this.Bounds), -context.Hairline, -context.Hairline);
			context.Clipped(new RoundedClip(inside, Math.Max(0, context.Px(FieldRadius) - context.Hairline), CombineMode.Intersect), inside, (c, _) =>
			{
				RectangleF arrows = this.ArrowBounds;
				Rectangle device = c.Device(arrows);
				if (column.HasValue)
				{
					c.FillDevice(device, column.Value);
				}

				c.VerticalHairline(device, true, line);
				float middle = arrows.Top + (arrows.Height / 2f);
				float left = arrows.Left + 1f;
				RectangleF up = new RectangleF(left, middle - GlyphLine, arrows.Right - left, GlyphLine);
				RectangleF down = new RectangleF(left, middle, arrows.Right - left, GlyphLine);
				Ink upGlyph = glyph;
				Ink downGlyph = glyph;
				// The arrow held, else the one under the pointer, fills its glyph's box in 00's look (the wide box's .nsp span, 00 2599-2600; 03's
				// compact .ud span, 10.3 5132-5133)
				int lit = disabled ? 0 : this._arrowDown != 0 ? this._arrowDown : (states & ElementStates.Hovered) != 0 ? this._arrowHot : 0;
				StateLook look = lit == 0 ? null : Palette.Look(ElementKind.NumberBox, compact ? "CompactArrow" : "Arrow", this._arrowDown != 0 ? StateSlot.Pressed : StateSlot.Hover);
				if (look?.Fill is Ink fill)
				{
					c.FillRect(lit > 0 ? up : down, fill);
					Ink lifted = look.Text ?? glyph;
					(upGlyph, downGlyph) = lit > 0 ? (lifted, upGlyph) : (downGlyph, lifted);
				}

				c.Glyph(Up, GlyphSize, false, upGlyph, up);
				c.Glyph(Down, GlyphSize, false, downGlyph, down);
			});

			return text;
		}
	}
}
