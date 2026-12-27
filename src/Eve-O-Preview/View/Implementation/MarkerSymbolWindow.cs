using EveOPreview.Services;
using EveOPreview.Services.Interop;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The status symbols' own window: the row of symbols with an alpha per pixel, so that a symbol's soft edge and its fade are partly
	// see-through, where the colour-keyed overlay could only show a pixel or not. A top-level window of EVE-O's own, built as the bleed's
	// (BleedGlowWindow): owned by the preview, layered (UpdateLayeredWindow with a premultiplied 32-bit picture), click-through
	// (WS_EX_TRANSPARENT) and never activated. It is only as large as the row (SymbolRow.Bounds) and lies over the overlay. The preview makes
	// it when a symbol is shown and closes it when none is (ThumbnailView.Symbols.cs). Its picture is drawn again only when the row changed, a
	// step of a pulse or a fade included; a move only moves the window, and the preview's opacity changes only its constant alpha
	public sealed class MarkerSymbolWindow : Form
	{
		// The picture at the window's size, premultiplied, and the row it shows
		private Bitmap _picture;
		private SymbolRow _row;

		internal MarkerSymbolWindow(Form owner)
		{
			this.Owner = owner;
			this.Name = "MarkerSymbolWindow";
			this.Text = "PreviewSymbols";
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

		// The constant alpha the window has now: the overlay's opacity
		internal byte ConstantAlpha { get; private set; }

		// Test seams: the picture (premultiplied, the window's size), and how often it was drawn
		internal Bitmap Picture => this._picture;
		internal int PictureDraws { get; private set; }

		// The window's extended styles, as it is created with them
		internal int ExtendedStyle => this.CreateParams.ExStyle;

		// What the window shows: the row, the place of the overlay it stands on (on the screen) and the overlay's opacity
		internal void Apply(SymbolRow row, Point overlay, double opacity)
		{
			bool stale = !row.ShowsTheSameAs(this._row);
			this._row = row;
			if (stale)
			{
				this.DrawPicture();
			}

			// WinForms moves an open window (SetWindowPos) and keeps the place for one not made yet; the picture's update gives the same place
			Rectangle bounds = row.Bounds;
			bounds.Offset(overlay);
			if (this.Bounds != bounds)
			{
				this.Bounds = bounds;
			}

			byte alpha = OverlayLayout.GlowConstantAlpha(1.0, opacity);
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

		// The preview's opacity changed (a hover, the setting): the constant alpha alone
		internal void SetOverlayOpacity(double opacity)
		{
			byte alpha = OverlayLayout.GlowConstantAlpha(1.0, opacity);
			if (alpha == this.ConstantAlpha)
			{
				return;
			}

			this.ConstantAlpha = alpha;
			this.PushAlpha();
		}

		// Shows the window right over another (the overlay, or a glow that lies over it), without taking the foreground. The picture goes
		// first: a layered window shows nothing until it has one
		internal void ShowOver(IntPtr below)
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

			this.PlaceOver(below);
		}

		// Right over the other window, swapping the two in place, as BleedGlowWindow.PlaceOver: neither leaves its band and neither rises over
		// another program's window
		internal void PlaceOver(IntPtr below)
		{
			User32NativeMethods.PlaceGlowUnder(this.Handle, below);
			User32NativeMethods.PlaceGlowUnder(below, this.Handle);
		}

		// The row in a picture of its size: the same bitmap while the size stays, as a pulse draws it at every step
		private void DrawPicture()
		{
			Rectangle row = this._row.Bounds;
			if ((this._picture == null) || (this._picture.Size != row.Size))
			{
				this._picture?.Dispose();
				this._picture = new Bitmap(row.Width, row.Height, PixelFormat.Format32bppPArgb);
			}

			using (Graphics g = Graphics.FromImage(this._picture))
			{
				g.Clear(Color.Transparent);
				g.TranslateTransform(-row.X, -row.Y);
				this._row.Draw(g, null, row);
			}

			this.PictureDraws++;
		}

		// The picture, the place and the constant alpha into the window; nothing before the window is made
		private void PushPicture()
		{
			if (this.IsHandleCreated && (this._picture != null))
			{
				User32NativeMethods.UpdateGlowPicture(this.Handle, this._picture, this.Bounds, this.ConstantAlpha);
			}
		}

		private void PushAlpha()
		{
			if (this.IsHandleCreated)
			{
				User32NativeMethods.UpdateGlowAlpha(this.Handle, this.ConstantAlpha);
			}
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

		// As the overlay's (ThumbnailOverlay.OnDpiChanged): the row stands in physical pixels, and a move onto a monitor of another scaling
		// must not resize it
		protected override void OnDpiChanged(DpiChangedEventArgs e)
		{
			e.Cancel = true;
			base.OnDpiChanged(e);
		}

		// Only the preview ends the window, by disposing it: one closed from outside (as ThumbnailOverlay.OnFormClosing) would take the symbols
		// with it, as the overlay paints none while the preview has this window
		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			if (ThumbnailOverlay.IsOutsideClose(e.CloseReason))
			{
				e.Cancel = true;
			}

			base.OnFormClosing(e);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._picture?.Dispose();
				this._picture = null;
			}

			base.Dispose(disposing);
		}
	}
}
