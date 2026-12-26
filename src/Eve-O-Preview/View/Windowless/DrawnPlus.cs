using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The "+" of an add button (04's and 07's .btn.ico-add), drawn as a shape whose middle is the middle of the button: as a text, Segoe
	/// UI's "+" stood on its baseline, 1 to 2 px under the middle. The drawings' symbol i-plus is this shape at 100 %; larger, an icon's own
	/// scaling would put its bars between px, which Outline avoids
	/// </summary>
	internal static class DrawnPlus
	{
		// The bars in px at 100 %: 8 long, and as thick as the strokes of the "×" on a member's remove button (IconRegistry.CrossStrokes)
		private const float Length = 8f;
		private const float Thickness = 1.25f;

		public static void Paint(PaintContext context, RectangleF button, Ink ink)
		{
			Graphics g = context.Graphics;
			SmoothingMode smoothing = g.SmoothingMode;
			PixelOffsetMode offset = g.PixelOffsetMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.Half;
			// One outline, so a see-through colour is no darker where the bars cross
			PaintTarget.FillPolygon(g, context.Palette.Brush(ink), DrawnPlus.Outline(context.Device(button), context.Scale));
			g.PixelOffsetMode = offset;
			g.SmoothingMode = smoothing;
		}

		/// <summary>
		/// The "+"'s twelve corners in a button's device rectangle, its middle exactly the rectangle's. Both bars are the even number of px
		/// nearest to the scale's own thickness, at least 2: whole px where the button's side is even (both at 100 % and 200 %), and where it is
		/// odd (27 px at 150 %) half a px on each side of a whole one, which GDI+ and Direct2D both draw evenly. One thickness a scale, whatever
		/// row the button stands in: a row's px height changes by 1 at 125 %
		/// </summary>
		public static PointF[] Outline(Rectangle device, float scale)
		{
			float half = DrawnPlus.Fitting(Thickness * scale, 0) / 2f, arm = DrawnPlus.Fitting(Length * scale, device.Width) / 2f;
			float x = device.Left + (device.Width / 2f), y = device.Top + (device.Height / 2f);
			return new[]
			{
				new PointF(x - half, y - arm), new PointF(x + half, y - arm), new PointF(x + half, y - half), new PointF(x + arm, y - half),
				new PointF(x + arm, y + half), new PointF(x + half, y + half), new PointF(x + half, y + arm), new PointF(x - half, y + arm),
				new PointF(x - half, y + half), new PointF(x - arm, y + half), new PointF(x - arm, y - half), new PointF(x - half, y - half),
			};
		}

		// The whole number nearest to a length that is even where the box is even and odd where it is odd, the smaller of two as near; at least 1
		private static int Fitting(float length, int box)
		{
			int odd = box % 2;
			int below = (2 * (int)Math.Floor((length - odd) / 2f)) + odd;
			int fitting = length - below <= below + 2 - length ? below : below + 2;
			return fitting > 0 ? fitting : fitting + 2;
		}
	}
}
