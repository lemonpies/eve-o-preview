using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.Services.Implementation.Intel;
using EveOPreview.Services.Interop;
using EveOPreview.View.Windowless;

namespace EveOPreview.View
{
	// The looks of a floating button (00 E6.8): at rest the bare icon, with the pointer on it the hover ring and fill, while the left
	// button is down on it the pressed ring and fill, one drawn pixel lower. A drag shows it at rest
	public enum FloatingButtonLook
	{
		Rest,
		Hover,
		Pressed
	}

	// The intel button: a small window of its own, borderless and always on top like a preview, that never takes the foreground
	// (WS_EX_NOACTIVATE and MA_NOACTIVATE, as ThumbnailView.Actions does), so a press leaves the client in front where it is; it is no Tab
	// stop of any page. A left click presses it; a left drag moves it, past the previews' drag threshold, and where it ends is reported.
	// One size at a time (SetScale); the player does not resize it. it is drawn as 00 E6.8 draws the floating buttons: the icon of the icon
	// registry (i-btn-intel, or i-btn-dotlan for the Dotlan button made from this code), 22 drawn pixels in a window of 26, with the 00
	// .fbtn-wrap ring and fill round it while hovered or pressed, in the dark or the light palette. The window is layered with per-pixel
	// alpha (UpdateLayeredWindow, as BleedGlowWindow), so the margin and the icon's cut corners show what is behind them and take no click.
	// It has no text at all: no tooltip, no line under it, and no glow after a press
	public sealed class IntelButtonForm : Form
	{
		// 00 .fbtn-wrap .hov and .prs: ring and fill, dark and light (00 .light), and the brightness each look's filter gives
		private static readonly Color HoverRingDark = Color.FromArgb(125, 211, 252);
		private static readonly Color HoverFillDark = Color.FromArgb(41, 56, 189, 248);
		private static readonly Color PressedRingDark = Color.FromArgb(56, 189, 248);
		private static readonly Color PressedFillDark = Color.FromArgb(115, 22, 54, 74);
		private static readonly Color HoverRingLight = Color.FromArgb(2, 132, 199);
		private static readonly Color HoverFillLight = Color.FromArgb(36, 2, 132, 199);
		private static readonly Color PressedRingLight = Color.FromArgb(3, 105, 161);
		private static readonly Color PressedFillLight = Color.FromArgb(56, 3, 105, 161);
		private const float HoverBrightness = 1.16f;
		private const float PressedBrightness = 0.84f;
		// The wrap's corner radius and its inset in the window, in drawn pixels: a 24 x 24 box with the 1 px ring outside it
		private const float WrapRadius = 4f;
		private const float WrapInset = 1f;

		private Point _pressPointer;
		private Point _pressLocation;
		private bool _pressed;
		// Ctrl was held when the press began (the Dotlan button's Ctrl+click)
		private bool _pressCtrl;
		private bool _dragging;
		private bool _hovered;
		private int _scalePercent = ThumbnailLimits.IntelButtonScalePercentDefault;
		// The DPI the window is sized at: the monitor's it stands on once its window exists (SizeAtMonitorDpi), or the one the
		// caller gave for where it is about to stand (SetScale with a DPI: the spawn slot's, the settings window's monitor). A window not made
		// yet answers the system DPI, not its monitor's
		private int _dpi;

		public IntelButtonForm()
		{
			this.FormBorderStyle = FormBorderStyle.None;
			this.ShowInTaskbar = false;
			this.StartPosition = FormStartPosition.Manual;
			this.ControlBox = false;
			this.Text = string.Empty;
			this.ReadMonitorDpi = () => this.DeviceDpi;
			this._dpi = this.DeviceDpi;
			this.SetScale(ThumbnailLimits.IntelButtonScalePercentDefault);
		}

		// Its size at a scale in percent: the drawn button, IntelButtonPlacement.WindowSideAt (the 26 drawn pixels times the scale) converted
		// for the window's DPI, and under it one more see-through drawn row for the pressed look, which is one drawn pixel lower (00 E6.8
		// draws the pressed ring whole). The window's top-left stays; the caller places it again after (IntelButtonPlacement.Place)
		public void SetScale(int scalePercent)
		{
			this._scalePercent = scalePercent;
			Size drawn = this.SizeAt(scalePercent);
			Size size = new Size(drawn.Width, drawn.Height + IntelButtonForm.PressRoom(drawn.Width));
			if (this.ClientSize != size)
			{
				this.ClientSize = size;
			}
		}

		// The same, at the DPI of the monitor the window is about to stand on (the spawn slot's), before Windows tells it its own
		public void SetScale(int scalePercent, int dpi)
		{
			this._dpi = dpi;
			this.SetScale(scalePercent);
		}

		// The drawn button's size at a scale, in this window's device pixels: what is placed and centred (the window is PressRoom taller)
		internal Size SizeAt(int scalePercent)
		{
			return IntelButtonForm.SizeAt(scalePercent, this._dpi);
		}

		// The drawn button's size at a scale on a monitor of a DPI, in device pixels: 26 drawn pixels times the scale, times the DPI over 96
		// rounded as WinForms' LogicalToDeviceUnits rounds
		internal static Size SizeAt(int scalePercent, int dpi)
		{
			int side = (int)Math.Round(IntelButtonPlacement.WindowSideAt(scalePercent) * (dpi / 96.0));
			return new Size(side, side);
		}

		// Test seam: the DPI of the monitor the window stands on once it is made (DeviceDpi), so a test has monitors of its own
		internal Func<int> ReadMonitorDpi;

		// The window is made: it takes the size at its monitor's DPI, its top-left kept, when it was sized at another. true: it did
		private bool SizeAtMonitorDpi()
		{
			int dpi = this.ReadMonitorDpi();
			if (!this.IsHandleCreated || (dpi == this._dpi))
			{
				return false;
			}

			this.SetScale(this._scalePercent, dpi);
			return true;
		}

		// The window put at a place by the settings window (MainForm.PlaceOnMonitor), and sized for the monitor there once it is made. The one
		// that places it goes on by its new size, so MonitorDpiTaken is not raised
		internal void MoveTo(Point place)
		{
			this._placing = true;
			try
			{
				this.Location = place;
				this.SizeAtMonitorDpi();
			}
			finally
			{
				this._placing = false;
			}
		}

		// MoveTo runs: a DPI change Windows tells of now is this move's own
		private bool _placing;

		// The window took another DPI's size on its own: Windows made it on a monitor of another DPI than the one it was sized at, moved it to
		// one, or that monitor's scale was changed. Its place was worked out for the size before. Not during a drag, whose end is its place
		internal Action MonitorDpiTaken { get; set; }

		private void RaiseMonitorDpiTaken()
		{
			if (!this._dragging)
			{
				this.MonitorDpiTaken?.Invoke();
			}
		}

		// Moved onto a monitor of another DPI (a drag, or a place on another monitor): the drawn 26 pixels at that monitor's scale, its top-left
		// kept as a drag keeps it, in place of the size Windows suggests (which would also move it). MonitorDpiTaken comes once Windows is done
		// with the move the message is part of, when the window answers where it stands
		protected override void OnDpiChanged(DpiChangedEventArgs e)
		{
			e.Cancel = true;
			base.OnDpiChanged(e);
			if (this.SizeAtMonitorDpi() && !this._placing && !this._dragging)
			{
				this.BeginInvoke((Action)this.RaiseMonitorDpiTaken);
			}
		}

		// The drawn button's size now: the window without the pressed look's row under it
		internal Size DrawnSize => new Size(this.ClientSize.Width, this.ClientSize.Width);

		// How much lower the pressed look is drawn, and so the see-through room under the drawn button: one drawn pixel at a side in device
		// pixels, at least one device pixel
		internal static int PressRoom(int side) => Math.Max(1, (int)Math.Round(side / (float)IntelButtonPlacement.LogicalWindow, MidpointRounding.AwayFromZero));

		// The scale the window was last given
		internal int ScalePercent => this._scalePercent;

		// A left click that was no drag, and whether Ctrl was held when it began (the Dotlan button opens the copied system then)
		public Action<bool> Pressed { get; set; }

		// A drag ended here
		public Action<Point> Moved { get; set; }

		// Its icon: the intel button's, or the Dotlan button's for the second window made from this code
		public IconName ButtonIcon { get; set; } = IconName.IntelButton;

		// Test seam: the pointer's place on the screen (Control.MousePosition), so a test never reads the real mouse
		internal Func<Point> ReadMousePosition = () => Control.MousePosition;

		internal bool IsPressed => this._pressed;

		// What the window shows now: pressed while the left button is down on it and it is not dragged, at rest while it is dragged, hovered
		// while the pointer is on it otherwise
		internal FloatingButtonLook Look
		{
			get
			{
				if (this._pressed)
				{
					return this._dragging ? FloatingButtonLook.Rest : FloatingButtonLook.Pressed;
				}

				return this._hovered ? FloatingButtonLook.Hover : FloatingButtonLook.Rest;
			}
		}

		protected override bool ShowWithoutActivation => true;

		// How many times a raise was asked for; the tests, which show nothing, read it
		internal int RaiseCount { get; private set; }

		// Brings the floating button to the top of the topmost z-order band without taking the foreground: clicking Reset positions
		// (or the settings window being activated again, or the slot being shown) on a topmost settings window leaves the settings window above an already-shown button,
		// hiding the button behind its spawn slot
		internal void RaiseAboveWindow()
		{
			this.RaiseCount++;
			if (this.Visible)
			{
				ThumbnailView.SetTopMostWithoutActivation(this, true);
			}
		}

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams parameters = base.CreateParams;
				// TOPMOST from the creation on, not through Form.TopMost, whose setter moves the window without SWP_NOACTIVATE and
				// whose Show takes the foreground (ThumbnailView.SetTopMost); TOOLWINDOW keeps it out of Alt+Tab; LAYERED for the
				// see-through margin
				parameters.ExStyle |= (int)(InteropConstants.WS_EX_TOOLWINDOW | InteropConstants.WS_EX_NOACTIVATE | InteropConstants.WS_EX_TOPMOST
					| User32NativeMethods.WS_EX_LAYERED);
				return parameters;
			}
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == InteropConstants.WM_MOUSEACTIVATE)
			{
				m.Result = (IntPtr)InteropConstants.MA_NOACTIVATE;
				return;
			}

			base.WndProc(ref m);
		}

		// A layered window shows only what UpdateLayeredWindow gives it: the picture goes when the window is made and whenever its size or
		// its look changes
		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			// Made now, the window knows its monitor's DPI, which no WM_DPICHANGED tells a window made on it
			bool resized = this.SizeAtMonitorDpi();
			this.PushPicture();
			if (resized)
			{
				this.RaiseMonitorDpiTaken();
			}
		}

		protected override void OnSizeChanged(EventArgs e)
		{
			base.OnSizeChanged(e);
			this.PushPicture();
		}

		private void PushPicture()
		{
			if (!this.IsHandleCreated)
			{
				return;
			}

			bool dark = !ReferenceEquals(Ui.CurrentPalette, Ui.LightPalette);
			using (Bitmap picture = IntelButtonForm.Render(this.ClientSize.Width, this.ButtonIcon, this.Look, dark))
			{
				User32NativeMethods.UpdateGlowPicture(this.Handle, picture, this.Bounds, byte.MaxValue);
			}
		}

		// The window's picture at the drawn button's side in device pixels, premultiplied as UpdateLayeredWindow takes it: side wide and
		// PressRoom(side) taller than wide. One drawn pixel is the side over 26 (IntelButtonPlacement.LogicalWindow). At rest only the icon,
		// 22 drawn pixels in the middle of the top side x side square, and nothing round it. Hovered and pressed, as 00 .fbtn-wrap: the fill
		// on the 24 x 24 box round the icon (corners of 4), the icon, the 1 px ring outside the box, all of it brightened (hover) or darkened
		// (pressed) as the wrap's filter does; pressed, all of it one drawn pixel lower, into the room under the square, so the ring is whole
		internal static Bitmap Render(int side, IconName icon, FloatingButtonLook look, bool dark)
		{
			Bitmap picture = new Bitmap(side, side + IntelButtonForm.PressRoom(side), PixelFormat.Format32bppPArgb);
			float unit = side / (float)IntelButtonPlacement.LogicalWindow;
			float iconInset = (IntelButtonPlacement.LogicalWindow - IntelButtonPlacement.LogicalIcon) / 2f;
			RectangleF iconBox = new RectangleF(iconInset * unit, iconInset * unit, IntelButtonPlacement.LogicalIcon * unit, IntelButtonPlacement.LogicalIcon * unit);
			using (Graphics g = Graphics.FromImage(picture))
			{
				g.Clear(Color.Transparent);
				if (look == FloatingButtonLook.Rest)
				{
					IconRegistry.Vector(icon).Draw(g, iconBox, Color.Empty);
					return picture;
				}

				bool pressed = look == FloatingButtonLook.Pressed;
				using (Bitmap wrap = new Bitmap(side, side, PixelFormat.Format32bppArgb))
				{
					using (Graphics w = Graphics.FromImage(wrap))
					{
						w.Clear(Color.Transparent);
						w.SmoothingMode = SmoothingMode.AntiAlias;
						w.PixelOffsetMode = PixelOffsetMode.Half;
						float box = IntelButtonPlacement.LogicalWindow - (2f * WrapInset);
						using (GraphicsPath fill = IntelButtonForm.RoundedPath(WrapInset * unit, box * unit, WrapRadius * unit))
						using (Brush brush = new SolidBrush(IntelButtonForm.FillOf(pressed, dark)))
						{
							w.FillPath(brush, fill);
						}

						IconRegistry.Vector(icon).Draw(w, iconBox, Color.Empty);
						w.SmoothingMode = SmoothingMode.AntiAlias;
						w.PixelOffsetMode = PixelOffsetMode.Half;
						float ring = unit / 2f;
						using (GraphicsPath outline = IntelButtonForm.RoundedPath(ring, side - unit, (WrapRadius * unit) + ring))
						using (Pen pen = new Pen(IntelButtonForm.RingOf(pressed, dark), unit))
						{
							w.DrawPath(pen, outline);
						}
					}

					float brightness = pressed ? PressedBrightness : HoverBrightness;
					ColorMatrix filter = new ColorMatrix(new[]
					{
						new[] { brightness, 0f, 0f, 0f, 0f },
						new[] { 0f, brightness, 0f, 0f, 0f },
						new[] { 0f, 0f, brightness, 0f, 0f },
						new[] { 0f, 0f, 0f, 1f, 0f },
						new[] { 0f, 0f, 0f, 0f, 1f }
					});
					int shift = pressed ? IntelButtonForm.PressRoom(side) : 0;
					using (ImageAttributes attributes = new ImageAttributes())
					{
						attributes.SetColorMatrix(filter);
						g.DrawImage(wrap, new Rectangle(0, shift, side, side), 0, 0, side, side, GraphicsUnit.Pixel, attributes);
					}
				}
			}

			return picture;
		}

		private static Color FillOf(bool pressed, bool dark)
		{
			if (pressed)
			{
				return dark ? PressedFillDark : PressedFillLight;
			}

			return dark ? HoverFillDark : HoverFillLight;
		}

		private static Color RingOf(bool pressed, bool dark)
		{
			if (pressed)
			{
				return dark ? PressedRingDark : PressedRingLight;
			}

			return dark ? HoverRingDark : HoverRingLight;
		}

		// A square with rounded corners, on device pixels that need not be whole
		private static GraphicsPath RoundedPath(float inset, float size, float radius)
		{
			GraphicsPath path = new GraphicsPath();
			float d = Math.Min(2f * radius, size);
			path.AddArc(inset, inset, d, d, 180, 90);
			path.AddArc(inset + size - d, inset, d, d, 270, 90);
			path.AddArc(inset + size - d, inset + size - d, d, d, 0, 90);
			path.AddArc(inset, inset + size - d, d, d, 90, 90);
			path.CloseFigure();
			return path;
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			base.OnMouseEnter(e);
			this.PointerEnter();
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			this.PointerLeave();
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			// The modifier keys of EVE-O's own process at this press: no call on another window
			this.PointerDown(e.Button, Control.ModifierKeys);
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			this.PointerMove();
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			this.PointerUp(e.Button);
		}

		internal void PointerEnter()
		{
			this.ChangeLook(() => this._hovered = true);
		}

		internal void PointerLeave()
		{
			this.ChangeLook(() => this._hovered = false);
		}

		internal void PointerDown(MouseButtons button, Keys modifiers)
		{
			if (button != MouseButtons.Left)
			{
				return;
			}

			this.ChangeLook(() =>
			{
				this._pressed = true;
				this._pressCtrl = (modifiers & Keys.Control) == Keys.Control;
				this._dragging = false;
				this._pressPointer = this.ReadMousePosition();
				this._pressLocation = this.Location;
			});
		}

		// Nothing moves until the pointer leaves the drag rectangle round the press point: a click that slips a pixel is still a press
		internal void PointerMove()
		{
			if (!this._pressed)
			{
				return;
			}

			Point pointer = this.ReadMousePosition();
			if (!this._dragging && !ThumbnailView.IsPastDragThreshold(this._pressPointer, pointer))
			{
				return;
			}

			this.ChangeLook(() => this._dragging = true);
			this.Location = new Point(this._pressLocation.X + (pointer.X - this._pressPointer.X), this._pressLocation.Y + (pointer.Y - this._pressPointer.Y));
		}

		internal void PointerUp(MouseButtons button)
		{
			if (!this._pressed || (button != MouseButtons.Left))
			{
				return;
			}

			bool dragged = this._dragging;
			this.ChangeLook(() =>
			{
				this._pressed = false;
				this._dragging = false;
			});
			if (dragged)
			{
				this.Moved?.Invoke(this.Location);
			}
			else
			{
				this.Pressed?.Invoke(this._pressCtrl);
			}
		}

		// The window gets a new picture only when what it shows changed
		private void ChangeLook(Action change)
		{
			FloatingButtonLook before = this.Look;
			change();
			if (this.Look != before)
			{
				this.PushPicture();
			}
		}
	}
}
