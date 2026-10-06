namespace EveOPreview.Services
{
	// When the thumbnail refresh forces a refresh: every live preview takes a new DWM thumbnail (the old one is dropped
	// after it), which is what heals a preview that went blank after DWM restarted, the PC slept or the GPU was reset.
	// It costs a round of DWM calls for every preview, so it isn't done every few refreshes any more:
	// - at once when Windows says something may have broken the previews (power resume, a display change, DWM
	//   composition on or off, a session unlock or reconnect), and when EVE-O itself asks (Request)
	// - once more RECOVERY_FOLLOW_UP_MS after such a recovery, since a display that has just come back may not be ready
	//   yet for the first one
	// - and every FALLBACK_MS otherwise, for whatever Windows doesn't announce
	// No Windows calls, so the bookkeeping can be checked on its own. Times are in milliseconds on the manager's clock
	sealed class ForcedRefreshSchedule
	{
		public const long FALLBACK_MS = 10_000;
		public const long RECOVERY_FOLLOW_UP_MS = 2_000;

		private long _fallbackDueMs;
		// When the follow-up of a recovery is due, or -1
		private long _followUpDueMs = -1;
		private bool _requested;
		private bool _recovery;

		public ForcedRefreshSchedule(long nowMs)
		{
			this._fallbackDueMs = nowMs + ForcedRefreshSchedule.FALLBACK_MS;
		}

		// The next look forces a refresh (a change EVE-O made itself, such as hiding all previews)
		public void Request()
		{
			this._requested = true;
		}

		// The next look forces a refresh, and so does one RECOVERY_FOLLOW_UP_MS later (Windows announced a change that may
		// have broken the previews)
		public void RequestRecovery()
		{
			this._requested = true;
			this._recovery = true;
		}

		// Whether this look forces a refresh. Asked once per look that goes through. Any forced refresh counts the fallback
		// from there: the previews have just been taken again
		public bool IsDue(long nowMs)
		{
			bool due = false;
			if (this._requested)
			{
				due = true;
				if (this._recovery)
				{
					this._followUpDueMs = nowMs + ForcedRefreshSchedule.RECOVERY_FOLLOW_UP_MS;
				}

				this._requested = false;
				this._recovery = false;
			}

			if ((this._followUpDueMs >= 0) && (nowMs >= this._followUpDueMs))
			{
				due = true;
				this._followUpDueMs = -1;
			}

			if (!due && (nowMs < this._fallbackDueMs))
			{
				return false;
			}

			this._fallbackDueMs = nowMs + ForcedRefreshSchedule.FALLBACK_MS;
			return true;
		}
	}
}
