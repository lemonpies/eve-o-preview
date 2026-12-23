using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace EveOPreview.View
{
	// A program's window icon as plain pixels, for the Add application dialog's rows: the pool thread that read the icon copies it here and
	// disposes its bitmap at once, and the dialog makes a bitmap of its own from it. So no GDI object crosses a thread or a layer.
	// Immutable: its pixels are never handed out, only copied into a new bitmap
	public sealed class ProgramIcon
	{
		private readonly int[] _argb;

		private ProgramIcon(int width, int height, int[] argb)
		{
			this.Width = width;
			this.Height = height;
			this._argb = argb;
		}

		public int Width { get; }

		public int Height { get; }

		// The bitmap's pixels, 32-bit ARGB; null for no bitmap or an empty one. The bitmap stays the caller's
		public static ProgramIcon FromBitmap(Bitmap bitmap)
		{
			if ((bitmap == null) || (bitmap.Width <= 0) || (bitmap.Height <= 0))
			{
				return null;
			}

			int[] argb = new int[bitmap.Width * bitmap.Height];
			BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			try
			{
				for (int y = 0; y < bitmap.Height; y++)
				{
					Marshal.Copy(data.Scan0 + (y * data.Stride), argb, y * bitmap.Width, bitmap.Width);
				}
			}
			finally
			{
				bitmap.UnlockBits(data);
			}

			return new ProgramIcon(bitmap.Width, bitmap.Height, argb);
		}

		// A new bitmap of the pixels, which the caller owns and disposes
		public Bitmap ToBitmap()
		{
			Bitmap bitmap = new Bitmap(this.Width, this.Height, PixelFormat.Format32bppArgb);
			BitmapData data = bitmap.LockBits(new Rectangle(0, 0, this.Width, this.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
			try
			{
				for (int y = 0; y < this.Height; y++)
				{
					Marshal.Copy(this._argb, y * this.Width, data.Scan0 + (y * data.Stride), this.Width);
				}
			}
			finally
			{
				bitmap.UnlockBits(data);
			}

			return bitmap;
		}
	}
}
