using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The intel button: a small window of its own, borderless and always on top like a preview, that never takes the foreground (WS_EX_NOACTIVATE and MA_NOACTIVATE, as ThumbnailView.Actions does), so a
	// press leaves the client in front where it is. A left click presses it; a left drag moves it, past the previews' drag threshold, and where it ends is reported. It draws a home-style glyph
	// (MarkerIcon.Intel.cs) in the settings window's palette; its only texts are its tooltips. One size at a time, the profile's scale (SetScale); the player does not resize it. After a press it glows with
	// what came of it (Glow): it emerges over GlowRiseMs, holds, and fades out over GlowFadeMs. The glow's timer is made when a glow starts and disposed when it ends, and only its tick reads the clock: a
	// button that is not glowing has no timer, asks for no paint and reads no clock
	public sealed class IntelButtonForm : Form
	{
		internal const int LogicalSide = 30;
		private const int MessageMilliseconds = 5000;
		internal const int GlowRiseMs = 180;
		internal const int GlowHoldMs = 300;
		internal const int GlowFadeMs = 600;
		private const int GlowIntervalMs = 16;

		private readonly ToolTip _tip;
		private Point _pressPointer;
		private Point _pressLocation;
		private bool _pressed;
		// Ctrl was held when the press began (the Dotlan button's Ctrl+click)
		private bool _pressCtrl;
		private bool _dragging;
		private readonly Stopwatch _glowClock = new Stopwatch();
		private Timer _glowTimer;
		private ButtonGlow _glow;
		private float _glowFrom;
		private float _glowStrength;

		public IntelButtonForm()
		{
			this.FormBorderStyle = FormBorderStyle.None;
			this.ShowInTaskbar = false;
			this.StartPosition = FormStartPosition.Manual;
			this.ControlBox = false;
			this.Text = string.Empty;
			this.DoubleBuffered = true;
			this.SetScale(ThumbnailLimits.IntelButtonScalePercentDefault);
			this._tip = new ToolTip { ShowAlways = true, AutoPopDelay = FormToolTips.PopDelay };
		}

		// The side in logical pixels at a scale in percent: the one size of both buttons
		internal static int LogicalSideAt(int scalePercent)
		{
			return (IntelButtonForm.LogicalSide * scalePercent) / 100;
		}

		// Its size at a scale in percent of LogicalSide, converted for this window's DPI. The window's top-left stays, so a bigger button grows
		// right and down; the caller places it again after (IntelButtonPlacement.Place)
		public void SetScale(int scalePercent)
		{
			int side = this.LogicalToDeviceUnits(IntelButtonForm.LogicalSideAt(scalePercent));
			Size size = new Size(side, side);
			if (this.ClientSize != size)
			{
				this.ClientSize = size;
			}
		}

		// What the pointer resting on the button shows, in the settings window's language
		public void SetHint(string hint)
		{
			this._tip.SetToolTip(this, hint);
		}

		// A left click that was no drag, and whether Ctrl was held when it began (the Dotlan button opens the copied system then)
		public Action<bool> Pressed { get; set; }

		// A drag ended here
		public Action<Point> Moved { get; set; }

		// Its face: the intel button's glyph, or the Dotlan button's for the second window made from this code
		public Action<Graphics, Rectangle, UiPalette, bool> DrawFace { get; set; } = MarkerIcon.DrawIntelButton;

		// Test seam: the pointer's place on the screen (Control.MousePosition), so a test never reads the real mouse
		internal Func<Point> ReadMousePosition = () => Control.MousePosition;

		internal bool IsPressed => this._pressed;

		// The glow's colour while it shows (None once it is over), how strong it is now (0 to 1), whether its timer exists, and how many
		// paints it has asked for in this window's life
		internal ButtonGlow GlowShown => this._glow;

		internal float GlowStrength => this._glowStrength;

		internal bool GlowTimerExists => this._glowTimer != null;

		internal int GlowPaintRequests { get; private set; }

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
			MarkerIcon.DrawButtonGlow(e.Graphics, this.ClientRectangle, Ui.CurrentPalette, this._glow, this._glowStrength);
		}

		// What came of a press, on the button: Success glows green, Refusal red, None leaves the button as it is. A glow over a glow
		// emerges from the strength the first has now, never from dark, so a second answer never blinks
		public void Glow(ButtonGlow glow)
		{
			if (glow == ButtonGlow.None)
			{
				return;
			}

			this._glow = glow;
			this._glowFrom = this._glowStrength;
			this._glowClock.Restart();
			if (this._glowTimer == null)
			{
				this._glowTimer = new Timer { Interval = IntelButtonForm.GlowIntervalMs };
				this._glowTimer.Tick += this.GlowTick;
				this._glowTimer.Start();
			}
		}

		private void GlowTick(object sender, EventArgs e)
		{
			this.StepGlow(this._glowClock.ElapsedMilliseconds);
		}

		// One step of the glow at the given time since it started (a test gives the time): its strength now, and one paint. The last step
		// ends it, and its paint draws the button without it
		internal void StepGlow(long elapsedMs)
		{
			if (this._glowTimer == null)
			{
				return;
			}

			this._glowStrength = IntelButtonForm.GlowStrengthAt(elapsedMs, this._glowFrom);
			if (elapsedMs >= IntelButtonForm.GlowRiseMs + IntelButtonForm.GlowHoldMs + IntelButtonForm.GlowFadeMs)
			{
				this.StopGlow();
			}

			this.GlowPaintRequests++;
			this.Invalidate();
		}

		// The glow's curve: up from `from` over the rise, fast then gentle; full through the hold; down to nothing over the fade, gentle at
		// both ends
		internal static float GlowStrengthAt(long elapsedMs, float from)
		{
			if (elapsedMs < IntelButtonForm.GlowRiseMs)
			{
				double rising = Math.Max(0, elapsedMs) / (double)IntelButtonForm.GlowRiseMs;
				return (float)(from + ((1.0 - from) * (1.0 - ((1.0 - rising) * (1.0 - rising)))));
			}

			long fading = elapsedMs - IntelButtonForm.GlowRiseMs - IntelButtonForm.GlowHoldMs;
			if (fading <= 0)
			{
				return 1f;
			}

			if (fading >= IntelButtonForm.GlowFadeMs)
			{
				return 0f;
			}

			return (float)((1.0 + Math.Cos(Math.PI * fading / IntelButtonForm.GlowFadeMs)) / 2.0);
		}

		// The glow is over: its timer goes, and nothing of it is drawn. No Invalidate: this runs during Dispose too
		private void StopGlow()
		{
			if (this._glowTimer == null)
			{
				return;
			}

			this._glowTimer.Stop();
			this._glowTimer.Tick -= this.GlowTick;
			this._glowTimer.Dispose();
			this._glowTimer = null;
			this._glowClock.Reset();
			this._glow = ButtonGlow.None;
			this._glowFrom = 0f;
			this._glowStrength = 0f;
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

		internal void PointerDown(MouseButtons button, Keys modifiers)
		{
			if (button != MouseButtons.Left)
			{
				return;
			}

			this._pressed = true;
			this._pressCtrl = (modifiers & Keys.Control) == Keys.Control;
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
				this.Pressed?.Invoke(this._pressCtrl);
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._tip.Dispose();
				this.StopGlow();
			}

			base.Dispose(disposing);
		}
	}
}
