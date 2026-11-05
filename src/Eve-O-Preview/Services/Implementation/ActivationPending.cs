using System;

namespace EveOPreview.Services
{
	// A switch EVE-O made to a client whose activation the client has not carried out yet (a cycle key, a thumbnail, a client's
	// own hotkey: ThumbnailManager.SwitchActiveClient). A busy or hung client takes its activation only when it next reads
	// its queue (SW-10: 150 to 600 ms late, and longer when it hangs), and until then the foreground is none or another
	// window. With the client left minimized meanwhile Windows hands the foreground on to the next window down, a client
	// nobody chose; followed as a switch (ThumbnailManager.FollowForeground), EVE-O would minimize the client it switched to
	// and leave the other in front. So the foreground on another window is not followed while the activation is pending, until
	// the client takes the foreground, MAX_MS are over, the client is gone, or the user gives input of their own (a click,
	// Alt+Tab, the Windows key: pressed later than the activation, see PrewarmStealGuard.PRESS_MARGIN_MS)
	sealed class ActivationPending
	{
		public const int MAX_MS = 3000;

		private IntPtr _handle;
		private DateTime _at;
		private bool _heldLogged;
		private IntPtr _behindMinimize;
		private DateTime _behindMinimizeAt;

		public bool IsPending => this._handle != IntPtr.Zero;

		public IntPtr Handle => this._handle;

		// The switch to this client was made, and the foreground is not on it yet. Its activation is judged by this note
		// from now, not by QueuedBehindMinimize's
		public void Started(IntPtr handle, DateTime now)
		{
			this._handle = handle;
			this._at = now;
			this._heldLogged = false;
			if (handle == this._behindMinimize)
			{
				this._behindMinimize = IntPtr.Zero;
			}
		}

		// A switch to this client whose restore EVE-O queued behind its own minimize the client hadn't carried out
		// (ThumbnailManager.RestoreBehindPendingMinimize: the client is up, so it hasn't read its queue since that minimize),
		// before the activation, or after a refused activation (ThumbnailManager.GoOnAfterRefusal, its own minimize timed
		// out). When the activation is then not noted as pending (Started) the foreground was named the client's at once: a
		// client busy since it lost the foreground is still its thread's active window, so Windows names it in front as soon
		// as SetForegroundWindow makes its thread the foreground one, before it carries out the activation (the lab, r187
		// sent-minimize-queued-switch case 1: T3 in front 100 ms into its 600 ms freeze, its foreground event only at the
		// thaw). Or Windows refused the switch. Either way the restore, and the activation if any, wait in the client's queue
		// behind that minimize. The latest such switch only: a later one leaves this client, and EVE-O minimizes or keeps it
		// up as for any client left
		public void QueuedBehindMinimize(IntPtr handle, DateTime now)
		{
			this._behindMinimize = handle;
			this._behindMinimizeAt = now;
		}

		// May that switch to this client still be queued? While the client is up and MAX_MS have not passed, as for a pending
		// activation. Up, the client has not carried out the minimize ahead yet, or has carried out the restore and the
		// activation behind it as well (one read; neither the foreground nor the window state tells which): the minimize EVE-O
		// waits for is sent and posted once more (ThumbnailManager.MinimizeWaiting), right in both. Seen minimized, the client
		// is reading its queue (the restore and the activation come with that read): forgotten, as after MAX_MS
		public bool IsQueuedBehindMinimize(IntPtr handle, bool clientIsUp, DateTime now)
		{
			if ((handle == IntPtr.Zero) || (handle != this._behindMinimize))
			{
				return false;
			}

			if (!clientIsUp || ((now - this._behindMinimizeAt).TotalMilliseconds >= ActivationPending.MAX_MS))
			{
				this._behindMinimize = IntPtr.Zero;
				return false;
			}

			return true;
		}

		// A minimize EVE-O posted behind that switch undoes it
		public void ForgetQueuedBehindMinimize(IntPtr handle)
		{
			if (handle == this._behindMinimize)
			{
				this._behindMinimize = IntPtr.Zero;
			}
		}

		public void Clear()
		{
			this._handle = IntPtr.Zero;
		}

		// A look at the foreground (the stack timer's, every tick): over when the client has it, is gone, or MAX_MS have passed
		public void Observe(IntPtr foreground, bool clientIsThere, DateTime now)
		{
			if (this._handle == IntPtr.Zero)
			{
				return;
			}

			if ((foreground == this._handle) || !clientIsThere || ((now - this._at).TotalMilliseconds >= ActivationPending.MAX_MS))
			{
				this.Clear();
			}
		}

		// Is this foreground (not the client's own) the fallout of the activation still on its way, so not a switch to follow?
		// lastPress: when input of the user's last went down (null: never, while watched; see MouseReleaseGate.ActivationInput)
		public bool Holds(IntPtr foreground, bool clientIsThere, DateTime now, DateTime? lastPress)
		{
			this.Observe(foreground, clientIsThere, now);
			if ((this._handle == IntPtr.Zero) || (foreground == IntPtr.Zero))
			{
				return false;
			}

			if (lastPress.HasValue && (lastPress.Value > this._at.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS)))
			{
				this.Clear();
				return false;
			}

			return true;
		}

		// True once for each pending activation, for the log line of the first foreground held back
		public bool TakeFirstHold()
		{
			bool first = !this._heldLogged;
			this._heldLogged = true;
			return first;
		}
	}
}
