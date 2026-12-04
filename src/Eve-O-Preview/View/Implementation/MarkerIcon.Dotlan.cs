using System.Drawing;

namespace EveOPreview.View
{
	// The Dotlan button's face (redrawn to the design): four systems of a star map joined by their gates in a loop, the top right one
	// ringed as the system you are in, in the chamfered box of MarkerIcon.Chamfer.cs. The gates to the ringed system stop at its ring. No
	// CCP symbol and no Dotlan logo is in it
	public static partial class MarkerIcon
	{
		private const float DotlanStroke = 1.15f;

		// pressed: drawn as the GUI draws a checked control (the accent colours), for as long as the left button is down on it
		public static void DrawDotlanButton(Graphics g, Rectangle cell, UiPalette palette, bool pressed)
		{
			MarkerIcon.DrawChamferButton(g, cell, palette, pressed, MarkerIcon.DotlanGlyph);
		}

		private static void DotlanGlyph(Graphics g, Color colour)
		{
			using (Pen pen = MarkerIcon.GlyphPen(colour, DotlanStroke))
			using (Brush dot = new SolidBrush(colour))
			{
				g.DrawLine(pen, 4.3f, 6.8f, 7.7f, 6.084f);
				g.DrawLine(pen, 4.3f, 6.8f, 5.4f, 11.8f);
				g.DrawLine(pen, 5.4f, 11.8f, 10.8f, 10.7f);
				g.DrawLine(pen, 10.8f, 10.7f, 10.364f, 7.922f);

				MarkerIcon.RingAt(g, pen, 10f, 5.6f, 2.35f);

				MarkerIcon.DotAt(g, dot, 10f, 5.6f, 0.95f);
				MarkerIcon.DotAt(g, dot, 4.3f, 6.8f, 1.05f);
				MarkerIcon.DotAt(g, dot, 5.4f, 11.8f, 1.05f);
				MarkerIcon.DotAt(g, dot, 10.8f, 10.7f, 1.05f);
			}
		}

		private static void RingAt(Graphics g, Pen pen, float x, float y, float radius)
		{
			g.DrawEllipse(pen, x - radius, y - radius, 2f * radius, 2f * radius);
		}

		private static void DotAt(Graphics g, Brush brush, float x, float y, float radius)
		{
			g.FillEllipse(brush, x - radius, y - radius, 2f * radius, 2f * radius);
		}
	}
}
