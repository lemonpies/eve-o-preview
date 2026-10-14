using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// A lazy minimize round that waited (no window in front, or a switch's foreground handover going on, see
	// ThumbnailManager.MinimizeRequiredClients) runs again RETRY_MS later on a one-shot timer of its own, rather than at
	// the next thumbnail refresh (500 ms by default). Seen in the lab (r050): a switch under load left no window in front
	// for about 150 ms across the refresh; the next key, 565 ms after it, restored another client before the next
	// refresh, and four clients were up for 47 ms.
	// The retry is the same round, with every check: one that waits again runs again RETRY_MS later, while that is within
	// RETRY_FOR_MS of the round that waited first; after that the refreshes alone, as before. A refresh that waits starts
	// over, unless a retry is on its way already.
	// Only with Use Lazy Minimize on, and only while a client is marked. Cancelled when a round runs (at a refresh or a
	// retry), at a profile switch, and when EVE-O stops. A timer that fires early (the system timer's granularity) is
	// waited out again: never before the due time.
	sealed class LazyMinimizeRetry
	{
		public const int RETRY_MS = 50;
		public const int RETRY_FOR_MS = 250;

		public enum Tick { None, Early, Due }

		private DateTime? _due;
		private DateTime _firstWaitAt;
		private int _tries;

		public bool Armed => this._due.HasValue;
		public DateTime? Due => this._due;
		// The retries run since the round that waited first (for the log)
		public int Tries => this._tries;

		// A round waited at now; retry: it was this timer's. The due time if armed, null if not
		public DateTime? Waited(DateTime now, bool retry)
		{
			if (!retry)
			{
				if (this._due.HasValue)
				{
					// A retry is on its way already
					return this._due;
				}
				this._firstWaitAt = now;
				this._tries = 0;
			}

			DateTime again = now.AddMilliseconds(LazyMinimizeRetry.RETRY_MS);
			if ((again - this._firstWaitAt).TotalMilliseconds > LazyMinimizeRetry.RETRY_FOR_MS)
			{
				this._due = null;
				return null;
			}
			this._due = again;
			return this._due;
		}

		// A round ran, a profile switch, or EVE-O stopping: no retry
		public void Cancel()
		{
			this._due = null;
		}

		// The timer fired: Due (run the round now; no longer armed), Early (not due yet; wait WaitMs again) or None (not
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

		// For the log: the time since the round that waited first
		public int SinceFirstWaitMs(DateTime now)
		{
			return (int)(now - this._firstWaitAt).TotalMilliseconds;
		}
	}
}
