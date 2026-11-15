using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View
{
	// The intel button's face: home style, as the markers are (official symbols only for scram, disrupt, neut and decloak). A skull over
	// a scan arc, for its three uses (a pilot's kills, a local, a d-scan), drawn in the box and colours of a settings window button. No
	// CCP symbol is in it: CCP's Developer License Agreement 7.3 forbids combining a CCP mark with another symbol (section 7)
	public static partial class MarkerIcon
	{
		// pressed: drawn as the GUI draws a checked control (the accent colours), for as long as the left button is down on it
		public static void DrawIntelButton(Graphics g, Rectangle cell, UiPalette palette, bool pressed)
		{
			MarkerIcon.DrawButtonFace(g, cell, palette, pressed, MarkerIcon.SkullOverArc);
		}

		// A button of the Intel page's windows (the intel button; and the Dotlan button): the box, and its glyph's shapes over it,
		// made here and disposed here
		private static void DrawButtonFace(Graphics g, Rectangle cell, UiPalette palette, bool pressed, Func<List<Shape>> glyphShapes)
		{
			GraphicsState saved = g.Save();
			try
			{
				MarkerIcon.DrawBox(g, cell, pressed ? palette.AccentSoft : palette.ButtonBack, pressed ? palette.Accent : palette.ButtonBorder);
				g.SmoothingMode = SmoothingMode.AntiAlias;
				g.TranslateTransform(cell.X, cell.Y);
				g.ScaleTransform(cell.Width / DesignSize, cell.Height / DesignSize);
				List<Shape> shapes = glyphShapes();
				try
				{
					Color glyph = pressed ? palette.Accent : palette.BodyText;
					foreach (Shape shape in shapes)
					{
						shape.Draw(g, glyph);
					}
				}
				finally
				{
					foreach (Shape shape in shapes)
					{
						shape.Dispose();
					}
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// A skull (the cranium, two eyes, the jaw with two teeth) over two arcs of a scan sweeping out from below
		private static List<Shape> SkullOverArc()
		{
			return new List<Shape>
			{
				MarkerIcon.Ellipse(5f, 2.5f, 6f, 5f, false, Fine),
				MarkerIcon.Ellipse(6.1f, 4.2f, 1.5f, 1.5f, true, 0f),
				MarkerIcon.Ellipse(8.4f, 4.2f, 1.5f, 1.5f, true, 0f),
				MarkerIcon.Box(6.4f, 6.9f, 3.2f, 1.9f, false, Fine),
				MarkerIcon.Line(7.47f, 7.4f, 7.47f, 8.8f, Fine),
				MarkerIcon.Line(8.53f, 7.4f, 8.53f, 8.8f, Fine),
				MarkerIcon.Arc(2.5f, 10.5f, 11f, 7f, 200f, 140f, Stroke),
				MarkerIcon.Arc(5f, 12f, 6f, 3.5f, 210f, 120f, Fine)
			};
		}

		private static Shape Arc(float x, float y, float w, float h, float start, float sweep, float width)
		{
			GraphicsPath path = new GraphicsPath();
			path.AddArc(x, y, w, h, start, sweep);
			return new Shape(path, false, width);
		}
	}
}
