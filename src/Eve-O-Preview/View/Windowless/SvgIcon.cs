using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// One icon source (an SVG of the subset those files use: svg, g with translate and scale, rect with rx and ry, line, circle, polyline,
	/// polygon, path with M L H V C A Z; fill, stroke, stroke-width, stroke-linecap, stroke-linejoin, fill-rule, colours as currentColor,
	/// #rrggbb or rgba), read into shapes in its viewBox's units and drawn at any size: so an icon is crisp at every scale (README section 6).
	/// A part in currentColor takes the colour of the place the icon stands; an icon drawn in one fixed colour takes it too (icons README: the
	/// engine replaces it with the token colour); an icon of several fixed colours keeps them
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
		/// Draws the icon into a device rectangle: currentColor parts, and every part of an icon of one fixed colour, in colour; its edges where
		/// the browser puts them (the viewBox's 0 is the rectangle's left edge), each px as much ink as the browser gives it: GDI+'s
		/// anti-aliasing counted 4 rows of samples that missed half of a 1.2 px stroke's edge px (the General icon's top bar, Edge's 148 drawn
		/// at 98). Each shape is laid out at 16 x 4 samples a px, as Edge's rasteriser counts a px (the General icon's straight strokes: Edge's
		/// every px), through the graphics' whole transform; its colour goes on each px at the share of samples it covers, the shapes over one
		/// another in their order, and the picture is set on whole device px
		/// </summary>
		public void Draw(Graphics g, RectangleF device, Color colour)
		{
			float scale = Math.Min(device.Width / this.ViewBox.Width, device.Height / this.ViewBox.Height);
			using (Matrix matrix = new Matrix())
			using (Matrix world = g.Transform)
			{
				matrix.Translate(device.X - (this.ViewBox.X * scale), device.Y - (this.ViewBox.Y * scale));
				matrix.Scale(scale, scale);
				List<(GraphicsPath Path, Shape Shape)> placed = new List<(GraphicsPath, Shape)>();
				try
				{
					RectangleF reach = RectangleF.Empty;
					foreach (Shape shape in this.Shapes)
					{
						GraphicsPath path = (GraphicsPath)shape.Path.Clone();
						path.Transform(matrix);
						placed.Add((path, shape));
						float width = shape.Stroke.HasValue ? shape.StrokeWidth * scale * SvgIcon.Stretch(world) : 0f;
						RectangleF bounds;
						using (GraphicsPath onDevice = (GraphicsPath)path.Clone())
						{
							onDevice.Transform(world);
							bounds = RectangleF.Inflate(onDevice.GetBounds(), width, width);
						}

						reach = reach.IsEmpty ? bounds : RectangleF.Union(reach, bounds);
					}

					Rectangle box = Rectangle.FromLTRB((int)Math.Floor(reach.Left) - 1, (int)Math.Floor(reach.Top) - 1, (int)Math.Ceiling(reach.Right) + 1, (int)Math.Ceiling(reach.Bottom) + 1);
					if (box.Width <= 0 || box.Height <= 0)
					{
						return;
					}

					using (Bitmap picture = new Bitmap(box.Width, box.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
					{
						using (Matrix samples = world.Clone())
						{
							// world units onto the picture's sample grid: the graphics' transform, the picture's place, the samples
							samples.Translate(-box.X, -box.Y, MatrixOrder.Append);
							samples.Scale(SamplesX, SamplesY, MatrixOrder.Append);
							foreach ((GraphicsPath path, Shape shape) in placed)
							{
								if (shape.Fill.HasValue)
								{
									SvgIcon.Cover(picture, samples, this.Resolve(shape.Fill.Value, colour), sample => sample.FillPath(Brushes.White, path));
								}

								if (shape.Stroke.HasValue)
								{
									using (Pen pen = new Pen(Color.White, shape.StrokeWidth * scale) { StartCap = shape.Cap, EndCap = shape.Cap, LineJoin = shape.Join })
									{
										SvgIcon.Cover(picture, samples, this.Resolve(shape.Stroke.Value, colour), sample => sample.DrawPath(pen, path));
									}
								}
							}
						}

						GraphicsState state = g.Save();
						try
						{
							g.ResetTransform();
							g.InterpolationMode = InterpolationMode.NearestNeighbor;
							g.PixelOffsetMode = PixelOffsetMode.Half;
							g.CompositingMode = CompositingMode.SourceOver;
							g.DrawImage(picture, box, 0, 0, box.Width, box.Height, GraphicsUnit.Pixel);
						}
						finally
						{
							g.Restore(state);
						}
					}
				}
				finally
				{
					foreach ((GraphicsPath path, Shape _) in placed)
					{
						path.Dispose();
					}
				}
			}
		}

		// The samples a device px is counted on, across and down (Draw)
		private const int SamplesX = 16;
		private const int SamplesY = 4;

		// How much a transform stretches a length at most (its larger axis): a stroke's reach through it
		private static float Stretch(Matrix m)
		{
			float[] e = m.Elements;
			return Math.Max((float)Math.Sqrt((e[0] * e[0]) + (e[1] * e[1])), (float)Math.Sqrt((e[2] * e[2]) + (e[3] * e[3])));
		}

		// One shape's colour put over a picture (whole device px) at the share of each px's samples the shape covers: drawn unsmoothed onto a
		// sample grid SamplesX x SamplesY times the picture (through samples: world units onto it), each sample in or out at its centre
		private static void Cover(Bitmap picture, Matrix samples, Color colour, Action<Graphics> draw)
		{
			int w = picture.Width, h = picture.Height;
			using (Bitmap grid = new Bitmap(w * SamplesX, h * SamplesY, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
			{
				using (Graphics sample = Graphics.FromImage(grid))
				{
					sample.SmoothingMode = SmoothingMode.None;
					sample.PixelOffsetMode = PixelOffsetMode.Half;
					sample.Transform = samples;
					draw(sample);
				}

				System.Drawing.Imaging.BitmapData read = grid.LockBits(new Rectangle(0, 0, grid.Width, grid.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
				System.Drawing.Imaging.BitmapData write = picture.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
				try
				{
					int[] cells = new int[grid.Width * grid.Height];
					for (int row = 0; row < grid.Height; row++)
					{
						System.Runtime.InteropServices.Marshal.Copy(read.Scan0 + (row * read.Stride), cells, row * grid.Width, grid.Width);
					}

					int[] pixels = new int[w * h];
					for (int row = 0; row < h; row++)
					{
						System.Runtime.InteropServices.Marshal.Copy(write.Scan0 + (row * write.Stride), pixels, row * w, w);
					}

					for (int y = 0; y < h; y++)
					{
						for (int x = 0; x < w; x++)
						{
							int inside = 0;
							for (int j = 0; j < SamplesY; j++)
							{
								int at = (((y * SamplesY) + j) * grid.Width) + (x * SamplesX);
								for (int i = 0; i < SamplesX; i++)
								{
									inside += (cells[at + i] >>> 24) > 127 ? 1 : 0;
								}
							}

							if (inside > 0)
							{
								pixels[(y * w) + x] = SvgIcon.Over(pixels[(y * w) + x], colour, colour.A * inside / (float)(SamplesX * SamplesY));
							}
						}
					}

					for (int row = 0; row < h; row++)
					{
						System.Runtime.InteropServices.Marshal.Copy(pixels, row * w, write.Scan0 + (row * write.Stride), w);
					}
				}
				finally
				{
					picture.UnlockBits(write);
					grid.UnlockBits(read);
				}
			}
		}

		// A colour at an alpha (0..255) over an ARGB px (not premultiplied): source over
		private static int Over(int under, Color colour, float alpha)
		{
			float a = alpha / 255f;
			float b = (under >>> 24) / 255f;
			float outA = a + (b * (1f - a));
			int Channel(int top, int bottom) => outA <= 0f ? 0 : (int)Math.Round(((top * a) + (bottom * b * (1f - a))) / outA, MidpointRounding.AwayFromZero);
			int red = Channel(colour.R, (under >> 16) & 0xFF);
			int green = Channel(colour.G, (under >> 8) & 0xFF);
			int blue = Channel(colour.B, under & 0xFF);
			return ((int)Math.Round(outA * 255f, MidpointRounding.AwayFromZero) << 24) | (red << 16) | (green << 8) | blue;
		}

		/// <summary>The icon's halo: each shape filled and outlined in one colour, grown by width device px on every side.</summary>
		public void DrawHalo(Graphics g, RectangleF device, Color colour, float width)
		{
			float scale = Math.Min(device.Width / this.ViewBox.Width, device.Height / this.ViewBox.Height);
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

		private Color Resolve(Color paint, Color colour)
		{
			if (paint == Color.Empty || this.FixedColourCount <= 1)
			{
				return paint == Color.Empty || paint.A == 255 ? colour : Color.FromArgb(paint.A, colour);
			}

			return paint;
		}
	}
}
