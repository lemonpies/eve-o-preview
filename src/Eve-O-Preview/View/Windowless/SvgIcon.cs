using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
#if !LINUX
using EveOPreview.View.Windowless.Direct2D;
#endif

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// One icon source of Icons/ (an SVG of the subset those files use: svg, g with translate and scale, rect with rx and ry, line,
	/// circle, polyline, polygon, path with M L H V C A Z; fill, stroke, stroke-width, stroke-linecap, stroke-linejoin, fill-rule, colours as
	/// currentColor, #rrggbb or rgba()), read into shapes in its viewBox's units and drawn at any size: so an icon is crisp at every scale
	/// (README section 6). A part in currentColor takes the colour of the place the icon stands in; an icon drawn in one fixed colour takes it
	/// too (the engine replaces it with the token colour); an icon of several fixed colours keeps them
	/// </summary>
	public sealed class SvgIcon
	{
		/// <summary>One filled or stroked part of the icon, in viewBox units.</summary>
		public sealed class Shape
		{
			public GraphicsPath Path { get; init; }

			// The fill and stroke colours: null for none, Color.Empty for currentColor
			public Color? Fill { get; init; }

			public Color? Stroke { get; init; }

			public float StrokeWidth { get; init; }

			public LineCap Cap { get; init; }

			public LineJoin Join { get; init; }
		}

		private SvgIcon(RectangleF viewBox, IReadOnlyList<Shape> shapes)
		{
			this.ViewBox = viewBox;
			this.Shapes = shapes;
			HashSet<int> fixedColours = new HashSet<int>();
			foreach (Shape shape in shapes)
			{
				foreach (Color? colour in new[] { shape.Fill, shape.Stroke })
				{
					if (colour.HasValue && colour.Value != Color.Empty)
					{
						fixedColours.Add(colour.Value.ToArgb());
					}
				}
			}

			this.FixedColourCount = fixedColours.Count;
		}

		public RectangleF ViewBox { get; }

		public IReadOnlyList<Shape> Shapes { get; }

		/// <summary>How many fixed colours the file draws in (0 or 1: the whole icon takes the place's colour).</summary>
		public int FixedColourCount { get; }

		public static SvgIcon Parse(Stream stream)
		{
			XDocument document = XDocument.Load(stream);
			XElement root = document.Root;
			float[] box = Numbers(Attr(root, "viewBox") ?? "0 0 12 12");
			List<Shape> shapes = new List<Shape>();
			Style style = new Style();
			// The matrices are the reading's own, disposed with it
			using (Matrix identity = new Matrix())
			{
				foreach (XElement child in root.Elements())
				{
					SvgIcon.Read(child, style, identity, shapes);
				}
			}

			return new SvgIcon(new RectangleF(box[0], box[1], box[2], box[3]), shapes);
		}

		// The presentation attributes a part inherits from its group
		private sealed class Style
		{
			public string Fill = "black";
			public string Stroke = "none";
			public float StrokeWidth = 1f;
			public LineCap Cap = LineCap.Flat;
			public LineJoin Join = LineJoin.Miter;
			public FillMode Rule = FillMode.Winding;

			public Style With(XElement element)
			{
				Style style = (Style)this.MemberwiseClone();
				style.Fill = Attr(element, "fill") ?? style.Fill;
				style.Stroke = Attr(element, "stroke") ?? style.Stroke;
				string width = Attr(element, "stroke-width");
				if (width != null)
				{
					style.StrokeWidth = Number(width);
				}

				switch (Attr(element, "stroke-linecap"))
				{
					case "round":
						style.Cap = LineCap.Round;
						break;
					case "square":
						style.Cap = LineCap.Square;
						break;
					case "butt":
						style.Cap = LineCap.Flat;
						break;
				}

				switch (Attr(element, "stroke-linejoin"))
				{
					case "round":
						style.Join = LineJoin.Round;
						break;
					case "bevel":
						style.Join = LineJoin.Bevel;
						break;
					case "miter":
						style.Join = LineJoin.Miter;
						break;
				}

				string rule = Attr(element, "fill-rule");
				if (rule != null)
				{
					style.Rule = rule == "evenodd" ? FillMode.Alternate : FillMode.Winding;
				}

				return style;
			}
		}

		private static void Read(XElement element, Style inherited, Matrix transform, List<Shape> shapes)
		{
			Style style = inherited.With(element);
			using Matrix matrix = transform.Clone();
			string transformText = Attr(element, "transform");
			if (transformText != null)
			{
				SvgIcon.ApplyTransform(matrix, transformText);
			}

			string name = element.Name.LocalName;
			if (name == "g")
			{
				foreach (XElement child in element.Elements())
				{
					SvgIcon.Read(child, style, matrix, shapes);
				}

				return;
			}

			GraphicsPath path = SvgIcon.Geometry(element, name);
			if (path == null)
			{
				return;
			}

			path.FillMode = style.Rule;
			path.Transform(matrix);
			float scale = (float)Math.Sqrt(Math.Abs(matrix.Elements[0] * matrix.Elements[3]));
			shapes.Add(new Shape
			{
				Path = path,
				// A line has no inside to fill; every other part is filled as SVG fills it (black unless it says otherwise)
				Fill = name != "line" ? SvgIcon.Paint(style.Fill) : null,
				Stroke = SvgIcon.Paint(style.Stroke),
				StrokeWidth = style.StrokeWidth * scale,
				Cap = style.Cap,
				Join = style.Join
			});
		}

		private static GraphicsPath Geometry(XElement element, string name)
		{
			GraphicsPath path = new GraphicsPath();
			switch (name)
			{
				case "rect":
				{
					float x = Number(Attr(element, "x") ?? "0");
					float y = Number(Attr(element, "y") ?? "0");
					float width = Number(Attr(element, "width"));
					float height = Number(Attr(element, "height"));
					string rxText = Attr(element, "rx");
					string ryText = Attr(element, "ry");
					float rx = Math.Min(width / 2f, Number(rxText ?? ryText ?? "0"));
					float ry = Math.Min(height / 2f, Number(ryText ?? rxText ?? "0"));
					if (rx <= 0f || ry <= 0f)
					{
						path.AddRectangle(new RectangleF(x, y, width, height));
					}
					else
					{
						path.AddArc(x, y, 2 * rx, 2 * ry, 180, 90);
						path.AddArc(x + width - (2 * rx), y, 2 * rx, 2 * ry, 270, 90);
						path.AddArc(x + width - (2 * rx), y + height - (2 * ry), 2 * rx, 2 * ry, 0, 90);
						path.AddArc(x, y + height - (2 * ry), 2 * rx, 2 * ry, 90, 90);
						path.CloseFigure();
					}

					return path;
				}

				case "circle":
				{
					float r = Number(Attr(element, "r"));
					path.AddEllipse(Number(Attr(element, "cx")) - r, Number(Attr(element, "cy")) - r, 2 * r, 2 * r);
					return path;
				}

				case "line":
					path.AddLine(Number(Attr(element, "x1")), Number(Attr(element, "y1")), Number(Attr(element, "x2")), Number(Attr(element, "y2")));
					return path;
				case "polyline":
				case "polygon":
				{
					float[] values = Numbers(Attr(element, "points"));
					PointF[] points = Enumerable.Range(0, values.Length / 2).Select(i => new PointF(values[2 * i], values[(2 * i) + 1])).ToArray();
					path.AddLines(points);
					if (name == "polygon")
					{
						path.CloseFigure();
					}

					return path;
				}

				case "path":
					SvgPathData.Add(path, Attr(element, "d"));
					return path;
				default:
					path.Dispose();
					return null;
			}
		}

		private static void ApplyTransform(Matrix matrix, string text)
		{
			int at = 0;
			while (at < text.Length)
			{
				int open = text.IndexOf('(', at);
				if (open < 0)
				{
					break;
				}

				int close = text.IndexOf(')', open);
				string kind = text.Substring(at, open - at).Trim();
				float[] values = Numbers(text.Substring(open + 1, close - open - 1));
				if (kind == "translate")
				{
					matrix.Translate(values[0], values.Length > 1 ? values[1] : 0f);
				}
				else if (kind == "scale")
				{
					matrix.Scale(values[0], values.Length > 1 ? values[1] : values[0]);
				}
				else
				{
					throw new FormatException($"transform {kind} is not used by the icon sources");
				}

				at = close + 1;
			}
		}

		// A paint: null for none, Color.Empty for currentColor, else the colour
		private static Color? Paint(string value)
		{
			value = value.Trim();
			if (value == "none")
			{
				return null;
			}

			if (value == "currentColor")
			{
				return Color.Empty;
			}

			if (value.StartsWith("#", StringComparison.Ordinal))
			{
				int rgb = int.Parse(value.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
				return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
			}

			if (value.StartsWith("rgba(", StringComparison.Ordinal))
			{
				float[] parts = Numbers(value.Substring(5, value.Length - 6));
				return Color.FromArgb((int)Math.Round(parts[3] * 255f), (int)parts[0], (int)parts[1], (int)parts[2]);
			}

			if (value == "black")
			{
				return Color.FromArgb(255, 0, 0, 0);
			}

			throw new FormatException($"colour {value} is not used by the icon sources");
		}

		private static string Attr(XElement element, string name)
		{
			return element.Attribute(name)?.Value;
		}

		private static float Number(string text)
		{
			return float.Parse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
		}

		internal static float[] Numbers(string text)
		{
			return text.Split(new[] { ' ', ',', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(Number).ToArray();
		}

		/// <summary>
		/// Draws the icon into a device rectangle: currentColor parts, and every part of an icon of one fixed colour, in colour; smoothed, its
		/// edges where the browser puts them (PixelOffsetMode.Half: the viewBox's 0 is the rectangle's left edge). Tinted, an icon of several
		/// fixed colours takes the colour too (a status symbol in the colour the user picked): its solid parts in it, a see-through part (the
		/// dark disc behind the crossed circle) in its own colour, as faded as the colour is
		/// </summary>
		public void Draw(Graphics g, RectangleF device, Color colour, bool tinted = false)
		{
			float scale = Math.Min(device.Width / this.ViewBox.Width, device.Height / this.ViewBox.Height);
#if !LINUX
			if (D2DSurface.Of(g) is D2DSurface d2d)
			{
				// On the GPU: each shape's viewBox geometry, kept, scaled and moved into the rectangle by the target's transform
				foreach (Shape shape in this.Shapes)
				{
					d2d.DrawIconShape(shape, shape.Fill.HasValue ? this.Resolve(shape.Fill.Value, colour, tinted) : null, shape.Stroke.HasValue ? this.Resolve(shape.Stroke.Value, colour, tinted) : null,
						shape.StrokeWidth, shape.Cap, shape.Join, scale, device.X - (this.ViewBox.X * scale), device.Y - (this.ViewBox.Y * scale));
				}

				return;
			}
#endif
			SmoothingMode smoothing = g.SmoothingMode;
			PixelOffsetMode offset = g.PixelOffsetMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.Half;
			bool keeps = SvgIcon.KeepsPlacedPaths;
			GraphicsPath[] paths = keeps ? this.PlacedPaths(device, scale) : this.Placed(device, scale);
			for (int i = 0; i < this.Shapes.Count; i++)
			{
				Shape shape = this.Shapes[i];
				GraphicsPath path = paths[i];
				if (shape.Fill.HasValue)
				{
					using (SolidBrush brush = new SolidBrush(this.Resolve(shape.Fill.Value, colour, tinted)))
					{
						g.FillPath(brush, path);
					}
				}

				if (shape.Stroke.HasValue)
				{
					using (Pen pen = new Pen(this.Resolve(shape.Stroke.Value, colour, tinted), shape.StrokeWidth * scale) { StartCap = shape.Cap, EndCap = shape.Cap, LineJoin = shape.Join })
					{
						g.DrawPath(pen, path);
					}
				}
			}

			if (!keeps)
			{
				foreach (GraphicsPath path in paths)
				{
					path.Dispose();
				}
			}

			g.PixelOffsetMode = offset;
			g.SmoothingMode = smoothing;
		}

		/// <summary>
		/// Test seam: whether an icon's shapes are kept moved into the device rectangles it was drawn in (false: made again on every draw, as
		/// before; both draw the same paths)
		/// </summary>
		internal static bool KeepsPlacedPaths { get; set; } = true;

		// Kept at most this many icon places a thread; past it they are all made again
		private const int KeptPlaces = 512;

		// The icons' shapes moved and scaled into the device rectangles they were drawn in, kept per thread (a path is never drawn by two threads
		// at once): an icon painted again where it stood draws the very same paths, without cloning and moving them again on every paint
		[ThreadStatic]
		private static Dictionary<(SvgIcon Icon, RectangleF Device), GraphicsPath[]> _placed;

		/// <summary>Test seam: how many icon places this thread keeps now.</summary>
		internal static int KeptPlaceCount => SvgIcon._placed?.Count ?? 0;

		// The icon's shapes in a device rectangle at a scale (the rectangle's), as Draw made them before: each path cloned and moved by the
		// rectangle's matrix; made once per rectangle
		private GraphicsPath[] PlacedPaths(RectangleF device, float scale)
		{
			Dictionary<(SvgIcon Icon, RectangleF Device), GraphicsPath[]> kept = SvgIcon._placed ??= new Dictionary<(SvgIcon Icon, RectangleF Device), GraphicsPath[]>();
			if (kept.TryGetValue((this, device), out GraphicsPath[] paths))
			{
				return paths;
			}

			if (kept.Count >= KeptPlaces)
			{
				foreach (GraphicsPath gone in kept.Values.SelectMany(p => p))
				{
					gone.Dispose();
				}

				kept.Clear();
			}

			paths = this.Placed(device, scale);
			kept[(this, device)] = paths;
			return paths;
		}

		// The icon's shapes made for a device rectangle at a scale: each path cloned and moved by the rectangle's matrix (the caller's to dispose)
		private GraphicsPath[] Placed(RectangleF device, float scale)
		{
			GraphicsPath[] paths = new GraphicsPath[this.Shapes.Count];
			using (Matrix matrix = new Matrix())
			{
				matrix.Translate(device.X - (this.ViewBox.X * scale), device.Y - (this.ViewBox.Y * scale));
				matrix.Scale(scale, scale);
				for (int i = 0; i < this.Shapes.Count; i++)
				{
					GraphicsPath path = (GraphicsPath)this.Shapes[i].Path.Clone();
					path.Transform(matrix);
					paths[i] = path;
				}
			}

			return paths;
		}

		/// <summary>The icon's halo: each shape filled and outlined in one colour, grown by width device px on every side.</summary>
		public void DrawHalo(Graphics g, RectangleF device, Color colour, float width)
		{
			float scale = Math.Min(device.Width / this.ViewBox.Width, device.Height / this.ViewBox.Height);
#if !LINUX
			if (D2DSurface.Of(g) is D2DSurface d2d)
			{
				// The stroke grown by width device px on every side, in viewBox units (the target's transform scales it back)
				foreach (Shape shape in this.Shapes)
				{
					float stroke = (shape.Stroke.HasValue ? shape.StrokeWidth : 0f) + (2f * width / scale);
					d2d.DrawIconShape(shape, shape.Fill.HasValue ? colour : null, colour, stroke, LineCap.Round, LineJoin.Round, scale, device.X - (this.ViewBox.X * scale),
						device.Y - (this.ViewBox.Y * scale));
				}

				return;
			}
#endif
			SmoothingMode smoothing = g.SmoothingMode;
			PixelOffsetMode offset = g.PixelOffsetMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.Half;
			using (Matrix matrix = new Matrix())
			using (SolidBrush brush = new SolidBrush(colour))
			{
				matrix.Translate(device.X - (this.ViewBox.X * scale), device.Y - (this.ViewBox.Y * scale));
				matrix.Scale(scale, scale);
				foreach (Shape shape in this.Shapes)
				{
					using (GraphicsPath path = (GraphicsPath)shape.Path.Clone())
					{
						path.Transform(matrix);
						if (shape.Fill.HasValue)
						{
							g.FillPath(brush, path);
						}

						float stroke = (shape.Stroke.HasValue ? shape.StrokeWidth * scale : 0f) + (2f * width);
						using (Pen pen = new Pen(colour, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
						{
							g.DrawPath(pen, path);
						}
					}
				}
			}

			g.PixelOffsetMode = offset;
			g.SmoothingMode = smoothing;
		}

		private Color Resolve(Color paint, Color colour, bool tinted)
		{
			if (paint == Color.Empty || this.FixedColourCount <= 1)
			{
				return paint == Color.Empty || paint.A == 255 ? colour : Color.FromArgb(paint.A, colour);
			}

			if (tinted)
			{
				return paint.A == 255 ? colour : Color.FromArgb(paint.A * colour.A / 255, paint);
			}

			return paint;
		}
	}
}
