#if !LINUX
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace EveOPreview.View.Windowless.Direct2D
{
	/// <summary>
	/// What the surface draws, each as the GDI+ call it stands for draws it (PaintTarget): fills and outlines on the GPU, anti-aliased where the
	/// Graphics' smoothing asks for it; text by DirectWrite in ClearType; pictures uploaded as bitmaps; what Direct2D has no form for (a
	/// gradient brush, a patterned pen) drawn by GDI+ into a picture laid over px for px (Raster)
	/// </summary>
	internal sealed partial class D2DSurface
	{
		// Kept at most this many; past it they are all released and made again
		private const int KeptBrushes = 256;
		private const int KeptBitmaps = 64;

		// The solid brushes by their colour (ARGB)
		private readonly Dictionary<int, IntPtr> _brushes = new Dictionary<int, IntPtr>();

		// The pictures uploaded once and drawn again (a marker's CCP symbol, the window's logo), by the picture
		private readonly Dictionary<object, IntPtr> _bitmaps = new Dictionary<object, IntPtr>();

		// The target's anti-alias mode now (-1: not known this frame)
		private int _antialias = -1;

		/// <summary>A rectangle filled in a colour; smooth: its fractional edges anti-aliased, else on the px whose centres it holds.</summary>
		public void FillRectangle(RectangleF rect, Color colour, bool smooth)
		{
			if (rect.Width <= 0f || rect.Height <= 0f)
			{
				return;
			}

			this.Antialias(smooth);
			D2D1_RECT_F fill = new D2D1_RECT_F(rect);
			this._methods.FillRectangle(this._target, ref fill, this.Brush(colour));
		}

		/// <summary>A rounded rectangle filled in a colour, its corners anti-aliased.</summary>
		public void FillRoundedRectangle(RectangleF rect, float radius, Color colour)
		{
			this.Antialias(true);
			D2D1_ROUNDED_RECT fill = new D2D1_ROUNDED_RECT { Rect = new D2D1_RECT_F(rect), RadiusX = radius, RadiusY = radius };
			this._methods.FillRoundedRectangle(this._target, ref fill, this.Brush(colour));
		}

		/// <summary>A rounded rectangle's outline in a colour, a solid stroke of a width centred on it, anti-aliased (a box's border, PaintContext.Box).</summary>
		public void DrawRoundedRectangle(RectangleF rect, float radius, Color colour, float width)
		{
			this.Antialias(true);
			D2D1_ROUNDED_RECT outline = new D2D1_ROUNDED_RECT { Rect = new D2D1_RECT_F(rect), RadiusX = radius, RadiusY = radius };
			this._methods.DrawRoundedRectangle(this._target, ref outline, this.Brush(colour), width, IntPtr.Zero);
		}

		/// <summary>An ellipse filling a rectangle in a colour, anti-aliased.</summary>
		public void FillEllipse(RectangleF rect, Color colour)
		{
			this.Antialias(true);
			D2D1_ELLIPSE fill = new D2D1_ELLIPSE
			{
				Point = new D2D1_POINT_2F(rect.X + (rect.Width / 2f), rect.Y + (rect.Height / 2f)),
				RadiusX = rect.Width / 2f,
				RadiusY = rect.Height / 2f,
			};
			this._methods.FillEllipse(this._target, ref fill, this.Brush(colour));
		}

		/// <summary>A GDI+ path filled in a colour, its points moved by offset (GDI+'s px centre to Direct2D's px edge).</summary>
		public void FillPath(GraphicsPath path, Color colour, bool smooth, float offset)
		{
			IntPtr geometry = D2DGeometry.Build(D2DFactory.Factory, path, offset);
			try
			{
				this.Antialias(smooth);
				this._methods.FillGeometry(this._target, geometry, this.Brush(colour), IntPtr.Zero);
			}
			finally
			{
				ComTable.Release(ref geometry);
			}
		}

		/// <summary>A GDI+ path outlined by a solid pen: its width (0: a hairline, 1 px, as GDI+ draws it), caps, join and dashes.</summary>
		public void DrawPath(GraphicsPath path, Pen pen, bool smooth, float offset)
		{
			IntPtr geometry = D2DGeometry.Build(D2DFactory.Factory, path, offset);
			try
			{
				float[] dashes = pen.DashStyle == DashStyle.Solid ? null : pen.DashPattern;
				IntPtr style = D2DFactory.StrokeStyle(pen.StartCap, pen.EndCap, pen.LineJoin, pen.MiterLimit, dashes);
				this.Antialias(smooth);
				this._methods.DrawGeometry(this._target, geometry, this.Brush(pen.Color), pen.Width > 0f ? pen.Width : 1f, style);
			}
			finally
			{
				ComTable.Release(ref geometry);
			}
		}

		/// <summary>A region filled in a colour: its rectangles, aliased, as GDI+ fills a region.</summary>
		public void FillRegion(Region region, Color colour)
		{
			using (Matrix identity = new Matrix())
			{
				foreach (RectangleF rect in region.GetRegionScans(identity))
				{
					this.FillRectangle(rect, colour, false);
				}
			}
		}

		/// <summary>
		/// One line of text by DirectWrite in a font's family, size, weight and style, its left at x and its baseline at baseline (device px), cut
		/// with "…" where it passes maxWidth (0: never cut). ClearType, at the font's own advances (natural measuring) with kerning off, as
		/// MockupText lays it out (D2DFactory.TextLayout). The font is the face MockupText draws in (MockupText.FaceOf): Segoe UI Semibold is
		/// DirectWrite's Segoe UI at 600 (EngineFonts.WriteFace)
		/// </summary>
		public void DrawText(string text, Font font, Color colour, float x, float baseline, float maxWidth)
		{
			float size = font.Unit == GraphicsUnit.Pixel ? font.Size : font.SizeInPoints * 96f / 72f;
			bool cut = maxWidth > 0f;
			(string family, int weight) = EngineFonts.WriteFace(font);
			IntPtr format = D2DFactory.TextFormat(family, size, weight, font.Italic, cut);
			IntPtr layout = D2DFactory.TextLayout(text, format, cut ? maxWidth : 100000f, 2f * size);
			try
			{
				// The format stands its baseline a size below the line's top (D2DFactory.TextFormat)
				this._methods.DrawTextLayout(this._target, new D2D1_POINT_2F(x, baseline - size), layout, this.Brush(colour), D2D.DRAW_TEXT_OPTIONS_NONE);
			}
			finally
			{
				ComTable.Release(ref layout);
			}
		}

		/// <summary>
		/// A part of a picture into a rectangle at an opacity; smooth: scaled with linear filtering, else px for px (nearest). keep: the picture is
		/// one the element keeps, uploaded once and drawn again; else uploaded for this draw only
		/// </summary>
		public void DrawImage(Bitmap image, RectangleF destination, RectangleF source, float opacity, bool smooth, bool keep)
		{
			IntPtr bitmap = keep ? this.KeptBitmap(image, () => image) : this.Upload(image);
			try
			{
				this.DrawBitmap(bitmap, destination, source, opacity, smooth);
			}
			finally
			{
				if (!keep)
				{
					ComTable.Release(ref bitmap);
				}
			}
		}

		/// <summary>An icon scaled into a rectangle (the window's logo), uploaded once.</summary>
		public void DrawIcon(Icon icon, Rectangle destination)
		{
			IntPtr bitmap = this.KeptBitmap(icon, icon.ToBitmap);
			this.DrawBitmap(bitmap, destination, new RectangleF(PointF.Empty, icon.Size), 1f, true);
		}

		/// <summary>
		/// An icon's shape (SvgIcon) from its kept viewBox geometry: scaled and moved into place by the target's transform, filled and outlined
		/// in colours (null: not), its stroke width in viewBox units, anti-aliased as SvgIcon draws it
		/// </summary>
		public void DrawIconShape(SvgIcon.Shape shape, Color? fill, Color? stroke, float strokeWidth, LineCap cap, LineJoin join, float scale, float dx, float dy)
		{
			IntPtr geometry = D2DFactory.ShapeGeometry(shape);
			D2D1_MATRIX_3X2_F placed = D2D1_MATRIX_3X2_F.Placed(scale, dx + this._offset.X, dy + this._offset.Y);
			this._methods.SetTransform(this._target, ref placed);
			try
			{
				this.Antialias(true);
				if (fill.HasValue)
				{
					this._methods.FillGeometry(this._target, geometry, this.Brush(fill.Value), IntPtr.Zero);
				}

				if (stroke.HasValue)
				{
					IntPtr style = D2DFactory.StrokeStyle(cap, cap, join, 10f, null);
					this._methods.DrawGeometry(this._target, geometry, this.Brush(stroke.Value), strokeWidth, style);
				}
			}
			finally
			{
				this.ApplyOffset();
			}
		}

		/// <summary>
		/// What Direct2D draws no other way (a gradient brush, a patterned pen): drawn by GDI+ into a picture of the bounds (the elements'
		/// coordinates) with the stand-in's smoothing, then laid over px for px, so its pixels are the ones GDI+ draws
		/// </summary>
		public void Raster(Rectangle bounds, Action<Graphics> draw)
		{
			if (bounds.Width <= 0 || bounds.Height <= 0)
			{
				return;
			}

			using (Bitmap layer = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb))
			{
				using (Graphics graphics = Graphics.FromImage(layer))
				{
					graphics.TranslateTransform(-bounds.X, -bounds.Y);
					graphics.SmoothingMode = this.Proxy.SmoothingMode;
					graphics.PixelOffsetMode = this.Proxy.PixelOffsetMode;
					graphics.InterpolationMode = this.Proxy.InterpolationMode;
					draw(graphics);
				}

				this.DrawImage(layer, bounds, new RectangleF(PointF.Empty, layer.Size), 1f, false, false);
			}
		}

		// Brushes, layers and pictures go with the target they were made for
		private void ReleaseTargetResources()
		{
			D2DFactory.ReleaseAll(this._brushes);
			D2DFactory.ReleaseAll(this._bitmaps);
			for (int i = 0; i < this._layers.Count; i++)
			{
				IntPtr layer = this._layers[i];
				ComTable.Release(ref layer);
			}

			this._layers.Clear();
			this._layersUsed = 0;
			this._opacityDepth = 0;
			this._stack.Clear();
		}

		private void DrawBitmap(IntPtr bitmap, RectangleF destination, RectangleF source, float opacity, bool smooth)
		{
			D2D1_RECT_F to = new D2D1_RECT_F(destination);
			D2D1_RECT_F from = new D2D1_RECT_F(source);
			this._methods.DrawBitmap(this._target, bitmap, ref to, Math.Max(0f, Math.Min(1f, opacity)), smooth ? D2D.BITMAP_INTERPOLATION_MODE_LINEAR : D2D.BITMAP_INTERPOLATION_MODE_NEAREST_NEIGHBOR, ref from);
		}

		private void Antialias(bool smooth)
		{
			int mode = smooth ? D2D.ANTIALIAS_MODE_PER_PRIMITIVE : D2D.ANTIALIAS_MODE_ALIASED;
			if (mode != this._antialias)
			{
				this._methods.SetAntialiasMode(this._target, mode);
				this._antialias = mode;
			}
		}

		private IntPtr Brush(Color colour)
		{
			int argb = colour.ToArgb();
			if (this._brushes.TryGetValue(argb, out IntPtr brush))
			{
				return brush;
			}

			if (this._brushes.Count >= KeptBrushes)
			{
				D2DFactory.ReleaseAll(this._brushes);
			}

			D2D1_COLOR_F colourF = D2D1_COLOR_F.From(colour);
			ComTable.Check(this._methods.CreateSolidColorBrush(this._target, ref colourF, IntPtr.Zero, out brush), "CreateSolidColorBrush");
			this._brushes[argb] = brush;
			return brush;
		}

		// A picture kept by its owner's object, uploaded on its first draw (picture: the bitmap to upload, disposed after when it is made for it)
		private IntPtr KeptBitmap(object owner, Func<Bitmap> picture)
		{
			if (this._bitmaps.TryGetValue(owner, out IntPtr bitmap))
			{
				return bitmap;
			}

			if (this._bitmaps.Count >= KeptBitmaps)
			{
				D2DFactory.ReleaseAll(this._bitmaps);
			}

			Bitmap image = picture();
			try
			{
				bitmap = this.Upload(image);
			}
			finally
			{
				if (!ReferenceEquals(image, owner))
				{
					image.Dispose();
				}
			}

			this._bitmaps[owner] = bitmap;
			return bitmap;
		}

		// A picture as a premultiplied 32-bit bitmap of the target (the caller releases it)
		private IntPtr Upload(Bitmap image)
		{
			BitmapData data = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
			try
			{
				D2D1_BITMAP_PROPERTIES properties = new D2D1_BITMAP_PROPERTIES
				{
					PixelFormat = new D2D1_PIXEL_FORMAT { Format = D2D.DXGI_FORMAT_B8G8R8A8_UNORM, AlphaMode = D2D.ALPHA_MODE_PREMULTIPLIED },
					DpiX = 96f,
					DpiY = 96f,
				};
				ComTable.Check(this._methods.CreateBitmap(this._target, new D2D1_SIZE_U(image.Size), data.Scan0, (uint)data.Stride, ref properties, out IntPtr bitmap), "CreateBitmap");
				return bitmap;
			}
			finally
			{
				image.UnlockBits(data);
			}
		}
	}
}
#endif
