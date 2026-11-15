using EveOPreview.Services;
using EveOPreview.Services.Implementation;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The colour bleed over the preview (status-effects design 3.2): the colour of the top status effect on the client, as an inset edge
	// fade and a faint wash over the whole preview, painted first, under the labels, the system name and the icon row. It paints over
	// the DWM thumbnail and changes nothing of what the thumbnail shows. Off (MarkerStyle.StatusBleed): nothing is looked at or painted
	public partial class ThumbnailOverlay
	{
		// The painted pixels of the bleed at the last size and colour, so a paint is a draw and not a computation. Disposed with the form
		private Bitmap _bleedBitmap;
		private Size _bleedSize;
		private Color _bleedColour;

		// The status effect whose colour tints the preview now, null for none (the bleed is off, no effect is on, or only an outgoing
		// neutralizer or nosferatu is). The ranking is the icon row's (GameLogRanking), and of two of one rank the newest wins
		public GameLogMarkerKind? BleedKind => this.TopBleedSlot()?.Kind;

		private MarkerSlot? TopBleedSlot()
		{
			MarkerSlot[] slots = this._markerSlots;
			if (!this._markerStyle.StatusBleed || (slots.Length == 0))
			{
				return null;
			}

			// A marker past its end is no bleed even before the refresh drops it, so the two end together
			DateTime now = this.Clock();
			MarkerSlot? best = null;
			foreach (MarkerSlot slot in slots)
			{
				if ((slot.End > now) && MarkerIcon.BleedColour(slot.Kind).HasValue && (!best.HasValue || ThumbnailOverlay.BleedBeats(slot, best.Value)))
				{
					best = slot;
				}
			}

			return best;
		}

		// The better rank first, then the newer line (the later start of the timer), then the kind's place in the enum, so the choice is
		// stable
		private static bool BleedBeats(MarkerSlot slot, MarkerSlot other)
		{
			int rank = GameLogRanking.OfMarker(slot.Kind);
			int otherRank = GameLogRanking.OfMarker(other.Kind);
			if (rank != otherRank)
			{
				return rank < otherRank;
			}

			DateTime start = slot.End - slot.Life;
			DateTime otherStart = other.End - other.Life;
			if (start != otherStart)
			{
				return start > otherStart;
			}

			return slot.Kind < other.Kind;
		}

		private void ShowBleed(PaintEventArgs e)
		{
			MarkerSlot? top = this.TopBleedSlot();
			Size size = this.ClientSize;
			if (!top.HasValue || (size.Width <= 0) || (size.Height <= 0))
			{
				return;
			}

			Color colour = MarkerIcon.BleedColour(top.Value.Kind).Value;
			if ((this._bleedBitmap == null) || (this._bleedSize != size) || (this._bleedColour != colour))
			{
				this._bleedBitmap?.Dispose();
				this._bleedBitmap = ThumbnailOverlay.BuildBleed(size, colour);
				this._bleedSize = size;
				this._bleedColour = colour;
			}

			// One image pixel to one pixel, whatever the resolution the bitmap or the graphics carry
			GraphicsState saved = e.Graphics.Save();
			try
			{
				e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
				e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
				e.Graphics.DrawImage(this._bleedBitmap, new Rectangle(Point.Empty, size), 0, 0, size.Width, size.Height, GraphicsUnit.Pixel);
			}
			finally
			{
				e.Graphics.Restore(saved);
			}
		}

		// The pixels the colour covers (OverlayLayout.Bleed*): the others are see-through, so the overlay's key colour keeps showing the client
		private static Bitmap BuildBleed(Size size, Color colour)
		{
			int fadeWidth = OverlayLayout.BleedFadeWidth(size.Width, size.Height);
			int spread = OverlayLayout.BleedSpreadWidth(size.Width, size.Height);
			double wash = OverlayLayout.BleedCoverageOf(0.0);
			int argb = colour.ToArgb();
			int[] pixels = new int[size.Width * size.Height];
			for (int y = 0; y < size.Height; y++)
			{
				for (int x = 0; x < size.Width; x++)
				{
					int distance = Math.Min(Math.Min(x, y), Math.Min(size.Width - 1 - x, size.Height - 1 - y));
					double coverage = (distance < fadeWidth) ? OverlayLayout.BleedCoverageOf(OverlayLayout.BleedFade(distance, fadeWidth, spread)) : wash;
					if (OverlayLayout.BleedPainted(x, y, coverage))
					{
						pixels[(y * size.Width) + x] = argb;
					}
				}
			}

			Bitmap bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
			BitmapData data = bitmap.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
			try
			{
				Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
			}
			finally
			{
				bitmap.UnlockBits(data);
			}

			return bitmap;
		}

		private void DisposeBleed()
		{
			this._bleedBitmap?.Dispose();
			this._bleedBitmap = null;
		}
	}
}
