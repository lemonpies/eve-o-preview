using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// An element drawn see-through (the record's opacity): as the browser draws an element with an opacity, the element and its children
	/// are drawn whole on a layer and the layer is laid over what is under it at the element's opacity, so a part over another part inside
	/// it is never laid over twice
	/// </summary>
	public partial class Canvas
	{
		// The elements whose layer is being drawn: inside its layer an element is drawn as it is
		private readonly HashSet<Element> _seeThrough = new HashSet<Element>();

		/// <summary>
		/// The text of the metafile comment that opens a see-through layer's commands; its opacity follows as the float's bits in eight hex
		/// digits, exact (RecordSeeThrough)
		/// </summary>
		internal const string SeeThroughBegins = "see-through ";

		/// <summary>The text of the metafile comment that closes a see-through layer's commands (RecordSeeThrough).</summary>
		internal const string SeeThroughEnds = "see-through end";

		/// <summary>
		/// A test seam: while it is set, a see-through element's layer is drawn as commands on the paint's own Graphics, clipped to the layer,
		/// between two metafile comments, the first naming the layer's opacity, so a recorder of the drawing commands reads each of them at
		/// that opacity. Only tests set it, and only on a Graphics of a metafile; unset, the layer is a picture laid over at the opacity
		/// </summary>
		internal bool RecordSeeThrough { get; set; }

		private void PaintSeeThrough(PaintContext context, Element element, Rectangle clip)
		{
			// Its outer shadow and anything else it draws past its bounds are on the layer too; only the part the paint asks for, so an element
			// outside it makes no layer (02's greyed view has some 50 see-through swatches)
			Rectangle device = Rectangle.Intersect(Rectangle.Inflate(context.Device(element.Bounds), this.PaintMargin, this.PaintMargin), clip);
			if (device.Width <= 0 || device.Height <= 0)
			{
				return;
			}

			if (this.RecordSeeThrough)
			{
				this.RecordLayer(context, element, device);
				return;
			}

			using (Bitmap layer = new Bitmap(device.Width, device.Height, PixelFormat.Format32bppPArgb))
			{
				using (Graphics graphics = Graphics.FromImage(layer))
				{
					graphics.TranslateTransform(-device.X, -device.Y);
					PaintContext inLayer = new PaintContext(graphics, context.Scale, context.Palette, context.Language);
					this._seeThrough.Add(element);
					this.PaintElement(inLayer, element, device);
					this._seeThrough.Remove(element);
				}

				using (ImageAttributes opacity = new ImageAttributes())
				{
					opacity.SetColorMatrix(new ColorMatrix { Matrix33 = element.OpacityIn(context.Palette.Theme) });
					context.Graphics.DrawImage(layer, device, 0, 0, device.Width, device.Height, GraphicsUnit.Pixel, opacity);
				}
			}
		}

		// The layer's commands as the layer draws them (the element and its children, clipped to the layer), on the paint's own Graphics between
		// the two comments (RecordSeeThrough)
		private void RecordLayer(PaintContext context, Element element, Rectangle device)
		{
			float opacity = element.OpacityIn(context.Palette.Theme);
			GraphicsState state = context.Graphics.Save();
			context.Graphics.SetClip(device, CombineMode.Intersect);
			string bits = BitConverter.SingleToInt32Bits(opacity).ToString("X8", CultureInfo.InvariantCulture);
			context.Graphics.AddMetafileComment(Encoding.ASCII.GetBytes(SeeThroughBegins + bits));
			this._seeThrough.Add(element);
			this.PaintElement(context, element, device);
			this._seeThrough.Remove(element);
			context.Graphics.AddMetafileComment(Encoding.ASCII.GetBytes(SeeThroughEnds));
			context.Graphics.Restore(state);
		}
	}
}
