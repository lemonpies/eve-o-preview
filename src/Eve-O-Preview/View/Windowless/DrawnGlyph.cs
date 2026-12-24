using System;
using System.Drawing;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// Where the mock-ups' text glyphs that EVE-O draws as shapes ("×", "−", "▼": IconRegistry's drawn glyphs) stand: as the browser draws the
	/// glyph of Segoe UI, on its line's baseline (MockupText.FallbackBaseline's rule, from the font's own ascent and descent), centred on its
	/// advance (in the middle of the line's box, a "×" stood 2 px high). The metrics are written here, not read from an installed font, so the
	/// shapes stand the same on Wine
	/// </summary>
	internal static class DrawnGlyph
	{
		// Segoe UI's units: 2048 to the em; its ascent and descent, and the glyphs' advances and the "▼"'s outline in them
		private const float Em = 2048f;
		private const float Ascent = 2210f;
		private const float Descent = 514f;
		private const float CrossAdvance = 1401f;
		private const float ArrowAdvance = 1764f;
		private const float ArrowSpan = 1604f;
		private const float ArrowRise = 1434f;

		// The rows over the baseline the browser's raster starts the "×" and the "−" on at the mock-ups' sizes (10.67 to 12 px)
		private const float CrossRise = 6f;
		private const float MinusRise = 4f;

		/// <summary>The font size a "×" or a "▼" is drawn at in a box as wide as its advance.</summary>
		public static float PxOf(IconName icon, float width)
		{
			return width * Em / (icon == IconName.DropArrow ? ArrowAdvance : CrossAdvance);
		}

		/// <summary>
		/// The box a drawn glyph inks (logical px) at a font size, in its line box: the "×" 6 x 5 and the "−" 6 x 1 (IconRegistry), the "▼" as
		/// large as the font draws it, from the baseline up; null for a vector icon
		/// </summary>
		public static RectangleF? Ink(IconName icon, float px, RectangleF line)
		{
			float middle = line.Left + (line.Width / 2f);
			float baseline = DrawnGlyph.Baseline(px, line);
			switch (icon)
			{
				case IconName.Cross:
					return new RectangleF(middle - (IconRegistry.CrossWidth / 2f), baseline - CrossRise, IconRegistry.CrossWidth, IconRegistry.CrossHeight);
				case IconName.Minimize:
					return new RectangleF(middle - (IconRegistry.CrossWidth / 2f), baseline - MinusRise, IconRegistry.CrossWidth, 1f);
				case IconName.DropArrow:
					float wide = ArrowSpan * px / Em, tall = ArrowRise * px / Em;
					return new RectangleF(middle - (wide / 2f), baseline - tall, wide, tall);
				default:
					return null;
			}
		}

		/// <summary>A glyph's line box, as high as the line height, in the middle of a box (a flex box's centred text).</summary>
		public static RectangleF LineIn(RectangleF box, float lineHeight)
		{
			return new RectangleF(box.Left, box.Top + ((box.Height - lineHeight) / 2f), box.Width, lineHeight);
		}

		// The row the browser stands the baseline on: the ascent and descent each rounded, the half-leading over the text floored
		private static float Baseline(float px, RectangleF line)
		{
			float ascent = (float)Math.Round(px * Ascent / Em, MidpointRounding.AwayFromZero);
			float descent = (float)Math.Round(px * Descent / Em, MidpointRounding.AwayFromZero);
			return (float)Math.Floor(line.Top + (float)Math.Floor((line.Height - ascent - descent) / 2f) + ascent + 0.5f);
		}
	}
}
