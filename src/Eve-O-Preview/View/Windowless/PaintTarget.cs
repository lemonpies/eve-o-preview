using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
#if !LINUX
using EveOPreview.View.Windowless.Direct2D;
#endif

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The drawing calls the engine makes on a Graphics, each drawn where the Graphics draws: on a picture's or a window's GDI+ Graphics as
	/// that call (the same call, so every picture and test draws as before), on a canvas's Direct2D stand-in (D2DSurface.Proxy, a window's
	/// paint on Windows) by Direct2D, as GDI+ would draw it there: the Graphics' smoothing picks anti-aliasing, and its pixel offset where a
	/// px's centre stands (GDI+ without PixelOffsetMode.Half puts a px's centre on the whole coordinate, Direct2D half a px in)
	/// </summary>
	public static class PaintTarget
	{
		public static void FillRectangle(Graphics g, Brush brush, RectangleF rect)
		{
#if !LINUX
			if (D2DSurface.Of(g) is D2DSurface d2d)
			{
				if (brush is SolidBrush solid)
				{
					RectangleF placed = PaintTarget.Smooth(g) ? PaintTarget.Offset(rect, PaintTarget.CentreOffset(g)) : rect;
					d2d.FillRectangle(placed, solid.Color, PaintTarget.Smooth(g));
				}
				else
				{
					d2d.Raster(Rectangle.Ceiling(RectangleF.Inflate(rect, 1f, 1f)), raster => raster.FillRectangle(brush, rect));
				}

				return;
			}
#endif
			g.FillRectangle(brush, rect);
		}

		public static void FillRectangle(Graphics g, Brush brush, Rectangle rect)
		{
#if !LINUX
			if (D2DSurface.Of(g) is not null)
			{
				PaintTarget.FillRectangle(g, brush, (RectangleF)rect);
				return;
			}
#endif
			g.FillRectangle(brush, rect);
		}

		public static void FillRectangle(Graphics g, Brush brush, float x, float y, float width, float height)
		{
#if !LINUX
			if (D2DSurface.Of(g) is not null)
			{
				PaintTarget.FillRectangle(g, brush, new RectangleF(x, y, width, height));
				return;
			}
#endif
			g.FillRectangle(brush, x, y, width, height);
		}

		public static void FillPath(Graphics g, Brush brush, GraphicsPath path)
		{
#if !LINUX
			if (D2DSurface.Of(g) is D2DSurface d2d)
			{
				if (brush is SolidBrush solid)
				{
					d2d.FillPath(path, solid.Color, PaintTarget.Smooth(g), PaintTarget.CentreOffset(g));
				}
				else
				{
					d2d.Raster(Rectangle.Ceiling(RectangleF.Inflate(path.GetBounds(), 1f, 1f)), raster => raster.FillPath(brush, path));
				}

				return;
			}
#endif
			g.FillPath(brush, path);
		}

		public static void DrawPath(Graphics g, Pen pen, GraphicsPath path)
		{
#if !LINUX
			if (D2DSurface.Of(g) is D2DSurface d2d)
			{
				if (pen.PenType == PenType.SolidColor)
				{
					d2d.DrawPath(path, pen, PaintTarget.Smooth(g), PaintTarget.CentreOffset(g));
				}
				else
				{
					float grow = pen.Width + 1f;
					d2d.Raster(Rectangle.Ceiling(RectangleF.Inflate(path.GetBounds(), grow, grow)), raster => raster.DrawPath(pen, path));
				}

				return;
			}
#endif
			g.DrawPath(pen, path);
		}

		public static void DrawRectangle(Graphics g, Pen pen, float x, float y, float width, float height)
		{
#if !LINUX
			if (D2DSurface.Of(g) is not null)
			{
				using (GraphicsPath path = new GraphicsPath())
				{
					path.AddRectangle(new RectangleF(x, y, width, height));
					PaintTarget.DrawPath(g, pen, path);
				}

				return;
			}
#endif
			g.DrawRectangle(pen, x, y, width, height);
		}

		public static void DrawLines(Graphics g, Pen pen, PointF[] points)
		{
#if !LINUX
			if (D2DSurface.Of(g) is not null)
			{
				using (GraphicsPath path = new GraphicsPath())
				{
					path.AddLines(points);
					PaintTarget.DrawPath(g, pen, path);
				}

				return;
			}
#endif
			g.DrawLines(pen, points);
		}

		public static void FillPolygon(Graphics g, Brush brush, PointF[] points)
		{
#if !LINUX
			if (D2DSurface.Of(g) is not null)
			{
				using (GraphicsPath path = new GraphicsPath())
				{
					path.AddPolygon(points);
					PaintTarget.FillPath(g, brush, path);
				}

				return;
			}
#endif
			g.FillPolygon(brush, points);
		}

		public static void FillRegion(Graphics g, SolidBrush brush, Region region)
		{
#if !LINUX
			if (D2DSurface.Of(g) is D2DSurface d2d)
			{
				d2d.FillRegion(region, brush.Color);
				return;
			}
#endif
			g.FillRegion(brush, region);
		}

		/// <summary>
		/// A text drawn as GDI+'s DrawString draws it in a layout rectangle, its baseline ascent below the rectangle's top (the rounded ascent
		/// MockupText puts it at: GDI+ draws the baseline its rounded ascent below the point it draws at); a format with EllipsisCharacter
		/// trimming cuts it at the rectangle's right. Direct2D draws it there by DirectWrite
		/// </summary>
		public static void DrawString(Graphics g, string text, Font font, SolidBrush brush, RectangleF layout, StringFormat format, float ascent)
		{
#if !LINUX
			if (D2DSurface.Of(g) is D2DSurface d2d)
			{
				d2d.DrawText(text, font, brush.Color, layout.X, layout.Y + ascent, format.Trimming == StringTrimming.EllipsisCharacter ? layout.Width : 0f);
				return;
			}
#endif
			g.DrawString(text, font, brush, layout, format);
		}

		/// <summary>A part of a picture made for this draw, px for px into a rectangle, at an opacity (attributes: GDI+'s, with that opacity; null: whole).</summary>
		public static void DrawImage(Graphics g, Bitmap image, Rectangle destination, Rectangle source, ImageAttributes attributes, float opacity)
		{
#if !LINUX
			if (D2DSurface.Of(g) is D2DSurface d2d)
			{
				d2d.DrawImage(image, destination, source, attributes == null ? 1f : opacity, false, false);
				return;
			}
#endif
			if (attributes == null)
			{
				g.DrawImage(image, destination, source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel);
			}
			else
			{
				g.DrawImage(image, destination, source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
			}
		}

		/// <summary>A picture an element keeps, scaled smoothly into a rectangle.</summary>
		public static void DrawImage(Graphics g, Bitmap image, RectangleF place)
		{
#if !LINUX
			if (D2DSurface.Of(g) is D2DSurface d2d)
			{
				d2d.DrawImage(image, place, new RectangleF(PointF.Empty, image.Size), 1f, true, true);
				return;
			}
#endif
			g.DrawImage(image, place);
		}

		/// <summary>An icon an element keeps, scaled into a rectangle.</summary>
		public static void DrawIcon(Graphics g, Icon icon, Rectangle place)
		{
#if !LINUX
			if (D2DSurface.Of(g) is D2DSurface d2d)
			{
				d2d.DrawIcon(icon, place);
				return;
			}
#endif
			g.DrawIcon(icon, place);
		}

#if !LINUX
		// Whether GDI+ smooths what it fills now
		private static bool Smooth(Graphics g)
		{
			return g.SmoothingMode == SmoothingMode.AntiAlias || g.SmoothingMode == SmoothingMode.HighQuality;
		}

		// How far a GDI+ coordinate is from the same point in Direct2D: none under PixelOffsetMode.Half (a px's edges on whole coordinates in
		// both), half a px otherwise (GDI+'s px centre on the whole coordinate)
		private static float CentreOffset(Graphics g)
		{
			return g.PixelOffsetMode == PixelOffsetMode.Half || g.PixelOffsetMode == PixelOffsetMode.HighQuality ? 0f : 0.5f;
		}

		private static RectangleF Offset(RectangleF rect, float offset)
		{
			return new RectangleF(rect.X + offset, rect.Y + offset, rect.Width, rect.Height);
		}
#endif
	}
}
