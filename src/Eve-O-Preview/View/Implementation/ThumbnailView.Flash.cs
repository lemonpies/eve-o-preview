using System;
using System.Windows.Forms;
using EveOPreview.Services;

namespace EveOPreview.View
{
	public abstract partial class ThumbnailView
	{
		private sealed class UiTimer : IUiTimer, IDisposable
		{
			private readonly Timer _t = new Timer();
			public TimeSpan Interval { get => TimeSpan.FromMilliseconds(this._t.Interval); set => this._t.Interval = (int)Math.Max(1, value.TotalMilliseconds); }
			public bool IsEnabled { get => this._t.Enabled; set => this._t.Enabled = value; }
			public void Start() => this._t.Start();
			public void Stop() => this._t.Stop();
			public event EventHandler Tick { add => this._t.Tick += value; remove => this._t.Tick -= value; }
			public void Dispose() => this._t.Dispose();
		}

		private IUiTimer _flashTimer;
		private int _flashPhase;

		public bool IsFlashing => this._flashTimer != null && this._flashTimer.IsEnabled;
		// Test seam: allows tests to inject an IUiTimer to verify border flash timing
		public static Func<IUiTimer> TimerFactory { get; set; }

		public void FlashBorder()
		{
			// No flash when previews are hidden or the setting that shows the frame is off
			if (!this.Visible || !this._config.EnableActiveClientHighlight || !this._config.IsHighlightShown(this.Title ?? "") || !this._isHighlightEnabled)
			{
				return;
			}

			this.StopFlash();
			this._flashPhase = 0;
			this._overlay.SetBorder(false, this._highlightColor, this._highlightWidth, this._highlightDashStyle);
			this._overlay.RepaintAll();

			this._flashTimer = ThumbnailView.TimerFactory?.Invoke() ?? new UiTimer();
			this._flashTimer.Interval = TimeSpan.FromMilliseconds(150);
			this._flashTimer.Tick += this.FlashTimer_Tick;
			this._flashTimer.Start();
		}

		private void FlashTimer_Tick(object sender, EventArgs e)
		{
			if (++this._flashPhase >= 5)
			{
				this.StopFlash();
				this._overlay.SetBorder(true, this._highlightColor, this._highlightWidth, this._highlightDashStyle);
			}
			else
			{
				this._overlay.SetBorder((this._flashPhase % 2) != 0, this._highlightColor, this._highlightWidth, this._highlightDashStyle);
			}

			this._overlay.RepaintAll();
		}

		private void StopFlash()
		{
			if (this._flashTimer == null)
			{
				return;
			}

			this._flashTimer.Stop();
			this._flashTimer.Tick -= this.FlashTimer_Tick;
			(this._flashTimer as IDisposable)?.Dispose();
			this._flashTimer = null;

			// The border back as asked, not the phase the flash stopped in: a preview hidden mid-flash comes back with its
			// highlight, which SetHighlight, finding nothing changed, would never set again. No Invalidate: this runs during
			// Dispose too, and SetBorder only sets fields
			this._overlay.SetBorder(this._isHighlightRequested, this._highlightColor, this._highlightWidth, this._highlightDashStyle);
		}
	}
}
