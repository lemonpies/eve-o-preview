using System;
using System.Collections.Generic;
using System.Drawing;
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
}
