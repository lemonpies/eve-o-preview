using System.Drawing;
using System.Windows.Forms;
#if !LINUX
using EveOPreview.View.Windowless.Direct2D;
#endif

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The canvas's window painted on the GPU (Windows): a WM_PAINT runs the canvas's paint pass on its Direct2D surface (D2DSurface), text by
	/// DirectWrite, instead of on WinForms' double buffer. Everything else paints by GDI+ exactly as before: PaintCanvas (every picture and
	/// test), an OnPaint not run by a WM_PAINT (a print, WM_PRINTCLIENT, or a test's call), a canvas whose Direct2D failed three frames in a
	/// row (a lost device's frame doesn't count: AfterFailedGpuFrame), and the Linux build. A hidden window holds no render target
	/// (OnVisibleChanged): no video memory while the settings window is in the tray. The window's paint (OnPaint) and the paint pass both
	/// ways share are here too
	/// </summary>
	public partial class Canvas
	{
		protected override void OnPaintBackground(PaintEventArgs pevent)
		{
			// OnPaint paints the whole canvas
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			// A window's WM_PAINT on the GPU where it can, else by GDI+
			if (!this.PaintOnGpu(e))
			{
				this.PaintCanvas(e.Graphics, e.ClipRectangle, true);
			}
		}

		// The paint pass on a GDI+ Graphics (PaintCanvas) or a window's Direct2D surface (PaintOnGpu): the background, the elements,
		// the focus's mark, the drop place and the lifted row, the rounded edge
		private void PaintPass(PaintContext context, Rectangle clip, bool live)
		{
			Rectangle whole = new Rectangle(Point.Empty, this.ClientSize);
			context.SquareWindow = this.LeavesCornersToDwm(live);
			context.FillDevice(whole, this.Background);
			this.PaintInFlowThenPositioned(context, Rectangle.Inflate(clip, 1, 1));
			this.PaintFocus(context);
			this.PaintDrop(context);
			this.PaintFloat(context);
			if (this.DrawsEdge(live))
			{
				context.WindowEdge(whole, this.WindowRadius, this.Background);
			}
		}

		// Whether a paint leaves the window's corners to DWM: the live paint of a window DWM rounds and borders itself (SystemRoundsCorners)
		private bool LeavesCornersToDwm(bool live)
		{
			return live && this.SystemRoundsCorners;
		}

		// Whether a paint draws the window's rounded edge
		private bool DrawsEdge(bool live)
		{
			return this.WindowRadius > 0f && !this.LeavesCornersToDwm(live);
		}

#if !LINUX
		// WM_PAINT (winuser.h)
		private const int WM_PAINT = 0x000F;

		// After this many frames in a row Direct2D could not paint, the canvas paints by GDI+ for good, with WinForms' double buffer again
		private const int GpuTries = 3;

		private D2DSurface _d2d;

		// Whether the OnPaint running now is a WM_PAINT's that paints on the GPU
		private bool _gpuPaint;

		private int _gpuFailures;
		private bool _gpuRefused;

		protected override void WndProc(ref Message m)
		{
			if (m.Msg != WM_PAINT)
			{
				if (!this.TakeTilt(ref m))
				{
					base.WndProc(ref m);
				}

				return;
			}

			// WinForms' double buffer lays its own picture over the window after OnPaint: off while the GPU paints the window, on otherwise
			bool gpu = this.PaintsOnGpu;
			if (this.GetStyle(ControlStyles.OptimizedDoubleBuffer) == gpu)
			{
				this.SetStyle(ControlStyles.OptimizedDoubleBuffer, !gpu);
			}

			this._gpuPaint = gpu;
			try
			{
				base.WndProc(ref m);
			}
			finally
			{
				this._gpuPaint = false;
			}
		}

		// The window paints on the GPU: shown, Direct2D there, and not given up on
		private bool PaintsOnGpu => !this._gpuRefused && !this.DesignMode && this.IsHandleCreated && this.Visible && D2DFactory.Available;

		/// <summary>
		/// Paints a WM_PAINT's frame on the GPU: true where it is painted (a frame Direct2D could not paint is painted by GDI+ through a buffer, as
		/// WinForms' double buffer paints it), false where OnPaint paints by GDI+ as always (not a WM_PAINT on the GPU)
		/// </summary>
		private bool PaintOnGpu(PaintEventArgs e)
		{
			if (!this._gpuPaint)
			{
				return false;
			}

			// A due layout first (M1), as PaintCanvas runs it
			this.FlushLayout();
			this._d2d ??= new D2DSurface(this.Handle);
			if (this._d2d.Render(this.ClientSize, e.ClipRectangle, area => this.PaintPass(new PaintContext(this._d2d, this.EngineScale, this.Palette, this._language), area, true)))
			{
				this._gpuFailures = 0;
				return true;
			}

			(this._gpuFailures, this._gpuRefused) = Canvas.AfterFailedGpuFrame(this._gpuFailures, this._d2d.LostDevice);
			if (this._gpuRefused)
			{
				this.DropGpu();
			}

			using (BufferedGraphics buffer = BufferedGraphicsManager.Current.Allocate(e.Graphics, this.ClientRectangle))
			{
				this.PaintCanvas(buffer.Graphics, e.ClipRectangle, true);
				buffer.Render(e.Graphics);
			}

			return true;
		}

		/// <summary>
		/// The failures in a row and whether the canvas gives Direct2D up, after a frame it could not paint: a lost device (sleep and wake, a
		/// remote session, a display change, a driver reset: D2DSurface.LostDevice) is no failure, as the next frame makes the target again and
		/// paints on the GPU once the device is back; any other failure counts, and GpuTries of them in a row give Direct2D up for good
		/// </summary>
		internal static (int Failures, bool Refused) AfterFailedGpuFrame(int failures, bool lostDevice)
		{
			if (lostDevice)
			{
				return (failures, false);
			}

			return (failures + 1, failures + 1 >= GpuTries);
		}

		// The window's size changed: its target's buffer takes it
		private void ResizeGpu()
		{
			this._d2d?.Resize(this.ClientSize);
		}

		// The window hid (to the tray): its render target and all made for it are freed; the next paint after it shows makes them again
		private void ReleaseGpuTarget()
		{
			this._d2d?.ReleaseTarget();
		}

		// The window is gone (its handle destroyed, the canvas disposed): its surface goes with it
		private void DropGpu()
		{
			this._d2d?.Dispose();
			this._d2d = null;
		}
#else
		// The tilted wheel goes to the key box under it, as in the Windows build; every other message is WinForms' own
		protected override void WndProc(ref Message m)
		{
			if (!this.TakeTilt(ref m))
			{
				base.WndProc(ref m);
			}
		}

		private bool PaintOnGpu(PaintEventArgs e)
		{
			return false;
		}

		private void ResizeGpu()
		{
		}

		private void ReleaseGpuTarget()
		{
		}

		private void DropGpu()
		{
		}
#endif
	}
}
