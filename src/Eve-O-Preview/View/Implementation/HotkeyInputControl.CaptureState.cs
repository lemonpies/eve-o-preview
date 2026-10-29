using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The capturing state shown in the box: while the box waits for a key, button or wheel it says so in words (the prompt in place of its
	// key), has a border in the accent colour and, while a time limit runs (HotkeyInputControl.TimeLimit.cs), a bar along its bottom edge that
	// shrinks with the time left. Words, border and bar together, so colour is never the only signal. The look is painted over the box's own
	// picture after it (WM_PAINT in WndProc): the box's Text stays the key (the pending prefix), which the rest of the control reads, and no
	// child control is added that a theme pass would recolour. The state ends at once when a key, button or wheel is taken, on Escape or
	// another navigation key, when the focus leaves and when the time limit ends.
	public sealed partial class HotkeyInputControl
	{
		private const int WM_PAINT = 0x000F;
		private const int ProgressTickMs = 100;
		private const int BarHeight = 3;

		// The capturing state is on screen: set while the box captures and no key, button or wheel was taken since
		private bool _captureShown;
		// Repaints the box while the bar shrinks; runs only while a time limit waits and the state is shown
		private Timer _progressTimer;

		/// <summary>The prompt shown in place of the key while the box captures.</summary>
		internal static string CapturePromptText
		{
			get { return LocalizationExtensions.GetString("MainForm.HotkeyInputControl.CapturePrompt", "Press a key or mouse button…"); }
		}

		/// <summary>True while the capturing state is shown (and the box has not taken a key, button or wheel, or been left, since it began).</summary>
		internal bool IsCaptureShown => this._captureShown;

		/// <summary>What the capturing state writes in the box: the prompt, or the pending prefix or refusal when the box shows one (never the key).</summary>
		internal string CaptureDisplayText
		{
			get { return this.Text == FormatHotkey(this._hotkey) ? CapturePromptText : this.Text; }
		}

		/// <summary>The part of the time limit that is left (1 when it began, 0 when it ends), or null when no time limit waits.</summary>
		internal double? CaptureTimeLeftFraction
		{
			get
			{
				if (this._captureDeadline == null)
				{
					return null;
				}

				long left = this._captureDeadline.Value - this.CaptureClock();
				return Math.Max(0d, Math.Min(1d, (double)left / HotkeyInputControl.CaptureTimeLimitMs));
			}
		}

		// Starts or ends the state, and repaints the box
		private void ShowCaptureState(bool shown)
		{
			if (this._captureShown == shown)
			{
				return;
			}

			this._captureShown = shown;
			if (!shown)
			{
				this._progressTimer?.Stop();
			}
			else if (this._captureDeadline != null)
			{
				this.RunProgressTimer();
			}

			this.Invalidate();
		}

		// The bar needs a repaint now and then: the time limit's own timer fires once, at the end
		private void RunProgressTimer()
		{
			if (this._progressTimer == null)
			{
				this._progressTimer = new Timer { Interval = HotkeyInputControl.ProgressTickMs };
				this._progressTimer.Tick += (sender, e) => this.Invalidate();
			}

			this._progressTimer.Start();
		}

		// Called by WndProc after the box painted itself
		private void PaintCaptureStateOver(ref Message m)
		{
			if (m.Msg == WM_PAINT && this._captureShown && this.IsHandleCreated)
			{
				using (Graphics graphics = Graphics.FromHwnd(this.Handle))
				{
					this.PaintCaptureState(graphics, this.ClientSize, Ui.CurrentPalette, SystemInformation.HighContrast);
				}
			}
		}

		/// <summary>
		/// Paints the capturing state over a box of <paramref name="size"/>: the background, the prompt (or pending prefix), the border and the bar.
		/// With high contrast on, the system's colours replace the palette's. Public to the tests, which paint it on a bitmap of each palette.
		/// </summary>
		internal void PaintCaptureState(Graphics graphics, Size size, UiPalette palette, bool highContrast)
		{
			Color back = highContrast ? SystemColors.Highlight : palette.AccentSoft;
			Color fore = highContrast ? SystemColors.HighlightText : palette.BodyText;
			Color border = highContrast ? SystemColors.WindowText : palette.Accent;
			Color bar = highContrast ? SystemColors.HighlightText : palette.Accent;
			int borderWidth = 2;

			using (SolidBrush backBrush = new SolidBrush(back))
			{
				graphics.FillRectangle(backBrush, 0, 0, size.Width, size.Height);
			}

			Rectangle textArea = new Rectangle(borderWidth + 2, borderWidth, Math.Max(1, size.Width - 2 * (borderWidth + 2)), Math.Max(1, size.Height - 2 * borderWidth - HotkeyInputControl.BarHeight));
			TextRenderer.DrawText(graphics, this.CaptureDisplayText, this.Font, textArea, fore,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

			double? fraction = this.CaptureTimeLeftFraction;
			if (fraction != null)
			{
				int width = (int)Math.Round((size.Width - 2 * borderWidth) * fraction.Value);
				using (SolidBrush barBrush = new SolidBrush(bar))
				{
					graphics.FillRectangle(barBrush, borderWidth, size.Height - borderWidth - HotkeyInputControl.BarHeight, width, HotkeyInputControl.BarHeight);
				}
			}

			using (Pen pen = new Pen(border, borderWidth))
			{
				graphics.DrawRectangle(pen, borderWidth / 2, borderWidth / 2, size.Width - borderWidth, size.Height - borderWidth);
			}
		}
	}
}
