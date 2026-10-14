using System;
using System.Collections.Generic;
using System.Linq;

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

		public bool IsPending => this._handle != IntPtr.Zero;

		public IntPtr Handle => this._handle;

		// The switch to this client was made, and the foreground is not on it yet
		public void Started(IntPtr handle, DateTime now)
		{
			this._handle = handle;
			this._at = now;
			this._heldLogged = false;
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
