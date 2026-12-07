using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Windowless
{
	/// <summary>The font picker's texts (the caller's, in the current language).</summary>
	public sealed class FontPickerTexts
	{
		public string Title { get; init; } = "Overlay font";

		public string Font { get; init; } = "Font";

		public string Style { get; init; } = "Style";

		public string Size { get; init; } = "Size (pt)";

		/// <summary>Regular, Bold, Italic and Bold Italic, in that order.</summary>
		public IReadOnlyList<string> Styles { get; init; } = new[] { "Regular", "Bold", "Italic", "Bold Italic" };

		/// <summary>The preview's sample line (the overlay's text).</summary>
		public string Sample { get; init; } = "Valkyrie Prime — Jita";

		/// <summary>The preview's description: {0} the font, {1} the size, {2} the style.</summary>
		public string Description { get; init; } = FontPickerTexts.EnglishDescription;

		/// <summary>The English description, used when a translation's placeholders are broken.</summary>
		internal const string EnglishDescription = "{0}, {1} pt {2}";

		public string Reset { get; init; } = "Reset to default";

		public string Ok { get; init; } = "OK";

		public string Cancel { get; init; } = "Cancel";
	}

	/// <summary>
	/// The font picker window's body (00-shared-states-and-pickers.html section 7, drawn at 4196-4262, light 4267-4333, CSS 909-932 and
	/// 1250-1256): three columns 8 px apart, Font (214), Style (110) and Size (the rest, 78), each its bold 10.67 px label, 4 px, its box (a text
	/// box; for the size a number box) and 4 px below its list (146 high, radius 6: rows 22 high with 7 px padding and a 1 px line, the chosen one
	/// filled, bold, with a 2 px accent bar inside its left edge; past its height the 12 px scroll bar); 8 px below, the preview strip (35.8 high,
	/// radius 6, 10 x 12 px padding): the sample in the chosen font, orange with a 1 px black outline, and the description at its right
	/// </summary>
	public sealed class FontPickerBody : CustomBodyElement
	{
		public const float BodyWidth = 418f;
		public const float BodyHeight = 232.07f;
		public const float Gap = 8f;
		public const float InnerGap = 4f;
		public const float FontColumn = 214f;
		public const float StyleColumn = 110f;
		public const float LabelHeight = 12.27f;
		public const float ListHeight = 146f;
		public const float PreviewHeight = 35.8f;
		public const float PreviewPadX = 12f;
		public const float ItemHeight = 22f;

		private readonly LabelElement[] _labels;
		private readonly TextFieldElement _fontBox;
		private readonly TextFieldElement _styleBox;
		private readonly NumberBoxElement _sizeBox;
		private readonly ItemListElement _fonts;
		private readonly ItemListElement _styles;
		private readonly ItemListElement _sizes;
		private readonly PreviewElement _preview;
		private readonly FontPickerTexts _texts;
		private readonly (string Family, FontStyle Style, int Size) _default;
		private bool _updating;

		public FontPickerBody(IReadOnlyList<string> families, IReadOnlyList<int> sizes, (string Family, FontStyle Style, int Size) current, (string Family, FontStyle Style, int Size) defaults, FontPickerTexts texts)
			: base("FontPicker")
		{
			this._texts = texts;
			this._default = defaults;
			this._labels = new[] { texts.Font, texts.Style, texts.Size }.Select((t, i) => this.Add(new LabelElement("Label" + i, t, FontRole.SmallBold, Token.FontLabel))).ToArray();
			this._fontBox = this.Add(new TextFieldElement("FontBox", string.Empty, string.Empty) { ScreenReaderName = texts.Font });
			this._styleBox = this.Add(new TextFieldElement("StyleBox", string.Empty, string.Empty) { ScreenReaderName = texts.Style });
			this._sizeBox = this.Add(new NumberBoxElement("SizeBox") { Minimum = 1, Maximum = 72, ScreenReaderName = texts.Size });
			this._fonts = this.Add(new ItemListElement("Fonts", families.Select(f => (f, FontStyle.Regular)).ToList()));
			this._styles = this.Add(new ItemListElement("Styles", texts.Styles.Select((s, i) => (s, FontPickerBody.StyleAt(i))).ToList()));
			this._sizes = this.Add(new ItemListElement("Sizes", sizes.Select(s => (s.ToString(CultureInfo.InvariantCulture), FontStyle.Regular)).ToList()));
			this._preview = this.Add(new PreviewElement(this));
			this._fonts.SelectionChanged += (sender, e) => this.ListChose();
			this._styles.SelectionChanged += (sender, e) => this.ListChose();
			this._sizes.SelectionChanged += (sender, e) => this.ListChose();
			this._fontBox.ValueChanged += (sender, e) => this.Typed(this._fontBox, this._fonts);
			this._styleBox.ValueChanged += (sender, e) => this.Typed(this._styleBox, this._styles);
			this._sizeBox.ValueChanged += (sender, e) => this.SizeTyped();
			this.Choose(current);
		}

		/// <summary>Raised when the chosen font changes.</summary>
		public event EventHandler ValueChanged;

		/// <summary>The chosen font: its family, its style and its size in points.</summary>
		public (string Family, FontStyle Style, int Size) Chosen { get; private set; }

		internal ItemListElement Fonts => this._fonts;

		internal ItemListElement Styles => this._styles;

		internal ItemListElement Sizes => this._sizes;

		internal TextFieldElement FontBox => this._fontBox;

		internal NumberBoxElement SizeBox => this._sizeBox;

		internal PreviewElement Preview => this._preview;

		/// <summary>The preview's description of the chosen font ("Microsoft Sans Serif, 9 pt Bold").</summary>
		public string Description => LocalizationExtensions.Format(this._texts.Description, FontPickerTexts.EnglishDescription, this.Chosen.Family, this.Chosen.Size, this._texts.Styles[FontPickerBody.IndexOf(this.Chosen.Style)]);

		public string Sample => this._texts.Sample;

		private static FontStyle StyleAt(int index) => index switch { 1 => FontStyle.Bold, 2 => FontStyle.Italic, 3 => FontStyle.Bold | FontStyle.Italic, _ => FontStyle.Regular };

		private static int IndexOf(FontStyle style) => (style & (FontStyle.Bold | FontStyle.Italic)) switch { FontStyle.Bold => 1, FontStyle.Italic => 2, FontStyle.Bold | FontStyle.Italic => 3, _ => 0 };

		public override void LayoutParts()
		{
			RectangleF b = this.Bounds;
			float[] lefts = { b.Left, b.Left + FontColumn + Gap, b.Left + FontColumn + Gap + StyleColumn + Gap };
			float[] widths = { FontColumn, StyleColumn, b.Right - lefts[2] };
			Element[] boxes = { this._fontBox, this._styleBox, this._sizeBox };
			ItemListElement[] lists = { this._fonts, this._styles, this._sizes };
			for (int i = 0; i < 3; i++)
			{
				this._labels[i].Bounds = new RectangleF(lefts[i], b.Top, widths[i], LabelHeight);
				boxes[i].Bounds = new RectangleF(lefts[i], b.Top + LabelHeight + InnerGap, widths[i], TextFieldElement.Height);
				lists[i].Bounds = new RectangleF(lefts[i], b.Top + LabelHeight + InnerGap + TextFieldElement.Height + InnerGap, widths[i], ListHeight);
			}

			this._preview.Bounds = new RectangleF(b.Left, b.Bottom - PreviewHeight, b.Width, PreviewHeight);
		}

		/// <summary>"Reset to default": the caller's default font.</summary>
		public void Reset()
		{
			this.Choose(this._default);
		}

		/// <summary>A font chosen whole: the three lists, boxes and the preview follow it.</summary>
		public void Choose((string Family, FontStyle Style, int Size) font)
		{
			this.Chosen = font;
			this._updating = true;
			this._fonts.SelectedIndex = this._fonts.IndexOfText(font.Family);
			this._styles.SelectedIndex = FontPickerBody.IndexOf(font.Style);
			this._sizes.SelectedIndex = this._sizes.IndexOfText(font.Size.ToString(CultureInfo.InvariantCulture));
			// The box being typed in keeps what is typed and its caret (R-24: it was rewritten at the first match)
			if (!ReferenceEquals(this._typing, this._fontBox))
			{
				this._fontBox.Box.Text = font.Family;
			}

			if (!ReferenceEquals(this._typing, this._styleBox))
			{
				this._styleBox.Box.Text = this._texts.Styles[FontPickerBody.IndexOf(font.Style)];
			}

			if (!ReferenceEquals(this._typing, this._sizeBox))
			{
				this._sizeBox.Number = font.Size;
			}

			this._updating = false;
			this.Canvas?.Invalidate();
			this.ValueChanged?.Invoke(this, EventArgs.Empty);
		}

		private void ListChose()
		{
			if (this._updating)
			{
				return;
			}

			string family = this._fonts.SelectedIndex >= 0 ? this._fonts.TextAt(this._fonts.SelectedIndex) : this.Chosen.Family;
			FontStyle style = this._styles.SelectedIndex >= 0 ? FontPickerBody.StyleAt(this._styles.SelectedIndex) : this.Chosen.Style;
			int size = this._sizes.SelectedIndex >= 0 ? int.Parse(this._sizes.TextAt(this._sizes.SelectedIndex), CultureInfo.InvariantCulture) : this.Chosen.Size;
			this.Choose((family, style, size));
		}

		// A box typed in: the first row its text begins (ignoring case) is chosen
		private void Typed(TextFieldElement box, ItemListElement list)
		{
			if (this._updating || box.Value.Length == 0)
			{
				return;
			}

			int index = list.IndexStartingWith(box.Value);
			if (index >= 0 && index != list.SelectedIndex)
			{
				this._typing = box;
				list.SelectedIndex = index;
				this._typing = null;
			}
		}

		// The size as it is typed (its text, not its committed number): a size once it is a whole number in the box's bounds
		private void SizeTyped()
		{
			if (this._updating || !int.TryParse(this._sizeBox.TextValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int size)
				|| size < this._sizeBox.Minimum || size > this._sizeBox.Maximum)
			{
				return;
			}

			this._typing = this._sizeBox;
			this.Choose((this.Chosen.Family, this.Chosen.Style, size));
			this._typing = null;
		}

		// The box typed in while the font it gives is shown (Choose leaves its text alone)
		private TextFieldElement _typing;

		/// <summary>A column's list (.fp-list-wrap): its frame, its rows (.fp-item) and the scroll bar.</summary>
		internal sealed class ItemListElement : ListBoxElement
		{
			public const float Radius = 6f;

			private readonly List<(string Text, FontStyle Style)> _items;

			public ItemListElement(string name, List<(string Text, FontStyle Style)> items)
				: base(name, ItemHeight)
			{
				this._items = items;
				for (int i = 0; i < items.Count; i++)
				{
					this.AddRow(new ItemRowElement(name + "Item" + i, items[i].Text, items[i].Style) { Last = i == items.Count - 1 });
				}
			}

			public string TextAt(int index) => this._items[index].Text;

			public int IndexOfText(string text) => this._items.FindIndex(i => string.Equals(i.Text, text, StringComparison.OrdinalIgnoreCase));

			public int IndexStartingWith(string text) => this._items.FindIndex(i => i.Text.StartsWith(text, StringComparison.OrdinalIgnoreCase));

			public override void Paint(PaintContext context)
			{
				context.Box(this.Bounds, Radius, Token.FontListBack, Token.FontListBorder);
				this.PaintScrollBar(context);
			}
		}

		/// <summary>One row of a column's list (.fp-item, .fp-item.sel), its text in its own style (the Style column's rows).</summary>
		internal sealed class ItemRowElement : ListRowElement
		{
			public const float Padding = 7f;
			public const float Bar = 2f;

			private readonly FontStyle _style;

			/// <summary>The list's last row: no line under it (00 4215, 4229, 4245: border-bottom: none).</summary>
			public bool Last { get; init; }

			public ItemRowElement(string name, string text, FontStyle style)
				: base(name, text)
			{
				this.Text = text;
				this._style = style;
			}

			public override void Paint(PaintContext context)
			{
				bool selected = this.Selected;
				RectangleF b = this.Bounds;
				Rectangle device = context.Device(b);
				if (selected)
				{
					context.FillDevice(device, Token.FontItemSelectedBack);
					context.FillRect(new RectangleF(b.Left, b.Top, Bar, b.Height), Token.Accent);
				}

				// Each row's 1 px line, but the last row's
				if (!this.Last)
				{
					context.HorizontalHairline(device, false, Token.FontItemLine);
				}
				FontStyle style = this._style | (selected ? FontStyle.Bold : FontStyle.Regular);
				Font plain = context.Font(FontRole.Body);
				using (Font font = new Font(plain.FontFamily, plain.Size, style & ~FontStyle.Bold, GraphicsUnit.Pixel))
				{
					// Bold is the regular face drawn twice 1 px apart (README section 9: the browser's synthetic bold)
					float line = context.LineBox(FontRole.Body, 1.15f);
					float top = device.Top + ((device.Height - line) / 2f);
					float x = context.Px(b.Left + Padding);
					Color color = context.Palette[selected ? Token.FontItemSelectedText : Token.FontItemText];
					float width = (b.Width - (2f * Padding)) * context.Scale;
					MockupText.DrawLine(context.Graphics, this.Text, font, color, x, top, line, width);
					if ((style & FontStyle.Bold) != 0)
					{
						MockupText.DrawLine(context.Graphics, this.Text, font, color, x + context.Px(1f), top, line, width);
					}
				}
			}
		}

		/// <summary>The preview strip (.fp-prev-box): the sample in the chosen font, orange with a 1 px black outline; the description at the right.</summary>
		internal sealed class PreviewElement : Element
		{
			public const float Radius = 6f;

			private readonly FontPickerBody _picker;

			public PreviewElement(FontPickerBody picker)
				: base("Preview")
			{
				this._picker = picker;
			}

			public override ElementKind Kind => ElementKind.Box;

			public override string Value => this._picker.Description;

			public override void Paint(PaintContext context)
			{
				context.Box(this.Bounds, Radius, Token.FontPreviewBack, Token.FontPreviewBorder);
				RectangleF b = this.Bounds;
				(string family, FontStyle style, int size) = this._picker.Chosen;
				float px = size * 96f / 72f * context.Scale;
				string description = this._picker.Description;
				float width = MockupText.Width(description, context.Font(FontRole.Pill)) / context.Scale;
				RectangleF descriptionBox = new RectangleF(b.Right - 1f - PreviewPadX - width, b.Top, width, b.Height);
				// The sample stays in the strip, before the description (a large size ran over it and out of the strip)
				GraphicsState clip = context.Graphics.Save();
				context.Graphics.SetClip(context.Device(RectangleF.FromLTRB(b.Left + 1f, b.Top + 1f, descriptionBox.Left - PreviewPadX, b.Bottom - 1f)), CombineMode.Intersect);
				using (Font font = FontPickerBody.TryFont(family, px, style))
				{
					float line = 1.15f * px;
					float top = context.Device(b).Top + ((context.Device(b).Height - line) / 2f);
					float x = context.Px(b.Left + 1f + PreviewPadX);
					Color outline = context.Palette[Token.FontPreviewOutline];
					foreach ((int dx, int dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
					{
						MockupText.DrawLine(context.Graphics, this._picker.Sample, font, outline, x + context.Px(dx), top + context.Px(dy), line);
					}

					MockupText.DrawLine(context.Graphics, this._picker.Sample, font, context.Palette[Token.FontPreviewText], x, top, line);
				}

				context.Graphics.Restore(clip);
				context.Text(description, FontRole.Pill, Token.FontPreviewSub, descriptionBox);
			}
		}

		// The chosen family at a size and style (a style the family lacks: its first face of regular, bold, italic, bold italic; a family with
		// none of them, a symbol font, draws in the body font's); a family Windows doesn't have (a picker opened on a removed font) draws in
		// the body font's
		internal static Font TryFont(string family, float px, FontStyle style)
		{
			string name = family;
			FontFamily found;
			try
			{
				found = new FontFamily(name);
			}
			catch (ArgumentException)
			{
				// Microsoft's note on FontFamily(string): ArgumentException when the family is not installed; the body font stands in
				name = EngineFonts.Family;
				found = new FontFamily(name);
			}

			using (found)
			{
				foreach (FontStyle face in new[] { style, FontStyle.Regular, FontStyle.Bold, FontStyle.Italic, FontStyle.Bold | FontStyle.Italic })
				{
					if (found.IsStyleAvailable(face))
					{
						return new Font(name, Math.Max(1f, px), face, GraphicsUnit.Pixel);
					}
				}
			}

			return new Font(EngineFonts.Family, Math.Max(1f, px), FontStyle.Regular, GraphicsUnit.Pixel);
		}
	}

	/// <summary>The font picker window: 06's dialog 440 wide with the font icon and the picker's body; "Reset to default" at the footer's left (00 section 7).</summary>
	public static class FontPicker
	{
		public const float Width = 440f;
		public const float ButtonMinWidth = 72f;

		/// <summary>The picker on a font, with the families and sizes to list and the default "Reset to default" chooses; OK's answer takes body.Chosen.</summary>
		public static DialogWindow BuildFontPicker(IReadOnlyList<string> families, IReadOnlyList<int> sizes, (string Family, FontStyle Style, int Size) current, (string Family, FontStyle Style, int Size) defaults, FontPickerTexts texts, out FontPickerBody body)
		{
			DialogWindow dialog = new DialogWindow(texts.Title, DialogKind.Message, IconName.Font);
			FontPickerBody picker = dialog.SetCustomBody(new FontPickerBody(families, sizes, current, defaults, texts), new SizeF(FontPickerBody.BodyWidth, FontPickerBody.BodyHeight), Width, ButtonMinWidth);
			ButtonElement reset = dialog.AddFooterLeftButton("Reset", texts.Reset);
			reset.Clicked += (sender, e) => picker.Reset();
			dialog.AddButton("Ok", texts.Ok, DialogResult.OK);
			dialog.AddButton("Cancel", texts.Cancel, DialogResult.Cancel, true);
			dialog.LayoutDialog();
			body = picker;
			return dialog;
		}
	}
}
