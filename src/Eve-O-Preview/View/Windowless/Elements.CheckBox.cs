using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A check box's look: Glyph the 13 px box of 01, 02 and 07 (.ck .g, ticked in the accent's dark blue with a light tick), Filled the 13 px
	/// box of 03 and 04 (.cb .box, filled with the accent and a dark bold tick when ticked), FilledSmall 03's 12 px one (.cb.sm)
	/// </summary>
	public enum CheckBoxStyle
	{
		Glyph,
		Filled,
		FilledSmall,
	}

	/// <summary>
	/// A drawn check box and its label (02 321-330, 01 170-185, 07 258-273, 03 194-204): the box, radius 3 with a 1 px border, the "✓" in it
	/// while ticked, and the label 6 px after it (5 px for the small one). A click on the box or the label, Space or Enter ticks or clears it.
	/// Centred on its line, or with AlignTop its box 1 px below the label's top (the CSS "align-items: flex-start" with the box's 1 px top
	/// margin), where a Wrap label wraps in its width
	/// </summary>
	public class CheckBoxElement : Element
	{
		public const float BoxSize = 13f;
		public const float SmallBoxSize = 12f;
		public const float BoxRadius = 3f;
		public const float Gap = 6f;
		public const float SmallGap = 5f;
		public const float BoxTop = 1f;
		public const string Tick = "✓";
		public const float GlyphTickSize = 9.5f;
		public const float FilledTickSize = 9f;
		public const float SmallTickSize = 8.5f;

		private bool _checked;

		public CheckBoxElement(string name, string text, CheckBoxStyle style = CheckBoxStyle.Glyph)
			: base(name)
		{
			this.Text = text;
			this.Style = style;
			this.AlignTop = style == CheckBoxStyle.Filled;
			// 01's and 07's labels are 1.25 lines high (.ck line-height), 03's the body's 1.15
			this.LineFactor = style == CheckBoxStyle.Glyph ? 1.25f : 1.15f;
		}

		/// <summary>Raised when the box is ticked or cleared (by the user or by the page).</summary>
		public event EventHandler CheckedChanged;

		public override ElementKind Kind => ElementKind.CheckBox;

		public CheckBoxStyle Style { get; }

		/// <summary>The box 1 px below the label's top instead of centred on its line (01's and 03's rows).</summary>
		public bool AlignTop { get; set; }

		/// <summary>A check box in a table cell (.cell-cb), drawn as its page's grid draws it, or null.</summary>
		public GridCell Cell { get; set; }

		/// <summary>The label wraps in its width (01's long labels); a wrapped label is top-aligned.</summary>
		public bool Wrap { get; set; }

		public float LineFactor { get; set; }

		public bool Checked
		{
			get => this._checked;
			set
			{
				if (this._checked == value)
				{
					return;
				}

				this._checked = value;
				this.Invalidate();
				this.CheckedChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.CheckButton;

		protected override bool NamedByContent => true;

		protected override ElementStates OwnStates => this._checked ? ElementStates.Checked : ElementStates.None;

		private bool Small => this.Style == CheckBoxStyle.FilledSmall;

		private float Box => this.Small ? SmallBoxSize : BoxSize;

		private float LabelGap => this.Small ? SmallGap : Gap;

		private FontRole LabelFont => this.Small ? FontRole.Small : FontRole.Body;

		/// <summary>The box's bounds in logical px: the laid place of its recorded g part where it is linked, else the formula below.</summary>
		public RectangleF BoxBounds
		{
			get
			{
				if (this.TryPlace("g", out RectangleF placed))
				{
					return placed;
				}

				RectangleF b = this.Bounds;
				float top = this.AlignTop || this.Wrap ? b.Top + BoxTop : b.Top + ((b.Height - this.Box) / 2f);
				return new RectangleF(b.Left, top, this.Box, this.Box);
			}
		}

		/// <summary>The width of the box, the gap and the one-line label in a language, in logical px.</summary>
		public float WidthFor(string language)
		{
			return this.Box + this.LabelGap + EngineFonts.TextWidth(this.Text, this.LabelFont, language);
		}

		// The ring round the box (00 2997: 01/02/07's .ck .g; and 04's filled box, RingOnBox: 04-cycle-groups-redesign.html 2987, .cb .box.foc-out);
		// 03's filled box takes it round the whole check box and its label, square (00 10.2, 4810, 4817: .cb.top03.foc-out, .cb.sm.foc-out); a table
		// cell's box round itself at its 3 px radius, as the outline follows it (00 4820-4847, .cell-cb.foc-out)
		internal override (RectangleF Bounds, float Radius)? FocusTarget => this.Cell != null ? (this.BoxBounds, GridCell.CheckRadius)
			: this.Style == CheckBoxStyle.Glyph || this.RingOnBox ? (this.BoxBounds, BoxRadius) : (this.Bounds, 0f);

		/// <summary>A filled box whose focus ring goes round its box only, not its label (04's .cb with .box.foc-out; the batch-1 brief's N1).</summary>
		public bool RingOnBox { get; set; }

		/// <summary>
		/// The fill, border and tick the record draws the box with, and the state it draws them in (ticked or not, greyed or not), or null: in
		/// that state the box takes them over its page's, as a box or a label takes its record's (00's .cell-cb.on: 2,132,199 in both themes;
		/// the coordinator 2026-12-09 07:03)
		/// </summary>
		public (bool Checked, bool Disabled, Token? Back, Token? Border, Token? Tick)? DrawnLook { get; set; }

		/// <summary>
		/// The box's fill, border and tick and the label's colour a record draws the box with while disabled, ticked or not as it draws it (04's
		/// .cb.dis: PageFromData.TakeDisabledLook), or null: in that state, where the drawn look doesn't name it, each over its page's
		/// </summary>
		public (bool Checked, Token? Back, Token? Border, Token? Tick, Token? Label)? DisabledLook { get; set; }

		/// <summary>
		/// The mark the record draws in the ticked box, its px size (100 %) and weight, or null: the style's "✓" (00's group rows draw "■" at 8 px
		/// bold in their .cell-cb.on, the other rows "✓" at 9 px bold; the tick trace)
		/// </summary>
		public (string Glyph, float Px, bool Bold)? Mark { get; set; }

		public override void Click(PointF point)
		{
			this.Activate();
		}

		public override void Activate()
		{
			if (this.IsLive)
			{
				this.Checked = !this._checked;
			}
		}

		public override void Paint(PaintContext context)
		{
			ElementStates states = this.State;
			bool disabled = (states & ElementStates.Disabled) != 0;
			(Ink back, Ink border, Ink tick, Ink label) = this.Tokens(disabled);
			// Hover and pressed change the box and its tick, never the label (00 2680-2681, light 2837-2838)
			string variant = this.Cell?.CheckVariant(this._checked) ?? (this.Style == CheckBoxStyle.Glyph ? "Glyph" : "Filled") + (this._checked ? ".On" : string.Empty);
			(back, border, tick) = Palette.Resolve(ElementKind.CheckBox, variant, states, back, border, tick);
			RectangleF box = this.BoxBounds;
			context.Box(box, BoxRadius, back, border);
			if (this._checked)
			{
				if (this.Mark is var mark && mark.HasValue)
				{
					context.GlyphText(mark.Value.Glyph, mark.Value.Px, mark.Value.Bold, tick, box);
				}
				else if (this.Cell == null && this.Style == CheckBoxStyle.Glyph)
				{
					// .ck .g.on's regular "✓" as Edge draws it
					context.GlyphTick(Tick, GlyphTickSize, tick, box);
				}
				else
				{
					float size = this.Cell?.TickSize ?? (this.Style == CheckBoxStyle.Glyph ? GlyphTickSize : this.Small ? SmallTickSize : FilledTickSize);
					context.Glyph(Tick, size, this.Cell?.TickBold ?? this.Style != CheckBoxStyle.Glyph, tick, box);
				}
			}

			if (this.LayoutLines != null)
			{
				LayoutText.Draw(context, this.LayoutLines, label);
				return;
			}

			RectangleF b = this.Bounds;
			float left = box.Right + this.LabelGap;
			RectangleF text = new RectangleF(left, b.Top, Math.Max(0f, b.Right - left), b.Height);
			if (this.Wrap)
			{
				context.Wrapped(this.Text, this.LabelFont, label, text, this.LineFactor);
			}
			else if (this.AlignTop)
			{
				context.Text(this.Text, this.LabelFont, label, new RectangleF(left, b.Top, text.Width, this.LineFactor * EngineFonts.SizePx(this.LabelFont)), false, this.LineFactor);
			}
			else
			{
				context.Text(this.Text, this.LabelFont, label, text, false, this.LineFactor);
			}
		}

		// The box's back, border and tick and the label's colour: the record's where it draws the box in this state, else its page's
		private (Token Back, Token Border, Token Tick, Token Label) Tokens(bool disabled)
		{
			(Token back, Token border, Token tick, Token label) = this.PageTokens(disabled);
			if (this.DrawnLook is var drawn && drawn.HasValue && drawn.Value.Checked == this._checked && drawn.Value.Disabled == disabled)
			{
				return (drawn.Value.Back ?? back, drawn.Value.Border ?? border, drawn.Value.Tick ?? tick, label);
			}

			if (disabled && this.DisabledLook is var greyed && greyed.HasValue && greyed.Value.Checked == this._checked)
			{
				return (greyed.Value.Back ?? back, greyed.Value.Border ?? border, greyed.Value.Tick ?? tick, greyed.Value.Label ?? label);
			}

			return (back, border, tick, label);
		}

		// The box's back, border and tick and the label's colour, as the style's page draws them ticked or not, disabled or not
		private (Token Back, Token Border, Token Tick, Token Label) PageTokens(bool disabled)
		{
			if (this.Cell != null)
			{
				(Token back, Token border, Token tick) = this.Cell.Check(this._checked, disabled);
				return (back, border, tick, Token.Text);
			}

			if (this.Style == CheckBoxStyle.Glyph)
			{
				if (disabled)
				{
					// 01 183-185 and 384-386
					return this._checked
						? (Token.CheckDisabledOnBack, Token.CheckDisabledOnBorder, Token.CheckDisabledOnTick, Token.CheckDisabledText)
						: (Token.CheckDisabledBack, Token.CheckDisabledBorder, Token.CheckDisabledOnTick, Token.CheckDisabledText);
				}

				return this._checked
					? (Token.CheckOnBack, Token.CheckOnBorder, Token.CheckTick, Token.Text)
					: (Token.CheckBack, Token.CheckBorder, Token.CheckTick, Token.Text);
			}

			// A disabled box cleared: 00 E6.2's (00:6542,:6563; 03's light rule 641-642 gives the same light look); ticked, v10's greyed accent
			// with the dark tick (all-pages-ticked-greyed-check-box.html 118, light 233), .cb and .cb.sm alike
			if (disabled)
			{
				return this._checked
					? (Token.FilledCheckDisabledOnBack, Token.FilledCheckDisabledOnBorder, Token.FilledCheckTick, Token.FilledCheckDisabledText)
					: (Token.FilledCheckDisabledBack, Token.FilledCheckDisabledBorder, Token.FilledCheckTick, Token.FilledCheckDisabledText);
			}

			return this._checked
				? (Token.FilledCheckOn, Token.FilledCheckOn, Token.FilledCheckTick, Token.Text)
				: (Token.CheckBack, Token.FilledCheckBorder, Token.FilledCheckTick, Token.Text);
		}
	}

	/// <summary>
	/// A chip (02 532-541: 22 high, 8 px side padding, radius 5, a 1 px border, the small font): a 7 px dot in the chip's own colour, 5 px
	/// before its text; on, it takes the accent's colours. A click, Space or Enter turns it on or off. Its focus and disabled looks are empty
	/// slots
	/// </summary>
	public class ChipElement : Element
	{
		public const float Height = 22f;
		public const float Padding = 8f;
		public const float Dot = 7f;
		public const float DotGap = 5f;
		public const float ChipRadius = 5f;
		public const float BorderWidth = 1f;

		private bool _on;
		private Color _dotColor;

		public ChipElement(string name, string text, Color dot)
			: base(name)
		{
			this.Text = text;
			this.DotColor = dot;
		}

		/// <summary>Raised when the chip is turned on or off.</summary>
		public event EventHandler Toggled;

		public override ElementKind Kind => ElementKind.Chip;

		/// <summary>The dot's colour: the chip's own (user data, as a colour tile's).</summary>
		public Color DotColor
		{
			get => this._dotColor;
			set
			{
				if (this._dotColor != value)
				{
					this._dotColor = value;
					this.Invalidate();
				}
			}
		}

		/// <summary>
		/// The dot's opacity while the chip is disabled, in the dark and the light theme, where the record draws one (02's .chip.dis .cd: 0.35),
		/// or null: drawn opaque (PageFromData.TakePartOpacity)
		/// </summary>
		public (float Dark, float Light)? DisabledDotOpacity { get; set; }

		/// <summary>
		/// The fill, border and text its record draws it in while disabled, on or off as drawn (02's .chip.dis: PageFromData.TakeDisabledLook),
		/// each over the chip's look in that state where the record names it; null where the record draws it never disabled
		/// </summary>
		public (bool On, Token? Fill, Token? Border, Token? Text)? DisabledLook { get; set; }

		public bool On
		{
			get => this._on;
			set
			{
				if (this._on == value)
				{
					return;
				}

				this._on = value;
				this.Invalidate();
				this.Toggled?.Invoke(this, EventArgs.Empty);
			}
		}

		public override bool Focusable => true;

		// 00 3009: the outer ring round the chip (.chip.foc-out)
		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.Bounds, ChipRadius);

		public override AccessibleRole Role => AccessibleRole.CheckButton;

		protected override ElementStates OwnStates => this._on ? ElementStates.Checked : ElementStates.None;

		/// <summary>The chip's width for its text in a language, in logical px.</summary>
		public static float WidthFor(string text, string language)
		{
			return (2f * (BorderWidth + Padding)) + Dot + DotGap + EngineFonts.TextWidth(text, FontRole.Small, language);
		}

		public override void Click(PointF point)
		{
			this.Activate();
		}

		public override void Activate()
		{
			if (this.IsLive)
			{
				this.On = !this._on;
			}
		}

		public override void Paint(PaintContext context)
		{
			RectangleF b = this.Bounds;
			(Ink back, Ink border, Ink text) = this._on
				? (Token.ChipOnBack, Token.ChipOnBorder, Token.ChipOnText)
				: (Token.ChipBack, Token.ChipBorder, Token.ChipText);
			(back, border, text) = Palette.Resolve(ElementKind.Chip, this._on ? "On" : "Off", this.State, back, border, text);
			if (!this.IsLive && this.DisabledLook is var greyed && greyed.HasValue && greyed.Value.On == this._on)
			{
				back = greyed.Value.Fill ?? back;
				border = greyed.Value.Border ?? border;
				text = greyed.Value.Text ?? text;
			}

			context.Box(b, ChipRadius, back, border);
			RectangleF dot = new RectangleF(b.Left + BorderWidth + Padding, b.Top + ((b.Height - Dot) / 2f), Dot, Dot);
			Rectangle device = context.Device(dot);
			float opacity = !this.IsLive && this.DisabledDotOpacity is (float dark, float light) ? (context.Palette.Theme == Theme.Light ? light : dark) : 1f;
			context.FillRoundedDevice(device, device.Width / 2, Palette.WithOpacity(this.DotColor, opacity));
			if (this.LayoutLines != null)
			{
				LayoutText.Draw(context, this.LayoutLines, text);
				return;
			}

			float left = dot.Right + DotGap;
			context.Text(this.Text, FontRole.Small, text, new RectangleF(left, b.Top, Math.Max(0f, b.Right - BorderWidth - Padding - left), b.Height));
		}
	}
}
