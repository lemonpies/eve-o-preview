using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The game log markers' icons (game-log design, section 4) as the Dummy preview draws them: a small button-shaped box, as the settings
	// window's own buttons are (flat fill, a 1 px border, square corners), holding the status's symbol from the one icon registry (a marker
	// glyph, or CCP's picture for the warp effects, the neutralizer, the nosferatu and the ECM jam: MarkerIcon.Picture.cs) in the status's
	// symbol colour (the Status markers tab's, StatusLooks.SymbolColour), taken toward black or white where that colour would vanish in the
	// box (MarkerIcon.Legible: the default white in the light theme's box). The box's colours come from the settings window's palette
	// (UiPalette), so the box follows its dark or light theme; it is opaque, so the icon reads on any client picture
	public static partial class MarkerIcon
	{
		// The markers that ask for attention (the urgent statuses: the warp effects, the neutralizer and the nosferatu, the ECM jam,
		// Disconnected, Decloaked and Aggression) stand in the accent's box, as the GUI draws a checked control; all others in a plain button's
		public static bool IsUrgent(GameLogMarkerKind kind)
		{
			switch (kind)
			{
				case GameLogMarkerKind.Disconnected:
				case GameLogMarkerKind.Decloak:
				case GameLogMarkerKind.Aggression:
				case GameLogMarkerKind.WarpScramble:
				case GameLogMarkerKind.WarpDisruption:
				case GameLogMarkerKind.DidntWarp:
				case GameLogMarkerKind.NeutralizerOnYou:
				case GameLogMarkerKind.NosferatuOnYou:
				case GameLogMarkerKind.EcmJammed:
					return true;
				default:
					return false;
			}
		}

		public static Color BoxBack(GameLogMarkerKind kind, UiPalette palette)
		{
			return MarkerIcon.IsUrgent(kind) ? palette.AccentSoft : palette.ButtonBack;
		}

		public static Color BoxBorder(GameLogMarkerKind kind, UiPalette palette)
		{
			return MarkerIcon.IsUrgent(kind) ? palette.Accent : palette.ButtonBorder;
		}

		// The marker's icon in its cell, in its symbol colour, with fade in [0, 1] (0 = full look, 1 = gone): it shrinks toward the cell's
		// centre and its colours blend toward fadeTarget
		public static void Draw(Graphics g, GameLogMarkerKind kind, Rectangle cell, UiPalette palette, Color symbol, double fade, Color fadeTarget)
		{
			double amount = MarkerIcon.ClampFade(fade);
			if (amount >= 1.0)
			{
				return;
			}

			Rectangle drawn = (amount > 0.0) ? MarkerIcon.ScaleCell(cell, 1.0 - amount) : cell;
			if ((drawn.Width <= 0) || (drawn.Height <= 0))
			{
				return;
			}

			Color back = MarkerIcon.BoxBack(kind, palette);
			Color border = MarkerIcon.BoxBorder(kind, palette);
			Color glyph = MarkerIcon.Legible(symbol, back);
			if (amount > 0.0)
			{
				back = MarkerIcon.BlendColour(back, fadeTarget, amount);
				border = MarkerIcon.BlendColour(border, fadeTarget, amount);
				glyph = MarkerIcon.BlendColour(glyph, fadeTarget, amount);
			}

			GraphicsState saved = g.Save();
			try
			{
				MarkerIcon.DrawBox(g, drawn, back, border);
				Image picture = MarkerIcon.PictureOf(kind);
				if (picture != null)
				{
					MarkerIcon.DrawPicture(g, drawn, picture, amount, fadeTarget);
					return;
				}

				Rectangle inner = MarkerIcon.GlyphBox(drawn);
				if ((inner.Width > 0) && (inner.Height > 0))
				{
					MarkerIcon.DrawGlyph(g, MarkerIcon.GlyphOf(kind), cell, inner, glyph);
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

		// The glyph into inner. A fading icon's glyph is drawn at the whole cell's place, scaled about it onto inner by the Graphics: the icon
		// paths' cache (SvgIcon.PlacedPaths) then keeps the one place of the cell, and a step of the fade adds no place of its own to it,
		// which would push the settings window's icons out of it. The caller saves and restores the Graphics' state
		private static void DrawGlyph(Graphics g, Windowless.IconName icon, Rectangle cell, Rectangle inner, Color colour)
		{
			Rectangle full = MarkerIcon.GlyphBox(cell);
			if ((full != inner) && (full.Width > 0) && (full.Height > 0))
			{
				MarkerIcon.ScaleOnto(g, full, inner);
				Windowless.IconRegistry.Draw(g, icon, full, colour);
				return;
			}

			Windowless.IconRegistry.Draw(g, icon, inner, colour);
		}

		// The transform that lays the rectangle from exactly onto the rectangle onto
		private static void ScaleOnto(Graphics g, Rectangle from, Rectangle onto)
		{
			g.TranslateTransform(onto.X, onto.Y);
			g.ScaleTransform(onto.Width / (float)from.Width, onto.Height / (float)from.Height);
			g.TranslateTransform(-from.X, -from.Y);
		}

		// Below the minimum size: a dot with the box's fill and a ring in the symbol's colour. It tells that a marker is there
		public static void DrawDot(Graphics g, Rectangle cell, GameLogMarkerKind kind, UiPalette palette, Color symbol, double fade, Color fadeTarget)
		{
			double amount = MarkerIcon.ClampFade(fade);
			if (amount >= 1.0)
			{
				return;
			}

			Rectangle drawn = (amount > 0.0) ? MarkerIcon.ScaleCell(cell, 1.0 - amount) : cell;
			if ((drawn.Width <= 0) || (drawn.Height <= 0))
			{
				return;
			}

			Color back = MarkerIcon.BoxBack(kind, palette);
			Color glyph = MarkerIcon.Legible(symbol, back);
			if (amount > 0.0)
			{
				back = MarkerIcon.BlendColour(back, fadeTarget, amount);
				glyph = MarkerIcon.BlendColour(glyph, fadeTarget, amount);
			}

			GraphicsState saved = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				float inset = Math.Min(0.75f, Math.Min(drawn.Width, drawn.Height) / 4f);
				RectangleF ring = new RectangleF(drawn.X + inset, drawn.Y + inset, drawn.Width - (2f * inset), drawn.Height - (2f * inset));
				float penWidth = (amount > 0.0) ? Math.Max(0.5f, 1.5f * (float)(1.0 - amount)) : 1.5f;
				using (Brush brush = new SolidBrush(back))
				using (Pen pen = new Pen(glyph, penWidth))
				{
					g.FillEllipse(brush, ring);
					g.DrawEllipse(pen, ring);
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

			Rectangle drawn = (amount > 0.0) ? MarkerIcon.ScaleCell(cell, 1.0 - amount) : cell;
			if ((drawn.Width <= 0) || (drawn.Height <= 0))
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
				MarkerIcon.DrawBox(g, drawn, back, border);
				// DrawFittedText subtracts 2 * MoreTextPad (4 px) from width and scales by height
				if ((drawn.Width > 4) && (drawn.Height > 4))
				{
					MarkerIcon.DrawFittedText(g, "+" + hidden, drawn, text);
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

		private static Rectangle ScaleCell(Rectangle cell, double scale)
		{
			int width = (int)Math.Round(cell.Width * scale);
			int height = (int)Math.Round(cell.Height * scale);
			if ((width <= 0) || (height <= 0))
			{
				return Rectangle.Empty;
			}

			int x = cell.X + ((cell.Width - width) / 2);
			int y = cell.Y + ((cell.Height - height) / 2);
			return new Rectangle(x, y, width, height);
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
