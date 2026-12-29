using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless.Pages
{
	// The Dummy window's live size edits: a drag of the Size slider gives a new preview size with every mouse move, and each one measures
	// the window, resizes it and makes its surface again. While the window is on screen it takes at most one size every ResizeMilliseconds:
	// the first at once, those that come sooner after it by a timer that applies the last of them
	internal sealed partial class PreviewsDummyWindow
	{
		/// <summary>The least time between two sizes the shown window takes, ms.</summary>
		internal const int ResizeMilliseconds = 22;

		// The size last asked for, which the canvas shows (PreviewSize) or takes when the timer ticks
		private Size? _askedSize;
		// When the shown window last took a size (ms on ResizeClock); null: it took none while shown, so the next one is taken at once
		private long? _resizedAt;
		// Runs only while a size waits
		private Timer _resize;

		/// <summary>
		/// Test seam: the steady clock the time between two sizes is read from (milliseconds). Not Environment.TickCount64, whose steps of about
		/// 16 ms are too coarse for ResizeMilliseconds
		/// </summary>
		internal Func<long> ResizeClock { get; set; } = () => (long)Stopwatch.GetElapsedTime(0).TotalMilliseconds;

		/// <summary>Test seam: whether the window is on screen, as if it were shown there; null: the canvas's own answer.</summary>
		internal Func<bool> OnScreenSeam { get; set; }

		/// <summary>Whether a size waits for the timer.</summary>
		internal bool ResizeWaits => this._resize != null && this._resize.Enabled;

		private bool TakesLiveSizes => this.OnScreenSeam?.Invoke() ?? this.Canvas.OnScreen;

		// A new preview size: taken at once by a window not on screen and by one that took its last size long enough ago, else by the timer
		private void AskSize(Size? size)
		{
			if (this._canvas == null || this._askedSize == size)
			{
				return;
			}

			this._askedSize = size;
			long wait = this.TakesLiveSizes && this._resizedAt.HasValue ? this._resizedAt.Value + ResizeMilliseconds - this.ResizeClock() : 0;
			if (wait <= 0)
			{
				this.TakeAskedSize();
				return;
			}

			if (this._resize == null)
			{
				this._resize = new Timer();
				this._resize.Tick += (sender, e) => this.TakeAskedSize();
			}

			// One that runs already keeps its time, so a steady drag can't put the resize off
			if (!this._resize.Enabled)
			{
				this._resize.Interval = (int)wait;
				this._resize.Start();
			}
		}

		// The canvas shows the size last asked for, and the window fits itself to it; nothing where a drag came back to the size it shows
		private void TakeAskedSize()
		{
			this._resize?.Stop();
			if (this._canvas.PreviewSize == this._askedSize)
			{
				return;
			}

			// Read before the canvas takes the size: a text read while a layout is due runs it, and the window would be laid out twice
			List<string> damage = this.DamageTexts();
			this._canvas.PreviewSize = this._askedSize;
			this.FitStage();
			this.ApplyMarkerScale();
			this.ApplyDamageScale(damage);
			this._resizedAt = this.TakesLiveSizes ? this.ResizeClock() : (long?)null;
		}

		// The window is gone: a size still waiting goes with it
		private void StopResize()
		{
			this._resize?.Dispose();
			this._resize = null;
		}
	}
}
