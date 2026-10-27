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
	// leaving the box, without the message; Control, Shift or Alt pressed alone doesn't (it may be held for a button that sends nothing
	// yet). The focus moved to the box by the keyboard inside an open window (Tab: Select below) or by the settings search
	// (MainForm.FocusForSearch) starts the same wait. The focus the box gets with its window has no time limit, as before: its window
	// getting the focus back, or opening with the box focused, or EVE-O's own code focusing it; nobody asked for a key there. The
	// Characters grid hides and shows its box again when it shows pushed rows, and carries the time limit across (CaptureTimeLimitState,
	// RestoreCaptureTimeLimit)
	public sealed partial class HotkeyInputControl
	{
		/// <summary>How long a capture asked for at the box waits for its first key, button or wheel.</summary>
		internal const int CaptureTimeLimitMs = 10000;

		/// <summary>
		/// Where the box reads the time for its time limit, in milliseconds. Production reads Environment.TickCount64; a test gives its own
		/// clock, and calls <see cref="CheckCaptureTimeLimit"/> as the timer does, so no test waits the limit out.
		/// </summary>
		internal Func<long> CaptureClock = () => Environment.TickCount64;

		/// <summary>
		/// Whether a window has the focus on one of its controls, read when the keyboard moves the focus to the box. Production asks WinForms
		/// (Form.ContainsFocus); a test gives its own answer, because a window that is never shown never has the focus.
		/// </summary>
		internal Func<Form, bool> WindowHasFocusSource = window => window.ContainsFocus;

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
		/// A capture asked for at the box starts waiting for its first key, button or wheel (again): called by a left click on the box, by the
		/// Characters grid when a click, F2 or Enter opens its box, by the keyboard moving the focus to the box (Select) and by the settings
		/// search putting the focus on it. Nothing while the box doesn't have the focus.
		/// </summary>
		internal void StartCaptureTimeLimit()
		{
			if (!this._hasFocus)
			{
				return;
			}

			this._endedAtTimeLimit = false;
			this.SetCapturing(true);
			this.WaitForFirstInputUntil(this.CaptureClock() + HotkeyInputControl.CaptureTimeLimitMs);
		}

		// WinForms selects the box with directed true when the keyboard moves the focus between the controls of a window (SelectNextControl:
		// Tab, Shift+Tab, an arrow key, a label's Alt+letter), and gives it the focus within this call while the window has the focus: the
		// capture waits as after a click. A window that opens selects its first control the same way, but before it has the focus (Form's
		// activation, which focuses that control after this call): no wait, nobody asked for a key yet. A window getting the focus back focuses
		// the box it had without selecting it, and EVE-O's own code focuses a box with Focus or Select (directed false): no wait. WinForms also
		// moves the focus on this way from a focused control that is hidden or disabled; a box it lands on waits as after Tab
		protected override void Select(bool directed, bool forward)
		{
			Form window = this.FindForm();
			bool keyboardMove = directed && (window != null) && this.WindowHasFocusSource(window);
			base.Select(directed, forward);
			if (keyboardMove)
			{
				// Nothing when the move left the focus elsewhere (StartCaptureTimeLimit waits only while the box has the focus)
				this.StartCaptureTimeLimit();
			}
		}

		/// <summary>
		/// The box's time limit as it stands: when the waiting capture's time is up (null while no capture waits), and whether the last capture
		/// ended at the limit. Read by the Characters grid before it hides its box, and given back with <see cref="RestoreCaptureTimeLimit"/>.
		/// </summary>
		internal (long? Deadline, bool EndedAtTimeLimit) CaptureTimeLimitState => (this._captureDeadline, this._endedAtTimeLimit);

		/// <summary>
		/// The box was hidden and shown and focused again by its window (the Characters grid showing pushed rows, which it does each time the
		/// settings window is activated, after the message too): hiding moved the focus off the box, which ended its wait, and the focus coming
		/// back to it anew (OnEnter) started a capture with no time limit. The box gets back what it had: a capture that ended at the limit
		/// stays ended, and a capture that waited for its first input waits on to the same time, while the box has the focus again.
		/// </summary>
		internal void RestoreCaptureTimeLimit((long? Deadline, bool EndedAtTimeLimit) state)
		{
			if (state.EndedAtTimeLimit)
			{
				this.StopCaptureTimeLimit();
				this._endedAtTimeLimit = true;
				this.SetCapturing(false);
				return;
			}

			if ((state.Deadline != null) && this._hasFocus)
			{
				this.SetCapturing(true);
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
