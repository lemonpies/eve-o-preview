using System;

namespace EveOPreview.Services
{
	// After a hit (a cycle-key switch that landed on a client the prewarm had up), the next prewarm comes on a one-shot
	// timer of its own at the earliest prewarm (PrewarmTiming.EarliestPrewarm: AFTER_HIT_MS after the switch, later only
	// if the client switched to is still in its first frame), rather than at the next regular check. Those come every
	// ThumbnailManager.PREWARM_CHECK_MS, and a check that ran between the switch and the earliest prewarm, or one that
	// found the switch not settled yet, put the next one that much later (read from the code; the lab measured a median
	// of 129-137 ms after the hit instead of 50, r018). The timer only decides when the check runs; the check itself,
	// with every gate, is the regular one.
	// A check that stops at the gates of a switch not settled yet (the client switched to not the foreground window yet,
	// its first frame not over, a cycle press waiting for the mouse release) would otherwise leave the prewarm to the
	// next regular check, up to PREWARM_CHECK_MS later: a busy client takes its activation only when it next reads its
	// queue. Then the timer runs the check again every RETRY_MS, until RETRY_FOR_MS after the first due time; after
	// that the regular checks alone, as before.
	// Armed at such a switch (or with depth >= 2, a client hotkey hit); cancelled at any other switch (a miss, a
	// thumbnail, a client hotkey at depth 1, Alt+Tab), at a new cycle key, and when the prewarm stops (the setting
	// off, a profile switch, the client in front closed, EVE-O closing). A timer that fires early (the system timer's
	// granularity) is waited out again: never before the due time.
	sealed class PrewarmAfterHit
	{
		// As the stack timer (ThumbnailManager.STACK_TIMER_MS)
		public const int RETRY_MS = 25;
		public const int RETRY_FOR_MS = 500;

		public enum Tick { None, Early, Due }

		private DateTime? _due;
		private DateTime _firstDue;
		private DateTime? _hitAt;
		private int _tries;
		// Its checks may still be run again (not cancelled, retries not over)
		private bool _open;

		public bool Armed => this._due.HasValue;
		public DateTime? Due => this._due;
		// The checks this timer has run since the hit (for the log: 1 is the first, at the earliest prewarm)
		public int Tries => this._tries;

		// A switch at switchAt; hit: a cycle key (or with depth >= 2, a client hotkey) landed on a client the prewarm had
		// up (see above); earliest: the earliest prewarm after it. The due time if armed, null if not
		public DateTime? Switched(bool hit, DateTime switchAt, DateTime earliest)
		{
			this._tries = 0;
			this._open = hit;
			if (!hit)
			{
				this._due = null;
				this._hitAt = null;
				return null;
			}

			this._hitAt = switchAt;
			this._due = (earliest > switchAt) ? earliest : switchAt;
			this._firstDue = this._due.Value;
			return this._due;
		}

		// The check the timer ran (at now) stopped at the gates of a switch not settled yet: armed again RETRY_MS later,
		// while that is within RETRY_FOR_MS of the first due time. The due time if armed again, null if not
		public DateTime? NotSettled(DateTime now)
		{
			if (!this._open || (this._tries == 0))
			{
				// Cancelled, or not a check of this timer
				return null;
			}

			DateTime again = now.AddMilliseconds(PrewarmAfterHit.RETRY_MS);
			if ((again - this._firstDue).TotalMilliseconds > PrewarmAfterHit.RETRY_FOR_MS)
			{
				this._open = false;
				return null;
			}
			this._due = again;
			return this._due;
		}

		// A new cycle key, or the prewarm stopping: no prewarm on this timer. The hit stays known for the log
		public void Cancel()
		{
			this._due = null;
			this._open = false;
		}

		// The timer fired: Due (run the check now; no longer armed), Early (not due yet; wait WaitMs again) or None (not
		// armed: cancelled meanwhile)
		public Tick Fire(DateTime now)
		{
			if (!this._due.HasValue)
			{
				return Tick.None;
			}
			if (now < this._due.Value)
			{
				return Tick.Early;
			}

			this._due = null;
			this._tries++;
			return Tick.Due;
		}

		// How long to set the timer for now, 1 ms at least; 0 if not armed
		public int WaitMs(DateTime now)
		{
			if (!this._due.HasValue)
			{
				return 0;
			}
			return Math.Max(1, (int)Math.Ceiling((this._due.Value - now).TotalMilliseconds));
		}

		// For the prewarm lines: the time since the switch, if the last switch was a hit; null otherwise
		public int? SinceHitMs(DateTime now)
		{
			return this._hitAt.HasValue ? (int)(now - this._hitAt.Value).TotalMilliseconds : (int?)null;
		}
	}
}
