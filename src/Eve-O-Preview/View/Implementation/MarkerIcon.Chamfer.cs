using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View
{
	// The box the intel and the Dotlan button share (the redesign of 2026-12-04): the whole cell in the button colour, opaque, and over
	// it an outline with the top-left and the bottom-right corner cut, in the 16 by 16 design grid. The outline and the glyph are drawn
	// together, so a pressed button shrinks as one piece
	public static partial class MarkerIcon
	{
		// The outline's width on the grid, and the size of the pressed drawing (about the cell's centre)
		private const float ChamferStroke = 1.2f;
		private const float PressedScale = 0.92f;

		// The outline's corners, inset by half its width so the stroke stays inside the grid
		private static GraphicsPath ChamferPath()
		{
			GraphicsPath path = new GraphicsPath();
			path.AddPolygon(new[]
			{
				new PointF(3.5f, 0.6f),
				new PointF(15.4f, 0.6f),
				new PointF(15.4f, 12.5f),
				new PointF(12.5f, 15.4f),
				new PointF(0.6f, 15.4f),
				new PointF(0.6f, 3.5f)
			});
			return path;
		}

		// A button of the Intel page's windows (the intel button; and the Dotlan button): the cell filled, then the outline and the
		// glyph in the grid, which drawGlyph draws in the colour it is given. Pressed: drawn as the GUI draws a checked control (the
		// accent colours), for as long as the left button is down on it
		private static void DrawChamferButton(Graphics g, Rectangle cell, UiPalette palette, bool pressed, Action<Graphics, Color> drawGlyph)
		{
			GraphicsState saved = g.Save();
			try
			{
				using (Brush back = new SolidBrush(pressed ? palette.AccentSoft : palette.ButtonBack))
				{
					g.FillRectangle(back, cell);
				}

				g.SmoothingMode = SmoothingMode.AntiAlias;
				g.PixelOffsetMode = PixelOffsetMode.HighQuality;
				float scale = pressed ? PressedScale : 1f;
				g.TranslateTransform(cell.X + (cell.Width / 2f), cell.Y + (cell.Height / 2f));
				g.ScaleTransform(cell.Width * scale / DesignSize, cell.Height * scale / DesignSize);
				g.TranslateTransform(-DesignSize / 2f, -DesignSize / 2f);

				using (GraphicsPath outline = MarkerIcon.ChamferPath())
				using (Pen pen = new Pen(pressed ? palette.Accent : palette.ButtonBorder, ChamferStroke) { LineJoin = LineJoin.Round })
				{
					g.DrawPath(pen, outline);
				}

				drawGlyph(g, pressed ? palette.Accent : palette.BodyText);
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// A pen of the glyphs: round ends and joins
		private static Pen GlyphPen(Color colour, float width)
		{
			return new Pen(colour, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
		}
	}
}
