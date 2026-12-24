#if !LINUX
using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Runtime.InteropServices;

namespace EveOPreview.View.Windowless.Direct2D
{
	// The structures of d2d1.h and dwrite.h the canvas passes, laid out as the Windows SDK lays them out for x64 (sequential, natural
	// alignment: a pointer field on 8 bytes). Direct2DRendererTests checks every size and every offset that alignment moves

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_COLOR_F
	{
		public float R;
		public float G;
		public float B;
		public float A;

		// Direct2D's colours are straight (not premultiplied), 0 to 1 a channel
		public static D2D1_COLOR_F From(Color colour)
		{
			return new D2D1_COLOR_F { R = colour.R / 255f, G = colour.G / 255f, B = colour.B / 255f, A = colour.A / 255f };
		}
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_POINT_2F
	{
		public float X;
		public float Y;

		public D2D1_POINT_2F(float x, float y)
		{
			this.X = x;
			this.Y = y;
		}
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_RECT_F
	{
		public float Left;
		public float Top;
		public float Right;
		public float Bottom;

		public D2D1_RECT_F(RectangleF r)
		{
			this.Left = r.Left;
			this.Top = r.Top;
			this.Right = r.Right;
			this.Bottom = r.Bottom;
		}

		// D2D1::InfiniteRect(): a layer's content bounds that bound nothing
		public static D2D1_RECT_F Infinite => new D2D1_RECT_F { Left = -float.MaxValue, Top = -float.MaxValue, Right = float.MaxValue, Bottom = float.MaxValue };
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_SIZE_U
	{
		public uint Width;
		public uint Height;

		public D2D1_SIZE_U(Size size)
		{
			this.Width = (uint)Math.Max(1, size.Width);
			this.Height = (uint)Math.Max(1, size.Height);
		}
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_ROUNDED_RECT
	{
		public D2D1_RECT_F Rect;
		public float RadiusX;
		public float RadiusY;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_ELLIPSE
	{
		public D2D1_POINT_2F Point;
		public float RadiusX;
		public float RadiusY;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_MATRIX_3X2_F
	{
		public float M11;
		public float M12;
		public float M21;
		public float M22;
		public float Dx;
		public float Dy;

		// A scale, then a move (the move in device px)
		public static D2D1_MATRIX_3X2_F Placed(float scale, float dx, float dy)
		{
			return new D2D1_MATRIX_3X2_F { M11 = scale, M12 = 0f, M21 = 0f, M22 = scale, Dx = dx, Dy = dy };
		}

		public static D2D1_MATRIX_3X2_F Identity => Placed(1f, 0f, 0f);
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_BEZIER_SEGMENT
	{
		public D2D1_POINT_2F Point1;
		public D2D1_POINT_2F Point2;
		public D2D1_POINT_2F Point3;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_PIXEL_FORMAT
	{
		public int Format;
		public int AlphaMode;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_RENDER_TARGET_PROPERTIES
	{
		public int Type;
		public D2D1_PIXEL_FORMAT PixelFormat;
		public float DpiX;
		public float DpiY;
		public int Usage;
		public int MinLevel;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_HWND_RENDER_TARGET_PROPERTIES
	{
		public IntPtr Hwnd;
		public D2D1_SIZE_U PixelSize;
		public int PresentOptions;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_BITMAP_PROPERTIES
	{
		public D2D1_PIXEL_FORMAT PixelFormat;
		public float DpiX;
		public float DpiY;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_LAYER_PARAMETERS
	{
		public D2D1_RECT_F ContentBounds;
		public IntPtr GeometricMask;
		public int MaskAntialiasMode;
		public D2D1_MATRIX_3X2_F MaskTransform;
		public float Opacity;
		public IntPtr OpacityBrush;
		public int LayerOptions;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct D2D1_STROKE_STYLE_PROPERTIES
	{
		public int StartCap;
		public int EndCap;
		public int DashCap;
		public int LineJoin;
		public float MiterLimit;
		public int DashStyle;
		public float DashOffset;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct DWRITE_TRIMMING
	{
		public int Granularity;
		public uint Delimiter;
		public uint DelimiterCount;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct DWRITE_FONT_FEATURE
	{
		public uint Tag;
		public uint Parameter;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct DWRITE_TEXT_RANGE
	{
		public uint Start;
		public uint Length;
	}

	// The enumerations' values the canvas uses (d2d1.h, dcommon.h, dxgiformat.h, dwrite.h)
	internal static class D2D
	{
		public const int RENDER_TARGET_TYPE_DEFAULT = 0;
		public const int DXGI_FORMAT_B8G8R8A8_UNORM = 87;
		public const int ALPHA_MODE_PREMULTIPLIED = 1;
		public const int ALPHA_MODE_IGNORE = 3;
		public const int RENDER_TARGET_USAGE_GDI_COMPATIBLE = 2;
		public const int FEATURE_LEVEL_DEFAULT = 0;
		public const int PRESENT_OPTIONS_RETAIN_CONTENTS = 1;
		public const int PRESENT_OPTIONS_IMMEDIATELY = 2;
		public const int ANTIALIAS_MODE_PER_PRIMITIVE = 0;
		public const int ANTIALIAS_MODE_ALIASED = 1;
		public const int TEXT_ANTIALIAS_MODE_CLEARTYPE = 1;
		public const int TEXT_ANTIALIAS_MODE_GRAYSCALE = 2;
		public const int BITMAP_INTERPOLATION_MODE_NEAREST_NEIGHBOR = 0;
		public const int BITMAP_INTERPOLATION_MODE_LINEAR = 1;
		public const int DRAW_TEXT_OPTIONS_NONE = 0;
		public const int LAYER_OPTIONS_NONE = 0;
		public const int LAYER_OPTIONS_INITIALIZE_FOR_CLEARTYPE = 1;
		public const int FILL_MODE_ALTERNATE = 0;
		public const int FILL_MODE_WINDING = 1;
		public const int FIGURE_BEGIN_FILLED = 0;
		public const int FIGURE_END_OPEN = 0;
		public const int FIGURE_END_CLOSED = 1;
		public const int CAP_STYLE_FLAT = 0;
		public const int CAP_STYLE_SQUARE = 1;
		public const int CAP_STYLE_ROUND = 2;
		public const int CAP_STYLE_TRIANGLE = 3;
		public const int LINE_JOIN_MITER = 0;
		public const int LINE_JOIN_BEVEL = 1;
		public const int LINE_JOIN_ROUND = 2;
		public const int LINE_JOIN_MITER_OR_BEVEL = 3;
		public const int DASH_STYLE_SOLID = 0;
		public const int DASH_STYLE_CUSTOM = 5;

		// D2DERR_RECREATE_TARGET: the device was lost (a driver reset, a remote session, a display change); the target is made again
		public const int RECREATE_TARGET = unchecked((int)0x8899000C);

		public const int DWRITE_FONT_WEIGHT_NORMAL = 400;
		public const int DWRITE_FONT_WEIGHT_SEMI_BOLD = 600;
		public const int DWRITE_FONT_WEIGHT_BOLD = 700;
		public const int DWRITE_FONT_STYLE_NORMAL = 0;
		public const int DWRITE_FONT_STYLE_ITALIC = 2;
		public const int DWRITE_FONT_STRETCH_NORMAL = 5;
		public const int DWRITE_WORD_WRAPPING_NO_WRAP = 1;
		public const int DWRITE_TRIMMING_GRANULARITY_CHARACTER = 1;
		public const int DWRITE_LINE_SPACING_METHOD_UNIFORM = 1;

		// DWRITE_FONT_FEATURE_TAG_KERNING: DWRITE_MAKE_OPENTYPE_TAG('k', 'e', 'r', 'n'), the first letter in the lowest byte
		public const uint DWRITE_FONT_FEATURE_TAG_KERNING = 0x6E72656B;
	}

	// The COM table slots called, each as d2d1.h and dwrite.h declare the interface's methods in order (IUnknown 0 to 2; ID2D1Resource 3,
	// GetFactory; a method's place counts only its virtual methods, never the inline overloads the headers add)
	internal static class Slot
	{
		// ID2D1Factory: 3 ReloadSystemMetrics, 4 GetDesktopDpi, 5 CreateRectangleGeometry, 6 CreateRoundedRectangleGeometry,
		// 7 CreateEllipseGeometry, 8 CreateGeometryGroup, 9 CreateTransformedGeometry, 10 CreatePathGeometry, 11 CreateStrokeStyle,
		// 12 CreateDrawingStateBlock, 13 CreateWicBitmapRenderTarget, 14 CreateHwndRenderTarget, 15 CreateDxgiSurfaceRenderTarget,
		// 16 CreateDCRenderTarget
		public const int FactoryCreateRoundedRectangleGeometry = 6;
		public const int FactoryCreatePathGeometry = 10;
		public const int FactoryCreateStrokeStyle = 11;
		public const int FactoryCreateHwndRenderTarget = 14;
		public const int FactoryCreateDCRenderTarget = 16;

		// ID2D1RenderTarget (after ID2D1Resource): 4 CreateBitmap, 5 CreateBitmapFromWicBitmap, 6 CreateSharedBitmap, 7 CreateBitmapBrush,
		// 8 CreateSolidColorBrush, 9 CreateGradientStopCollection, 10 CreateLinearGradientBrush, 11 CreateRadialGradientBrush,
		// 12 CreateCompatibleRenderTarget, 13 CreateLayer, 14 CreateMesh, 15 DrawLine, 16 DrawRectangle, 17 FillRectangle,
		// 18 DrawRoundedRectangle, 19 FillRoundedRectangle, 20 DrawEllipse, 21 FillEllipse, 22 DrawGeometry, 23 FillGeometry, 24 FillMesh,
		// 25 FillOpacityMask, 26 DrawBitmap, 27 DrawText, 28 DrawTextLayout, 29 DrawGlyphRun, 30 SetTransform, 31 GetTransform,
		// 32 SetAntialiasMode, 33 GetAntialiasMode, 34 SetTextAntialiasMode, 35 GetTextAntialiasMode, 36 SetTextRenderingParams,
		// 37 GetTextRenderingParams, 38 SetTags, 39 GetTags, 40 PushLayer, 41 PopLayer, 42 Flush, 43 SaveDrawingState,
		// 44 RestoreDrawingState, 45 PushAxisAlignedClip, 46 PopAxisAlignedClip, 47 Clear, 48 BeginDraw, 49 EndDraw, 50 GetPixelFormat,
		// 51 SetDpi, 52 GetDpi, 53 GetSize, 54 GetPixelSize, 55 GetMaximumBitmapSize, 56 IsSupported. The ones returning a structure by
		// value (50, 53, 54) are never called: the canvas knows its size
		public const int TargetCreateBitmap = 4;
		public const int TargetCreateSolidColorBrush = 8;
		public const int TargetCreateLayer = 13;
		public const int TargetFillRectangle = 17;
		public const int TargetDrawRoundedRectangle = 18;
		public const int TargetFillRoundedRectangle = 19;
		public const int TargetFillEllipse = 21;
		public const int TargetDrawGeometry = 22;
		public const int TargetFillGeometry = 23;
		public const int TargetDrawBitmap = 26;
		public const int TargetDrawTextLayout = 28;
		public const int TargetSetTransform = 30;
		public const int TargetSetAntialiasMode = 32;
		public const int TargetSetTextAntialiasMode = 34;
		public const int TargetPushLayer = 40;
		public const int TargetPopLayer = 41;
		public const int TargetPushAxisAlignedClip = 45;
		public const int TargetPopAxisAlignedClip = 46;
		public const int TargetBeginDraw = 48;
		public const int TargetEndDraw = 49;

		// ID2D1HwndRenderTarget (after ID2D1RenderTarget): 57 CheckWindowState, 58 Resize, 59 GetHwnd
		public const int HwndTargetResize = 58;

		// ID2D1DCRenderTarget (after ID2D1RenderTarget): 57 BindDC
		public const int DCTargetBindDC = 57;

		// ID2D1Geometry (after ID2D1Resource): 4 GetBounds to 16 Widen; ID2D1PathGeometry: 17 Open, 18 Stream, 19 GetSegmentCount,
		// 20 GetFigureCount
		public const int PathGeometryOpen = 17;

		// ID2D1SimplifiedGeometrySink (after IUnknown): 3 SetFillMode, 4 SetSegmentFlags, 5 BeginFigure, 6 AddLines, 7 AddBeziers,
		// 8 EndFigure, 9 Close
		public const int SinkSetFillMode = 3;
		public const int SinkBeginFigure = 5;
		public const int SinkAddLines = 6;
		public const int SinkAddBeziers = 7;
		public const int SinkEndFigure = 8;
		public const int SinkClose = 9;

		// IDWriteFactory (after IUnknown): 3 GetSystemFontCollection, 4 CreateCustomFontCollection, 5 RegisterFontCollectionLoader,
		// 6 UnregisterFontCollectionLoader, 7 CreateFontFileReference, 8 CreateCustomFontFileReference, 9 CreateFontFace,
		// 10 CreateRenderingParams, 11 CreateMonitorRenderingParams, 12 CreateCustomRenderingParams, 13 RegisterFontFileLoader,
		// 14 UnregisterFontFileLoader, 15 CreateTextFormat, 16 CreateTypography, 17 GetGdiInterop, 18 CreateTextLayout,
		// 19 CreateGdiCompatibleTextLayout, 20 CreateEllipsisTrimmingSign, 21 CreateTextAnalyzer, 22 CreateNumberSubstitution,
		// 23 CreateGlyphRunAnalysis
		public const int WriteCreateTextFormat = 15;
		public const int WriteCreateTypography = 16;
		public const int WriteCreateTextLayout = 18;
		public const int WriteCreateEllipsisTrimmingSign = 20;

		// IDWriteTextFormat (after IUnknown): 3 SetTextAlignment, 4 SetParagraphAlignment, 5 SetWordWrapping, 6 SetReadingDirection,
		// 7 SetFlowDirection, 8 SetIncrementalTabStop, 9 SetTrimming, 10 SetLineSpacing, then the getters 11 to 27
		public const int FormatSetWordWrapping = 5;
		public const int FormatSetTrimming = 9;
		public const int FormatSetLineSpacing = 10;

		// IDWriteTypography (after IUnknown): 3 AddFontFeature, 4 GetFontFeatureCount, 5 GetFontFeature
		public const int TypographyAddFontFeature = 3;

		// IDWriteTextLayout (after IDWriteTextFormat's 3 to 27): 28 SetMaxWidth, 29 SetMaxHeight, 30 SetFontCollection, 31 SetFontFamilyName,
		// 32 SetFontWeight, 33 SetFontStyle, 34 SetFontStretch, 35 SetFontSize, 36 SetUnderline, 37 SetStrikethrough, 38 SetDrawingEffect,
		// 39 SetInlineObject, 40 SetTypography, 41 SetLocaleName, then the getters
		public const int LayoutSetTypography = 40;
	}

	// The methods' signatures (stdcall: x64 has one convention). A structure the header passes by pointer is a ref; one passed by value is
	// 8 bytes (D2D1_POINT_2F, D2D1_SIZE_U, DWRITE_FONT_FEATURE, DWRITE_TEXT_RANGE), which x64 passes in a register as the managed side does

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void ComVoid(IntPtr self);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int ComResult(IntPtr self);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void ComSetMode(IntPtr self, int mode);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int ComSetModeResult(IntPtr self, int mode);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int ComCreate(IntPtr self, out IntPtr made);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int FactoryCreateRoundedRectangleGeometry(IntPtr self, ref D2D1_ROUNDED_RECT rect, out IntPtr geometry);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int FactoryCreateStrokeStyle(IntPtr self, ref D2D1_STROKE_STYLE_PROPERTIES properties, [In] float[] dashes, uint dashCount, out IntPtr style);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int FactoryCreateHwndRenderTarget(IntPtr self, ref D2D1_RENDER_TARGET_PROPERTIES properties, ref D2D1_HWND_RENDER_TARGET_PROPERTIES hwndProperties, out IntPtr target);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int FactoryCreateDCRenderTarget(IntPtr self, ref D2D1_RENDER_TARGET_PROPERTIES properties, out IntPtr target);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int TargetCreateBitmap(IntPtr self, D2D1_SIZE_U size, IntPtr source, uint pitch, ref D2D1_BITMAP_PROPERTIES properties, out IntPtr bitmap);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int TargetCreateSolidColorBrush(IntPtr self, ref D2D1_COLOR_F colour, IntPtr brushProperties, out IntPtr brush);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int TargetCreateLayer(IntPtr self, IntPtr size, out IntPtr layer);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetFillRectangle(IntPtr self, ref D2D1_RECT_F rect, IntPtr brush);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetDrawRoundedRectangle(IntPtr self, ref D2D1_ROUNDED_RECT rect, IntPtr brush, float strokeWidth, IntPtr strokeStyle);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetFillRoundedRectangle(IntPtr self, ref D2D1_ROUNDED_RECT rect, IntPtr brush);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetFillEllipse(IntPtr self, ref D2D1_ELLIPSE ellipse, IntPtr brush);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetDrawGeometry(IntPtr self, IntPtr geometry, IntPtr brush, float strokeWidth, IntPtr strokeStyle);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetFillGeometry(IntPtr self, IntPtr geometry, IntPtr brush, IntPtr opacityBrush);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetDrawBitmap(IntPtr self, IntPtr bitmap, ref D2D1_RECT_F destination, float opacity, int interpolation, ref D2D1_RECT_F source);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetDrawTextLayout(IntPtr self, D2D1_POINT_2F origin, IntPtr layout, IntPtr brush, int options);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetSetTransform(IntPtr self, ref D2D1_MATRIX_3X2_F transform);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetPushLayer(IntPtr self, ref D2D1_LAYER_PARAMETERS parameters, IntPtr layer);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void TargetPushAxisAlignedClip(IntPtr self, ref D2D1_RECT_F rect, int antialias);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int TargetEndDraw(IntPtr self, IntPtr tag1, IntPtr tag2);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int HwndTargetResize(IntPtr self, ref D2D1_SIZE_U size);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int DCTargetBindDC(IntPtr self, IntPtr hdc, ref Services.Interop.RECT rect);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void SinkBeginFigure(IntPtr self, D2D1_POINT_2F start, int figureBegin);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void SinkAddLines(IntPtr self, [In] D2D1_POINT_2F[] points, uint count);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate void SinkAddBeziers(IntPtr self, [In] D2D1_BEZIER_SEGMENT[] beziers, uint count);

	[UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
	internal delegate int WriteCreateTextFormat(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string family, IntPtr collection, int weight, int style, int stretch, float size,
		[MarshalAs(UnmanagedType.LPWStr)] string locale, out IntPtr format);

	[UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
	internal delegate int WriteCreateTextLayout(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string text, uint length, IntPtr format, float maxWidth, float maxHeight, out IntPtr layout);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int WriteCreateEllipsisTrimmingSign(IntPtr self, IntPtr format, out IntPtr sign);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int TypographyAddFontFeature(IntPtr self, DWRITE_FONT_FEATURE feature);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int LayoutSetTypography(IntPtr self, IntPtr typography, DWRITE_TEXT_RANGE range);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int FormatSetTrimming(IntPtr self, ref DWRITE_TRIMMING trimming, IntPtr sign);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	internal delegate int FormatSetLineSpacing(IntPtr self, int method, float lineSpacing, float baseline);

	/// <summary>A method of a COM object from its table, and the object's release (IUnknown 2, through Marshal.Release).</summary>
	internal static class ComTable
	{
		// One delegate per method and signature: every object of a class shares its table, so a method is wrapped once for the process
		private static readonly ConcurrentDictionary<(IntPtr Method, Type Signature), Delegate> Methods = new ConcurrentDictionary<(IntPtr, Type), Delegate>();

		public static T Method<T>(IntPtr instance, int slot)
			where T : Delegate
		{
			IntPtr table = Marshal.ReadIntPtr(instance);
			IntPtr method = Marshal.ReadIntPtr(table, slot * IntPtr.Size);
			return (T)Methods.GetOrAdd((method, typeof(T)), static key => Marshal.GetDelegateForFunctionPointer(key.Method, key.Signature));
		}

		public static void Release(ref IntPtr instance)
		{
			if (instance != IntPtr.Zero)
			{
				Marshal.Release(instance);
				instance = IntPtr.Zero;
			}
		}

		// A failed HRESULT as the exception the canvas's paint catches (Canvas.Direct2D.cs) and paints by GDI+ after
		public static void Check(int result, string call)
		{
			if (result < 0)
			{
				throw new COMException(call, result);
			}
		}
	}
}
#endif
