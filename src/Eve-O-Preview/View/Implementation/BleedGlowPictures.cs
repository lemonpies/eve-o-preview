using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace EveOPreview.View
{
	// The glow windows' pictures (BleedGlowWindow), one for each size, look and shape that a window shows now, shared by every window that
	// shows the same: previews in a grid share one size, so a fleet scrammed at once makes one picture, not one per preview. A window
	// takes its picture when it needs a new one and gives it back when it needs another or closes; the picture goes with the last window
	// that gave it back. Thread-static, as the fade timer (MarkerFadeTimer): the UI thread's windows share one, while parallel test
	// threads each own theirs
	internal sealed class BleedGlowPictures
	{
		[ThreadStatic]
		private static BleedGlowPictures _shared;

		public static BleedGlowPictures Shared => BleedGlowPictures._shared ??= new BleedGlowPictures();

		private sealed class Entry
		{
			public Bitmap Picture;
			public int Users;
		}

		private readonly Dictionary<(Size Size, BleedLook Look, bool Pulsing), Entry> _entries = new Dictionary<(Size Size, BleedLook Look, bool Pulsing), Entry>();

		// Test seam: how many pictures are kept now
		internal int Count => this._entries.Count;

		// The picture of a size, look and shape, premultiplied, made when no window shows it now; built says whether this call made it.
		// The caller gives it back with Release, and never disposes it
		public Bitmap Take(Size size, BleedLook look, bool pulsing, out bool built)
		{
			(Size, BleedLook, bool) key = (size, look, pulsing);
			if (!this._entries.TryGetValue(key, out Entry entry))
			{
				entry = new Entry { Picture = BleedGlowPictures.Build(size, look, pulsing) };
				this._entries[key] = entry;
				built = true;
			}
			else
			{
				built = false;
			}

			entry.Users++;
			return entry.Picture;
		}

		// A window no longer shows that picture: it goes once no window does
		public void Release(Size size, BleedLook look, bool pulsing)
		{
			(Size, BleedLook, bool) key = (size, look, pulsing);
			if (!this._entries.TryGetValue(key, out Entry entry))
			{
				return;
			}

			entry.Users--;
			if (entry.Users <= 0)
			{
				this._entries.Remove(key);
				entry.Picture.Dispose();
			}
		}

		private static Bitmap Build(Size size, BleedLook look, bool pulsing)
		{
			int[] pixels = OverlayLayout.GlowPixels(size.Width, size.Height, look, pulsing, premultiplied: true);
			Bitmap picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
			BitmapData data = picture.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
			try
			{
				for (int y = 0; y < size.Height; y++)
				{
					Marshal.Copy(pixels, y * size.Width, data.Scan0 + (y * data.Stride), size.Width);
				}
			}
			finally
			{
				picture.UnlockBits(data);
			}

			return picture;
		}
	}
}
