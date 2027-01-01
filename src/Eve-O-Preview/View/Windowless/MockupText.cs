using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Text;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A text of a window built from a mock-up, measured and drawn as the browser drew the mock-up (carried, README section 9 point 1): by
	/// GDI+ at the font's exact size (11.67, 12.33 or 10.67 px; GDI rounds a font to whole px), at the font's own advances, no padding, never
	/// kerned (the mock-ups' font-kerning: none). A bold text of the mock-ups' font (font-weight 600) is drawn in Segoe UI's own Semibold face
	/// at its own advances (FaceOf); a bold of a family the browser has no bold face of (Segoe UI Symbol's "✓", a picked font such as
	/// Microsoft Sans Serif) is the regular face drawn twice 1 px apart, and more often where the offset is wider (BoldSteps: the browser's
	/// synthetic bold, which doesn't widen the advance). zh-CN draws in Microsoft YaHei, whose bold is its own face, as the browser's (README
	/// section 2). A line stands in its CSS line box (the line height times the font's size) where the browser puts it, and is never clipped
	/// below its box (a descender shows whole). The layout tools measure with the same code, so a measured width is the drawn width in every
	/// language
	/// </summary>
	public static class MockupText
	{
		private const string Ellipsis = "\u2026";

		// Unhinted and grey, as the browser drew it: every glyph at its own advance, so a space keeps its width (grid-fitted, the glyphs took
		// the room of the spaces between them: "Reset to Defaults" read "Resetto Defaults")
		public const TextRenderingHint Hint = TextRenderingHint.AntiAlias;

		/// <summary>The family zh-CN draws in (README section 2).</summary>
		public const string ChineseFamily = "Microsoft YaHei";

		// How much wider than its room a text may measure and still stand whole: a record gives a box in hundredths of a px, so a box the
		// browser sized to its text is up to 0.005 px narrower than the text (128.48 for 128.484: "Fleet notes.txt - Notepad", which the mock-up
		// draws whole, was cut), twice that at 200 %
		private const float RecordRounding = 0.02f;

		// The browser's 11.67 px body font, the size the bold's 1 px is made for
		private const float BodyPx = 11.67f;

		/// <summary>A font's size in the px of the Graphics it draws on (a font in px, as the engine's are, is that size).</summary>
		public static float Px(Font font, Graphics g)
		{
			return font.Unit == GraphicsUnit.Pixel ? font.Size : font.SizeInPoints * g.DpiY / 72f;
		}

		// The two cuts with "…": this one (GDI+'s EllipsisCharacter trimming, through DrawLine's maxWidth) cuts a whole one-line text at its end;
		// Cut cuts only a slotted name part (LayoutText.Draw's namePart), so the fixed words around it stay whole (R-35)
		// Made once per thread and kept, never disposed by a caller (a GDI+ object is used by one thread at a time; performance review W6)
		private static StringFormat LineFormat(bool ellipsis)
		{
			ref StringFormat kept = ref ellipsis ? ref MockupText._ellipsisFormat : ref MockupText._plainFormat;
			if (kept == null)
			{
				kept = new StringFormat(StringFormat.GenericTypographic);
				kept.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip;
				kept.Trimming = ellipsis ? StringTrimming.EllipsisCharacter : StringTrimming.None;
			}

			return kept;
		}

		[ThreadStatic]
		private static StringFormat _plainFormat;

		[ThreadStatic]
		private static StringFormat _ellipsisFormat;

		// The Graphics every measure without one of its own takes: made once per thread and kept (performance review W6)
		private static Graphics Measuring
		{
			get
			{
				if (MockupText._measuring == null)
				{
					MockupText._measuringImage = new Bitmap(1, 1);
					MockupText._measuring = Graphics.FromImage(MockupText._measuringImage);
				}

				return MockupText._measuring;
			}
		}

		[ThreadStatic]
		private static Bitmap _measuringImage;

		[ThreadStatic]
		private static Graphics _measuring;

		// Microsoft YaHei, Tahoma and Arial have a bold face of their own, which the browser uses (Tahoma: the UI family's stand-in on Wine,
		// EngineFonts.StandInFamily; Arial: a bold run of symbols only, EngineFonts.SymbolRunFont, E2)
		private static bool HasOwnBold(Font font)
		{
			return string.Equals(font.FontFamily.Name, ChineseFamily, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(font.FontFamily.Name, EngineFonts.StandInFamily, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(font.FontFamily.Name, EngineFonts.ArialFamily, StringComparison.OrdinalIgnoreCase);
		}

		// Whether a bold font is the mock-ups' font at font-weight 600, drawn in Segoe UI Semibold (where it is installed, EngineFonts.HasSemibold)
		private static bool IsSemibold(Font font)
		{
			return font.Bold && EngineFonts.HasSemibold && string.Equals(font.FontFamily.Name, EngineFonts.Family, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// Whether a bold text is the regular face drawn two or more times: every family but Segoe UI, whose bold is its Semibold face, and
		/// Microsoft YaHei, Tahoma and Arial, whose bold faces the browser uses
		/// </summary>
		public static bool SyntheticBold(Font font)
		{
			return font.Bold && !MockupText.HasOwnBold(font) && !MockupText.IsSemibold(font);
		}

		/// <summary>
		/// The face a text is measured and drawn: Segoe UI Semibold for a bold of the mock-ups' font (font-weight 600); the regular face of
		/// the font's family for a synthetic bold (SyntheticBold); else the font itself (a regular text; Microsoft YaHei's, Tahoma's and
		/// Arial's own bold). Italic is kept. Made once per thread for each family, size, unit, style and character set and kept, never
		/// disposed by a caller: the bold font itself may be disposed by its maker (performance review W6)
		/// </summary>
		internal static Font FaceOf(Font font)
		{
			if (MockupText.IsSemibold(font))
			{
				return MockupText.Kept(font, EngineFonts.SemiboldFamily, font.Style & ~FontStyle.Bold);
			}

			return MockupText.SyntheticBold(font) ? MockupText.Kept(font, font.FontFamily.Name, font.Style & ~FontStyle.Bold) : font;
		}

		// A face of a family and style at a font's size, unit and character set, made once per thread and kept, keyed by those values
		private static Font Kept(Font font, string family, FontStyle style)
		{
			(string, float, GraphicsUnit, FontStyle, byte) key = (family, font.Size, font.Unit, style, font.GdiCharSet);
			MockupText._faces ??= new Dictionary<(string, float, GraphicsUnit, FontStyle, byte), Font>();
			if (!MockupText._faces.TryGetValue(key, out Font face))
			{
				face = new Font(family, font.Size, style, font.Unit, font.GdiCharSet);
				MockupText._faces[key] = face;
			}

			return face;
		}

		[ThreadStatic]
		private static Dictionary<(string, float, GraphicsUnit, FontStyle, byte), Font> _faces;

		// The one-line widths by text and font, in two generations as TextRuns keeps its own: GDI+ measures under one lock for the whole
		// process, so the size solver's threads waited on each other (113 s alone, 70.5 s on 24 threads). Every thread measures on a Graphics
		// of the same kind (Measuring), so a width found by one is the width any finds. Capped as TextRuns' is, so it never grows past twice
		// the cap however many languages, scales and typed texts pass through it
		private static readonly GenerationCache<(string, string, float, GraphicsUnit, FontStyle, byte), float> Widths = new GenerationCache<(string, string, float, GraphicsUnit, FontStyle, byte), float>(Layout.TextRuns.WidthsCap);

		/// <summary>How many one-line widths the cache holds now (test seam).</summary>
		internal static int CachedWidths => MockupText.Widths.Count;

		/// <summary>The width of a text on one line, in the font's px (the window's px: the engine's fonts are made at its scale).</summary>
		public static float Width(string text, Font font)
		{
			if (string.IsNullOrEmpty(text))
			{
				return 0f;
			}

			return MockupText.Widths.Get((text, font.FontFamily.Name, font.Size, font.Unit, font.Style, font.GdiCharSet), font, static (key, measured) => MockupText.Width(MockupText.Measuring, key.Item1, measured));
		}

		/// <summary>
		/// The width of a text on one line measured now, past the cache (test seam: EngineRound6MockupTextTests compares every cached width with
		/// it, so a font part missing from the cache's key shows)
		/// </summary>
		internal static float MeasuredWidth(string text, Font font)
		{
			return string.IsNullOrEmpty(text) ? 0f : MockupText.Width(MockupText.Measuring, text, font);
		}

		private static float Width(Graphics g, string text, Font font)
		{
			g.TextRenderingHint = Hint;
			// Measured in the face it is drawn in (FaceOf): a Semibold text at Segoe UI Semibold's own advances; a synthetic bold at the regular
			// face's, as the browser grows its glyphs' ink, not their advances (every one-line synthetic-bold text recorded in Microsoft Sans
			// Serif had its regular face's width)
			return g.MeasureString(text, MockupText.FaceOf(font), new PointF(0, 0), LineFormat(false)).Width;
		}

		internal static float BoldOffset(Font font, Graphics g)
		{
			return Math.Max(1f, (float)Math.Round(Px(font, g) / BodyPx, MidpointRounding.AwayFromZero));
		}

		// The steps of at most 1 px a synthetic bold's offset is drawn across, a copy of the regular face at each end of every step: two copies
		// 1 px apart at 100 %, three at 2 px (150 % and 200 %), whose two ends alone left a light slit down the middle of every stem
		private static int BoldSteps(float bold)
		{
			return Math.Max(1, (int)Math.Ceiling(bold));
		}

		// Where the copy after a number of those steps stands, from the text's x: from half the offset left of it to half right
		private static float BoldShift(float bold, int step, int steps)
		{
			return (bold * step / steps) - (bold / 2f);
		}

		/// <summary>
		/// Whether a one-line text is wider than maxWidth, so DrawLine cuts it with "…" (user data only, README section 2), with its CSS
		/// letter-spacing in device px (0: none)
		/// </summary>
		public static bool IsCut(string text, Font font, float maxWidth, float spacing = 0f)
		{
			return maxWidth > 0f && MockupText.Width(text, font, spacing) > maxWidth + RecordRounding;
		}

		/// <summary>
		/// A one-line text cut with "…" to fit maxWidth (device px): whole where it fits, "…" alone where nothing more does; a surrogate pair is
		/// never split (the name part of a slotted text); with its CSS letter-spacing in device px (0: none; a letter-spaced user data text, the)
		/// </summary>
		public static string Cut(string text, Font font, float maxWidth, float spacing = 0f)
		{
			if (string.IsNullOrEmpty(text) || (maxWidth > 0f && MockupText.Width(text, font, spacing) <= maxWidth + RecordRounding))
			{
				return text;
			}

			for (int length = text.Length - 1; length > 0; length--)
			{
				string cut = text.Substring(0, length) + Ellipsis;
				if (!char.IsHighSurrogate(text[length - 1]) && MockupText.Width(cut, font, spacing) <= maxWidth)
				{
					return cut;
				}
			}

			return Ellipsis;
		}

		/// <summary>A text's width in device px with CSS letter-spacing: each character's width and the spacing after it (step 3).</summary>
		public static float Width(string text, Font font, float spacing)
		{
			if (spacing == 0f || string.IsNullOrEmpty(text))
			{
				return MockupText.Width(text, font);
			}

			return text.Sum(c => MockupText.Width(c.ToString(), font) + spacing);
		}

		/// <summary>A line with CSS letter-spacing (device px): character by character, the spacing after each.</summary>
		public static void DrawSpaced(Graphics g, string text, Font font, Color color, float x, float lineTop, float lineHeight, float spacing)
		{
			if (spacing == 0f)
			{
				MockupText.DrawLine(g, text, font, color, x, lineTop, lineHeight);
				return;
			}

			foreach (char c in text ?? string.Empty)
			{
				MockupText.DrawLine(g, c.ToString(), font, color, x, lineTop, lineHeight);
				x += MockupText.Width(c.ToString(), font) + spacing;
			}
		}

		/// <summary>
		/// Where a line-through stands (device px): 0.26 em above the baseline, about the middle of the x-height (the faces' strikeout position;
		/// GDI+ doesn't give it), and its thickness: the font's px over 14, at least 1 device px (1 px at 11.67 px and 100 %)
		/// </summary>
		public static (float Y, float Thickness) Strike(Graphics g, Font font, float lineTop, float lineHeight)
		{
			Font face = MockupText.FaceOf(font);
			float em = Px(face, g);
			return (MockupText.Baseline(face, g, lineTop, lineHeight) - (float)Math.Round(0.26f * em), Math.Max(1f, (float)Math.Round(em / 14f)));
		}

		/// <summary>
		/// Where an underline stands (device px): its top a gap below the baseline, as the browser places text-underline-position auto (the
		/// gap half the thickness rounded up, at least 1 px), and its thickness the strike's (Strike: 1 px at 11.67 px and 100 %)
		/// </summary>
		public static (float Y, float Thickness) Underline(Graphics g, Font font, float lineTop, float lineHeight)
		{
			Font face = MockupText.FaceOf(font);
			float thickness = Math.Max(1f, (float)Math.Round(Px(face, g) / 14f));
			return (MockupText.Baseline(face, g, lineTop, lineHeight) + Math.Max(1f, (float)Math.Ceiling(thickness / 2f)), thickness);
		}

		/// <summary>
		/// One line of text: its left at x, in the CSS line box from lineTop, lineHeight high (in the Graphics' px); cut with an ellipsis where it
		/// would pass maxWidth (0: never cut). Only user data is ever cut (README section 2)
		/// </summary>
		public static void DrawLine(Graphics g, string text, Font font, Color color, float x, float lineTop, float lineHeight, float maxWidth = 0f)
		{
			if (string.IsNullOrEmpty(text))
			{
				return;
			}

			TextRenderingHint hint = g.TextRenderingHint;
			try
			{
				g.TextRenderingHint = Hint;
				Font face = MockupText.FaceOf(font);
				// GDI+ draws the baseline its own rounded ascent (DrawnAscent) below the point it draws at, and an unhinted text at a fractional point
				// blurred over an extra row (R5): so the point is a whole px The layout rectangle is two cells high: one cell exactly drew nothing of Microsoft
				// YaHei's Chinese glyphs (Latin drew; pictures); the text stands at its top and NoClip lets nothing be cut
				float cell = face.GetHeight(g) * 2f;
				float ascent = DrawnAscent(face, g);
				float top = MockupText.Baseline(face, g, lineTop, lineHeight) - ascent;
				// Copies only for a synthetic bold: a Semibold text is one draw of its own face
				float bold = MockupText.SyntheticBold(font) ? BoldOffset(font, g) : 0f;
				float width = maxWidth > 0f ? maxWidth + RecordRounding : 100000f;
				StringFormat format = LineFormat(maxWidth > 0f);
				using (SolidBrush brush = new SolidBrush(color))
				{
					if (bold > 0f)
					{
						// Chrome's synthetic bold grows each glyph's outline on both sides: the face drawn half the offset left and half right of x
						// (drawn at x and x + offset, 06's bold texts stood up to 2 px off the mock-up's ink on the left), and at each px between
						int steps = MockupText.BoldSteps(bold);
						for (int step = 0; step <= steps; step++)
						{
							PaintTarget.DrawString(g, text, face, brush, new RectangleF(x + MockupText.BoldShift(bold, step, steps), top, width, cell), format, ascent);
						}
					}
					else
					{
						PaintTarget.DrawString(g, text, face, brush, new RectangleF(x, top, width, cell), format, ascent);
					}
				}
			}
			finally
			{
				g.TextRenderingHint = hint;
			}
		}

		// The ascent the browser lays a line out with: the font's, rounded to a whole px
		private static float Ascent(Font face, Graphics g)
		{
			return (float)Math.Round(Px(face, g) * face.FontFamily.GetCellAscent(face.Style) / face.FontFamily.GetEmHeight(face.Style), MidpointRounding.AwayFromZero);
		}

		// How far below the point it draws at GDI+ stands the baseline: it takes the font's size to the nearest 1/32 px, then rounds the ascent
		// (measured for sizes from 7 to 30 px in Segoe UI, Segoe UI Semibold, Microsoft YaHei, Tahoma, Arial and Microsoft Sans Serif). It is
		// the browser's ascent but where the two sizes round apart: Segoe UI's 11.51 px at 10.67 px is 12 to the browser and 11 to GDI+, which
		// stood every small text a row high
		private static float DrawnAscent(Font face, Graphics g)
		{
			float px = (float)Math.Round(Px(face, g) * 32f, MidpointRounding.AwayFromZero) / 32f;
			return (float)Math.Round(px * face.FontFamily.GetCellAscent(face.Style) / face.FontFamily.GetEmHeight(face.Style), MidpointRounding.AwayFromZero);
		}

		/// <summary>
		/// The row a line's baseline stands on, as the browser puts it: Blink's, from the face's own ascent and descent, each rounded to whole
		/// px, the half-leading above the baseline floored (FallbackBaseline with the face as its primary font). Segoe UI's ascent and descent
		/// (16 px at 11.67 px) are taller than most of the mock-ups' lines (13.42 px), and the floored half-leading of -1.29 px stands the text a
		/// row higher than the centred one did (the Dummy preview's labels, 02's caption, every block text of the records)
		/// </summary>
		public static float Baseline(Font font, Graphics g, float lineTop, float lineHeight)
		{
			return MockupText.FallbackBaseline(MockupText.FaceOf(font), g, lineTop, lineHeight);
		}

		private static float Descent(Font face, Graphics g)
		{
			return (float)Math.Round(Px(face, g) * face.FontFamily.GetCellDescent(face.Style) / face.FontFamily.GetEmHeight(face.Style), MidpointRounding.AwayFromZero);
		}

		/// <summary>
		/// The row a glyph from a fallback font stands on in a line of another font (a "✓" of Segoe UI Symbol in a box whose font is the mock-ups'):
		/// Blink lays the line out in the element's own font (primary), its ascent and descent each rounded, the half-leading above the baseline
		/// floored to a whole px (its CalculateLeadingSpace), and draws the glyph on the nearest whole px (every ticked box of 00, 03 and 06 in
		/// Edge's renders, at 9 and 8.5 px)
		/// </summary>
		public static float FallbackBaseline(Font primary, Graphics g, float lineTop, float lineHeight)
		{
			float ascent = Ascent(primary, g);
			float above = (float)Math.Floor((lineHeight - ascent - Descent(primary, g)) / 2f);
			return (float)Math.Floor(lineTop + above + ascent + 0.5f);
		}

		/// <summary>
		/// A regular line of glyphs on a baseline (device px), its left at x, with its CSS letter-spacing in device px (0: none): a fallback
		/// symbol drawn where the browser stands it, on its line's baseline (FallbackBaseline; ruling (5), round 3)
		/// </summary>
		public static void DrawGlyphs(Graphics g, string text, Font font, Color color, float x, float baseline, float spacing)
		{
			if (string.IsNullOrEmpty(text))
			{
				return;
			}

			TextRenderingHint hint = g.TextRenderingHint;
			try
			{
				g.TextRenderingHint = Hint;
				float cell = font.GetHeight(g) * 2f;
				float ascent = DrawnAscent(font, g);
				float top = baseline - ascent;
				StringFormat format = LineFormat(false);
				using (SolidBrush brush = new SolidBrush(color))
				{
					foreach (string piece in spacing == 0f ? new[] { text } : text.Select(c => c.ToString()))
					{
						PaintTarget.DrawString(g, piece, font, brush, new RectangleF(x, top, 100000f, cell), format, ascent);
						x += MockupText.Width(piece, font) + spacing;
					}
				}
			}
			finally
			{
				g.TextRenderingHint = hint;
			}
		}

		/// <summary>
		/// A synthetic-bold line of glyphs on a baseline (device px), its left at x, with its CSS letter-spacing in device px (0: none): the regular
		/// face drawn four times, half the bold offset left and right of x (and at each px between where the offset is wider than 1 px, BoldSteps)
		/// and a quarter of it above and below the baseline, as the browser grows a synthetic bold symbol's outline (Edge's bold 9 px "✓" is
		/// 8 x 8 px where the regular face is 7 x 7). Half the offset above and below drew a faint row above Edge's tick; a quarter gives Edge's
		/// ink rows and columns in every ticked box of 00, 03 and 06 but where Edge's light-theme colour fringes add a column
		/// </summary>
		public static void DrawBoldGlyphs(Graphics g, string text, Font font, Color color, float x, float baseline, float spacing)
		{
			if (string.IsNullOrEmpty(text))
			{
				return;
			}

			Font face = MockupText.FaceOf(font);
			float bold = BoldOffset(font, g);
			float quarter = bold / 4f;
			int steps = MockupText.BoldSteps(bold);
			TextRenderingHint hint = g.TextRenderingHint;
			try
			{
				g.TextRenderingHint = Hint;
				float cell = face.GetHeight(g) * 2f;
				float ascent = DrawnAscent(face, g);
				float top = baseline - ascent;
				StringFormat format = LineFormat(false);
				using (SolidBrush brush = new SolidBrush(color))
				{
					foreach (string piece in spacing == 0f ? new[] { text } : text.Select(c => c.ToString()))
					{
						foreach (float dy in new[] { -quarter, quarter })
						{
							for (int step = 0; step <= steps; step++)
							{
								PaintTarget.DrawString(g, piece, face, brush, new RectangleF(x + MockupText.BoldShift(bold, step, steps), top + dy, 100000f, cell), format, ascent);
							}
						}

						x += MockupText.Width(piece, font) + spacing;
					}
				}
			}
			finally
			{
				g.TextRenderingHint = hint;
			}
		}

		/// <summary>
		/// The lines a text wraps to at a width. A line breaks only where the language allows a break (README section 3): after a space, and
		/// between two characters of which one is a Chinese, Japanese or Korean ideograph, but never before a closing mark or after an opening
		/// one (UAX #14's rule for those, as the browser applies it). A word is never split: a word wider than the width stands alone on its line,
		/// unless anywhere (CSS overflow-wrap: anywhere, the cut-name tooltip): then it breaks between any two of its characters where it must
		/// </summary>
		public static IReadOnlyList<string> Wrap(string text, Font font, float width, bool anywhere = false)
		{
			List<string> lines = new List<string>();
			if (string.IsNullOrEmpty(text))
			{
				return lines;
			}

			Graphics g = MockupText.Measuring;
			foreach (string paragraph in text.Replace("\r\n", "\n").Split('\n'))
			{
				string line = string.Empty;
				foreach (string piece in MockupText.BreakPieces(paragraph))
				{
					string candidate = line + piece;
					if (line.Length > 0 && MockupText.Width(g, candidate.TrimEnd(' '), font) > width)
					{
						lines.Add(line.TrimEnd(' '));
						line = piece;
					}
					else
					{
						line = candidate;
					}
				}

				lines.Add(line.TrimEnd(' '));
			}

			if (anywhere)
			{
				return MockupText.SplitWide(lines, g, font, width);
			}

			return lines;
		}

		// Each line wider than the width broken between characters, as many on a line as fit (at least one)
		private static List<string> SplitWide(List<string> lines, Graphics g, Font font, float width)
		{
			List<string> split = new List<string>();
			foreach (string line in lines)
			{
				string rest = line;
				while (rest.Length > MockupText.NextChar(rest, 0) && MockupText.Width(g, rest, font) > width)
				{
					// Whole characters only: a surrogate pair (an emoji in a name) is never split (note 9)
					int take = MockupText.NextChar(rest, 0);
					while (take < rest.Length && MockupText.Width(g, rest.Substring(0, MockupText.NextChar(rest, take)).TrimEnd(' '), font) <= width)
					{
						take = MockupText.NextChar(rest, take);
					}

					split.Add(rest.Substring(0, take).TrimEnd(' '));
					rest = rest.Substring(take).TrimStart(' ');
				}

				split.Add(rest);
			}

			return split;
		}

		// Where the character after the one at i starts: past a surrogate pair whole
		private static int NextChar(string text, int i)
		{
			return i + (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? 2 : 1);
		}

		/// <summary>A paragraph cut at every place a line may break: each piece keeps its trailing space.</summary>
		public static IReadOnlyList<string> BreakPieces(string paragraph)
		{
			List<string> pieces = new List<string>();
			StringBuilder piece = new StringBuilder();
			HashSet<int> whole = MockupText.InsideNames(paragraph);
			for (int i = 0; i < paragraph.Length; i++)
			{
				char c = paragraph[i];
				piece.Append(c);
				bool last = i == paragraph.Length - 1;
				if (!last && !whole.Contains(i) && MockupText.BreakAfter(i > 0 ? paragraph[i - 1] : ' ', c, paragraph[i + 1]))
				{
					pieces.Add(piece.ToString());
					piece.Clear();
				}
			}

			if (piece.Length > 0)
			{
				pieces.Add(piece.ToString());
			}

			return pieces;
		}

		// The product's name is one word: no line breaks at its hyphens (the coordinator's od decision of 2026-12-08T03:30Z; README section 3,
		// a word is never split), with the endings Finnish ("in") and the Scandinavian languages ("s") write onto it; the older program's name, which
		// the import's texts hold, and its short form "EVE-O" too (the coordinator, 2026-12-08T03:53Z)
		private static readonly string[] WholeNames = { "EVE-BridgeView", "EVE-BridgeViewin", "EVE-BridgeViews", "EVE-O-Preview", "EVE-O" };

		// The places inside a name that keeps whole: no break after them. A name counts only as a word of its own, with no letter or digit of
		// a spaced script right before or after it: German's "EVE-Ordner" (the EVE folder) is not the short name and may break after its
		// hyphen; an ideograph, kana or hangul beside it is a word of its own (UAX #14 ID, CJ, H2, H3): Chinese writes "在EVE-O也" with no space
		// (the reviewc)
		private static HashSet<int> InsideNames(string paragraph)
		{
			HashSet<int> inside = new HashSet<int>();
			foreach (string name in MockupText.WholeNames)
			{
				for (int at = paragraph.IndexOf(name, StringComparison.Ordinal); at >= 0; at = paragraph.IndexOf(name, at + name.Length, StringComparison.Ordinal))
				{
					int end = at + name.Length;
					if ((at > 0 && MockupText.InWord(paragraph[at - 1])) || (end < paragraph.Length && MockupText.InWord(paragraph[end])))
					{
						continue;
					}

					for (int i = at; i < end - 1; i++)
					{
						inside.Add(i);
					}
				}
			}

			return inside;
		}

		// A letter or digit that joins a name into a longer word: not an ideograph, kana or hangul syllable
		private static bool InWord(char c)
		{
			return char.IsLetterOrDigit(c) && !MockupText.IsIdeograph(c) && !MockupText.IsJamo(c);
		}

		// Whether a line may break between c and next (prev before c; a space at the paragraph's start): after spaces, around CJK ideographs,
		// and after a hyphen or dash as the browser breaks (UAX #14)
		private static bool BreakAfter(char prev, char c, char next)
		{
			if (next == ' ')
			{
				return false;
			}

			if (c == ' ')
			{
				return true;
			}

			// No break beside a no-break space (UAX #14 GL: the French texts' space before ":", ";", "!", "?", "%" and inside « »; the
			// coordinator's od decision of 2026-12-08T03:30Z)
			if (MockupText.IsNoBreakSpace(c) || MockupText.IsNoBreakSpace(next))
			{
				return false;
			}

			// No line starts with a hyphen or a closing mark (LB21, LB13); an em dash takes a break before it (LB31)
			if (MockupText.IsHyphen(next) || MockupText.IsClosing(next))
			{
				return false;
			}

			if (next == '—')
			{
				return c != '—' && !MockupText.IsOpening(c);
			}

			// After a hyphen: not before a digit ("-5", LB25), nor after one that starts a word ("-Wort", LB20a, which takes U+2010 too;
			// the); after a dash always
			if (c == '-')
			{
				return !char.IsDigit(next) && prev != ' ';
			}

			if (c == '‐')
			{
				return prev != ' ';
			}

			if (MockupText.IsHyphen(c) || c == '—')
			{
				return true;
			}

			// Conjoining hangul jamo make one syllable with their neighbour (LB26, LB27): no break inside it; beside other text as an ideograph
			if ((MockupText.IsJamo(c) && (MockupText.IsJamo(next) || MockupText.IsHangulSyllable(next)))
				|| (MockupText.IsJamo(next) && MockupText.IsHangulSyllable(c)))
			{
				return false;
			}

			if (!MockupText.IsIdeograph(c) && !MockupText.IsIdeograph(next) && !MockupText.IsJamo(c) && !MockupText.IsJamo(next))
			{
				return false;
			}

			return !MockupText.IsClosing(next) && !MockupText.IsOpening(c);
		}

		// UAX #14 class GL's spaces: the no-break space, the narrow one and the figure space
		private static bool IsNoBreakSpace(char c)
		{
			return c == '\u00A0' || c == '\u202F' || c == '\u2007';
		}

		// UAX #14 classes HY and BA's hyphens: the hyphen-minus, the hyphen, the en dash
		private static bool IsHyphen(char c)
		{
			return c == '-' || c == '‐' || c == '–';
		}

		private static bool IsIdeograph(char c)
		{
			return (c >= '⺀' && c <= '鿿') || (c >= '가' && c <= '힯') || (c >= '豈' && c <= '﫿') || (c >= '＀' && c <= '￯');
		}

		// UAX #14 classes JL, JV, JT: the conjoining hangul jamo (U+1100-11FF and their extensions A and B; the 3d review's low note)
		private static bool IsJamo(char c)
		{
			return (c >= 'ᄀ' && c <= 'ᇿ') || (c >= 'ꥠ' && c <= '꥿') || (c >= 'ힰ' && c <= '퟿');
		}

		// UAX #14 classes H2 and H3: a hangul syllable
		private static bool IsHangulSyllable(char c)
		{
			return c >= '가' && c <= '힣';
		}

		// UAX #14 classes CL, CP, EX, IS, NS of the CJK texts: no line starts with one
		private static bool IsClosing(char c)
		{
			return "，。、．：；！？）」』】》〉〕〗〙〛’”…‥ー々〻～·・%)]},.:;!?".IndexOf(c) >= 0;
		}

		// UAX #14 class OP: no line ends with one
		private static bool IsOpening(char c)
		{
			return "（「『【《〈〔〖〘〚‘“([{".IndexOf(c) >= 0;
		}

		/// <summary>A wrapped text: its lines from top, one line box of lineHeight each (the CSS line height), each at most width wide.</summary>
		public static void DrawWrapped(Graphics g, string text, Font font, Color color, float x, float top, float width, float lineHeight)
		{
			IReadOnlyList<string> lines = MockupText.Wrap(text, font, width);
			for (int i = 0; i < lines.Count; i++)
			{
				MockupText.DrawLine(g, lines[i], font, color, x, top + (i * lineHeight), lineHeight);
			}
		}
	}
}
