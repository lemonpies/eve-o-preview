using System;
using System.Collections.Generic;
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
	/// Tab stop (README section 6). Its hover, pressed and focus looks are 00-shared's (Palette.States.cs, by Variant)
	/// </summary>
	public class ButtonElement : Element, IPopupOwner
	{
		public const float NormalHeight = 24f;
		public const float NormalPadding = 9f;
		public const float SmallHeight = 22f;
		public const float SmallPadding = 8f;
		public const float ButtonRadius = 5f;
		public const float BorderWidth = 1f;
		public const float IconSize = 11f;
		public const float IconGap = 4f;
		// The title bar's buttons and a dialog's close x (06-profiles.geometry.txt tb-btn, wb and ms-x: radius 4)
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

		/// <summary>
		/// The look the button's record draws it in (PageFromData.RecordedLookOf; made the bare, the Normal and the Danger look one), or null. A Bare
		/// button: its look whatever its state but hover and press (01's and 03's .gear-btn: a chip with its 1 px border at radius 4; .rm: its
		/// row's fill and the row's line under it; 07's); null, transparent at rest (the title bar's buttons, whose records name no colours).,.
		/// A Normal button: its look at rest where its colours are its own, not the generic button's (04's .btn.ico-xs, .ico-add and .ico-rem:
		/// E1), its fill, border, glyph or text ink and radius, hover, pressed and disabled keeping their state looks over it; null, the fixed
		/// look (ButtonBack, ButtonBorder, ButtonText at ButtonRadius)
		/// </summary>
		public ButtonLook RecordedLook { get; set; }

		/// <summary>
		/// Where the browser draws the "▼" of an icon-only button that writes it as a text glyph (a .btn.mv), from the button's top left,
		/// as its record measures it (IconGlyphData), or null: the arrow stands in that box as a drop-down's arrow stands in its "▼"'s box
		/// </summary>
		public RectangleF? ArrowPlace { get; set; }

		/// <summary>
		/// The radius a Primary or Danger button's record draws it at where that is not ButtonRadius (03's More settings .btn.ico-xs.pri at 4),
		/// or null: such a button keeps its style's colours, which take no recorded look, and only rounds as drawn
		/// </summary>
		public float? DrawnRadius { get; set; }

		/// <summary>
		/// The radius the button paints at: its recorded look's, else a Primary or Danger button's drawn one, else a bare button's BareRadius or
		/// any other's ButtonRadius
		/// </summary>
		public float PaintRadius => this.RecordedLook?.Radius ?? this.DrawnRadius ?? (this.Style == ButtonStyle.Bare ? BareRadius : ButtonRadius);

		/// <summary>A glyph of the glyph rule in place of a text (00's small "▲" button), centred, at its CSS size and weight; or null.</summary>
		public string Glyph { get; set; }

		public float GlyphPx { get; set; }

		public bool GlyphBold { get; set; }

		/// <summary>
		/// The fill, border and text the record draws the button in while it is disabled (each page names its own: 03's and 06's
		/// CharactersMsFootBtnSm*, 05's and 07's SetupMvPairBtnIcoXs*), each over the engine's disabled look; null where the record names none
		/// </summary>
		public Token? DisabledFill { get; set; }

		public Token? DisabledBorder { get; set; }

		public Token? DisabledInk { get; set; }

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.PushButton;

		protected override bool NamedByContent => true;

		// 00 section 2 draws the outer ring on every button: text buttons (2981), icon-only ones (2985), the title bar's (2989) and a dialog's
		// close x (4579), round the button at its own radius
		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.Bounds, this.Style == ButtonStyle.Bare ? BareRadius : this.PaintRadius);

		/// <summary>The state looks' variant where the style alone doesn't say it (a dialog's close x: "DialogClose"); null: from the style.</summary>
		public string LookVariant { get; set; }

		/// <summary>The variant of Palette.States.cs this button's states take: a bare button with the cross is the window's close (00 2605).</summary>
		internal string Variant => this.LookVariant ?? (this.Style == ButtonStyle.Bare && this.Icon == IconName.Cross ? "WindowClose" : this.Style.ToString());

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

		/// <summary>A click, Space or Enter: raises Clicked; on a menu button it opens the menu, or chooses its highlighted row and closes it.</summary>
		public override void Activate()
		{
			if (!this.IsLive)
			{
				return;
			}

			if (this._menu == null)
			{
				this.Clicked?.Invoke(this, EventArgs.Empty);
				return;
			}

			if (this._popup != null)
			{
				int highlighted = this._popup.Highlighted;
				if (highlighted >= 0)
				{
					this.Choose(highlighted);
				}
				else
				{
					this.Close();
				}

				return;
			}

			this.OpenMenu();
		}

		// --- A button's menu (00 section 3: 06's "Import…" and 07's "Import configuration…"; no arrow is added to the button) ---

		private DropDownItem[] _menu;
		private DropDownPopup _popup;

		/// <summary>Raised when a row of the button's menu is chosen: its index.</summary>
		public event EventHandler<int> MenuChosen;

		/// <summary>The rows of the button's menu (null: a plain button). Set, a click, Space or Enter opens the menu instead of Clicked.</summary>
		public string[] MenuItems
		{
			get => this._menu == null ? null : Array.ConvertAll(this._menu, item => item.Text);
			set
			{
				this.Close();
				this._menu = value == null ? null : Array.ConvertAll(value, text => new DropDownItem(text));
			}
		}

		/// <summary>
		/// The menu's least width in logical px (00: 164 under 06's button, 176 under 07's; 0: the button's own); it grows to its widest row
		/// </summary>
		public float MenuWidth { get; set; }

		/// <summary>The open menu's window (null while closed).</summary>
		public DropDownPopup Popup => this._popup;

		public bool IsOpen => this._popup != null;

		protected override ElementStates OwnStates => this.IsOpen ? ElementStates.Open : ElementStates.None;

		Element IPopupOwner.Anchor => this;

		IReadOnlyList<DropDownItem> IPopupOwner.PopupItems => this._menu ?? Array.Empty<DropDownItem>();

		bool IPopupOwner.IsMenu => true;

		int IPopupOwner.PopupCurrent => -1;

		float IPopupOwner.PopupWidth => Math.Max(Math.Max(this.MenuWidth, this.Bounds.Width), DropDownPopup.MenuNeed(this._menu ?? Array.Empty<DropDownItem>(), this.Canvas?.Language ?? EngineFonts.CurrentLanguage));

		/// <summary>Opens the menu (no row highlighted: the arrow keys start at its first).</summary>
		public void OpenMenu()
		{
			if (this._popup != null || this._menu == null || this._menu.Length == 0)
			{
				return;
			}

			this._popup = new DropDownPopup(this);
			this.Canvas?.PopupOpened(this);
			this._popup.ShowBelow();
			this.Invalidate();
		}

		/// <summary>Closes the menu without choosing.</summary>
		public void Close()
		{
			DropDownPopup popup = this._popup;
			if (popup == null)
			{
				return;
			}

			this._popup = null;
			this.Canvas?.PopupClosed(this);
			popup.Dispose();
			this.Invalidate();
		}

		/// <summary>Chooses a row of the menu and closes it.</summary>
		public void Choose(int index)
		{
			this.Close();
			if (index >= 0 && this._menu != null && index < this._menu.Length)
			{
				this.MenuChosen?.Invoke(this, index);
			}
		}

		public override bool Arrow(Keys key)
		{
			if (this._popup == null)
			{
				return false;
			}

			int count = this._menu.Length;
			int current = this._popup.Highlighted;
			int? next = key switch
			{
				Keys.Up => current < 0 ? count - 1 : Math.Max(0, current - 1),
				Keys.Down => current < 0 ? 0 : Math.Min(count - 1, current + 1),
				Keys.Home => 0,
				Keys.End => count - 1,
				_ => null,
			};
			if (next.HasValue)
			{
				this._popup.Highlighted = next.Value;
			}

			return true;
		}

		public override bool Cancel()
		{
			if (this._popup == null)
			{
				return false;
			}

			this.Close();
			return true;
		}

		public override void FocusChanged(bool focused)
		{
			if (!focused)
			{
				this.Close();
			}
		}

		protected override void Detached()
		{
			this.Close();
		}

		public override void Paint(PaintContext context)
		{
			// With its menu open, the button draws its pressed look (00 3300 .btn.sm.prs, 06's Import… menu)
			ElementStates states = this.IsOpen ? this.State | ElementStates.Pressed : this.State;
			bool disabled = (states & ElementStates.Disabled) != 0;
			(Ink fill, Ink border, Ink text) = this.Style switch
			{
				ButtonStyle.Primary => (Token.PrimaryBack, Token.PrimaryBorder, Token.PrimaryText),
				// A Danger button in its record's own colours at rest (07's card buttons), each the Danger one where the record names none
				ButtonStyle.Danger when this.RecordedLook is ButtonLook danger => (danger.Fill ?? Token.DangerBack, danger.Border ?? Token.DangerBorder, danger.Ink ?? Token.DangerText),
				ButtonStyle.Danger => (Token.DangerBack, Token.DangerBorder, Token.DangerText),
				// No fill or border at rest: only the glyph's token is drawn
				ButtonStyle.Bare => (Token.TitleButtonGlyph, Token.TitleButtonGlyph, Token.TitleButtonGlyph),
				// A Normal button in its record's own colours at rest (E1), each the generic one where the record names none
				_ when this.RecordedLook is ButtonLook mine => (mine.Fill ?? Token.ButtonBack, mine.Border ?? Token.ButtonBorder, mine.Ink ?? Token.ButtonText),
				_ => (Token.ButtonBack, Token.ButtonBorder, Token.ButtonText),
			};
			if (disabled && this.Style != ButtonStyle.Bare)
			{
				(fill, border, text) = (Token.DisabledBack, Token.DisabledBorder, Token.DisabledText);
			}

			Ink rest = fill;
			(fill, border, text) = Palette.Resolve(ElementKind.Button, this.Variant, states, fill, border, text);
			if (disabled && this.Style != ButtonStyle.Bare)
			{
				fill = this.DisabledFill.HasValue ? this.DisabledFill.Value : fill;
				border = this.DisabledBorder.HasValue ? this.DisabledBorder.Value : border;
				text = this.DisabledInk.HasValue ? this.DisabledInk.Value : text;
			}
			if (this.Style == ButtonStyle.Bare)
			{
				ButtonLook own = this.RecordedLook;
				bool pointed = (states & (ElementStates.Hovered | ElementStates.Pressed)) != 0;
				if (own != null)
				{
					// The recorded look, a hover's or a press's fill over its own (a disabled one keeps the look its record draws)
					context.Box(this.Bounds, own.Radius, pointed && fill != rest ? fill : own.Fill.HasValue ? own.Fill.Value : (Ink?)null, own.Border.HasValue ? own.Border.Value : (Ink?)null);
					BoxElement.PaintSides(context, this.Bounds, own.Sides, false, own.Radius);
					text = !pointed && own.Ink.HasValue ? own.Ink.Value : text;
				}
				else if (fill != rest)
				{
					// Transparent at rest (the mock-up's tb-btn, wb, ms-x): only a state's look fills it (hover and pressed, 00 2605-2606, 4577-4578)
					context.Box(this.Bounds, BareRadius, fill, null);
				}

				if (disabled && this.DisabledInk.HasValue)
				{
					text = this.DisabledInk.Value;
				}

				if (this.Icon.HasValue)
				{
					float size = this.BareIconSize;
					float height = this.Icon.Value == IconName.Cross ? IconRegistry.CrossHeight * size / IconRegistry.CrossWidth
						: this.Icon.Value == IconName.Minimize ? size / IconRegistry.CrossWidth
						: size;
					RectangleF square = new RectangleF(this.Bounds.Left + ((this.Bounds.Width - size) / 2f), this.Bounds.Top + ((this.Bounds.Height - height) / 2f), size, height);
					// A drawn glyph in a button drawn in its record's look (03's place table's "×" cell, 02's picked file's) stands as the label the
					// record draws it on does; the title bars' "−" and "×", which have none, stand in the middle, where Edge's 13 and 14 px ones ink
					if (own != null && IconElement.GlyphBox(this.Icon.Value, this.Bounds) is RectangleF glyph)
					{
						square = glyph;
					}

					// Where the record lays its icon, for a button drawn in its record's look (03's .rm cell, 26 px high, lays its 12 px icon
					// 5.78 px under its top, not centred at 7)
					if (own != null && this.TryPlace("svg", out RectangleF place))
					{
						square = place;
					}

					context.Icon(this.Icon.Value, square, text);
				}

				return;
			}

			context.Box(this.Bounds, this.PaintRadius, fill, border);
			// the "+" of an add button (04's and 07's .btn.ico-add): in the button's middle at every scale
			if (this.Icon == IconName.Plus && string.IsNullOrEmpty(this.Text))
			{
				DrawnPlus.Paint(context, this.Bounds, text);
				return;
			}

			if (this.Glyph != null)
			{
				context.GlyphText(this.Glyph, this.GlyphPx, this.GlyphBold, text, this.Bounds);
				return;
			}

			if (this.LayoutLines != null)
			{
				if (this.Icon.HasValue && this.TryPlace("svg", out RectangleF place))
				{
					context.Icon(this.Icon.Value, place, text);
				}

				LayoutText.Draw(context, this.LayoutLines, text);
				return;
			}

			// An icon-only button drawn in its record's own look (E1 (a)): its icon where the record lays its svg, else a drawn glyph icon
			// (icons.tsv's "−", "×", "▼": 04's .ico-rem, .ico-xs) at its glyph's own size, where its line stands it (GlyphIconBox); a vector icon
			// with no recorded place, and every generic button, as before
			if (this.RecordedLook != null && this.Icon.HasValue && string.IsNullOrEmpty(this.Text))
			{
				RectangleF? own = this.TryPlace("svg", out RectangleF svg) ? svg : this.GlyphIconBox(this.Icon.Value);
				if (own is RectangleF square)
				{
					context.Icon(this.Icon.Value, square, text);
					return;
				}
			}

			// An icon-only button in the generic look whose record lays its icon at another size than IconSize (a lock button, a 12 px svg):
			// its icon where the record lays it (LaidIcon)
			if (this.LaidIcon is RectangleF laid)
			{
				context.Icon(this.Icon.Value, laid, text);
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

		/// <summary>
		/// The place the record lays the icon of an icon-only Normal button in the generic look (no RecordedLook, no glyph, no laid-out text)
		/// when it is not IconSize square, or null: such a button draws its icon there, every other one as before
		/// </summary>
		internal RectangleF? LaidIcon => this.Style != ButtonStyle.Bare && this.RecordedLook == null && this.Glyph == null && this.LayoutLines == null && this.Icon.HasValue
			&& string.IsNullOrEmpty(this.Text) && this.TryPlace("svg", out RectangleF laid)
			&& (Math.Abs(laid.Width - IconSize) > 0.01f || Math.Abs(laid.Height - IconSize) > 0.01f) ? laid : (RectangleF?)null;

		// The size of the glyph an icon-only button draws ("−": 04's .ico-rem, 12 px at line height 1)
		private const float GlyphIconPx = 12f;

		// A drawn glyph icon's ink box in the button, its 12 px line in the middle (DrawnGlyph.Ink); null for a vector icon. A "▼" with a
		// recorded place (ArrowPlace) stands in it as a drop-down's does (DropDownElement.ArrowBox)
		private RectangleF? GlyphIconBox(IconName icon)
		{
			if (icon == IconName.DropArrow && this.ArrowPlace is RectangleF at)
			{
				RectangleF place = new RectangleF(this.Bounds.Left + at.X, this.Bounds.Top + at.Y, at.Width, at.Height);
				return DropDownElement.ArrowBox(place);
			}

			return DrawnGlyph.Ink(icon, GlyphIconPx, DrawnGlyph.LineIn(this.Bounds, GlyphIconPx));
		}
	}

	/// <summary>
	/// A button's recorded look (ButtonElement.RecordedLook, of a Bare, a Normal or a Danger button): its fill, its border all round or its sides (a
	/// Bare button's), its radius and its glyph's or text's ink
	/// </summary>
	public sealed class ButtonLook
	{
		public Token? Fill { get; set; }

		public Token? Border { get; set; }

		public (float Width, Token Ink)?[] Sides { get; set; }

		public float Radius { get; set; }

		public Token? Ink { get; set; }
	}
}
