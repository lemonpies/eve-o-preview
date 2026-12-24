#if !LINUX
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using EveOPreview.Services.Interop;

namespace EveOPreview.View.Windowless.Direct2D
{
	/// <summary>
	/// A canvas's Direct2D render target and everything made for it: a window's (ID2D1HwndRenderTarget, its own swap chain presenting at once,
	/// no wait for the screen's refresh, the last frame kept so a part repaint repaints only that part) or a device context's
	/// (ID2D1DCRenderTarget, ForDC). 96 DPI, so a Direct2D unit is a device px of the engine's PaintContext. The brushes, layers and bitmaps
	/// made for the target go with it: ReleaseTarget frees them all, and the next frame makes them again. While a frame paints, the elements
	/// draw through the surface's stand-in Graphics (Proxy): PaintTarget and MockupText hand what they draw on it to the surface
	/// </summary>
	internal sealed partial class D2DSurface : IDisposable
	{
		// The surface whose frame paints on this thread now, if any (Of)
		[ThreadStatic]
		private static D2DSurface _drawing;

		// The window it presents to (IntPtr.Zero: a device context's surface)
		private readonly IntPtr _window;

		// The device context and its area a DC surface binds to on every frame
		private readonly IntPtr _dc;
		private readonly Rectangle _dcBounds;

		private readonly Bitmap _proxyImage;
		private IntPtr _target;
		private Methods _methods;
		private Size _size;

		// The whole target is painted on the next frame: it is new, or its size changed, and its buffer holds nothing yet
		private bool _wholeDue = true;
		private bool _disposed;

		private D2DSurface(IntPtr window, IntPtr dc, Rectangle dcBounds)
		{
			this._window = window;
			this._dc = dc;
			this._dcBounds = dcBounds;
			this._proxyImage = new Bitmap(1, 1, PixelFormat.Format32bppPArgb);
			this.Proxy = Graphics.FromImage(this._proxyImage);
		}

		/// <summary>A window's surface; its target is made on the first frame.</summary>
		public D2DSurface(IntPtr window)
			: this(window, IntPtr.Zero, Rectangle.Empty)
		{
		}

		/// <summary>
		/// Test seam: a surface drawing into a device context's area (a picture's), through an ID2D1DCRenderTarget bound to it on every frame;
		/// null where this thread has no Direct2D. Production code paints through a window's surface only
		/// </summary>
		internal static D2DSurface ForDC(IntPtr dc, Rectangle bounds)
		{
			return D2DFactory.Available ? new D2DSurface(IntPtr.Zero, dc, bounds) : null;
		}

		/// <summary>The stand-in Graphics the elements draw on while a frame paints: it measures, and holds the smoothing they set, never pixels.</summary>
		public Graphics Proxy { get; }

		/// <summary>Whether the surface holds a render target now (a hidden window's holds none: ReleaseTarget).</summary>
		public bool HasTarget => this._target != IntPtr.Zero;

		/// <summary>The surface painting a frame on this thread through this Graphics (its Proxy), else null: the Graphics draws its own pixels.</summary>
		public static D2DSurface Of(Graphics g)
		{
			D2DSurface drawing = D2DSurface._drawing;
			return drawing != null && ReferenceEquals(drawing.Proxy, g) ? drawing : null;
		}

		/// <summary>
		/// Whether the last frame Render could not paint failed only because the device was lost (D2DERR_RECREATE_TARGET: sleep and wake, a
		/// remote session, a display change, a driver reset): an expected result, which the next frame recovers from by making the target
		/// again, not a failure of Direct2D (Canvas.Direct2D.cs counts it so)
		/// </summary>
		public bool LostDevice { get; private set; }

		/// <summary>Whether a failed call's result is the lost device's (D2DERR_RECREATE_TARGET), which a new target recovers from.</summary>
		internal static bool IsLostDevice(int result)
		{
			return result == D2D.RECREATE_TARGET;
		}

		/// <summary>
		/// Paints one frame of a size: paint gets the device area to paint (the clip, or the whole when the target's buffer holds nothing yet),
		/// and draws inside it. False where Direct2D could not paint the frame (no Direct2D, a failed call, a lost device: LostDevice says
		/// which): the target is then released, and the caller paints the frame by GDI+
		/// </summary>
		public bool Render(Size size, Rectangle clip, Action<Rectangle> paint)
		{
			this.LostDevice = false;
			if (this._disposed || size.Width <= 0 || size.Height <= 0 || !this.EnsureTarget(size))
			{
				return false;
			}

			Rectangle whole = new Rectangle(Point.Empty, size);
			Rectangle area = this._wholeDue ? whole : Rectangle.Intersect(clip, whole);
			if (area.Width <= 0 || area.Height <= 0)
			{
				return true;
			}

			D2DSurface outer = D2DSurface._drawing;
			bool painted = false;
			int ended = 0;
			this._methods.BeginDraw(this._target);
			D2DSurface._drawing = this;
			try
			{
				this.StartFrame(area);
				paint(area);
				painted = true;
			}
			catch (COMException failed)
			{
				// A Direct2D or DirectWrite call failed in the frame (ComTable.Check: a refused font, a target that can make no more, a lost
				// device): the frame is given up, the target released below, and the canvas paints this frame by GDI+ (Canvas.Direct2D.cs)
				this.LostDevice = D2DSurface.IsLostDevice(failed.HResult);
			}
			finally
			{
				this.EndFrame();
				D2DSurface._drawing = outer;
				ended = this._methods.EndDraw(this._target, IntPtr.Zero, IntPtr.Zero);
				if (D2DSurface.IsLostDevice(ended))
				{
					this.LostDevice = true;
				}

				if (!painted || ended < 0)
				{
					// D2DERR_RECREATE_TARGET (D2D.RECREATE_TARGET) or any other failure: the next frame makes the target again, whole
					this.ReleaseTarget();
				}
			}

			if (!painted || ended < 0)
			{
				return false;
			}

			this._wholeDue = false;
			return true;
		}

		/// <summary>The window's size changed: the target's buffer takes it (on the next frame, if it has none now), and the next frame paints it whole.</summary>
		public void Resize(Size size)
		{
			if (this._target == IntPtr.Zero || this._window == IntPtr.Zero || size == this._size || size.Width <= 0 || size.Height <= 0)
			{
				return;
			}

			D2D1_SIZE_U pixels = new D2D1_SIZE_U(size);
			if (ComTable.Method<HwndTargetResize>(this._target, Slot.HwndTargetResize)(this._target, ref pixels) < 0)
			{
				this.ReleaseTarget();
				return;
			}

			this._size = size;
			this._wholeDue = true;
		}

		/// <summary>
		/// Frees the render target and everything made for it (brushes, layers, bitmaps) at once: a hidden window holds no video memory. The
		/// next frame makes them again
		/// </summary>
		public void ReleaseTarget()
		{
			this.ReleaseTargetResources();
			ComTable.Release(ref this._target);
			this._methods = null;
			this._size = Size.Empty;
			this._wholeDue = true;
		}

		public void Dispose()
		{
			if (this._disposed)
			{
				return;
			}

			this._disposed = true;
			this.ReleaseTarget();
			this.Proxy.Dispose();
			this._proxyImage.Dispose();
		}

		// The target for a frame of a size: made where there is none (a window's at its size, a device context's bound to its area), a window's
		// resized where the size changed; false where Direct2D refused it
		private bool EnsureTarget(Size size)
		{
			if (this._target != IntPtr.Zero && this._window != IntPtr.Zero)
			{
				this.Resize(size);
			}

			try
			{
				if (this._target == IntPtr.Zero)
				{
					if (!D2DFactory.Available)
					{
						return false;
					}

					this._target = this._window != IntPtr.Zero ? D2DSurface.WindowTarget(this._window, size) : D2DSurface.DCTarget();
					this._methods = new Methods(this._target);
					this._size = size;
					this._wholeDue = true;
				}

				if (this._window == IntPtr.Zero)
				{
					// A device context's target draws into whatever the context holds now: bound on every frame, and painted whole
					RECT bounds = new RECT(this._dcBounds.Left, this._dcBounds.Top, this._dcBounds.Right, this._dcBounds.Bottom);
					ComTable.Check(ComTable.Method<DCTargetBindDC>(this._target, Slot.DCTargetBindDC)(this._target, this._dc, ref bounds), "BindDC");
					this._wholeDue = true;
				}

				return true;
			}
			catch (COMException failed)
			{
				// The target could not be made or bound (Microsoft: CreateHwndRenderTarget fails without a usable device, BindDC on a bad
				// context, or a device lost meanwhile): no target, and the canvas paints by GDI+
				this.LostDevice = D2DSurface.IsLostDevice(failed.HResult);
				this.ReleaseTarget();
				return false;
			}
		}

		// The window's own target: 32-bit BGRA with its alpha ignored (the window is opaque, and ClearType text needs it), GDI-compatible,
		// presenting at once and keeping its last frame
		private static IntPtr WindowTarget(IntPtr window, Size size)
		{
			D2D1_RENDER_TARGET_PROPERTIES properties = D2DSurface.TargetProperties();
			D2D1_HWND_RENDER_TARGET_PROPERTIES hwnd = new D2D1_HWND_RENDER_TARGET_PROPERTIES
			{
				Hwnd = window,
				PixelSize = new D2D1_SIZE_U(size),
				PresentOptions = D2D.PRESENT_OPTIONS_IMMEDIATELY | D2D.PRESENT_OPTIONS_RETAIN_CONTENTS,
			};
			IntPtr factory = D2DFactory.Factory;
			ComTable.Check(ComTable.Method<FactoryCreateHwndRenderTarget>(factory, Slot.FactoryCreateHwndRenderTarget)(factory, ref properties, ref hwnd, out IntPtr target), "CreateHwndRenderTarget");
			return target;
		}

		private static IntPtr DCTarget()
		{
			D2D1_RENDER_TARGET_PROPERTIES properties = D2DSurface.TargetProperties();
			IntPtr factory = D2DFactory.Factory;
			ComTable.Check(ComTable.Method<FactoryCreateDCRenderTarget>(factory, Slot.FactoryCreateDCRenderTarget)(factory, ref properties, out IntPtr target), "CreateDCRenderTarget");
			return target;
		}

		private static D2D1_RENDER_TARGET_PROPERTIES TargetProperties()
		{
			return new D2D1_RENDER_TARGET_PROPERTIES
			{
				Type = D2D.RENDER_TARGET_TYPE_DEFAULT,
				PixelFormat = new D2D1_PIXEL_FORMAT { Format = D2D.DXGI_FORMAT_B8G8R8A8_UNORM, AlphaMode = D2D.ALPHA_MODE_IGNORE },
				DpiX = 96f,
				DpiY = 96f,
				Usage = D2D.RENDER_TARGET_USAGE_GDI_COMPATIBLE,
				MinLevel = D2D.FEATURE_LEVEL_DEFAULT,
			};
		}

		/// <summary>A render target's methods the surface calls, each taken once from its table.</summary>
		private sealed class Methods
		{
			public Methods(IntPtr target)
			{
				this.CreateBitmap = ComTable.Method<TargetCreateBitmap>(target, Slot.TargetCreateBitmap);
				this.CreateSolidColorBrush = ComTable.Method<TargetCreateSolidColorBrush>(target, Slot.TargetCreateSolidColorBrush);
				this.CreateLayer = ComTable.Method<TargetCreateLayer>(target, Slot.TargetCreateLayer);
				this.FillRectangle = ComTable.Method<TargetFillRectangle>(target, Slot.TargetFillRectangle);
				this.DrawRoundedRectangle = ComTable.Method<TargetDrawRoundedRectangle>(target, Slot.TargetDrawRoundedRectangle);
				this.FillRoundedRectangle = ComTable.Method<TargetFillRoundedRectangle>(target, Slot.TargetFillRoundedRectangle);
				this.FillEllipse = ComTable.Method<TargetFillEllipse>(target, Slot.TargetFillEllipse);
				this.DrawGeometry = ComTable.Method<TargetDrawGeometry>(target, Slot.TargetDrawGeometry);
				this.FillGeometry = ComTable.Method<TargetFillGeometry>(target, Slot.TargetFillGeometry);
				this.DrawBitmap = ComTable.Method<TargetDrawBitmap>(target, Slot.TargetDrawBitmap);
				this.DrawTextLayout = ComTable.Method<TargetDrawTextLayout>(target, Slot.TargetDrawTextLayout);
				this.SetTransform = ComTable.Method<TargetSetTransform>(target, Slot.TargetSetTransform);
				this.SetAntialiasMode = ComTable.Method<ComSetMode>(target, Slot.TargetSetAntialiasMode);
				this.SetTextAntialiasMode = ComTable.Method<ComSetMode>(target, Slot.TargetSetTextAntialiasMode);
				this.PushLayer = ComTable.Method<TargetPushLayer>(target, Slot.TargetPushLayer);
				this.PopLayer = ComTable.Method<ComVoid>(target, Slot.TargetPopLayer);
				this.PushAxisAlignedClip = ComTable.Method<TargetPushAxisAlignedClip>(target, Slot.TargetPushAxisAlignedClip);
				this.PopAxisAlignedClip = ComTable.Method<ComVoid>(target, Slot.TargetPopAxisAlignedClip);
				this.BeginDraw = ComTable.Method<ComVoid>(target, Slot.TargetBeginDraw);
				this.EndDraw = ComTable.Method<TargetEndDraw>(target, Slot.TargetEndDraw);
			}

			public TargetCreateBitmap CreateBitmap { get; }

			public TargetCreateSolidColorBrush CreateSolidColorBrush { get; }

			public TargetCreateLayer CreateLayer { get; }

			public TargetFillRectangle FillRectangle { get; }

			public TargetDrawRoundedRectangle DrawRoundedRectangle { get; }

			public TargetFillRoundedRectangle FillRoundedRectangle { get; }

			public TargetFillEllipse FillEllipse { get; }

			public TargetDrawGeometry DrawGeometry { get; }

			public TargetFillGeometry FillGeometry { get; }

			public TargetDrawBitmap DrawBitmap { get; }

			public TargetDrawTextLayout DrawTextLayout { get; }

			public TargetSetTransform SetTransform { get; }

			public ComSetMode SetAntialiasMode { get; }

			public ComSetMode SetTextAntialiasMode { get; }

			public TargetPushLayer PushLayer { get; }

			public ComVoid PopLayer { get; }

			public TargetPushAxisAlignedClip PushAxisAlignedClip { get; }

			public ComVoid PopAxisAlignedClip { get; }

			public ComVoid BeginDraw { get; }

			public TargetEndDraw EndDraw { get; }
		}
	}
}
#endif
