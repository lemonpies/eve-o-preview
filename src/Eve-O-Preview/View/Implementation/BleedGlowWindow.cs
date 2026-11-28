using EveOPreview.Services;
using EveOPreview.Services.Interop;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The status-effect bleed's own window (the GUI walk, item 3): a smooth glow in from every edge of the preview, each pixel partly
	// see-through, where the colour-keyed overlay could only paint a dither of opaque dots. A top-level window of EVE-O's own, owned by the
	// preview as the overlay is, layered with per-pixel alpha (UpdateLayeredWindow with a premultiplied 32-bit picture), click-through
	// (WS_EX_TRANSPARENT: a click on it reaches the preview or the overlay as before) and never activated. It lies over the preview's
	// client area, where the overlay is, and under the overlay, so the labels, the border and the icons stay over it. The preview makes it
	// when a bleed is shown and closes it when none is (ThumbnailView.Glow.cs): with the bleed off it never exists. The pulse (shape E)
	// changes only the window's constant alpha, through the one timer of all previews (BleedGlowPulse); the picture is made again only when
	// the size, the look or the shape changed. Without the pulse (shape B) nothing ticks
	public sealed class BleedGlowWindow : Form, IBleedPulsed
	{
		private readonly BleedGlowPulse _pulse;
		// The picture at the window's size, premultiplied, and what it was made for
		private Bitmap _picture;
		private BleedLook _look;
		private bool _pulsing;
		private double _opacity = 1.0;
		// The pulse's level last given (1 without the pulse)
		private double _level = 1.0;

		internal BleedGlowWindow(Form owner, BleedGlowPulse pulse)
		{
			this._pulse = pulse;
			this.Owner = owner;
			this.Name = "BleedGlowWindow";
			this.Text = "PreviewGlow";
			this.AutoScaleMode = AutoScaleMode.None;
			this.FormBorderStyle = FormBorderStyle.None;
			this.StartPosition = FormStartPosition.Manual;
			this.ControlBox = false;
			this.MinimizeBox = false;
			this.MaximizeBox = false;
			this.ShowIcon = false;
			this.ShowInTaskbar = false;
		}

		// Topmost for the window's creation, as the overlay's (ThumbnailOverlay.IsTopMost): set by the preview, which moves the band itself
		public bool IsTopMost { get; set; }

		internal BleedLook Look => this._look;
		internal bool Pulsing => this._pulsing;

		// The constant alpha the window has now: the pulse's level (all of it without the pulse) times the overlay's opacity
		internal byte ConstantAlpha { get; private set; }

		// Test seams: the picture (premultiplied, the window's size), how often it was made, and how often each kind of update went out
		internal Bitmap Picture => this._picture;
		internal int PictureBuilds { get; private set; }
		internal int PicturePushes { get; private set; }
		internal int AlphaPushes { get; private set; }

		// The window's extended styles, as it is created with them
		internal int ExtendedStyle => this.CreateParams.ExStyle;

		// What the window shows: its place (the preview's client area on the screen, the overlay's bounds), the effect's look, the shape
		// (pulse or still) and the overlay's opacity. The picture is made again only when the size, the look or the shape changed; a move
		// only moves the window, and a change of the opacity only its constant alpha
		internal void Apply(Rectangle bounds, BleedLook look, bool pulsing, double opacity)
		{
			bool stale = (this._picture == null) || (this._picture.Size != bounds.Size) || !this._look.Equals(look) || (this._pulsing != pulsing);
			this._look = look;
			this._pulsing = pulsing;
			this._opacity = opacity;
			if (stale)
			{
				this.BuildPicture(bounds.Size);
			}

			// WinForms moves an open window (SetWindowPos) and keeps the place for one not made yet; the picture's update gives the same place
			if (this.Bounds != bounds)
			{
				this.Bounds = bounds;
			}

			if (pulsing)
			{
				this._pulse.Join(this);
				this._level = this._pulse.Level;
			}
			else
			{
				this._pulse.Leave(this);
				this._level = 1.0;
			}

			byte alpha = OverlayLayout.GlowConstantAlpha(this._level, this._opacity);
			bool alphaChanged = alpha != this.ConstantAlpha;
			this.ConstantAlpha = alpha;
			if (stale)
			{
				this.PushPicture();
			}
			else if (alphaChanged)
			{
				this.PushAlpha();
			}
		}

		// Shows the window right under the overlay (above), without taking the foreground. The picture goes first: a layered window shows
		// nothing until it has one
		// With overOverlay (the fake preview's opaque fill is the overlay's) it goes right over the overlay instead (PlaceOver)
		internal void ShowUnder(IntPtr above, bool overOverlay = false)
		{
			if (!this.IsHandleCreated)
			{
				this.CreateHandle();
				this.PushPicture();
			}

			if (!this.Visible)
			{
				this.Show();
			}

			if (overOverlay)
			{
				this.PlaceOver(above);
			}
			else
			{
				User32NativeMethods.PlaceGlowUnder(this.Handle, above);
			}
		}

		// Right over the overlay, swapping the two in place: the glow goes right under the overlay, then the overlay right under the glow.
		// Neither leaves its band and neither rises over another program's window, whichever band they are in
		internal void PlaceOver(IntPtr overlay)
		{
			User32NativeMethods.PlaceGlowUnder(this.Handle, overlay);
			User32NativeMethods.PlaceGlowUnder(overlay, this.Handle);
		}

		// A step of the pulse: the constant alpha alone, and only when it changed
		void IBleedPulsed.Pulse(double level)
		{
			if (!this._pulsing)
			{
				return;
			}

			this._level = level;
			byte alpha = OverlayLayout.GlowConstantAlpha(level, this._opacity);
			if (alpha == this.ConstantAlpha)
			{
				return;
			}

			this.ConstantAlpha = alpha;
			this.PushAlpha();
		}

		private void BuildPicture(Size size)
		{
			this._picture?.Dispose();
			this._picture = null;
			if ((size.Width <= 0) || (size.Height <= 0))
			{
				return;
			}

			int[] pixels = OverlayLayout.GlowPixels(size.Width, size.Height, this._look, this._pulsing, premultiplied: true);
			Bitmap picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
			BitmapData data = picture.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
			try
			{
				for (int y = 0; y < size.Height; y++)
				{
					Marshal.Copy(pixels, y * size.Width, data.Scan0 + (y * data.Stride), size.Width);
				}
			}
			finally
			{
				picture.UnlockBits(data);
			}

			this._picture = picture;
			this.PictureBuilds++;
		}

		// The picture, the place and the constant alpha into the window; nothing before the window is made
		private void PushPicture()
		{
			if (!this.IsHandleCreated || (this._picture == null))
			{
				return;
			}

			this.PicturePushes++;
			User32NativeMethods.UpdateGlowPicture(this.Handle, this._picture, this.Bounds, this.ConstantAlpha);
		}

		private void PushAlpha()
		{
			if (!this.IsHandleCreated)
			{
				return;
			}

			this.AlphaPushes++;
			User32NativeMethods.UpdateGlowAlpha(this.Handle, this.ConstantAlpha);
		}

		// Shown without taking the foreground, as the overlay (ThumbnailOverlay.ShowWithoutActivation)
		protected override bool ShowWithoutActivation => true;

		// Layered with per-pixel alpha, click-through, never activated and no taskbar button; topmost from its creation while the preview is
		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams parameters = base.CreateParams;
				parameters.ExStyle |= (int)(User32NativeMethods.WS_EX_LAYERED | User32NativeMethods.WS_EX_TRANSPARENT | InteropConstants.WS_EX_NOACTIVATE | InteropConstants.WS_EX_TOOLWINDOW);
				if (this.IsTopMost)
				{
					parameters.ExStyle |= (int)InteropConstants.WS_EX_TOPMOST;
				}

				return parameters;
			}
		}

		// As the overlay's (ThumbnailOverlay.OnDpiChanged): the window covers the preview's client area in physical pixels, and a move onto a
		// monitor of another scaling must not resize it
		protected override void OnDpiChanged(DpiChangedEventArgs e)
		{
			e.Cancel = true;
			base.OnDpiChanged(e);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._pulse.Leave(this);
				this._picture?.Dispose();
				this._picture = null;
			}

			base.Dispose(disposing);
		}
	}
}
