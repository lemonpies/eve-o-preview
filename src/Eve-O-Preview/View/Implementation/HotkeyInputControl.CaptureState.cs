using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The capturing state of the box: set while it waits for a key, button or wheel; only then does it record one. The box draws nothing of
	// it: its face is drawn by the windowless engine's key box, which repaints when the box is invalidated. The state starts when a capture
	// is asked for (StartCaptureTimeLimit), and ends at once when a key, button or wheel is taken, when the right button is refused, on
	// Escape or another navigation key, when the focus leaves and when the time limit ends.
	public sealed partial class HotkeyInputControl
	{
		// Set while the box captures: what it shows and what it records are one state
		private bool _captureShown;

		/// <summary>True while the box captures (and has not taken a key, button or wheel, or been left, since it began).</summary>
		internal bool IsCaptureShown => this._captureShown;

		/// <summary>
		/// True when the key press under way is the Enter that ended the box's capture (ProcessCmdKey sees it before the canvas does): it asks
		/// for no new one (KeyBoxElement.EnterKey). False again at the next key, at a new capture and when the focus leaves
		/// </summary>
		internal bool EnterEndedCapture { get; private set; }

		// The box's last capture took a key, button or wheel, and the focus hasn't left the box since
		private bool _tookKey;

		/// <summary>
		/// True while the box still has the focus with the key its last capture took: Enter is the window's accept then, not a request for
		/// another key. False once that key is cleared, a new capture starts or the focus leaves
		/// </summary>
		internal bool HoldsTakenKey => this._tookKey && this._hotkey != Keys.None;

		/// <summary>Raised when a capture starts: a drawn page clears the box's card's refusal line (05 D44)</summary>
		internal event EventHandler CaptureStarted;

		// Set by KeyBoxElement only and read by nothing: the box has no tooltip and paints no look of its own
		internal bool HintShown { get; set; }
		internal bool PaintsCaptureState { get; set; }

		// Starts or ends the state, and tells the face to repaint
		private void ShowCaptureState(bool shown)
		{
			if (this._captureShown == shown)
			{
				return;
			}

			this._captureShown = shown;
			this.Invalidate();
			if (shown)
			{
				this.EnterEndedCapture = false;
				this._tookKey = false;
				this.CaptureStarted?.Invoke(this, EventArgs.Empty);
			}
		}
	}
}
