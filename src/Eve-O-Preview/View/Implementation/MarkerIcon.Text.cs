using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View
{
	// The ISK counter's text (game-log design 4): drawn in the body text colour of the theme, in a plain button box as tall as an icon
	// of the row, so it reads on any client picture as the icons do. Measured from the path itself, so the box is known without a Graphics
	public static partial class MarkerIcon
	{
		// The text's em size in an icon's height, as the "+N" cell has it
		private const float TextEm = 0.62f;

		// The room between the box's edge and the text
		private const int TextPad = 4;

		// The same in the "+N" cell, whose size is the icon's: the box's border and a pixel
		private const int MoreTextPad = 2;

		// The box the text needs when it is as tall as an icon of the given height
		public static Size MeasureText(string text, int height)
		{
			using (GraphicsPath path = MarkerIcon.TextPath(text, height))
			{
				RectangleF bounds = path.GetBounds();
				return new Size((int)Math.Ceiling(bounds.Width) + (2 * TextPad), height);
			}
		}

		public static void DrawText(Graphics g, string text, Rectangle box, UiPalette palette)
		{
			GraphicsState saved = g.Save();
			try
			{
				MarkerIcon.DrawBox(g, box, palette.ButtonBack, palette.ButtonBorder);
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = MarkerIcon.TextPath(text, box.Height))
				using (Brush brush = new SolidBrush(palette.BodyText))
				{
					RectangleF bounds = path.GetBounds();
					g.TranslateTransform(box.X + TextPad - bounds.X, box.Y + ((box.Height - bounds.Height) / 2f) - bounds.Y);
					g.FillPath(brush, path);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		// The text centred in the cell, made smaller when it is wider than the cell has room for
		private static void DrawFittedText(Graphics g, string text, Rectangle cell, Color colour)
		{
			GraphicsState saved = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = MarkerIcon.TextPath(text, cell.Height))
				using (Brush brush = new SolidBrush(colour))
				{
					RectangleF bounds = path.GetBounds();
					float room = cell.Width - (2f * MoreTextPad);
					float scale = (bounds.Width > room) ? room / bounds.Width : 1f;
					g.TranslateTransform(cell.X + (cell.Width / 2f), cell.Y + (cell.Height / 2f));
					g.ScaleTransform(scale, scale);
					g.TranslateTransform(-(bounds.X + (bounds.Width / 2f)), -(bounds.Y + (bounds.Height / 2f)));
					g.FillPath(brush, path);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}

		private static GraphicsPath TextPath(string text, int height)
		{
			GraphicsPath path = new GraphicsPath();
			using (FontFamily family = new FontFamily(System.Drawing.Text.GenericFontFamilies.SansSerif))
			{
				path.AddString(text, family, (int)FontStyle.Bold, height * TextEm, PointF.Empty, StringFormat.GenericTypographic);
			}

			return path;
		}
	}
}
