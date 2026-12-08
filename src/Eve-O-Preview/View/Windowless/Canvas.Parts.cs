using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The test seam of a popup's picture (1173's round 9, E-r9-5): the layout tools picture a part view (06's open Profile icon list, its
	/// Import menu) by drawing the popup's owner and the open popup, each through its own canvas's paint path with its states, at the places
	/// the part view draws them in a frame canvas of their own; nothing is moved, so no laid-out line is moved by hand. Only tests call it
	/// </summary>
	public partial class Canvas
	{
		/// <summary>
		/// Test seam (E-r9-5): paints an element of this canvas and everything under it, as this canvas paints it, with its top left at a
		/// point (logical px) of another canvas's paint. Both canvases draw at one scale
		/// </summary>
		internal void PaintElementAt(PaintContext context, Element element, PointF at)
		{
			if (!ReferenceEquals(element.Canvas, this))
			{
				throw new ArgumentException(element.Name + ": not an element of this canvas", nameof(element));
			}

			if (Math.Abs(context.Scale - this.EngineScale) > 0.001f)
			{
				throw new ArgumentException($"{element.Name}: painted at {context.Scale}, its canvas draws at {this.EngineScale}", nameof(context));
			}

			// Whole device pixels, so its lines stay as crisp as on its own canvas
			Point offset = Canvas.DeviceOffset(element.Bounds.Location, at, context.Scale);
			GraphicsState saved = context.Graphics.Save();
			try
			{
				context.Graphics.TranslateTransform(offset.X, offset.Y);
				this.PaintElement(context, element, new Rectangle(-100000, -100000, 200000, 200000));
			}
			finally
			{
				context.Graphics.Restore(saved);
			}
		}

		// The whole device pixels that move a logical point to another
		internal static Point DeviceOffset(PointF from, PointF to, float scale)
		{
			return new Point(PaintContext.ToDevice(to.X, scale) - PaintContext.ToDevice(from.X, scale), PaintContext.ToDevice(to.Y, scale) - PaintContext.ToDevice(from.Y, scale));
		}
	}
}
