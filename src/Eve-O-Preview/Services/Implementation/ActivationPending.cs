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
	// Alt+Tab, the Windows key: pressed later than the activation, see PrewarmStealGuard.PRESS_MARGIN_MS), but not a key's own
	// press (Holds)
	sealed class ActivationPending
	{
		public const int MAX_MS = 3000;

		// A key or button the input watch saw down this long ago at most is still held (Holds): it looks every
		// MouseReleaseGate.POLL_MS (16 ms), so two of its looks
		public const int KEY_HELD_MS = 32;

		// How a pending activation ended (TakeEnded): the client took the foreground, the client is gone, MAX_MS passed, the
		// user's input, Minimize all, a later switch, or a minimize EVE-O posted behind it
		public const string END_TOOK_FRONT = "took_front";
		public const string END_GONE = "gone";
		public const string END_TIMEOUT = "timeout";
		public const string END_INPUT = "input";
		public const string END_MINIMIZE_ALL = "minimize_all";
		public const string END_SUPERSEDED = "superseded";
		public const string END_MINIMIZE_POSTED = "minimize_posted";

		private IntPtr _handle;
		private DateTime _at;
		private bool _heldLogged;
		private IntPtr _behindMinimize;
		private DateTime _behindMinimizeAt;
		private IntPtr _endedHandle;
		private string _endedReason;
		private bool _endedHeld;
		private DateTime _endedFrom;
		private DateTime? _endedAt;
		// The foreground the looks last saw, and the look that first saw it there
		private IntPtr _front;
		private DateTime _frontSince;
		// A look saw a press of the user's past the margin that is no key's own (Observe)
		private bool _userPressSeen;

		public bool IsPending => this._handle != IntPtr.Zero;

		public IntPtr Handle => this._handle;

		// When the switch of the pending activation was made
		public DateTime At => this._at;

		// The switch to this client was made, and the foreground is not on it yet. Its activation is judged by this note
		// from now, not by QueuedBehindMinimize's
		public void Started(IntPtr handle, DateTime now)
		{
			this.End(ActivationPending.END_SUPERSEDED, now);
			this._handle = handle;
			this._at = now;
			this._heldLogged = false;
			this._front = IntPtr.Zero;
			this._frontSince = now;
			this._userPressSeen = false;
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

		// Minimize all ends it (ThumbnailManager.MinimizeAllClients); its end time is taken when the end is (TakeEnded)
		public void Clear()
		{
			this.End(ActivationPending.END_MINIMIZE_ALL, null);
		}

		// Ended for reason (one of the END_ constants) at now
		public void Clear(string reason, DateTime now)
		{
			this.End(reason, now);
		}

		// A look at the foreground (the stack timer's, every tick): over when the client has it, is gone, or MAX_MS have passed.
		// lastPress and lastDown: the input watch's (MouseReleaseGate.ActivationInput). A press past the margin that is no key's own
		// is noted for Holds, as a key's own press that comes later takes its place in lastPress: one no later than the look
		// that first saw the window now in front (it brought it there: Alt+Tab, a click into it), or one let go (nothing seen down
		// for more than KEY_HELD_MS)
		public void Observe(IntPtr foreground, bool clientIsThere, DateTime now, DateTime? lastPress = null, DateTime? lastDown = null)
		{
			if (this._handle == IntPtr.Zero)
			{
				return;
			}

			if (foreground != this._front)
			{
				this._front = foreground;
				this._frontSince = now;
			}
			if (this.IsPastMargin(lastPress)
				&& (((foreground != IntPtr.Zero) && (foreground != this._handle) && (lastPress.Value <= this._frontSince)) || !ActivationPending.IsHeld(lastDown, now)))
			{
				this._userPressSeen = true;
			}

			if (foreground == this._handle)
			{
				this.End(ActivationPending.END_TOOK_FRONT, now);
			}
			else if (!clientIsThere)
			{
				this.End(ActivationPending.END_GONE, now);
			}
			else if ((now - this._at).TotalMilliseconds >= ActivationPending.MAX_MS)
			{
				this.End(ActivationPending.END_TIMEOUT, now);
			}
		}

		// The end of a pending activation, noted for the log when a hold of it was logged (TakeFirstHold) or MAX_MS ended it:
		// the log then says how long the hold lasted and why it ended. One note per activation, so one row per switch at most
		private void End(string reason, DateTime? at)
		{
			if (this._handle == IntPtr.Zero)
			{
				return;
			}

			if (this._heldLogged || (reason == ActivationPending.END_TIMEOUT))
			{
				this._endedHandle = this._handle;
				this._endedReason = reason;
				this._endedHeld = this._heldLogged;
				this._endedFrom = this._at;
				this._endedAt = at;
			}
			this._handle = IntPtr.Zero;
		}

		// The end noted by End, once: the client, why it ended, whether a hold was logged, and the time from the switch to the
		// end (to now, for an end that came without a time: Minimize all's)
		public bool TakeEnded(DateTime now, out IntPtr handle, out string reason, out bool held, out int pendingMs)
		{
			handle = this._endedHandle;
			reason = this._endedReason;
			held = this._endedHeld;
			pendingMs = 0;
			if (handle == IntPtr.Zero)
			{
				return false;
			}

			pendingMs = (int)((this._endedAt ?? now) - this._endedFrom).TotalMilliseconds;
			this._endedHandle = IntPtr.Zero;
			this._endedReason = null;
			return true;
		}

		// Is this foreground (not the client's own) the fallout of the activation still on its way, so not a switch to follow?
		// lastPress and lastDown: when input of the user's last went down, and was last seen down (null: never, while watched; see
		// MouseReleaseGate.ActivationInput); lastClickRelease: when the left or the right button last came up (null while one is
		// down). A press past the margin ends the hold when a look saw it bring the window in front or saw it let go (Observe, this
		// look too), or when it is a click: a click button down, or one came up since the press. A key's own press is none of
		// those, held at the key and pressed after the window in front came: a cycle key with Alt, or on the middle or a side
		// button, is itself a press the input watch sees, and before, the second press of such a key ended the hold the first one
		// made, the key went on from the client Windows handed the foreground to meanwhile, and a client was skipped. The same at
		// the refresh's look, which KeepStackOrder makes every STACK_TIMER_MS: a key's Alt went down there before its key came. An
		// Alt+Tab past the margin still ends the hold, by design (seed 0x3720f013d): it brought the window in front, with or
		// without Alt on a key that follows it. Without lastDown and lastClickRelease, any press past the margin ends it
		public bool Holds(IntPtr foreground, bool clientIsThere, DateTime now, DateTime? lastPress, DateTime? lastDown = null, DateTime? lastClickRelease = null)
		{
			this.Observe(foreground, clientIsThere, now, lastPress, lastDown);
			if ((this._handle == IntPtr.Zero) || (foreground == IntPtr.Zero))
			{
				return false;
			}

			bool click = this.IsPastMargin(lastPress) && (!lastClickRelease.HasValue || (lastClickRelease.Value >= lastPress.Value));
			if (this._userPressSeen || click)
			{
				this.End(ActivationPending.END_INPUT, now);
				return false;
			}

			return true;
		}

		// A press later than the activation by more than PrewarmStealGuard.PRESS_MARGIN_MS: not the input of the switch's own key
		private bool IsPastMargin(DateTime? press)
		{
			return press.HasValue && (press.Value > this._at.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS));
		}

		// A key or button the input watch saw down KEY_HELD_MS ago at most
		private static bool IsHeld(DateTime? lastDown, DateTime now)
		{
			return lastDown.HasValue && ((now - lastDown.Value).TotalMilliseconds <= ActivationPending.KEY_HELD_MS);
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
