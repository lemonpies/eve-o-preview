using System.Drawing;

namespace EveOPreview.View
{
	// The intel button's face (redrawn to the design): three staggered lines, the rows of the text the player copied, and an arrow
	// running out to the north-east, the lookup, in the chamfered box of MarkerIcon.Chamfer.cs. No CCP symbol is in it: CCP's Developer
	// License Agreement 7.3 forbids combining a CCP mark with another symbol (section 7)
	public static partial class MarkerIcon
	{
		private const float IntelStroke = 1.2f;

		// pressed: drawn as the GUI draws a checked control (the accent colours), for as long as the left button is down on it
		public static void DrawIntelButton(Graphics g, Rectangle cell, UiPalette palette, bool pressed)
		{
			MarkerIcon.DrawChamferButton(g, cell, palette, pressed, MarkerIcon.IntelGlyph);
		}

		private static void IntelGlyph(Graphics g, Color colour)
		{
			using (Pen pen = MarkerIcon.GlyphPen(colour, IntelStroke))
			{
				g.DrawLine(pen, 3.4f, 5.6f, 6.7f, 5.6f);
				g.DrawLine(pen, 3.4f, 8.5f, 7.8f, 8.5f);
				g.DrawLine(pen, 3.4f, 11.4f, 11.2f, 11.4f);

				g.DrawLine(pen, 9.2f, 7.4f, 12.4f, 4.2f);
				g.DrawLines(pen, new[] { new PointF(9.8f, 4f), new PointF(12.6f, 4f), new PointF(12.6f, 6.8f) });
			}
		}
	}
}
