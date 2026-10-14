using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// The foreground handover of a switch: from the switch until the new client is the foreground window and has been for
	// SETTLE_MS, MAX_MS at most. While a switch's activation is pending (the new client is busy, e.g. in its first-frame
	// stall after the prewarm's restore) Windows has no foreground window (GetForegroundWindow NULL). A minimize the client
	// just left carries out then can leave that client its thread's active window (see PrewarmStealGuard), so the lazy
	// minimize and the prewarm's grace-over minimize wait for the handover to end.
	sealed class PrewarmHandover
	{
		public const int SETTLE_MS = 100;
		public const int MAX_MS = 1500;

		private DateTime _switchAt = DateTime.MinValue;
		private DateTime? _settledSince;

		public void Switched(DateTime now)
		{
			this._switchAt = now;
			this._settledSince = null;
		}

		// One look (every stack timer tick)
		public void Observe(IntPtr foreground, IntPtr active, DateTime now)
		{
			if ((foreground != IntPtr.Zero) && (foreground == active))
			{
				if (!this._settledSince.HasValue)
				{
					this._settledSince = now;
				}
			}
			else
			{
				this._settledSince = null;
			}
		}

		public bool InProgress(IntPtr foreground, IntPtr active, DateTime now)
		{
			if ((now - this._switchAt).TotalMilliseconds >= PrewarmHandover.MAX_MS)
			{
				return false;
			}
			if ((foreground == IntPtr.Zero) || (foreground != active))
			{
				return true;
			}
			return !this._settledSince.HasValue || ((now - this._settledSince.Value).TotalMilliseconds < PrewarmHandover.SETTLE_MS);
		}
	}
}
