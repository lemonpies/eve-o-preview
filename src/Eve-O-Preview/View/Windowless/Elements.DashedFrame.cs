using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The dashed outline an inline svg draws over 02's Dummy canvas (.dprev-dash-svg, 02-previews-dummy-preview-and-picked-file-states.html
	/// 76, 462, 506; 09:44Z): one rounded rect's stroke, its width t inside the svg's box by t / 2 (x and y 0.5 at 1 px, 1 at 2 px), corner
	/// radius 3, dashes 3t long with 2t gaps (stroke-dasharray "3 2", "6 4"; the decided 3:2 ratio, as GDI+ scales a pen's dashes by its
	/// width), in the frame's colour. It takes no pointer (pointer-events: none) and draws nothing else
	/// </summary>
	public sealed class DashedFrameElement : Element
	{
		private readonly Token _colour;

		public DashedFrameElement(string name, float stroke, float dash, float gap, float inset, float radius, Token colour)
			: base(name)
		{
			this.Stroke = stroke;
			this.Dash = dash;
			this.Gap = gap;
			this.Inset = inset;
			this.Radius = radius;
			this._colour = colour;
		}

		public override ElementKind Kind => ElementKind.Icon;

		public override AccessibleRole Role => AccessibleRole.Graphic;

		/// <summary>The stroke's width, its dash and gap, the rect's inset in the box and its corner radius (logical px).</summary>
		public float Stroke { get; }

		public float Dash { get; }

		public float Gap { get; }

		public float Inset { get; }

		public float Radius { get; }

		public Token Colour => this._colour;

		/// <summary>The rect the stroke is centred on (logical px).</summary>
		public RectangleF Path => RectangleF.Inflate(this.Bounds, -this.Inset, -this.Inset);

		public override void Paint(PaintContext context)
		{
			RectangleF r = this.Path;
			float s = context.Scale;
			RectangleF device = new RectangleF(r.X * s, r.Y * s, r.Width * s, r.Height * s);
			if (device.Width <= 0f || device.Height <= 0f || this.Stroke <= 0f)
			{
				return;
			}

			float d = Math.Min(2f * this.Radius * s, Math.Min(device.Width, device.Height));
			Graphics g = context.Graphics;
			SmoothingMode smoothing = g.SmoothingMode;
			PixelOffsetMode offset = g.PixelOffsetMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath path = new GraphicsPath())
			using (Pen pen = new Pen(context.Palette[this._colour], this.Stroke * s))
			{
				if (d > 0f)
				{
					path.AddArc(device.Left, device.Top, d, d, 180f, 90f);
					path.AddArc(device.Right - d, device.Top, d, d, 270f, 90f);
					path.AddArc(device.Right - d, device.Bottom - d, d, d, 0f, 90f);
					path.AddArc(device.Left, device.Bottom - d, d, d, 90f, 90f);
					path.CloseFigure();
				}
				else
				{
					path.AddRectangle(device);
				}

				// GDI+ counts a dash pattern in pen widths: dash / t and gap / t (no dash: a solid stroke)
				if (this.Dash > 0f && this.Gap > 0f)
				{
					pen.DashPattern = new[] { this.Dash / this.Stroke, this.Gap / this.Stroke };
				}

				// The stroke as the area it covers, filled: a fill keeps to whole px under PixelOffsetMode.Half (as PaintContext's rings),
				// where a pen's line stands half a px off them
				path.Widen(pen);
				using (SolidBrush brush = new SolidBrush(context.Palette[this._colour]))
				{
					PaintTarget.FillPath(g, brush, path);
				}
			}

			g.PixelOffsetMode = offset;
			g.SmoothingMode = smoothing;
		}
	}
}
