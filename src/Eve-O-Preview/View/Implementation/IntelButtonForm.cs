using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The intel button: a small window of its own, borderless and always on top like a preview, that never takes the foreground
	// (WS_EX_NOACTIVATE and MA_NOACTIVATE, as ThumbnailView.Actions does), so a press leaves the client in front where it is. A left
	// click presses it; a left drag moves it, past the previews' drag threshold, and where it ends is reported. It draws a home-style
	// glyph (MarkerIcon.Intel.cs) in the settings window's palette; its only texts are its tooltips. One size, no resize
	public sealed class IntelButtonForm : Form
	{
		internal const int LogicalSide = 30;
		private const int MessageMilliseconds = 5000;

		private readonly ToolTip _tip;
		private Point _pressPointer;
		private Point _pressLocation;
		private bool _pressed;
		private bool _dragging;

		public IntelButtonForm()
		{
			this.FormBorderStyle = FormBorderStyle.None;
			this.ShowInTaskbar = false;
			this.StartPosition = FormStartPosition.Manual;
			this.ControlBox = false;
			this.Text = string.Empty;
			this.DoubleBuffered = true;
			int side = this.LogicalToDeviceUnits(IntelButtonForm.LogicalSide);
			this.ClientSize = new Size(side, side);
			this._tip = new ToolTip { ShowAlways = true, AutoPopDelay = FormToolTips.PopDelay };
		}

		// What the pointer resting on the button shows, in the settings window's language
		public void SetHint(string hint)
		{
			this._tip.SetToolTip(this, hint);
		}

		// A left click that was no drag
		public Action Pressed { get; set; }

		// A drag ended here
		public Action<Point> Moved { get; set; }

		// Its face: the intel button's glyph, or the Dotlan button's for the second window made from this code
		public Action<Graphics, Rectangle, UiPalette, bool> DrawFace { get; set; } = MarkerIcon.DrawIntelButton;

		// Test seam: the pointer's place on the screen (Control.MousePosition), so a test never reads the real mouse
		internal Func<Point> ReadMousePosition = () => Control.MousePosition;

		internal bool IsPressed => this._pressed;

		protected override bool ShowWithoutActivation => true;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams parameters = base.CreateParams;
				// TOPMOST from the creation on, not through Form.TopMost, whose setter moves the window without SWP_NOACTIVATE and
				// whose Show() takes the foreground (ThumbnailView.SetTopMost); TOOLWINDOW keeps it out of Alt+Tab
				parameters.ExStyle |= (int)(InteropConstants.WS_EX_TOOLWINDOW | InteropConstants.WS_EX_NOACTIVATE | InteropConstants.WS_EX_TOPMOST);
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

		// One line under the button, for a few seconds
		public void ShowMessage(string text)
		{
			this._tip.Show(text, this, 0, this.Height + 2, IntelButtonForm.MessageMilliseconds);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			this.DrawFace(e.Graphics, this.ClientRectangle, Ui.CurrentPalette, this._pressed && !this._dragging);
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			this.PointerDown(e.Button);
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

		internal void PointerDown(MouseButtons button)
		{
			if (button != MouseButtons.Left)
			{
				return;
			}

			this._pressed = true;
			this._dragging = false;
			this._pressPointer = this.ReadMousePosition();
			this._pressLocation = this.Location;
			this.Invalidate();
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

			this._dragging = true;
			this.Location = new Point(this._pressLocation.X + (pointer.X - this._pressPointer.X), this._pressLocation.Y + (pointer.Y - this._pressPointer.Y));
		}

		internal void PointerUp(MouseButtons button)
		{
			if (!this._pressed || (button != MouseButtons.Left))
			{
				return;
			}

			bool dragged = this._dragging;
			this._pressed = false;
			this._dragging = false;
			this.Invalidate();
			if (dragged)
			{
				this.Moved?.Invoke(this.Location);
			}
			else
			{
				this.Pressed?.Invoke();
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._tip.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
