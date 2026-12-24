#if !LINUX
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using EveOPreview.Services.Interop;

namespace EveOPreview.View.Windowless.Direct2D
{
	/// <summary>
	/// The factories and what does not depend on a render target: a single-threaded Direct2D factory for each painting thread (the canvases
	/// paint on their window's thread; a factory's objects work with that factory's targets only, so its geometries and stroke styles are
	/// kept with it), and DirectWrite's shared factory for the process with each thread's text formats. Made on first use and kept for the
	/// thread's life: none of them holds video memory (the targets do, D2DSurface)
	/// </summary>
	internal static class D2DFactory
	{
		// Kept at most this many of each; past it they are all released and made again
		private const int KeptFormats = 256;
		private const int KeptStrokes = 64;
		private const int KeptShapes = 512;

		// The locale DirectWrite shapes text for: the engine's fonts are named, so the locale only picks among a font's own variants
		private const string Locale = "en-us";

		[ThreadStatic]
		private static IntPtr _factory;

		// Whether this thread asked for its factory and was refused (no Direct2D: the canvas paints by GDI+)
		[ThreadStatic]
		private static bool _refused;

		private static readonly object WriteLock = new object();
		private static IntPtr _write;
		private static bool _writeRefused;

		[ThreadStatic]
		private static Dictionary<(string Family, float Size, int Weight, bool Italic, bool Ellipsis), IntPtr> _formats;

		[ThreadStatic]
		private static IntPtr _noKerning;

		[ThreadStatic]
		private static Dictionary<(LineCap Start, LineCap End, LineJoin Join, float Miter, string Dashes), IntPtr> _strokes;

		[ThreadStatic]
		private static Dictionary<SvgIcon.Shape, IntPtr> _shapes;

		/// <summary>This thread's Direct2D factory, made on first use; IntPtr.Zero where Direct2D refused it.</summary>
		public static IntPtr Factory
		{
			get
			{
				if (D2DFactory._factory == IntPtr.Zero && !D2DFactory._refused)
				{
					Guid iid = Direct2DNativeMethods.IID_ID2D1Factory;
					int result = Direct2DNativeMethods.D2D1CreateFactory(Direct2DNativeMethods.D2D1_FACTORY_TYPE_SINGLE_THREADED, ref iid, IntPtr.Zero, out IntPtr factory);
					D2DFactory._refused = result < 0 || factory == IntPtr.Zero;
					D2DFactory._factory = D2DFactory._refused ? IntPtr.Zero : factory;
				}

				return D2DFactory._factory;
			}
		}

		/// <summary>The process's DirectWrite factory, made on first use; IntPtr.Zero where DirectWrite refused it.</summary>
		public static IntPtr Write
		{
			get
			{
				lock (D2DFactory.WriteLock)
				{
					if (D2DFactory._write == IntPtr.Zero && !D2DFactory._writeRefused)
					{
						Guid iid = Direct2DNativeMethods.IID_IDWriteFactory;
						int result = Direct2DNativeMethods.DWriteCreateFactory(Direct2DNativeMethods.DWRITE_FACTORY_TYPE_SHARED, ref iid, out IntPtr write);
						D2DFactory._writeRefused = result < 0 || write == IntPtr.Zero;
						D2DFactory._write = D2DFactory._writeRefused ? IntPtr.Zero : write;
					}

					return D2DFactory._write;
				}
			}
		}

		/// <summary>Whether this thread can paint with Direct2D and DirectWrite: both factories made.</summary>
		public static bool Available => D2DFactory.Factory != IntPtr.Zero && D2DFactory.Write != IntPtr.Zero;

		/// <summary>
		/// The text format of a family at a size in px (DIPs at 96 DPI) and a weight (DWRITE_FONT_WEIGHT: 400, 600 or 700, EngineFonts.WriteFace),
		/// kept: one line, never wrapped, cut with "…" where asked
		/// </summary>
		public static IntPtr TextFormat(string family, float size, int weight, bool italic, bool ellipsis)
		{
			Dictionary<(string, float, int, bool, bool), IntPtr> formats = D2DFactory._formats ??= new Dictionary<(string, float, int, bool, bool), IntPtr>();
			(string, float, int, bool, bool) key = (family, size, weight, italic, ellipsis);
			if (formats.TryGetValue(key, out IntPtr format))
			{
				return format;
			}

			if (formats.Count >= KeptFormats)
			{
				// The typography goes with the formats it is drawn with, and is made again with them
				D2DFactory.ReleaseAll(formats);
				ComTable.Release(ref D2DFactory._noKerning);
			}

			IntPtr write = D2DFactory.Write;
			ComTable.Check(ComTable.Method<WriteCreateTextFormat>(write, Slot.WriteCreateTextFormat)(write, family, IntPtr.Zero, weight,
				italic ? D2D.DWRITE_FONT_STYLE_ITALIC : D2D.DWRITE_FONT_STYLE_NORMAL, D2D.DWRITE_FONT_STRETCH_NORMAL, size, Locale, out format), "CreateTextFormat");
			try
			{
				ComTable.Check(ComTable.Method<ComSetModeResult>(format, Slot.FormatSetWordWrapping)(format, D2D.DWRITE_WORD_WRAPPING_NO_WRAP), "SetWordWrapping");
				// The line's baseline a size below its top: D2DSurface.DrawText puts the top there above the baseline MockupText works out
				ComTable.Check(ComTable.Method<FormatSetLineSpacing>(format, Slot.FormatSetLineSpacing)(format, D2D.DWRITE_LINE_SPACING_METHOD_UNIFORM, 2f * size, size), "SetLineSpacing");
				if (ellipsis)
				{
					IntPtr sign = IntPtr.Zero;
					try
					{
						ComTable.Check(ComTable.Method<WriteCreateEllipsisTrimmingSign>(write, Slot.WriteCreateEllipsisTrimmingSign)(write, format, out sign), "CreateEllipsisTrimmingSign");
						DWRITE_TRIMMING trimming = new DWRITE_TRIMMING { Granularity = D2D.DWRITE_TRIMMING_GRANULARITY_CHARACTER, Delimiter = 0, DelimiterCount = 0 };
						ComTable.Check(ComTable.Method<FormatSetTrimming>(format, Slot.FormatSetTrimming)(format, ref trimming, sign), "SetTrimming");
					}
					finally
					{
						// The format holds its own reference to the sign
						ComTable.Release(ref sign);
					}
				}
			}
			catch
			{
				// A half-made format is never kept: released before the failure goes on to the paint, which paints by GDI+ (D2DSurface.Render)
				ComTable.Release(ref format);
				throw;
			}

			formats[key] = format;
			return format;
		}

		/// <summary>
		/// This thread's typography with kerning off ('kern' at 0), made on first use and kept: the mock-ups draw with font-kerning: none, and
		/// MockupText measures by GDI+, which never kerns, so a line on the GPU has the widths the layout measured
		/// </summary>
		public static IntPtr NoKerning
		{
			get
			{
				if (D2DFactory._noKerning == IntPtr.Zero)
				{
					IntPtr write = D2DFactory.Write;
					ComTable.Check(ComTable.Method<ComCreate>(write, Slot.WriteCreateTypography)(write, out IntPtr typography), "CreateTypography");
					try
					{
						DWRITE_FONT_FEATURE kerning = new DWRITE_FONT_FEATURE { Tag = D2D.DWRITE_FONT_FEATURE_TAG_KERNING, Parameter = 0 };
						ComTable.Check(ComTable.Method<TypographyAddFontFeature>(typography, Slot.TypographyAddFontFeature)(typography, kerning), "AddFontFeature");
					}
					catch
					{
						// A half-made typography is never kept: released before the failure goes on to the paint, which paints by GDI+ (D2DSurface.Render)
						ComTable.Release(ref typography);
						throw;
					}

					D2DFactory._noKerning = typography;
				}

				return D2DFactory._noKerning;
			}
		}

		/// <summary>
		/// One line's text layout in a text format (TextFormat), kerning off over the whole line (NoKerning), at most maxWidth wide (the format
		/// cuts it with "…" there where it was made to) and maxHeight high, measured in DirectWrite's natural mode (CreateTextLayout's); the
		/// caller releases it
		/// </summary>
		public static IntPtr TextLayout(string text, IntPtr format, float maxWidth, float maxHeight)
		{
			IntPtr typography = D2DFactory.NoKerning;
			IntPtr write = D2DFactory.Write;
			uint length = (uint)text.Length;
			ComTable.Check(ComTable.Method<WriteCreateTextLayout>(write, Slot.WriteCreateTextLayout)(write, text, length, format, maxWidth, maxHeight, out IntPtr layout), "CreateTextLayout");
			try
			{
				DWRITE_TEXT_RANGE line = new DWRITE_TEXT_RANGE { Start = 0, Length = length };
				ComTable.Check(ComTable.Method<LayoutSetTypography>(layout, Slot.LayoutSetTypography)(layout, typography, line), "SetTypography");
			}
			catch
			{
				// A half-made layout is never handed out: released before the failure goes on to the paint, which paints by GDI+ (D2DSurface.Render)
				ComTable.Release(ref layout);
				throw;
			}

			return layout;
		}

		/// <summary>The stroke style of a pen's caps, join, miter limit and dashes (in pen widths, null: solid), kept.</summary>
		public static IntPtr StrokeStyle(LineCap start, LineCap end, LineJoin join, float miter, float[] dashes)
		{
			Dictionary<(LineCap, LineCap, LineJoin, float, string), IntPtr> strokes = D2DFactory._strokes ??= new Dictionary<(LineCap, LineCap, LineJoin, float, string), IntPtr>();
			string dashKey = dashes == null ? string.Empty : string.Join(",", dashes);
			(LineCap, LineCap, LineJoin, float, string) key = (start, end, join, miter, dashKey);
			if (strokes.TryGetValue(key, out IntPtr style))
			{
				return style;
			}

			if (strokes.Count >= KeptStrokes)
			{
				D2DFactory.ReleaseAll(strokes);
			}

			D2D1_STROKE_STYLE_PROPERTIES properties = new D2D1_STROKE_STYLE_PROPERTIES
			{
				StartCap = D2DFactory.Cap(start),
				EndCap = D2DFactory.Cap(end),
				DashCap = D2D.CAP_STYLE_FLAT,
				LineJoin = D2DFactory.Join(join),
				MiterLimit = miter,
				DashStyle = dashes == null ? D2D.DASH_STYLE_SOLID : D2D.DASH_STYLE_CUSTOM,
				DashOffset = 0f,
			};
			IntPtr factory = D2DFactory.Factory;
			ComTable.Check(ComTable.Method<FactoryCreateStrokeStyle>(factory, Slot.FactoryCreateStrokeStyle)(factory, ref properties, dashes, dashes == null ? 0u : (uint)dashes.Length, out style), "CreateStrokeStyle");
			strokes[key] = style;
			return style;
		}

		/// <summary>
		/// An icon shape's path geometry in its viewBox's units, kept: made once and drawn at any size and scale through the target's transform
		/// (D2DSurface.DrawIconShape)
		/// </summary>
		public static IntPtr ShapeGeometry(SvgIcon.Shape shape)
		{
			Dictionary<SvgIcon.Shape, IntPtr> shapes = D2DFactory._shapes ??= new Dictionary<SvgIcon.Shape, IntPtr>();
			if (shapes.TryGetValue(shape, out IntPtr geometry))
			{
				return geometry;
			}

			if (shapes.Count >= KeptShapes)
			{
				D2DFactory.ReleaseAll(shapes);
			}

			geometry = D2DGeometry.Build(D2DFactory.Factory, shape.Path, 0f);
			shapes[shape] = geometry;
			return geometry;
		}

		/// <summary>A rounded rectangle's geometry (a rounded clip's mask); the caller releases it.</summary>
		public static IntPtr RoundedGeometry(RectangleF rect, float radius)
		{
			D2D1_ROUNDED_RECT rounded = new D2D1_ROUNDED_RECT { Rect = new D2D1_RECT_F(rect), RadiusX = radius, RadiusY = radius };
			IntPtr factory = D2DFactory.Factory;
			ComTable.Check(ComTable.Method<FactoryCreateRoundedRectangleGeometry>(factory, Slot.FactoryCreateRoundedRectangleGeometry)(factory, ref rounded, out IntPtr geometry), "CreateRoundedRectangleGeometry");
			return geometry;
		}

		// GDI+'s caps as Direct2D's: an anchor or a custom cap has no Direct2D form and draws flat
		private static int Cap(LineCap cap)
		{
			switch (cap)
			{
				case LineCap.Round:
				case LineCap.RoundAnchor:
					return D2D.CAP_STYLE_ROUND;
				case LineCap.Square:
				case LineCap.SquareAnchor:
					return D2D.CAP_STYLE_SQUARE;
				case LineCap.Triangle:
					return D2D.CAP_STYLE_TRIANGLE;
				default:
					return D2D.CAP_STYLE_FLAT;
			}
		}

		private static int Join(LineJoin join)
		{
			switch (join)
			{
				case LineJoin.Round:
					return D2D.LINE_JOIN_ROUND;
				case LineJoin.Bevel:
					return D2D.LINE_JOIN_BEVEL;
				case LineJoin.MiterClipped:
					return D2D.LINE_JOIN_MITER;
				default:
					return D2D.LINE_JOIN_MITER_OR_BEVEL;
			}
		}

		internal static void ReleaseAll<TKey>(Dictionary<TKey, IntPtr> kept)
		{
			foreach (TKey key in new List<TKey>(kept.Keys))
			{
				IntPtr made = kept[key];
				ComTable.Release(ref made);
			}

			kept.Clear();
		}
	}
}
#endif
