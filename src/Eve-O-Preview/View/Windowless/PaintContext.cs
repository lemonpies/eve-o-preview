using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;

namespace EveOPreview.View.Windowless
{
	/// <summary>The mock-ups' fonts by use (tokens.md "Font"): their px size at 100 % and their weight.</summary>
	public enum FontRole
	{
		// Body, labels, inputs, normal buttons: 11.67 px
		Body,
		// Window or dialog title, a selected side-menu item, a row's name, an action title: body size, bold
		BodyBold,
		// A card's title: 12.33 px, bold
		CardTitle,
		// A small button, a sub-line, a hint, a meta text, the footer: 10.67 px
		Small,
		// A status pill: 10 px
		Pill,
		// 03's number box value (.num .nv), a search text, a mute label (.st, .mut-lab): 11 px
		Value,
		// 03's accordion title (.acc-title), a dummy preview's label (.dprev-lbl): 12 px, bold
		SectionTitle,
		// A table head, a status table's column head, a bold run in a hint (th, .c-nm, .mk-sub, .map-dst, b): 10.67 px, bold
		SmallBold,
		// A status pill in a list row, a scope pill (.sbadge.row-st, .scope-pill): 9.8 px
		RowPill,
		// A small tag, a drag grip (.prog-tag, .grip): 9.5 px
		Tag,
		// A wizard step's number, a count badge (.wn, .cbadge): 9.5 px, bold
		TagBold,
		// A cycle group's detail line (.gd): 10.33 px
		Detail,
		// A monitor's caption in the placement picture (.mon-cap): 10.3 px
		Caption,
		// A key chip in a tip (.kbd): 10 px, bold
		KeyChip,
		// An info box's heading (.ib-h): 11 px, bold
		ValueBold,
		// A setup section's heading (.s10-h3): 12.67 px, bold
		Heading,
		// The About page's product name (.hero-name): 14.5 px, bold
		Hero,
	}

	/// <summary>
	/// The engine's fonts: each role at its px size times the window's scale, in px (never Windows' automatic scaling, README section 6), in
	/// Microsoft Sans Serif, or Microsoft YaHei for zh-CN (README section 2). Made once per thread and kept
	/// </summary>
	public static class EngineFonts
	{
		public const string Family = "Microsoft Sans Serif";

		[ThreadStatic]
		private static Dictionary<(FontRole, float, bool), Font> _fonts;

		/// <summary>A role's size in px at 100 %.</summary>
		public static float SizePx(FontRole role)
		{
			switch (role)
			{
				case FontRole.CardTitle:
					return 12.33f;
				case FontRole.Small:
					return 10.67f;
				case FontRole.Pill:
					return 10f;
				case FontRole.Value:
					return 11f;
				case FontRole.SectionTitle:
					return 12f;
				case FontRole.SmallBold:
					return 10.67f;
				case FontRole.RowPill:
					return 9.8f;
				case FontRole.Tag:
				case FontRole.TagBold:
					return 9.5f;
				case FontRole.Detail:
					return 10.33f;
				case FontRole.Caption:
					return 10.3f;
				case FontRole.KeyChip:
					return 10f;
				case FontRole.ValueBold:
					return 11f;
				case FontRole.Heading:
					return 12.67f;
				case FontRole.Hero:
					return 14.5f;
				default:
					return 11.67f;
			}
		}

		/// <summary>Whether a role is drawn bold.</summary>
		public static bool IsBold(FontRole role)
		{
			switch (role)
			{
				case FontRole.BodyBold:
				case FontRole.CardTitle:
				case FontRole.SectionTitle:
				case FontRole.SmallBold:
				case FontRole.TagBold:
				case FontRole.KeyChip:
				case FontRole.ValueBold:
				case FontRole.Heading:
				case FontRole.Hero:
					return true;
				default:
					return false;
			}
		}

		/// <summary>Whether a language draws in Microsoft YaHei (zh-CN, and any other Chinese).</summary>
		public static bool IsChinese(string language)
		{
			return !string.IsNullOrEmpty(language) && language.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>The font of a role at a scale in a language; kept: never disposed by the caller.</summary>
		public static Font Get(FontRole role, float scale, string language)
		{
			bool chinese = EngineFonts.IsChinese(language);
			Dictionary<(FontRole, float, bool), Font> fonts = EngineFonts._fonts ??= new Dictionary<(FontRole, float, bool), Font>();
			if (!fonts.TryGetValue((role, scale, chinese), out Font font))
			{
				FontStyle style = EngineFonts.IsBold(role) ? FontStyle.Bold : FontStyle.Regular;
				font = new Font(chinese ? MockupText.ChineseFamily : EngineFonts.Family, EngineFonts.SizePx(role) * scale, style, GraphicsUnit.Pixel);
				fonts[(role, scale, chinese)] = font;
			}

			return font;
		}

		[ThreadStatic]
		private static Dictionary<(FontRole, float, bool), Font> _italics;

		/// <summary>The font of a role, italic (a text the mock-up draws in font-style italic: text.italic); kept: never disposed by the caller.</summary>
		public static Font Italic(FontRole role, float scale, string language)
		{
			bool chinese = EngineFonts.IsChinese(language);
			Dictionary<(FontRole, float, bool), Font> fonts = EngineFonts._italics ??= new Dictionary<(FontRole, float, bool), Font>();
			if (!fonts.TryGetValue((role, scale, chinese), out Font font))
			{
				Font plain = EngineFonts.Get(role, scale, language);
				font = new Font(plain, plain.Style | FontStyle.Italic);
				fonts[(role, scale, chinese)] = font;
			}

			return font;
		}

		/// <summary>The family the browser draws a symbol the mock-ups' font lacks in (a check box's "✓").</summary>
		public const string SymbolFamily = "Segoe UI Symbol";

		/// <summary>
		/// The family the browser draws "■": Tahoma, the third font of 00's stack ("Microsoft Sans Serif", "MS Sans Serif", Tahoma, Arial), which
		/// has the glyph where the first two lack it (an Edge probe: 00's 8 px bold "■" of .cell-cb.on is Tahoma's; the tick trace). 03's stack
		/// ("Microsoft Sans Serif", sans-serif) falls back to Arial: the same 4 px square, one corner pixel's shade apart
		/// </summary>
		public const string SquareFamily = "Tahoma";

		/// <summary>The black square, drawn in SquareFamily.</summary>
		public const string Square = "■";

		[ThreadStatic]
		private static Dictionary<(float, bool), Font> _squares;

		[ThreadStatic]
		private static Dictionary<(float, bool), Font> _symbols;

		/// <summary>The symbol font at a px size (100 %) times a scale; kept: never disposed by the caller.</summary>
		public static Font Symbol(float sizePx, bool bold, float scale)
		{
			Dictionary<(float, bool), Font> symbols = EngineFonts._symbols ??= new Dictionary<(float, bool), Font>();
			float size = sizePx * scale;
			if (!symbols.TryGetValue((size, bold), out Font font))
			{
				font = new Font(EngineFonts.SymbolFamily, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
				symbols[(size, bold)] = font;
			}

			return font;
		}

		[ThreadStatic]
		private static Dictionary<(float, bool), Font> _glyphs;

		/// <summary>
		/// Whether a glyph of the glyph rule is drawn in the mock-ups' own font: Microsoft Sans Serif has Latin and the general punctuation (below
		/// U+2100: "#", "+", "—"); for any other symbol the browser falls back: to Tahoma for 00's "■" (SquareFamily), else to Cambria Math for the
		/// mathematical operators U+2200-22FF, else Segoe UI Symbol (GlyphFont; ruling (5), round 2)
		/// </summary>
		public static bool InMockupFont(string glyph)
		{
			foreach (char c in glyph)
			{
				if (c >= '℀')
				{
					return false;
				}
			}

			return true;
		}

		/// <summary>
		/// Whether a text run holds only symbols the mock-ups' font lacks (E2: 04's grip "⋮⋮", the hint lines' "▲", "▼" and "−"): every character
		/// a Unicode symbol at or past U+2100, so not InMockupFont, and no letter, digit, punctuation or space. The browser draws such a run in
		/// its fallback font, as the glyph rule does
		/// </summary>
		public static bool SymbolsOnly(string text)
		{
			if (string.IsNullOrEmpty(text) || EngineFonts.InMockupFont(text))
			{
				return false;
			}

			foreach (char c in text)
			{
				UnicodeCategory category = char.GetUnicodeCategory(c);
				if (c < '℀' || (category != UnicodeCategory.MathSymbol && category != UnicodeCategory.OtherSymbol && category != UnicodeCategory.ModifierSymbol
					&& category != UnicodeCategory.CurrencySymbol))
				{
					return false;
				}
			}

			return true;
		}

		/// <summary>
		/// The font a text run is measured and drawn in (E2): a run of symbols only (SymbolsOnly) in the font Edge falls back to (SymbolRunFont)
		/// at its role's size and weight; any other run in its role's font, italic where asked. Kept: never disposed by the caller
		/// </summary>
		public static Font RunFont(string text, FontRole role, float scale, string language, bool italic = false)
		{
			if (EngineFonts.SymbolsOnly(text))
			{
				return EngineFonts.SymbolRunFont(text, EngineFonts.SizePx(role), EngineFonts.IsBold(role), scale);
			}

			return italic ? EngineFonts.Italic(role, scale, language) : EngineFonts.Get(role, scale, language);
		}

		/// <summary>The first fallback of the mock-ups' stack ("Microsoft Sans Serif", sans-serif) in Edge.</summary>
		public const string ArialFamily = "Arial";

		/// <summary>Edge's fallback for the mathematical operators (U+2200-22FF) Arial lacks: 04's grip "⋮⋮".</summary>
		public const string MathFamily = "Cambria Math";

		/// <summary>
		/// The symbols at or past U+2100 Arial has (its cmap, the WGL4 set): a run of these only is drawn in Arial, as Edge falls back from the
		/// mock-ups' font (E2: "▲", "▼" and "−" measured 10.56, 10.56 and 6.23 px in Edge, Arial's widths)
		/// </summary>
		public const string ArialSymbols = "℅№℗™℮⅍←↑→↓↔↕↨∂∆∏∑−∕∙√∞∟∩∫≈≠≡≤≥⌂⌐⌠⌡─│┌┐└┘├┤┬┴┼═║╒╓╔╕╖╗╘╙╚╛╜╝╞╟╠╡╢╣╤╥╦╧╨╩╪╫╬▀▄█▌▐░▒▓■□▪▫▬▲►▼◄◊○◌●◘◙◦☺☻☼♀♂♠♣♥♦♪♫♯";

		[ThreadStatic]
		private static Dictionary<(string, float, bool), Font> _runFonts;

		// The family Edge falls back to for a text of symbols the mock-ups' font lacks (E2 and ruling (5)): Arial where it has every
		// character, else Cambria Math for the mathematical operators, else Segoe UI Symbol ("✓")
		private static string FallbackFamily(string text)
		{
			return text.All(c => EngineFonts.ArialSymbols.IndexOf(c) >= 0) ? EngineFonts.ArialFamily
				: text.All(c => c >= '\u2200' && c <= '\u22FF') ? EngineFonts.MathFamily
				: EngineFonts.SymbolFamily;
		}

		/// <summary>
		/// The font a run of symbols only is drawn in, as Edge falls back (E2): Arial when it has every character (ArialSymbols), else Cambria
		/// Math when every character is a mathematical operator (U+2200-22FF), else Segoe UI Symbol (SymbolFamily), at a px size (100 %) times a
		/// scale; the glyph rule's mathematical operators take it too (GlyphFont); kept: never disposed by the caller
		/// </summary>
		public static Font SymbolRunFont(string text, float sizePx, bool bold, float scale)
		{
			string family = EngineFonts.FallbackFamily(text);
			if (family == EngineFonts.SymbolFamily)
			{
				return EngineFonts.Symbol(sizePx, bold, scale);
			}

			Dictionary<(string, float, bool), Font> fonts = EngineFonts._runFonts ??= new Dictionary<(string, float, bool), Font>();
			float px = sizePx * scale;
			if (!fonts.TryGetValue((family, px, bold), out Font font))
			{
				font = new Font(family, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
				fonts[(family, px, bold)] = font;
			}

			return font;
		}

		/// <summary>The font a glyph of the glyph rule is drawn in, at a px size (100 %) times a scale; kept: never disposed by the caller.</summary>
		public static Font GlyphFont(string glyph, float sizePx, bool bold, float scale)
		{
			if (glyph == EngineFonts.Square)
			{
				Dictionary<(float, bool), Font> squares = EngineFonts._squares ??= new Dictionary<(float, bool), Font>();
				float px = sizePx * scale;
				if (!squares.TryGetValue((px, bold), out Font square))
				{
					square = new Font(EngineFonts.SquareFamily, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
					squares[(px, bold)] = square;
				}

				return square;
			}

			if (!EngineFonts.InMockupFont(glyph))
			{
				// past U+2100: Cambria Math for the mathematical operators (04's grips "⋮⋮"), Segoe UI Symbol for every other symbol ("▲", "✓"),
				// never Arial (ruling (5), round 2). Text runs keep SymbolRunFont's Arial first
				return glyph.All(c => c >= '\u2200' && c <= '\u22FF') ? EngineFonts.SymbolRunFont(glyph, sizePx, bold, scale) : EngineFonts.Symbol(sizePx, bold, scale);
			}

			return EngineFonts.MockupFamily(sizePx, bold, scale);
		}

		/// <summary>
		/// The mock-ups' own font, regular, at a px size (100 %) times a scale: the font a ticked box's line is laid out in, whatever font its
		/// glyph falls back to; kept: never disposed by the caller
		/// </summary>
		public static Font MockupFace(float sizePx, float scale)
		{
			return EngineFonts.MockupFamily(sizePx, false, scale);
		}

		private static Font MockupFamily(float sizePx, bool bold, float scale)
		{
			Dictionary<(float, bool), Font> glyphs = EngineFonts._glyphs ??= new Dictionary<(float, bool), Font>();
			float size = sizePx * scale;
			if (!glyphs.TryGetValue((size, bold), out Font font))
			{
				font = new Font(EngineFonts.Family, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
				glyphs[(size, bold)] = font;
			}

			return font;
		}

		/// <summary>A one-line text's width in logical px (100 %), as MockupText draws it: what the layout measures with.</summary>
		public static float TextWidth(string text, FontRole role, string language)
		{
			return MockupText.Width(text, EngineFonts.Get(role, 1f, language));
		}

		/// <summary>The language a new canvas draws in: the user interface's.</summary>
		public static string CurrentLanguage => CultureInfo.CurrentUICulture.Name;
	}

	/// <summary>
	/// What an element paints with: the Graphics, the window's scale and palette and language, and the drawing helpers every element uses so
	/// the mock-up's rules hold everywhere (README section 9): a logical px times the scale, rounded to a whole device px; a hairline is 1 device
	/// px at every scale; lines and bands filled without smoothing, only curves smoothed; a box's border drawn inside its box, as the browser
	/// draws it; text by MockupText. A window's paint on Windows draws on its Direct2D surface: the Graphics is then the surface's stand-in,
	/// and what is drawn on it goes to the GPU (PaintTarget, PaintContext.Layers.cs)
	/// </summary>
	public sealed partial class PaintContext
	{
		public PaintContext(Graphics graphics, float scale, Palette palette, string language)
		{
			this.Graphics = graphics;
			this.Scale = scale;
			this.Palette = palette;
			this.Language = language;
		}

		public Graphics Graphics { get; }

		public float Scale { get; }

		public Palette Palette { get; }

		public string Language { get; }

		/// <summary>A logical length in device px, rounded (a half away from zero).</summary>
		public int Px(float logical)
		{
			return PaintContext.ToDevice(logical, this.Scale);
		}

		public static int ToDevice(float logical, float scale)
		{
			return (int)Math.Round(logical * scale, MidpointRounding.AwayFromZero);
		}

		/// <summary>A logical rectangle in device px: each edge rounded on its own, so neighbours meet without a gap.</summary>
		public Rectangle Device(RectangleF logical)
		{
			return PaintContext.ToDevice(logical, this.Scale);
		}

		public static Rectangle ToDevice(RectangleF logical, float scale)
		{
			int left = PaintContext.ToDevice(logical.Left, scale);
			int top = PaintContext.ToDevice(logical.Top, scale);
			return Rectangle.FromLTRB(left, top, Math.Max(left, PaintContext.ToDevice(logical.Right, scale)), Math.Max(top, PaintContext.ToDevice(logical.Bottom, scale)));
		}

		/// <summary>A hairline's width: 1 device px at every scale (tokens.md).</summary>
		public int Hairline => 1;

		public Font Font(FontRole role)
		{
			return EngineFonts.Get(role, this.Scale, this.Language);
		}

		/// <summary>The font a text run is drawn: its role's, or Edge's fallback for a run of symbols only (EngineFonts.RunFont, E2).</summary>
		public Font RunFont(string text, FontRole role, bool italic = false)
		{
			return EngineFonts.RunFont(text, role, this.Scale, this.Language, italic);
		}

		/// <summary>The font of a role, italic where asked (text.italic).</summary>
		public Font Font(FontRole role, bool italic)
		{
			return italic ? EngineFonts.Italic(role, this.Scale, this.Language) : EngineFonts.Get(role, this.Scale, this.Language);
		}

		/// <summary>A band or a square: filled on whole device px without smoothing.</summary>
		public void FillRect(RectangleF logical, Ink token)
		{
			this.FillDevice(this.Device(logical), token);
		}

		public void FillDevice(Rectangle device, Ink token)
		{
			if (device.Width <= 0 || device.Height <= 0)
			{
				return;
			}

			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			this.Graphics.SmoothingMode = SmoothingMode.None;
			PaintTarget.FillRectangle(this.Graphics, this.Palette.Brush(token), device);
			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>A 1 px line across a device rectangle's top (top true) or bottom row.</summary>
		public void HorizontalHairline(Rectangle device, bool top, Ink token)
		{
			this.FillDevice(new Rectangle(device.Left, top ? device.Top : device.Bottom - this.Hairline, device.Width, this.Hairline), token);
		}

		/// <summary>A 1 px line down a device rectangle's left (left true) or right column.</summary>
		public void VerticalHairline(Rectangle device, bool left, Ink token)
		{
			this.FillDevice(new Rectangle(left ? device.Left : device.Right - this.Hairline, device.Top, this.Hairline, device.Height), token);
		}

		/// <summary>
		/// A box with rounded corners (a logical radius), filled, and its 1 px border laid over the box's own edge (border null: none), as the
		/// browser draws a border inside its box (rule). Edges on whole px (PixelOffsetMode.Half), the corners smoothed; a box with no radius
		/// is filled without smoothing
		/// </summary>
		public void Box(RectangleF logical, float radius, Ink? fill, Ink? border)
		{
			Rectangle device = this.Device(logical);
			if (device.Width <= 0 || device.Height <= 0)
			{
				return;
			}

			int r = this.Px(radius);
			if (r <= 0)
			{
				if (fill.HasValue)
				{
					this.FillDevice(device, fill.Value);
				}

				if (border.HasValue)
				{
					this.HorizontalHairline(device, true, border.Value);
					this.HorizontalHairline(device, false, border.Value);
					this.VerticalHairline(device, true, border.Value);
					this.VerticalHairline(device, false, border.Value);
				}

				return;
			}

			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath outer = PaintContext.RoundedPath(device, r))
			{
				// On the GPU the fill is Direct2D's own rounded rectangle, as the path lays its arcs (PaintContext.Layers.cs)
				if (fill.HasValue && !this.FillRoundedOnGpu(device, r, this.Palette[fill.Value]))
				{
					PaintTarget.FillPath(this.Graphics, this.Palette.Brush(fill.Value), outer);
				}

				if (border.HasValue)
				{
					using (GraphicsPath ring = this.Ring(device, r))
					{
						PaintTarget.FillPath(this.Graphics, this.Palette.Brush(border.Value), ring);
					}
				}
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>
		/// A rounded window's edge (<see cref="Canvas.WindowRadius"/>): all of the device rectangle outside its rounded inside, a hairline in and
		/// with the radius less a hairline, as the browser draws a 1 px border with border-radius and cuts what is inside to it
		/// </summary>
		public void WindowEdge(Rectangle device, float radius, Ink token)
		{
			Rectangle inside = Rectangle.Inflate(device, -this.Hairline, -this.Hairline);
			if (inside.Width <= 0 || inside.Height <= 0)
			{
				this.FillDevice(device, token);
				return;
			}

			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath edge = new GraphicsPath(FillMode.Alternate))
			{
				edge.AddRectangle(device);
				using (GraphicsPath insidePath = PaintContext.RoundedPath(inside, Math.Max(0, this.Px(radius) - this.Hairline)))
				{
					edge.AddPath(insidePath, false);
				}

				PaintTarget.FillPath(this.Graphics, this.Palette.Brush(token), edge);
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>
		/// The keyboard focus's mark round a logical rectangle whose corners have a logical radius (00-shared-states-and-pickers.html 259-262):
		/// Outer 2 px from 1 px outside it, Inset its 2 px inside edge (the 1 px border and the 1 px shadow within it), Row the 2 px inside a
		/// row's edge, all in the accent colour; Thumb 2 px from 2 px outside a slider's thumb, in the slider's focus colour. An outline follows
		/// the corner radius grown by its distance from the edge, as the browser draws it
		/// </summary>
		public void FocusRing(FocusRing ring, RectangleF logical, float radius)
		{
			Rectangle device = this.Device(logical);
			int r = this.Px(radius);
			(int from, int to, Token token) = ring switch
			{
				Windowless.FocusRing.Outer => (this.Px(1f), this.Px(3f), Token.Accent),
				Windowless.FocusRing.Thumb => (this.Px(2f), this.Px(4f), Token.SliderFocusRing),
				_ => (-this.Px(2f), 0, Token.Accent),
			};
			Rectangle outer = Rectangle.Inflate(device, to, to);
			Rectangle inner = Rectangle.Inflate(device, from, from);
			int outerRadius = r > 0 ? Math.Max(0, r + to) : 0;
			int innerRadius = r > 0 ? Math.Max(0, r + from) : 0;
			this.RingDevice(outer, outerRadius, inner, innerRadius, this.Palette[token]);
		}

		/// <summary>The band between two rounded device rectangles (the inner one inside the outer), in a colour; corners smoothed.</summary>
		public void RingDevice(Rectangle outer, int outerRadius, Rectangle inner, int innerRadius, Color color)
		{
			if (outer.Width <= 0 || outer.Height <= 0)
			{
				return;
			}

			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = outerRadius > 0 || innerRadius > 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			SolidBrush brush = this.Palette.Brush(Ink.State(color, color));
			using (GraphicsPath ring = PaintContext.RoundedPath(outer, outerRadius))
			{
				if (inner.Width > 0 && inner.Height > 0)
				{
					using (GraphicsPath hole = PaintContext.RoundedPath(inner, innerRadius))
					{
						ring.AddPath(hole, false);
					}
				}

				ring.FillMode = FillMode.Alternate;
				PaintTarget.FillPath(this.Graphics, brush, ring);
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>A rounded device rectangle filled in a colour (user data: a colour tile's, a chip's dot), corners smoothed.</summary>
		public void FillRoundedDevice(Rectangle device, int radius, Color color)
		{
			this.RingDevice(device, radius, Rectangle.Empty, 0, color);
		}

		/// <summary>
		/// A disc filling a device rectangle (a "radius 50 %" box, 06's pill dot), each px laid over at the part of it the ellipse covers (16 x 16
		/// samples a px): the same mirrored left to right and top to bottom, as the browser draws it. GDI+'s smoothed ellipse leant one step right
		/// and low (06's dot at 467,172 had 52 and 56 on its top row where its mirror has the same)
		/// </summary>
		public void Disc(Rectangle device, Color color)
		{
			// On the GPU Direct2D's own ellipse, whose coverage is exact and so mirrored too (PaintContext.Layers.cs)
			if (this.DiscOnGpu(device, color))
			{
				return;
			}

			const int samples = 16;
			float rx = device.Width / 2f, ry = device.Height / 2f;
			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			this.Graphics.SmoothingMode = SmoothingMode.None;
			using SolidBrush brush = new SolidBrush(color);
			for (int y = 0; y < device.Height; y++)
			{
				for (int x = 0; x < device.Width; x++)
				{
					int inside = 0;
					for (int j = 0; j < samples; j++)
					{
						float dy = (y + ((j + 0.5f) / samples) - ry) / ry;
						for (int i = 0; i < samples; i++)
						{
							float dx = (x + ((i + 0.5f) / samples) - rx) / rx;
							inside += (dx * dx) + (dy * dy) <= 1f ? 1 : 0;
						}
					}

					if (inside > 0)
					{
						brush.Color = Palette.WithOpacity(color, inside / (float)(samples * samples));
						this.Graphics.FillRectangle(brush, device.Left + x, device.Top + y, 1, 1);
					}
				}
			}

			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>A box rounded at its top corners only (a raised tab, CSS "radius r r 0 0"), filled.</summary>
		public void TopRoundedBox(RectangleF logical, float radius, Ink fill)
		{
			Rectangle r = this.Device(logical);
			int d = Math.Min(2 * this.Px(radius), Math.Min(r.Width, 2 * r.Height));
			if (r.Width <= 0 || r.Height <= 0)
			{
				return;
			}

			if (d <= 0)
			{
				this.FillDevice(r, fill);
				return;
			}

			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath path = new GraphicsPath())
			{
				path.AddArc(r.Left, r.Top, d, d, 180, 90);
				path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
				path.AddLine(r.Right, r.Bottom, r.Left, r.Bottom);
				path.CloseFigure();
				PaintTarget.FillPath(this.Graphics, this.Palette.Brush(fill), path);
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>
		/// A symbol glyph (a check box's tick "✓") centred in a logical rectangle, at a px size with the CSS line height 1. The mock-ups' font has
		/// no such glyph, and the browser draws it in Segoe UI Symbol, so the engine does too
		/// </summary>
		public void Glyph(string glyph, float sizePx, bool bold, Ink color, RectangleF logical)
		{
			this.Glyph(glyph, EngineFonts.Symbol(sizePx, bold, this.Scale), sizePx, color, logical);
		}

		/// <summary>
		/// A glyph of the glyph rule (a symbols-only text no kind draws) centred in a logical rectangle, in its font (EngineFonts.GlyphFont); a regular
		/// one in Segoe UI Symbol on its line's baseline (RegularSymbol)
		/// </summary>
		public void GlyphText(string glyph, float sizePx, bool bold, Ink color, RectangleF logical, float spacing = 0f)
		{
			Font font = EngineFonts.GlyphFont(glyph, sizePx, bold, this.Scale);
			if (!font.Bold && string.Equals(font.FontFamily.Name, EngineFonts.SymbolFamily, StringComparison.OrdinalIgnoreCase))
			{
				this.RegularSymbol(glyph, font, sizePx, color, logical, spacing);
				return;
			}

			this.Glyph(glyph, font, sizePx, color, logical, spacing);
		}

		/// <summary>
		/// A regular symbol of the glyph rule in Segoe UI Symbol (04's "▲") where Edge draws it (ruling (5), round 3): centred on its advance as
		/// Glyph centres it, and on the baseline of its box's own line, the line Glyph centres (CSS line height 1, the mock-ups' .btn.ico-xs), laid
		/// out in the mock-ups' font with the fallback glyph standing on it (MockupText.FallbackBaseline), as BoldSymbol stands the bold tick.
		/// Context.Glyph's callers (the drop-down and tray ticks, the number box arrows, the accordion mark) keep Glyph's centred line
		/// </summary>
		private void RegularSymbol(string glyph, Font font, float sizePx, Ink color, RectangleF logical, float spacing)
		{
			float width = MockupText.Width(glyph, font, spacing * this.Scale);
			float line = sizePx * this.Scale;
			float left = (((logical.Left + logical.Right) / 2f) * this.Scale) - (width / 2f);
			float top = (((logical.Top + logical.Bottom) / 2f) * this.Scale) - (line / 2f);
			float baseline = MockupText.FallbackBaseline(EngineFonts.MockupFace(sizePx, this.Scale), this.Graphics, top, line);
			MockupText.DrawGlyphs(this.Graphics, glyph, font, this.Palette[color], left, baseline, spacing * this.Scale);
		}

		// Centred with its letter-spacing (logical px after each character: 02's grips "⋮⋮", glyphSpacing -1)
		private void Glyph(string glyph, Font font, float sizePx, Ink color, RectangleF logical, float spacing = 0f)
		{
			if (glyph == EngineFonts.Square)
			{
				this.Square(font, sizePx, color, logical);
				return;
			}

			if (font.Bold && string.Equals(font.FontFamily.Name, EngineFonts.SymbolFamily, StringComparison.OrdinalIgnoreCase))
			{
				this.BoldSymbol(glyph, font, sizePx, color, logical, spacing);
				return;
			}

			// Centred on its ink: a synthetic bold's ink is its advance and the bold offset (takes the offset off the advance; the tick
			// trace's 8 x 8 px "✓" stands where Edge's does)
			float width = MockupText.Width(glyph, font, spacing * this.Scale) + (MockupText.SyntheticBold(font) ? MockupText.BoldOffset(font, this.Graphics) : 0f);
			float line = sizePx * this.Scale;
			float left = (((logical.Left + logical.Right) / 2f) * this.Scale) - (width / 2f);
			float top = (((logical.Top + logical.Bottom) / 2f) * this.Scale) - (line / 2f);
			MockupText.DrawSpaced(this.Graphics, glyph, font, this.Palette[color], left, top, line, spacing * this.Scale);
		}

		/// <summary>
		/// A bold symbol (a ticked box's bold "✓", synthetic bold in Segoe UI Symbol) where Edge draws it: centred on its regular advance, as
		/// the browser centres a synthetic bold, whose ink grows half the bold offset on every side (MockupText.DrawBoldGlyphs); and on the
		/// baseline of its box's own line: the browser lays that line out in the element's font, the mock-ups' own, at the line height the box
		/// inherits from the body (1.15), and the fallback glyph stands on it (MockupText.FallbackBaseline). Every ticked box of 00, 03 and 06
		/// in Edge's renders: its ink centre within 0.26 px of Edge's
		/// </summary>
		private void BoldSymbol(string glyph, Font font, float sizePx, Ink color, RectangleF logical, float spacing)
		{
			float width = this.LayoutWidth(MockupText.Width(glyph, font, spacing * this.Scale));
			float line = InheritedLine * sizePx * this.Scale;
			float left = (((logical.Left + logical.Right) / 2f) * this.Scale) - (width / 2f);
			float top = (((logical.Top + logical.Bottom) / 2f) * this.Scale) - (line / 2f);
			float baseline = MockupText.FallbackBaseline(EngineFonts.MockupFace(sizePx, this.Scale), this.Graphics, top, line);
			MockupText.DrawBoldGlyphs(this.Graphics, glyph, font, this.Palette[color], left, baseline, spacing * this.Scale);
		}

		/// <summary>
		/// The glyph check box's regular "✓" (.ck .g.on of 01, 02 and 07, 9.5 px) as Edge draws it in the mock-ups' renders: Segoe UI Symbol's
		/// outline, unhinted (GDI+'s hinted text drew it smaller and less than half as heavy), as large as Edge's ink (GlyphTickGrowth) and filled
		/// twice with smoothing, which gives its edges Edge's coverage (its weight within 3 % of Edge's in every ticked .ck of 01, 02 and 07, dark
		/// and light); centred on its advance as the browser lays it out (LayoutWidth), GlyphTickRight to the right, on the baseline of its box's
		/// own line in the mock-ups' font (an icon box's line, as high as its px): its ink centre within 0.2 px of Edge's
		/// (Engine1236GlyphTickTests)
		/// </summary>
		public void GlyphTick(string glyph, float sizePx, Ink color, RectangleF logical)
		{
			Font font = EngineFonts.Symbol(sizePx * GlyphTickGrowth, false, this.Scale);
			float width = this.LayoutWidth(MockupText.Width(glyph, font));
			float line = GlyphTickLine * sizePx * this.Scale;
			float left = (((logical.Left + logical.Right) / 2f) * this.Scale) - (width / 2f) + (GlyphTickRight * this.Scale);
			float top = (((logical.Top + logical.Bottom) / 2f) * this.Scale) - (line / 2f);
			float baseline = MockupText.FallbackBaseline(EngineFonts.MockupFace(sizePx, this.Scale), this.Graphics, top, line);
			float px = MockupText.Px(font, this.Graphics);
			float ascent = px * font.FontFamily.GetCellAscent(font.Style) / font.FontFamily.GetEmHeight(font.Style);
			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath path = new GraphicsPath())
			using (SolidBrush brush = new SolidBrush(this.Palette[color]))
			{
				path.AddString(glyph, font.FontFamily, (int)font.Style, px, new PointF(left, baseline - ascent), StringFormat.GenericTypographic);
				PaintTarget.FillPath(this.Graphics, brush, path);
				PaintTarget.FillPath(this.Graphics, brush, path);
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		// The line of the glyph check box's tick box (.g, an icon box: line-height 1); the .ck's 1.25 puts its baseline a px off Edge's where
		// the box stands 0.75 px or more below a whole px (07's wizard-4 boxes at 154.75 and 195.91, 01's at 274.86)
		private const float GlyphTickLine = 1f;

		// Edge's ink of the 9.5 px "✓" (.ck .g.on in 01's, 02's and 07's renders) is 1.15 times Segoe UI Symbol's outline at that size, and its
		// centre 0.25 px right of the outline's centred on its advance (measured over every ticked .ck of the three pages)
		private const float GlyphTickGrowth = 1.15f;
		private const float GlyphTickRight = 0.25f;

		/// <summary>
		/// 00's mixed-state square "■" (Tahoma, EngineFonts.SquareFamily) where Edge draws it: filled from Tahoma's outline, its pen at the
		/// box's middle less half its advance as the browser lays the advance out (whole 1/64 px, rounded up: Edge's text rect of 00's 8 px "■"
		/// is 4.84375 px wide, 4.078125 px right of its 13 px box), on the baseline of the box's own line, as the bold tick's (BoldSymbol).
		/// GDI+'s DrawString put its ink 0.154 px left of that place
		/// </summary>
		private void Square(Font font, float sizePx, Ink color, RectangleF logical)
		{
			float width = this.LayoutWidth(MockupText.Width(EngineFonts.Square, font));
			float line = InheritedLine * sizePx * this.Scale;
			float left = (((logical.Left + logical.Right) / 2f) * this.Scale) - (width / 2f);
			float top = (((logical.Top + logical.Bottom) / 2f) * this.Scale) - (line / 2f);
			float baseline = MockupText.FallbackBaseline(EngineFonts.MockupFace(sizePx, this.Scale), this.Graphics, top, line);
			float px = MockupText.Px(font, this.Graphics);
			float ascent = px * font.FontFamily.GetCellAscent(font.Style) / font.FontFamily.GetEmHeight(font.Style);
			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath path = new GraphicsPath())
			using (SolidBrush brush = new SolidBrush(this.Palette[color]))
			{
				path.AddString(EngineFonts.Square, font.FontFamily, (int)font.Style, px, new PointF(left, baseline - ascent), StringFormat.GenericTypographic);
				PaintTarget.FillPath(this.Graphics, brush, path);
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		// A glyph's advance (device px) as the browser lays it out: in whole 1/64 logical px, rounded up (Blink's LayoutUnit; Edge's 9 px "✓"
		// is 6.75 px wide where its advance is 6.7412, its 8 px "■" 4.84375 where it is 4.8320)
		private float LayoutWidth(float device)
		{
			return (float)Math.Ceiling(device / this.Scale * 64f) / 64f * this.Scale;
		}

		// The mock-ups' body line height (html, body { line-height: 1.15 } in 00, 03 and 06), which a ticked box's line inherits
		private const float InheritedLine = 1.15f;

		/// <summary>A rounded rectangle's outline on device px (radius 0: a plain rectangle).</summary>
		public static GraphicsPath RoundedPath(Rectangle r, int radius)
		{
			GraphicsPath path = new GraphicsPath();
			int d = Math.Min(2 * radius, Math.Min(r.Width, r.Height));
			if (d <= 0)
			{
				path.AddRectangle(r);
				return path;
			}

			path.AddArc(r.Left, r.Top, d, d, 180, 90);
			path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
			path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
			path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
			path.CloseFigure();
			return path;
		}

		/// <summary>The CSS line box of a role's font at a line-height factor, in device px.</summary>
		public float LineBox(FontRole role, float factor)
		{
			return factor * EngineFonts.SizePx(role) * this.Scale;
		}

		/// <summary>
		/// One line of text by MockupText: its left at a logical x, its CSS line box (factor times the font's size, 1.15 by default) centred on
		/// the logical rectangle's middle; cut with "…" at the rectangle's right only when cut is true (user data, README section 2)
		/// </summary>
		public void Text(string text, FontRole role, Ink color, RectangleF logical, bool cut = false, float factor = 1.15f)
		{
			this.Text(text, role, this.Palette[color], logical, cut, factor);
		}

		/// <summary>One line of text in a colour between two of the palette's (a side-menu item while its press animation runs).</summary>
		public void Text(string text, FontRole role, Color color, RectangleF logical, bool cut = false, float factor = 1.15f)
		{
			if (string.IsNullOrEmpty(text))
			{
				return;
			}

			float line = this.LineBox(role, factor);
			float left = this.Px(logical.Left);
			float top = (logical.Top * this.Scale) + (((logical.Height * this.Scale) - line) / 2f);
			float maxWidth = cut ? Math.Max(1f, (logical.Right * this.Scale) - left) : 0f;
			MockupText.DrawLine(this.Graphics, text, this.Font(role), color, left, top, line, maxWidth);
		}

		/// <summary>A wrapped text from a logical top-left, each line one CSS line box (factor times the font's size) high.</summary>
		public void Wrapped(string text, FontRole role, Ink color, RectangleF logical, float factor)
		{
			if (string.IsNullOrEmpty(text))
			{
				return;
			}

			float line = this.LineBox(role, factor);
			MockupText.DrawWrapped(this.Graphics, text, this.Font(role), this.Palette[color], this.Px(logical.Left), logical.Top * this.Scale, logical.Width * this.Scale, line);
		}

		/// <summary>An icon of the registry, in a token's colour, into a logical square.</summary>
		public void Icon(IconName icon, RectangleF logical, Ink color)
		{
			IconRegistry.Draw(this.Graphics, icon, this.Device(logical), this.Palette[color]);
		}
	}
}
