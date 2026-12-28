using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A status marker's slot (02-previews-redesign.html .mk-slot, 428-466; part 7, A): four corner marks in the slot's colour (--mk-col: the
	/// data's "mark" token), each an arm 26 % of the side long and 1.5 px thick along both edges of its corner, under a 0.7 px dark halo (the
	/// drawing's drop-shadow(0 0 0.7px rgba(0,0,0,0.95)) on the whole svg, drawn as three rings fading outwards at the window's scale: the
	/// engine draws no blur). What stands in the slot is its child: the marker's icon (an IconElement in the slot's colour, under the same
	/// halo) or an official CCP picture (PictureElement, which the drawing gives none)
	/// </summary>
	public sealed class MarkerSlotElement : Element
	{
		public const float ArmShare = 0.26f;
		public const float Thickness = 1.5f;
		public const float Halo = 0.7f;

		/// <summary>The side of the Dummy preview's slot, px: the marks of a slot larger than that (the size slider's) are thicker in step with it.</summary>
		public const float DrawnSide = 22f;

		// The halo's drop-shadow blur (0.7 px, at the window's scale) as three rings, the outer ones fainter: its share of the halo's reach
		// and of the halo colour's alpha (0.95, 0.5, 0.2 of full). An icon's own halo is drawn the same way (IconElement.Halo)
		internal static readonly (float Extent, float Alpha)[] HaloRings = { (1f, 0.2f / 0.95f), (2f / 3f, 0.5f / 0.95f), (1f / 3f, 1f) };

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

		/// <summary>The colour the user picked for the status's symbol, which the corner marks take over their token's; null: none.</summary>
		public Color? OwnColor { get; set; }

		/// <summary>
		/// Shows the slot's symbol in a colour the user picked: the corner marks, and the icon in it. An official CCP picture is never tinted
		/// (it takes no colour: PictureElement)
		/// </summary>
		internal void ShowIn(Color color)
		{
			this.OwnColor = color;
			foreach (IconElement icon in this.Children.OfType<IconElement>())
			{
				icon.OwnColor = color;
			}

			this.Invalidate();
		}

		/// <summary>
		/// Whether the marks of a slot smaller than DrawnSide are thinner in step with it, as a live preview's are (MarkerIcon.BracketArms): the
		/// Dummy canvas sets it while it shows a preview's size (NineCellElement.PreviewSize). The drawings' own smaller slots (18 px, the
		/// Status markers table's and the setup wizard's) keep 1.5 px marks
		/// </summary>
		internal bool ThinsBelowDrawn { get; set; }

		/// <summary>The eight arms in logical px: for each corner (top left, top right, bottom left, bottom right) its across arm, then its down arm.</summary>
		public RectangleF[] Arms => MarkerSlotElement.ArmsOf(this.Bounds, this.ThinsBelowDrawn);

		/// <summary>The eight arms of a slot whose box is b, in its px, in the order of Arms; thins: ThinsBelowDrawn.</summary>
		public static RectangleF[] ArmsOf(RectangleF b, bool thins = false)
		{
			float across = b.Width * ArmShare;
			float down = b.Height * ArmShare;
			float share = b.Width / DrawnSide;
			float thick = Thickness * (thins ? share : Math.Max(1f, share));
			return new[]
			{
				new RectangleF(b.Left, b.Top, across, thick), new RectangleF(b.Left, b.Top, thick, down),
				new RectangleF(b.Right - across, b.Top, across, thick), new RectangleF(b.Right - thick, b.Top, thick, down),
				new RectangleF(b.Left, b.Bottom - thick, across, thick), new RectangleF(b.Left, b.Bottom - down, thick, down),
				new RectangleF(b.Right - across, b.Bottom - thick, across, thick), new RectangleF(b.Right - thick, b.Bottom - down, thick, down),
			};
		}

		public override void Paint(PaintContext context)
		{
			Graphics g = context.Graphics;
			SmoothingMode smoothing = g.SmoothingMode;
			PixelOffsetMode offset = g.PixelOffsetMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.Half;
			float s = context.Scale;
			Color haloColour = context.Palette[Token.MarkerHalo];
			// The drawing's filter is on the whole svg (02:455-458): its child icon takes the halo too, under the icon's own paint
			IconElement[] icons = this.Children.OfType<IconElement>().Where(i => i.IsShown).ToArray();
			foreach ((float extent, float alpha) in HaloRings)
			{
				Color ring = Palette.WithOpacity(haloColour, alpha);
				using (Brush halo = new SolidBrush(ring))
				{
					foreach (RectangleF arm in this.Arms)
					{
						RectangleF device = new RectangleF(arm.X * s, arm.Y * s, arm.Width * s, arm.Height * s);
						PaintTarget.FillRectangle(g, halo, RectangleF.Inflate(device, Halo * extent * s, Halo * extent * s));
					}
				}

				foreach (IconElement icon in icons)
				{
					IconRegistry.DrawHalo(g, icon.Icon, context.Device(icon.Bounds), ring, Halo * extent * s);
				}
			}

			using (Brush mark = new SolidBrush(this.OwnColor ?? context.Palette[this._mark]))
			{
				foreach (RectangleF arm in this.Arms)
				{
					PaintTarget.FillRectangle(g, mark, new RectangleF(arm.X * s, arm.Y * s, arm.Width * s, arm.Height * s));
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
			PictureElement.PaintFitted(context, this._bitmap, this.Bounds);
		}

		/// <summary>
		/// A picture scaled to the device box of bounds, its aspect kept, centred, smoothly: this element's picture, and a program's icon an
		/// IconElement draws in place of its glyph (IconElement.Picture). The picture stays the caller's
		/// </summary>
		internal static void PaintFitted(PaintContext context, Bitmap bitmap, RectangleF bounds)
		{
			Rectangle device = context.Device(bounds);
			float fit = Math.Min(device.Width / (float)bitmap.Width, device.Height / (float)bitmap.Height);
			float width = bitmap.Width * fit;
			float height = bitmap.Height * fit;
			RectangleF place = new RectangleF(device.Left + ((device.Width - width) / 2f), device.Top + ((device.Height - height) / 2f), width, height);
			Graphics g = context.Graphics;
			InterpolationMode interpolation = g.InterpolationMode;
			g.InterpolationMode = InterpolationMode.HighQualityBicubic;
			PaintTarget.DrawImage(g, bitmap, place);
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
