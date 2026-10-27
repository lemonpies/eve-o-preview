using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The time limit of a capture: many mice's extra buttons send nothing Windows sees until the mouse's own software binds them to a
	// key, so a box that waits for such a button waits for ever. A capture asked for at the box (a left click on it, or the Characters
	// grid opening its box for a hotkey cell: StartCaptureTimeLimit) waits CaptureTimeLimitMs for its first key, button or wheel. When
	// nothing comes, the box stops capturing, keeps the key it had (no HotkeyChanged) and its window shows the message once. Any key,
	// button or wheel the box gets before that, a refused one too, ends the wait (the capture goes on as before), and so does the focus
	// leaving the box, without the message. A capture the box gets with the focus alone (Tab, the search, its window getting the focus
	// back) has no time limit, as before: nobody asked for a key there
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
		// The last capture ended at the time limit: the box records nothing until it is clicked or the focus comes to it anew
		private bool _endedAtTimeLimit;
		// When the waiting capture's time is up (CaptureClock); null while no capture waits
		private long? _captureDeadline;
		private Timer _captureTimer;

		/// <summary>The message shown when a capture ended at its time limit with nothing detected.</summary>
		internal static string NoKeyDetectedText
		{
			get { return LocalizationExtensions.GetString("MainForm.HotkeyInputControl.NoKeyDetected", "No key was detected. If you pressed a mouse button, bind it to a keyboard key in your mouse's own software, then capture the key again."); }
		}

		/// <summary>The window shows the message of the boxes inside it with <paramref name="show"/>, which gets that window.</summary>
		internal static void SetNoKeyMessageHost(Form window, Action<Form> show)
		{
			HotkeyInputControl.NoKeyMessageHosts.AddOrUpdate(window, show);
		}

		/// <summary>
		/// A capture asked for at the box starts waiting for its first key, button or wheel (again): called by a left click on the box and by the
		/// Characters grid when a click, F2 or Enter opens its box. Nothing while the box doesn't have the focus.
		/// </summary>
		internal void StartCaptureTimeLimit()
		{
			if (!this._hasFocus)
			{
				return;
			}

			this._endedAtTimeLimit = false;
			this.SetCapturing(true);
			this._captureDeadline = this.CaptureClock() + HotkeyInputControl.CaptureTimeLimitMs;
			if (this._captureTimer == null)
			{
				this._captureTimer = new Timer();
				this._captureTimer.Tick += (sender, e) => this.CheckCaptureTimeLimit();
			}

			this.RunCaptureTimer(HotkeyInputControl.CaptureTimeLimitMs);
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
			this._endedAtTimeLimit = true;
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
