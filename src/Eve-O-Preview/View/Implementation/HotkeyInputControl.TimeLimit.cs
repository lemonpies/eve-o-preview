using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The time limit of a capture: many mice's extra buttons send nothing Windows sees until the mouse's own software binds them to a
	// key, so a box that waits for such a button waits for ever. A capture asked for at the box (a left click on it, or Space or Enter on
	// the drawn key box: StartCaptureTimeLimit) waits CaptureTimeLimitMs for its first key, button or wheel. When
	// nothing comes, the box stops capturing, keeps the key it had (no HotkeyChanged) and its window shows the message once. Any key,
	// button or wheel the box gets before that, a refused one too, ends the wait, and so does the focus
	// leaving the box, without the message; Control, Shift or Alt pressed alone doesn't (it may be held for a button that sends nothing
	// yet). The focus alone, whatever moved it, starts no capture and no wait. A table row made again hands its key box's capture to the
	// new row's box (CaptureTimeLimitState, RestoreCaptureTimeLimit)
	public sealed partial class HotkeyInputControl
	{
		/// <summary>How long a capture asked for at the box waits for its first key, button or wheel.</summary>
		internal const int CaptureTimeLimitMs = 10000;

		/// <summary>
		/// Where the box reads the time for its time limit, in milliseconds. Production reads Environment.TickCount64; a test gives its own
		/// clock, and calls <see cref="CheckCaptureTimeLimit"/> as the timer does, so no test waits the limit out.
		/// </summary>
		internal Func<long> CaptureClock = () => Environment.TickCount64;

		// The windows that show the message of a box inside them: the settings window, for itself and for each window it opens (the Keys…
		// window, the Cycle groups window, the setup wizard; see MainForm.ShowHotkeyNoKeyDetected). A box in any other window ends its
		// capture without a message
		private static readonly ConditionalWeakTable<Form, Action<Form>> NoKeyMessageHosts = new ConditionalWeakTable<Form, Action<Form>>();

		// The box has the focus (GotFocus to LostFocus): read instead of Focused by the time limit, which a test drives on an unshown box
		private bool _hasFocus;
		// When the waiting capture's time is up (CaptureClock); null while no capture waits
		private long? _captureDeadline;
		private Timer _captureTimer;

		/// <summary>
		/// The message shown when a capture ended at its time limit with nothing detected: shared-4's approved row (06 B41), read from the
		/// locale directly (its English where the language has none), as the projects that compile this control have no windowless code
		/// </summary>
		internal static string NoKeyDetectedText
		{
			get { return LocalizationExtensions.GetString("Windowless.t.40ce395245", string.Empty); }
		}

		/// <summary>The window shows the message of the boxes inside it with <paramref name="show"/>, which gets that window.</summary>
		internal static void SetNoKeyMessageHost(Form window, Action<Form> show)
		{
			HotkeyInputControl.NoKeyMessageHosts.AddOrUpdate(window, show);
		}

		/// <summary>
		/// A capture asked for at the box starts, waiting for its first key, button or wheel (again): called by a left click on the box and by
		/// Space, Enter or the default action on the drawn key box. Nothing while the box doesn't have the focus.
		/// </summary>
		internal void StartCaptureTimeLimit()
		{
			if (!this._hasFocus)
			{
				return;
			}

			this.SetCapturing(true);
			this.WaitForFirstInputUntil(this.CaptureClock() + HotkeyInputControl.CaptureTimeLimitMs);
		}

		/// <summary>
		/// The box's capture as it stands: when the waiting capture's time is up (null while none waits), and whether the box doesn't capture.
		/// Read from a table row's key box as the row is made again, and given to the new one's with <see cref="RestoreCaptureTimeLimit"/>.
		/// </summary>
		internal (long? Deadline, bool Idle) CaptureTimeLimitState => (this._captureDeadline, !this._captureShown);

		/// <summary>
		/// The box takes over a capture as it stood (CaptureTimeLimitState): none, which ends its own, or, while the box has the focus, one that
		/// goes on, waiting to the same time if it still waited for its first input.
		/// </summary>
		internal void RestoreCaptureTimeLimit((long? Deadline, bool Idle) state)
		{
			if (state.Idle)
			{
				this.StopCaptureTimeLimit();
				this.SetCapturing(false);
				return;
			}

			if (!this._hasFocus)
			{
				return;
			}

			this.SetCapturing(true);
			if (state.Deadline != null)
			{
				this.WaitForFirstInputUntil(state.Deadline.Value);
			}
		}

		// The capture waits for its first key, button or wheel until the clock reaches the deadline
		private void WaitForFirstInputUntil(long deadline)
		{
			this._captureDeadline = deadline;
			if (this._captureTimer == null)
			{
				this._captureTimer = new Timer();
				this._captureTimer.Tick += (sender, e) => this.CheckCaptureTimeLimit();
			}

			long left = deadline - this.CaptureClock();
			this.RunCaptureTimer((int)Math.Min(left, int.MaxValue));
		}

		/// <summary>The timer's tick (and a test's): the waiting capture ends when its time is up.</summary>
		internal void CheckCaptureTimeLimit()
		{
			if (this._captureDeadline == null)
			{
				this._captureTimer?.Stop();
				return;
			}

			long left = this._captureDeadline.Value - this.CaptureClock();
			if (left > 0)
			{
				// The tick came before the clock reached the time: it waits for the rest
				this.RunCaptureTimer((int)Math.Min(left, int.MaxValue));
				return;
			}

			this.StopCaptureTimeLimit();
			this.SetCapturing(false);
			// The key it had, unchanged and not reported again
			this.RefreshText();
			this.ShowNoKeyMessage();
		}

		private void RunCaptureTimer(int milliseconds)
		{
			this._captureTimer.Stop();
			this._captureTimer.Interval = Math.Max(1, milliseconds);
			this._captureTimer.Start();
		}

		// A key, button or wheel came, or the capture ended: no capture waits any more
		private void StopCaptureTimeLimit()
		{
			this._captureDeadline = null;
			this._captureTimer?.Stop();
			this.Invalidate();
		}

		private void ShowNoKeyMessage()
		{
			Form window = this.FindForm();
			if ((window != null) && HotkeyInputControl.NoKeyMessageHosts.TryGetValue(window, out Action<Form> show))
			{
				show(window);
			}
		}
	}
}
