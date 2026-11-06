using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// Minimizes posted by the prewarm (ShowWindowAsync, carried out by the client's own thread) until the window is seen
	// minimized, for PENDING_MS at most. A switch to such a client finds it not minimized yet, so no restore would be
	// posted, and the minimize would then land on the client in front. PENDING_MS is as long as the client's transitions
	// hold: a busy client carries the minimize out only when it reads its queue, and a shorter note ran out while the
	// minimize was still queued (seed 0x3721b6f08: a key 0.4 ms past the 2 s it was, the client minimized in front).
	// A minimize posted while the window was minimized with the prewarm's restore of it not seen carried out (restoreFirst:
	// Minimize all or a Ctrl+click shortly after a prewarm to a busy client, the setting turned off, a hung client) is
	// carried out after that restore. It is pending until the window has been seen up and then minimized again, for
	// PENDING_MS at most; or, never seen up, until RESTORE_BOUND_MS after that
	// restore was posted: by then the client's thread has carried out the restore and the minimize queued behind it
	// between two looks (lab, r016: 2 ms apart, the client never drew in between), so seen minimized then, nothing of the
	// prewarm is queued for it any more. EVE-O can't see that pair carried out (the window is minimized before and after,
	// and no call of the kinds EVE-O makes on a client window shows it), so the bound is what the thread physically needs:
	// a busy minimized client carries a restore out within RESTORE_CARRY_OUT_MS of the post (lab, r016: 16-216 ms, with
	// the client busy 200 ms at a time), and its first frame (PrewarmTiming.FIRST_FRAME_MS) comes on top as margin.
	sealed class PrewarmReminimizes
	{
		public const int PENDING_MS = PrewarmTransitionHold.TIMEOUT_MS;
		public const int RESTORE_CARRY_OUT_MS = 200;
		public const int RESTORE_BOUND_MS = PrewarmTiming.FIRST_FRAME_MS + PrewarmReminimizes.RESTORE_CARRY_OUT_MS;

		private struct Entry
		{
			public DateTime At;
			public bool RestoreFirst;
			// restoreFirst: when the restore it waits for was posted
			public DateTime RestorePostedAt;
			public bool SeenUp;

			public bool Expired(DateTime now)
			{
				return (now - this.At).TotalMilliseconds >= PrewarmReminimizes.PENDING_MS;
			}

			// restoreFirst, not seen up: that restore may still be queued (not carried out)
			public bool RestoreMayBeQueued(DateTime now)
			{
				return this.RestoreFirst && !this.SeenUp && PrewarmReminimizes.RestoreMayBeQueued(this.RestorePostedAt, now);
			}
		}

		private readonly Dictionary<IntPtr, Entry> _posted = new Dictionary<IntPtr, Entry>();

		public int Count => this._posted.Count;

		// A restore of the prewarm posted then, not seen carried out, may still be queued now (see RESTORE_BOUND_MS)
		public static bool RestoreMayBeQueued(DateTime restorePostedAt, DateTime now)
		{
			return (now - restorePostedAt).TotalMilliseconds < PrewarmReminimizes.RESTORE_BOUND_MS;
		}

		// restorePostedAt (restoreFirst only): when the restore this minimize is queued behind was posted; now if unknown
		public void Posted(IntPtr handle, DateTime now, bool restoreFirst = false, DateTime? restorePostedAt = null)
		{
			this._posted[handle] = new Entry { At = now, RestoreFirst = restoreFirst, RestorePostedAt = restorePostedAt ?? now, SeenUp = false };
		}

		public void Forget(IntPtr handle)
		{
			this._posted.Remove(handle);
		}

		// Drops the windows gone, seen minimized (for restoreFirst: after having been seen up, or once its restore can't be
		// queued any more), or past their time
		public void Observe(Func<IntPtr, bool> isGone, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			foreach (var entry in this._posted.ToList())
			{
				if (entry.Value.Expired(now) || isGone(entry.Key))
				{
					this._posted.Remove(entry.Key);
				}
				else if (!isMinimized(entry.Key))
				{
					Entry seen = entry.Value;
					seen.SeenUp = true;
					this._posted[entry.Key] = seen;
				}
				else if (!entry.Value.RestoreFirst || entry.Value.SeenUp || !entry.Value.RestoreMayBeQueued(now))
				{
					this._posted.Remove(entry.Key);
				}
			}
		}

		public bool IsPending(IntPtr handle, DateTime now)
		{
			return (handle != IntPtr.Zero) && this._posted.TryGetValue(handle, out Entry entry) && !entry.Expired(now);
		}

		// The windows with a minimize pending
		public List<IntPtr> Pending(DateTime now)
		{
			return this._posted.Where(entry => !entry.Value.Expired(now)).Select(entry => entry.Key).ToList();
		}

		// The windows whose minimize waits for a restore of the prewarm not seen carried out (restoreFirst, not seen up), with
		// when that restore was posted. Past RESTORE_BOUND_MS the next look drops them (see Observe)
		public List<(IntPtr Handle, DateTime RestorePostedAt)> PendingRestoreFirst(DateTime now)
		{
			return this._posted.Where(entry => entry.Value.RestoreFirst && !entry.Value.SeenUp && !entry.Value.Expired(now))
				.Select(entry => (entry.Key, entry.Value.RestorePostedAt)).ToList();
		}
	}
}
