using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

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

		private void PaintSeeThrough(PaintContext context, Element element)
		{
			// Its outer shadow and anything else it draws past its bounds are on the layer too
			Rectangle device = Rectangle.Inflate(context.Device(element.Bounds), this.PaintMargin, this.PaintMargin);
			if (device.Width <= 0 || device.Height <= 0)
			{
				return;
			}

			using (Bitmap layer = new Bitmap(device.Width, device.Height, PixelFormat.Format32bppPArgb))
			{
				using (Graphics graphics = Graphics.FromImage(layer))
				{
					graphics.TranslateTransform(-device.X, -device.Y);
					PaintContext inLayer = new PaintContext(graphics, context.Scale, context.Palette, context.Language);
					this._seeThrough.Add(element);
					this.PaintElement(inLayer, element, Everywhere);
					this._seeThrough.Remove(element);
				}

				using (ImageAttributes opacity = new ImageAttributes())
				{
					opacity.SetColorMatrix(new ColorMatrix { Matrix33 = element.OpacityIn(context.Palette.Theme) });
					context.Graphics.DrawImage(layer, device, 0, 0, device.Width, device.Height, GraphicsUnit.Pixel, opacity);
				}
			}
		}
	}
}
