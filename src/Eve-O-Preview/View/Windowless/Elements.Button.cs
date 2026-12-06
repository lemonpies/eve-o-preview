using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>A button's look (tokens.md "button", "button primary", "button danger"; Bare: the title bar's search, minimize and close, a dialog's close x).</summary>
	public enum ButtonStyle
	{
		Normal,
		Primary,
		Danger,
		Bare,
	}

	/// <summary>
	/// A drawn button (tokens.md: 24 high with 9 px side padding and the body font, small 22 high with 8 px and the small font, radius 5; a
	/// width of its text plus padding, README section 2). Disabled it is drawn in the disabled colours, does nothing when clicked and is no
	/// Tab stop (README section 6). Its hover, pressed and focus looks are the empty slots (StateSlot)
	/// </summary>
	public class ButtonElement : Element
	{
		public const float NormalHeight = 24f;
		public const float NormalPadding = 9f;
		public const float SmallHeight = 22f;
		public const float SmallPadding = 8f;
		public const float ButtonRadius = 5f;
		public const float BorderWidth = 1f;
		public const float IconSize = 11f;
		public const float IconGap = 4f;
		// The title bar's buttons and a dialog's close x (05-profiles.geometry.txt tb-btn, wb and ms-x: radius 4)
		public const float BareRadius = 4f;

		public ButtonElement(string name, string text, ButtonStyle style = ButtonStyle.Normal)
			: base(name)
		{
			this.Text = text;
			this.Style = style;
		}

		/// <summary>Raised by a click, Space or Enter on the live button (and a screen reader's default action).</summary>
		public event EventHandler Clicked;

		public override ElementKind Kind => ElementKind.Button;

		public ButtonStyle Style { get; set; }

		/// <summary>The small button (22 high, the small font).</summary>
		public bool Small { get; set; }

		/// <summary>An icon before the text (Delete's trash), or alone (a bare button's).</summary>
		public IconName? Icon { get; set; }

		/// <summary>A bare button's icon square in logical px (the glyph's own size: 6 for the "×" and "−", 12 for an icon).</summary>
		public float BareIconSize { get; set; } = 12f;

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.PushButton;

		// 00 draws the focus of a text button (normal and primary): the title bar's buttons, a dialog's x and an icon-only button are empty slots
		internal override (RectangleF Bounds, float Radius)? FocusTarget =>
			this.Style == ButtonStyle.Bare || string.IsNullOrEmpty(this.Text) ? null : (this.Bounds, ButtonRadius);

		private FontRole FontRole => this.Small ? FontRole.Small : FontRole.Body;

		/// <summary>The button's width for its text in a language: the text and icon, the side padding and the border (min: a primary dialog button's 74).</summary>
		public float WidthFor(string language, float min = 0f)
		{
			float content = EngineFonts.TextWidth(this.Text, this.FontRole, language);
			if (this.Icon.HasValue)
			{
				content += IconSize + (string.IsNullOrEmpty(this.Text) ? 0f : IconGap);
			}

			// The CSS box: the text, the side padding and the 1 px border on each side
			return Math.Max(min, content + (2f * ((this.Small ? SmallPadding : NormalPadding) + BorderWidth)));
		}

		public override void Click(PointF point)
		{
			this.Activate();
		}

		public override void Activate()
		{
			if (this.IsLive)
			{
				this.Clicked?.Invoke(this, EventArgs.Empty);
			}
		}

		public override void Paint(PaintContext context)
		{
			ElementStates states = this.State;
			bool disabled = (states & ElementStates.Disabled) != 0;
			(Token fill, Token border, Token text) = this.Style switch
			{
				ButtonStyle.Primary => (Token.PrimaryBack, Token.PrimaryBorder, Token.PrimaryText),
				ButtonStyle.Danger => (Token.DangerBack, Token.DangerBorder, Token.DangerText),
				// No fill or border at rest: only the glyph's token is drawn
				ButtonStyle.Bare => (Token.TitleButtonGlyph, Token.TitleButtonGlyph, Token.TitleButtonGlyph),
				_ => (Token.ButtonBack, Token.ButtonBorder, Token.ButtonText),
			};
			if (disabled && this.Style != ButtonStyle.Bare)
			{
				(fill, border, text) = (Token.DisabledBack, Token.DisabledBorder, Token.DisabledText);
			}

			(fill, border, text) = Palette.Resolve(ElementKind.Button, states, fill, border, text);
			if (this.Style == ButtonStyle.Bare)
			{
				// Transparent at rest (the mock-up's tb-btn, wb, ms-x): only a state slot's look fills it
				StateLook hover = (states & ElementStates.Hovered) != 0 ? Palette.Look(ElementKind.Button, StateSlot.Hover) : null;
				if (hover?.Fill != null)
				{
					context.Box(this.Bounds, BareRadius, fill, hover.Border);
				}

				if (this.Icon.HasValue)
				{
					float size = this.BareIconSize;
					float height = this.Icon.Value == IconName.Cross ? IconRegistry.CrossHeight * size / IconRegistry.CrossWidth
						: this.Icon.Value == IconName.Minimize ? size / IconRegistry.CrossWidth
						: size;
					RectangleF square = new RectangleF(this.Bounds.Left + ((this.Bounds.Width - size) / 2f), this.Bounds.Top + ((this.Bounds.Height - height) / 2f), size, height);
					context.Icon(this.Icon.Value, square, text);
				}

				return;
			}

			context.Box(this.Bounds, ButtonRadius, fill, border);
			if (this.LayoutLines != null)
			{
				if (this.Icon.HasValue && this.TryPlace("svg", out RectangleF place))
				{
					context.Icon(this.Icon.Value, place, text);
				}

				LayoutText.Draw(context, this.LayoutLines, text);
				return;
			}

			float iconWidth = this.Icon.HasValue ? IconSize + (string.IsNullOrEmpty(this.Text) ? 0f : IconGap) : 0f;
			float textWidth = MockupText.Width(this.Text, context.Font(this.FontRole)) / context.Scale;
			float left = this.Bounds.Left + ((this.Bounds.Width - iconWidth - textWidth) / 2f);
			if (this.Icon.HasValue)
			{
				context.Icon(this.Icon.Value, new RectangleF(left, this.Bounds.Top + ((this.Bounds.Height - IconSize) / 2f), IconSize, IconSize), text);
			}

			context.Text(this.Text, this.FontRole, text, new RectangleF(left + iconWidth, this.Bounds.Top, textWidth, this.Bounds.Height));
		}
	}
}
