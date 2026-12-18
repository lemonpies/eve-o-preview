using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View.Windowless
{
	// A status's bleed as a picture the Dummy canvas lays over its inside (NineCellElement.Bleed): the live previews' glow (OverlayLayout.
	// GlowPixels) in straight alpha, at the top of its pulse for the pulsing shape, drawn at the pulse's level
	internal static class GlowPicture
	{
		// One status effect's glow with a preview's own alpha of it (OverlayLayout.GlowPixels, straight: an ordinary window draws it with
		// plain alpha), at the top of its pulse for the pulsing shape. The caller disposes it
		internal static Bitmap Make(Size size, BleedLook look, bool pulse)
		{
			int[] pixels = OverlayLayout.GlowPixels(size.Width, size.Height, look, pulse, premultiplied: false);
			Bitmap glow = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			System.Drawing.Imaging.BitmapData data = glow.LockBits(new Rectangle(Point.Empty, size), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			try
			{
				for (int y = 0; y < size.Height; y++)
				{
					System.Runtime.InteropServices.Marshal.Copy(pixels, y * size.Width, data.Scan0 + (y * data.Stride), size.Width);
				}
			}
			finally
			{
				glow.UnlockBits(data);
			}

			return glow;
		}

		// The glow over the picture, its alpha times the pulse's level (1: all of it), one pixel of it to one pixel
		internal static void Draw(Graphics g, Bitmap glow, double level)
		{
			Rectangle all = new Rectangle(Point.Empty, glow.Size);
			GraphicsState saved = g.Save();
			try
			{
				g.InterpolationMode = InterpolationMode.NearestNeighbor;
				g.PixelOffsetMode = PixelOffsetMode.Half;
				if (level >= 1.0)
				{
					g.DrawImage(glow, all, 0, 0, glow.Width, glow.Height, GraphicsUnit.Pixel);
					return;
				}

				using (System.Drawing.Imaging.ImageAttributes faded = new System.Drawing.Imaging.ImageAttributes())
				{
					faded.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = (float)Math.Max(0.0, level) });
					g.DrawImage(glow, all, 0, 0, glow.Width, glow.Height, GraphicsUnit.Pixel, faded);
				}
			}
			finally
			{
				g.Restore(saved);
			}
		}
	}
}
