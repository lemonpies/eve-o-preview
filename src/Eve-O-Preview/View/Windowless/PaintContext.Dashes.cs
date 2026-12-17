using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A 1 px border's ring, and a dashed one (CSS border-style: dashed; 02's Dummy canvas draws its grid lines and its parts so,
	/// 02-previews-dummy-preview-and-cycle-group-indicator.html 150-171; step 6): 3 px dashes with gaps of about 3 px, spread along each side
	/// so it starts and ends on a dash, as the browser draws a dashed side; a rounded corner is drawn whole between them
	/// </summary>
	public sealed partial class PaintContext
	{
		/// <summary>A dash of a dashed 1 px border, and the gap the dashes are spread with (logical px).</summary>
		public const float BorderDash = 3f;

		/// <summary>
		/// The gap a single dashed side's dashes are counted with (logical px): the browser draws a lone 1 px dashed side (02's Dummy canvas's
		/// guides) as 3 px dashes about 2 px apart, one every 5 px, where a dashed box's sides keep BorderDash's gaps
		/// </summary>
		public const float SideDashGap = 2f;

		/// <summary>A box's 1 px border as a path: its rounded outside less its inside, a hairline in.</summary>
		private GraphicsPath Ring(Rectangle device, int radius)
		{
			GraphicsPath ring = PaintContext.RoundedPath(device, radius);
			Rectangle inner = Rectangle.Inflate(device, -this.Hairline, -this.Hairline);
			if (inner.Width > 0 && inner.Height > 0)
			{
				using (GraphicsPath innerPath = PaintContext.RoundedPath(inner, Math.Max(0, radius - this.Hairline)))
				{
					ring.AddPath(innerPath, false);
				}
			}

			ring.FillMode = FillMode.Alternate;
			return ring;
		}

		/// <summary>A box as <see cref="Box"/> draws it, its 1 px border dashed.</summary>
		public void DashedBox(RectangleF logical, float radius, Ink? fill, Ink border)
		{
			Rectangle device = this.Device(logical);
			if (device.Width <= 0 || device.Height <= 0)
			{
				return;
			}

			this.Box(logical, radius, fill, null);
			int r = Math.Min(this.Px(radius), Math.Min(device.Width, device.Height) / 2);
			if (r > 0)
			{
				// The rounded corners whole: the ring inside each corner's square
				SmoothingMode smoothing = this.Graphics.SmoothingMode;
				PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
				GraphicsState state = this.Graphics.Save();
				this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
				this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
				using (Region corners = new Region(new Rectangle(device.Left, device.Top, r, r)))
				using (GraphicsPath ring = this.Ring(device, r))
				{
					corners.Union(new Rectangle(device.Right - r, device.Top, r, r));
					corners.Union(new Rectangle(device.Left, device.Bottom - r, r, r));
					corners.Union(new Rectangle(device.Right - r, device.Bottom - r, r, r));
					this.Graphics.SetClip(corners, CombineMode.Intersect);
					this.Graphics.FillPath(this.Palette.Brush(border), ring);
				}

				this.Graphics.Restore(state);
				this.Graphics.PixelOffsetMode = offset;
				this.Graphics.SmoothingMode = smoothing;
			}

			for (int side = 0; side < 4; side++)
			{
				bool across = side % 2 == 0;
				this.DashedRun(device, side, (across ? device.Left : device.Top) + r, (across ? device.Right : device.Bottom) - r, border);
			}
		}

		/// <summary>
		/// One 1 px side of a device rectangle dashed (side: 0 top, 1 right, 2 bottom, 3 left), corner to corner: its dashes counted as the
		/// browser counts a lone dashed side's, with SideDashGap's gaps (the length less a dash over a dash and a gap, rounded, and one more),
		/// the first at the start and the last ending at the end, the gaps evened out
		/// </summary>
		public void DashedSide(Rectangle device, int side, Ink ink)
		{
			bool across = side % 2 == 0;
			int start = across ? device.Left : device.Top, end = across ? device.Right : device.Bottom;
			int dash = Math.Max(1, this.Px(BorderDash));
			int gap = Math.Max(1, this.Px(SideDashGap));
			int length = end - start;
			int count = length < dash ? 0 : (int)Math.Round((length - dash) / (float)(dash + gap), MidpointRounding.AwayFromZero) + 1;
			this.DashedRun(device, side, start, end, ink, count);
		}

		// The dashes of one side between two device px along it: as many 3 px dashes as fit with 3 px gaps (or the count given), the first at
		// the start and the last ending at the end, the gaps evened out; a side too short for two dashes is drawn whole
		private void DashedRun(Rectangle device, int side, int start, int end, Ink ink, int? dashes = null)
		{
			int length = end - start;
			if (length <= 0)
			{
				return;
			}

			int dash = Math.Max(1, this.Px(BorderDash));
			int count = dashes ?? (length + dash) / (2 * dash);
			if (count < 2)
			{
				this.FillDevice(PaintContext.SidePiece(device, side, start, length, this.Hairline), ink);
				return;
			}

			float step = (length - dash) / (float)(count - 1);
			for (int i = 0; i < count; i++)
			{
				int at = i == count - 1 ? end - dash : start + (int)Math.Round(i * step, MidpointRounding.AwayFromZero);
				this.FillDevice(PaintContext.SidePiece(device, side, at, dash, this.Hairline), ink);
			}
		}

		// A piece of a side: from a device px along it, of a length, a hairline thick on the side's edge
		private static Rectangle SidePiece(Rectangle device, int side, int at, int length, int hairline)
		{
			switch (side)
			{
				case 0:
					return new Rectangle(at, device.Top, length, hairline);
				case 1:
					return new Rectangle(device.Right - hairline, at, hairline, length);
				case 2:
					return new Rectangle(at, device.Bottom - hairline, length, hairline);
				default:
					return new Rectangle(device.Left, at, hairline, length);
			}
		}
	}
}
