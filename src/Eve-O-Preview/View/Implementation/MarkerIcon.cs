using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The game log markers' icons (game-log design, section 4) as the Dummy preview draws them: the status's symbol from the one icon
	// registry (a marker glyph, or CCP's picture for the warp effects, the neutralizer, the nosferatu and the ECM jam: MarkerIcon.Picture.cs)
	// in the status's symbol colour (the Status markers tab's, StatusLooks.SymbolColour), drawn straight onto the overlay with no box
	// behind it: the overlay's transparency key shows through everywhere but the symbol itself. The "+N" and the ISK counter keep their
	// plain button box (UiPalette, so it follows the settings window's dark or light theme)
	public static partial class MarkerIcon
	{
		// The marker's icon in its cell, in its symbol colour, with fade in [0, 1] (0 = full look, 1 = gone): always at the cell's full size,
		// its colours blending toward fadeTarget (a pulse dims it to a share of it, an ending symbol fades all the way)
		public static void Draw(Graphics g, GameLogMarkerKind kind, Rectangle cell, Color symbol, double fade, Color fadeTarget)
		{
			double amount = MarkerIcon.ClampFade(fade);
			if (amount >= 1.0)
			{
				return;
			}

			if ((cell.Width <= 0) || (cell.Height <= 0))
			{
				return;
			}

			Color glyph = (amount > 0.0) ? MarkerIcon.BlendColour(symbol, fadeTarget, amount) : symbol;

			GraphicsState saved = g.Save();
			try
			{
				Image picture = MarkerIcon.PictureOf(kind);
				if (picture != null)
				{
					MarkerIcon.DrawPicture(g, cell, picture, amount, fadeTarget);
					return;
				}

				Rectangle inner = MarkerIcon.GlyphBox(cell);
				if ((inner.Width > 0) && (inner.Height > 0))
				{
					Windowless.IconRegistry.Draw(g, MarkerIcon.GlyphOf(kind), inner, glyph);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// Where a glyph stands in its box: the box less the room round it
		private static Rectangle GlyphBox(Rectangle box)
		{
			int inset = Math.Max(PictureMinInset, box.Width / 8);
			return Rectangle.Inflate(box, -inset, -inset);
		}

		// Below the minimum size: a dot in the symbol's colour. It tells that a marker is there
		public static void DrawDot(Graphics g, Rectangle cell, Color symbol, double fade, Color fadeTarget)
		{
			double amount = MarkerIcon.ClampFade(fade);
			if (amount >= 1.0)
			{
				return;
			}

			if ((cell.Width <= 0) || (cell.Height <= 0))
			{
				return;
			}

			Color glyph = (amount > 0.0) ? MarkerIcon.BlendColour(symbol, fadeTarget, amount) : symbol;

			GraphicsState saved = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				float inset = Math.Min(0.75f, Math.Min(cell.Width, cell.Height) / 4f);
				RectangleF ring = new RectangleF(cell.X + inset, cell.Y + inset, cell.Width - (2f * inset), cell.Height - (2f * inset));
				using (Brush brush = new SolidBrush(glyph))
				{
					g.FillEllipse(brush, ring);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// The "+N" for the markers that had no room, as text in a plain button box
		public static void DrawMore(Graphics g, Rectangle cell, int hidden, UiPalette palette)
		{
			MarkerIcon.DrawMore(g, cell, hidden, palette, 0.0, Color.Empty);
		}

		public static void DrawMore(Graphics g, Rectangle cell, int hidden, UiPalette palette, double fade, Color fadeTarget)
		{
			double amount = MarkerIcon.ClampFade(fade);
			if (amount >= 1.0)
			{
				return;
			}

			if ((cell.Width <= 0) || (cell.Height <= 0))
			{
				return;
			}

			Color back = palette.ButtonBack;
			Color border = palette.ButtonBorder;
			Color text = palette.BodyText;
			if (amount > 0.0)
			{
				back = MarkerIcon.BlendColour(back, fadeTarget, amount);
				border = MarkerIcon.BlendColour(border, fadeTarget, amount);
				text = MarkerIcon.BlendColour(text, fadeTarget, amount);
			}

			GraphicsState saved = g.Save();
			try
			{
				MarkerIcon.DrawBox(g, cell, back, border);
				// DrawFittedText subtracts 2 * MoreTextPad (4 px) from width and scales by height
				if ((cell.Width > 4) && (cell.Height > 4))
				{
					MarkerIcon.DrawFittedText(g, "+" + hidden, cell, text);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		private static double ClampFade(double fade)
		{
			if (double.IsNaN(fade) || (fade <= 0.0))
			{
				return 0.0;
			}

			return (fade >= 1.0) ? 1.0 : fade;
		}

		private static Color BlendColour(Color colour, Color target, double amount)
		{
			int r = (int)Math.Round(colour.R + ((target.R - colour.R) * amount));
			int g = (int)Math.Round(colour.G + ((target.G - colour.G) * amount));
			int b = (int)Math.Round(colour.B + ((target.B - colour.B) * amount));
			return Color.FromArgb(colour.A, MarkerIcon.ClampByte(r), MarkerIcon.ClampByte(g), MarkerIcon.ClampByte(b));
		}

		private static int ClampByte(int value)
		{
			return (value < 0) ? 0 : (value > 255) ? 255 : value;
		}

		// The box as the GUI drew a toggle button: the fill, and a 1 px border on the pixels of the cell's edge
		private static void DrawBox(Graphics g, Rectangle cell, Color back, Color border)
		{
			g.SmoothingMode = SmoothingMode.None;
			using (Brush brush = new SolidBrush(back))
			using (Pen pen = new Pen(border, 1f))
			{
				g.FillRectangle(brush, cell);
				if ((cell.Width >= 2) && (cell.Height >= 2))
				{
					g.DrawRectangle(pen, cell.X, cell.Y, cell.Width - 1, cell.Height - 1);
				}
			}
		}
	}
}
