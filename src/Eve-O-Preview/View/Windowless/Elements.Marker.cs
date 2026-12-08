using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A status marker's slot (02-previews-redesign.html .mk-slot, 428-466; part 7, A): four corner marks in the slot's colour (--mk-col: the
	/// data's "mark" token), each an arm 26 % of the side long and 1.5 px thick along both edges of its corner, under a 0.7 px dark halo (the
	/// drawing's drop-shadow(0 0 0.7px rgba(0,0,0,0.95)), drawn as a hard 0.7 px edge: the engine draws no blur). What stands in the slot is
	/// its child: the marker's icon (an IconElement in the slot's colour) or an official CCP picture (PictureElement)
	/// </summary>
	public sealed class MarkerSlotElement : Element
	{
		public const float ArmShare = 0.26f;
		public const float Thickness = 1.5f;
		public const float Halo = 0.7f;

		private readonly Token _mark;

		public MarkerSlotElement(string name, Token mark)
			: base(name)
		{
			this._mark = mark;
		}

		public override ElementKind Kind => ElementKind.MarkerSlot;

		public override AccessibleRole Role => AccessibleRole.Graphic;

		/// <summary>The corner marks' colour token.</summary>
		public Token Mark => this._mark;

		/// <summary>The eight arms in logical px: for each corner (top left, top right, bottom left, bottom right) its across arm, then its down arm.</summary>
		public RectangleF[] Arms
		{
			get
			{
				RectangleF b = this.Bounds;
				float across = b.Width * ArmShare;
				float down = b.Height * ArmShare;
				return new[]
				{
					new RectangleF(b.Left, b.Top, across, Thickness), new RectangleF(b.Left, b.Top, Thickness, down),
					new RectangleF(b.Right - across, b.Top, across, Thickness), new RectangleF(b.Right - Thickness, b.Top, Thickness, down),
					new RectangleF(b.Left, b.Bottom - Thickness, across, Thickness), new RectangleF(b.Left, b.Bottom - down, Thickness, down),
					new RectangleF(b.Right - across, b.Bottom - Thickness, across, Thickness), new RectangleF(b.Right - Thickness, b.Bottom - down, Thickness, down),
				};
			}
		}

		public override void Paint(PaintContext context)
		{
			Graphics g = context.Graphics;
			SmoothingMode smoothing = g.SmoothingMode;
			PixelOffsetMode offset = g.PixelOffsetMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.Half;
			float s = context.Scale;
			using (Brush halo = new SolidBrush(context.Palette[Token.MarkerHalo]))
			using (Brush mark = new SolidBrush(context.Palette[this._mark]))
			{
				foreach (RectangleF arm in this.Arms)
				{
					RectangleF device = new RectangleF(arm.X * s, arm.Y * s, arm.Width * s, arm.Height * s);
					g.FillRectangle(halo, RectangleF.Inflate(device, Halo * s, Halo * s));
				}

				foreach (RectangleF arm in this.Arms)
				{
					g.FillRectangle(mark, new RectangleF(arm.X * s, arm.Y * s, arm.Width * s, arm.Height * s));
				}
			}

			g.SmoothingMode = smoothing;
			g.PixelOffsetMode = offset;
		}
	}

	/// <summary>
	/// A picture of the icon registry (an official CCP symbol in a marker slot, .mk-slot .ccp: 88 % of the slot, background-size contain, centred;
	/// 02 457-460): scaled to its bounds, its aspect kept, centred, smoothly
	/// </summary>
	public sealed class PictureElement : Element
	{
		private readonly PictureName _picture;
		private Bitmap _bitmap;

		public PictureElement(string name, PictureName picture)
			: base(name)
		{
			this._picture = picture;
		}

		public override ElementKind Kind => ElementKind.Icon;

		public override AccessibleRole Role => AccessibleRole.Graphic;

		public PictureName Picture => this._picture;

		public override void Paint(PaintContext context)
		{
			// Read once (a 64 x 64 resource), not on every paint (performance review M4's rule)
			this._bitmap ??= IconRegistry.Picture(this._picture);
			Rectangle device = context.Device(this.Bounds);
			float fit = Math.Min(device.Width / (float)this._bitmap.Width, device.Height / (float)this._bitmap.Height);
			float width = this._bitmap.Width * fit;
			float height = this._bitmap.Height * fit;
			RectangleF place = new RectangleF(device.Left + ((device.Width - width) / 2f), device.Top + ((device.Height - height) / 2f), width, height);
			Graphics g = context.Graphics;
			InterpolationMode interpolation = g.InterpolationMode;
			g.InterpolationMode = InterpolationMode.HighQualityBicubic;
			g.DrawImage(this._bitmap, place);
			g.InterpolationMode = interpolation;
		}

		protected override void Detached()
		{
			this._bitmap?.Dispose();
			this._bitmap = null;
			base.Detached();
		}
	}
}
