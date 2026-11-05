using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View
{
	// The ISK counter's text (game-log design 4): drawn as outlined text in the bounty colour, as tall as an icon of the row, so it
	// reads on any client picture. Measured from the path itself, so the box is known without a Graphics
	public static partial class MarkerIcon
	{
		// The text's em size in an icon's height, as the "+N" cell has it
		private const float TextEm = 0.62f;

		// The room round the text for its outline
		private const int TextPad = 2;

		// The box the text needs when it is as tall as an icon of the given height
		public static Size MeasureText(string text, int height)
		{
			using (GraphicsPath path = MarkerIcon.TextPath(text, height))
			{
				RectangleF bounds = path.GetBounds();
				return new Size((int)Math.Ceiling(bounds.Width) + (2 * TextPad), height);
			}
		}

		public static void DrawText(Graphics g, string text, Rectangle box)
		{
			GraphicsState saved = g.Save();
			try
			{
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = MarkerIcon.TextPath(text, box.Height))
				using (Pen pen = new Pen(Outline, 2f) { LineJoin = LineJoin.Round })
				using (Brush brush = new SolidBrush(BountyColour))
				{
					RectangleF bounds = path.GetBounds();
					g.TranslateTransform(box.X + TextPad - bounds.X, box.Y + ((box.Height - bounds.Height) / 2f) - bounds.Y);
					g.DrawPath(pen, path);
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
