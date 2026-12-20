#if !LINUX
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View.Windowless.Direct2D
{
	/// <summary>
	/// A GDI+ path as a Direct2D path geometry: the same figures, lines and cubic Béziers point for point (GDI+ keeps an arc as Béziers), so a
	/// shape the engine builds as a GraphicsPath (a rounded box, a ring, an icon's outline) fills the same area on the GPU
	/// </summary>
	internal static class D2DGeometry
	{
		// GDI+'s PathPointType (gdipluspath.h): the point's type in the low 3 bits, the figure's close in the top bit
		private const byte TypeMask = 0x07;
		private const byte Start = 0x00;
		private const byte Bezier = 0x03;
		private const byte CloseSubpath = 0x80;

		/// <summary>One figure of a path: its start, its segments in order (a line is one point, a Bézier three) and whether it closes.</summary>
		internal sealed class Figure
		{
			public PointF Start { get; set; }

			public List<(bool Bezier, PointF[] Points)> Segments { get; } = new List<(bool, PointF[])>();

			public bool Closed { get; set; }
		}

		/// <summary>A GDI+ path's points and types as figures, every point moved by offset (GDI+'s px centre to Direct2D's px edge).</summary>
		internal static List<Figure> Figures(PointF[] points, byte[] types, float offset)
		{
			List<Figure> figures = new List<Figure>();
			Figure figure = null;
			for (int i = 0; i < points.Length; i++)
			{
				byte type = (byte)(types[i] & TypeMask);
				PointF p = new PointF(points[i].X + offset, points[i].Y + offset);
				if (type == Start || figure == null)
				{
					figure = new Figure { Start = p };
					figures.Add(figure);
				}
				else if (type == Bezier && i + 2 < points.Length)
				{
					PointF[] bezier = { p, new PointF(points[i + 1].X + offset, points[i + 1].Y + offset), new PointF(points[i + 2].X + offset, points[i + 2].Y + offset) };
					figure.Segments.Add((true, bezier));
					i += 2;
				}
				else
				{
					figure.Segments.Add((false, new[] { p }));
				}

				if ((types[i] & CloseSubpath) != 0)
				{
					figure.Closed = true;
					figure = null;
				}
			}

			return figures;
		}

		/// <summary>A path geometry of a GDI+ path on a factory, its points moved by offset; the caller releases it.</summary>
		public static IntPtr Build(IntPtr factory, GraphicsPath path, float offset)
		{
			if (path.PointCount == 0)
			{
				return D2DGeometry.Build(factory, new List<Figure>(), path.FillMode);
			}

			return D2DGeometry.Build(factory, D2DGeometry.Figures(path.PathPoints, path.PathTypes, offset), path.FillMode);
		}

		/// <summary>Figures as a path geometry on a factory, filled by a GDI+ fill mode; the caller releases it.</summary>
		public static IntPtr Build(IntPtr factory, List<Figure> figures, FillMode fillMode)
		{
			ComTable.Check(ComTable.Method<ComCreate>(factory, Slot.FactoryCreatePathGeometry)(factory, out IntPtr geometry), "CreatePathGeometry");
			IntPtr sink = IntPtr.Zero;
			try
			{
				ComTable.Check(ComTable.Method<ComCreate>(geometry, Slot.PathGeometryOpen)(geometry, out sink), "ID2D1PathGeometry.Open");
				ComTable.Method<ComSetMode>(sink, Slot.SinkSetFillMode)(sink, fillMode == FillMode.Winding ? D2D.FILL_MODE_WINDING : D2D.FILL_MODE_ALTERNATE);
				SinkBeginFigure begin = ComTable.Method<SinkBeginFigure>(sink, Slot.SinkBeginFigure);
				SinkAddLines lines = ComTable.Method<SinkAddLines>(sink, Slot.SinkAddLines);
				SinkAddBeziers beziers = ComTable.Method<SinkAddBeziers>(sink, Slot.SinkAddBeziers);
				ComSetMode end = ComTable.Method<ComSetMode>(sink, Slot.SinkEndFigure);
				foreach (Figure figure in figures)
				{
					begin(sink, new D2D1_POINT_2F(figure.Start.X, figure.Start.Y), D2D.FIGURE_BEGIN_FILLED);
					D2DGeometry.AddSegments(sink, figure, lines, beziers);
					end(sink, figure.Closed ? D2D.FIGURE_END_CLOSED : D2D.FIGURE_END_OPEN);
				}

				ComTable.Check(ComTable.Method<ComResult>(sink, Slot.SinkClose)(sink), "ID2D1GeometrySink.Close");
			}
			catch
			{
				// A geometry whose sink failed is useless: released before the failure goes on to the paint, which paints by GDI+ (D2DSurface.Render)
				ComTable.Release(ref geometry);
				throw;
			}
			finally
			{
				ComTable.Release(ref sink);
			}

			return geometry;
		}

		// A figure's segments, each run of lines and each run of Béziers given to the sink in one call
		private static void AddSegments(IntPtr sink, Figure figure, SinkAddLines lines, SinkAddBeziers beziers)
		{
			List<D2D1_POINT_2F> lineRun = new List<D2D1_POINT_2F>();
			List<D2D1_BEZIER_SEGMENT> bezierRun = new List<D2D1_BEZIER_SEGMENT>();
			void Flush()
			{
				if (lineRun.Count > 0)
				{
					lines(sink, lineRun.ToArray(), (uint)lineRun.Count);
					lineRun.Clear();
				}

				if (bezierRun.Count > 0)
				{
					beziers(sink, bezierRun.ToArray(), (uint)bezierRun.Count);
					bezierRun.Clear();
				}
			}

			foreach ((bool bezier, PointF[] points) in figure.Segments)
			{
				if (bezier)
				{
					if (lineRun.Count > 0)
					{
						Flush();
					}

					bezierRun.Add(new D2D1_BEZIER_SEGMENT
					{
						Point1 = new D2D1_POINT_2F(points[0].X, points[0].Y),
						Point2 = new D2D1_POINT_2F(points[1].X, points[1].Y),
						Point3 = new D2D1_POINT_2F(points[2].X, points[2].Y),
					});
				}
				else
				{
					if (bezierRun.Count > 0)
					{
						Flush();
					}

					lineRun.Add(new D2D1_POINT_2F(points[0].X, points[0].Y));
				}
			}

			Flush();
		}
	}
}
#endif
