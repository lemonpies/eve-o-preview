using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// The bookkeeping of Unminimize next in cycle (see ThumbnailManager.UpdatePrewarm), apart from any window call

	// When the next prewarm may start after a switch. A switch that had to restore the new client (it was minimized when
	// the switch began: every miss) is followed by EVE's first frame after the restore, about 486 ms with the client's
	// message queue blocked. EVE-O can't see that frame, so a fixed allowance is waited out before the settle time; a
	// restore of the next client meanwhile would compete with it.
	// A switch that landed on a client already up and past its first frame (a hit) has nothing to compete with: the new
	// client was drawing already. The next prewarm starts AFTER_HIT_MS after it. A client restored ahead whose restore was
	// seen carried out less than FIRST_FRAME_MS before is still in its first frame: then not before that allowance is over.
	static class PrewarmTiming
	{
		public const int SETTLE_MS = 400;
		public const int FIRST_FRAME_MS = 500;
		public const int AFTER_HIT_MS = 50;

		public static int FirstFrameAllowanceMs(bool frontWasMinimized)
		{
			return frontWasMinimized ? PrewarmTiming.FIRST_FRAME_MS : 0;
		}

		// The wait after the first-frame allowance (a miss) or after the switch (a hit)
		public static int SettleMs(bool frontWasMinimized)
		{
			return frontWasMinimized ? PrewarmTiming.SETTLE_MS : PrewarmTiming.AFTER_HIT_MS;
		}

		// frontFirstFrameDue (a hit only): when the new client's own first frame after the prewarm's restore is over, if that
		// restore was seen carried out; null if not restored by the prewarm
		public static DateTime EarliestPrewarm(DateTime switchAt, bool frontWasMinimized, DateTime? frontFirstFrameDue = null)
		{
			DateTime earliest = switchAt.AddMilliseconds(PrewarmTiming.FirstFrameAllowanceMs(frontWasMinimized) + PrewarmTiming.SettleMs(frontWasMinimized));
			if (!frontWasMinimized && frontFirstFrameDue.HasValue && (frontFirstFrameDue.Value > earliest))
			{
				earliest = frontFirstFrameDue.Value;
			}
			return earliest;
		}
	}

	// After a hit (a cycle-key switch that landed on a client the prewarm had up), the next prewarm comes on a one-shot
	// timer of its own at the earliest prewarm (PrewarmTiming.EarliestPrewarm: AFTER_HIT_MS after the switch, later only
	// if the client switched to is still in its first frame), rather than at the next regular check. Those come every
	// ThumbnailManager.PREWARM_CHECK_MS, and a check that ran between the switch and the earliest prewarm, or one that
	// found the switch not settled yet, put the next one that much later (read from the code; the lab measured a median
	// of 129-137 ms after the hit instead of 50, r018). The timer only decides when the check runs; the check itself, with every gate, is the regular one.
	// A check that stops at the gates of a switch not settled yet (the client switched to not the foreground window yet,
	// its first frame not over, a cycle press waiting for the mouse release) would otherwise leave the prewarm to the
	// next regular check, up to PREWARM_CHECK_MS later: a busy client takes its activation only when it next reads its
	// queue. Then the timer runs the check again every RETRY_MS, until RETRY_FOR_MS after the first due time; after
	// that the regular checks alone, as before.
	// Armed at such a switch (or with depth >= 2, a client hotkey hit); cancelled at any other switch (a miss, a thumbnail, a client hotkey at depth 1, Alt+Tab), at a
	// new cycle key, and when the prewarm stops (the setting off, a profile switch, the client in front closed, EVE-O
	// closing). A timer that fires early (the system timer's granularity) is waited out again: never before the due time.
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

		// A switch at switchAt; hit: a cycle key (or with depth >= 2, a client hotkey) landed on a client the prewarm had up (see above); earliest: the earliest
		// prewarm after it. The due time if armed, null if not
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

	// How many clients ahead of the one in front are kept restored (UnminimizeNextInCycleDepth, 1-3, the player's choice in
	// the main window; 1 is the single prewarmed client). Out of range is clamped
	static class PrewarmPace
	{
		public const int MIN_DEPTH = 1;
		public const int MAX_DEPTH = 3;

		public static int ClampDepth(int depth)
		{
			return Math.Max(PrewarmPace.MIN_DEPTH, Math.Min(PrewarmPace.MAX_DEPTH, depth));
		}
	}

	// The clients the most likely cycle key reaches from the client in front after 1, 2, ... presses: first, then next(first),
	// ... up to count, stopping at the client in front or a client already in the chain (a group smaller than the depth)
	static class PrewarmChain
	{
		public static List<T> Build<T>(T first, Func<T, T> next, T front, int count) where T : class
		{
			var chain = new List<T>();
			EqualityComparer<T> same = EqualityComparer<T>.Default;
			T current = first;
			while ((current != null) && (chain.Count < count) && !same.Equals(current, front) && !chain.Contains(current))
			{
				chain.Add(current);
				if (chain.Count < count)
				{
					current = next(current);
				}
			}
			return chain;
		}
	}

	// With more than one client ahead: at most one restore of the prewarm in flight. The next restore is posted only once
	// the last one has been seen carried out and its first-frame allowance (PrewarmTiming.FIRST_FRAME_MS) is over, so a
	// fill from rest doesn't restore several clients at once. A restore not seen carried out TIMEOUT_MS after it was posted
	// (a hung client), or of a client gone, holds nothing back any more. Also counts how long each client's restore was held
	// back, for the log (stagger_ms).
	sealed class PrewarmStagger
	{
		public const int TIMEOUT_MS = PrewarmTransitionHold.TIMEOUT_MS;

		private IntPtr _handle;
		private DateTime _postedAt;
		private DateTime? _seenAt;
		private readonly Dictionary<IntPtr, DateTime> _heldSince = new Dictionary<IntPtr, DateTime>();

		public bool InFlight => this._handle != IntPtr.Zero;
		public IntPtr Handle => this._handle;

		public void Posted(IntPtr handle, DateTime now)
		{
			this._handle = handle;
			this._postedAt = now;
			this._seenAt = null;
		}

		// One look at the restore in flight (every stack timer tick while there is one)
		public void Observe(Func<IntPtr, bool> isGone, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			if (this._handle == IntPtr.Zero)
			{
				return;
			}
			if (isGone(this._handle))
			{
				this._handle = IntPtr.Zero;
				return;
			}
			if (!this._seenAt.HasValue && !isMinimized(this._handle))
			{
				this._seenAt = now;
			}
			if ((this._seenAt.HasValue && ((now - this._seenAt.Value).TotalMilliseconds >= PrewarmTiming.FIRST_FRAME_MS))
				|| (!this._seenAt.HasValue && ((now - this._postedAt).TotalMilliseconds >= PrewarmStagger.TIMEOUT_MS)))
			{
				this._handle = IntPtr.Zero;
			}
		}

		// Another restore may not be posted now
		public bool Blocks => this._handle != IntPtr.Zero;

		// A restore of this client held back now (the first time counts)
		public void Held(IntPtr handle, DateTime now)
		{
			if (!this._heldSince.ContainsKey(handle))
			{
				this._heldSince[handle] = now;
			}
		}

		// The restore of this client is posted now: how long it was held back (0: not)
		public int TakeHeldMs(IntPtr handle, DateTime now)
		{
			if (!this._heldSince.TryGetValue(handle, out DateTime since))
			{
				return 0;
			}
			this._heldSince.Remove(handle);
			return (int)(now - since).TotalMilliseconds;
		}

		// A switch: what was held back before it counts no more (the switch's own wait comes first)
		public void Switched()
		{
			this._heldSince.Clear();
		}

		// The setting off, or back to one client ahead: nothing in flight is tracked any more
		public void Clear()
		{
			this._handle = IntPtr.Zero;
			this._heldSince.Clear();
		}
	}

	// The clients up because of the prewarm, as allowed with this depth: at most depth clients in their grace period, and at
	// most depth + 1 clients in all (prewarmed and in the grace period). With depth 1 that is one prewarmed and one in its
	// grace period, as before the depth existed.
	static class PrewarmCaps
	{
		public static int Grace(int depth)
		{
			return PrewarmPace.ClampDepth(depth);
		}

		public static int Total(int depth)
		{
			return PrewarmPace.ClampDepth(depth) + 1;
		}
	}

	// A window's transitions held off for a restore or minimize posted by the prewarm (see ClientTransitions.HoldOff):
	// done HOLD_MS after the window was seen in the target state, or TIMEOUT_MS after the hold (re)started. A minimize
	// posted while an earlier restore of the prewarm was not carried out yet (the window still minimized) is carried out
	// after that restore, so the window has to be seen restored first and then minimized again.
	struct PrewarmTransitionHold
	{
		public const int HOLD_MS = 1000;
		public const int TIMEOUT_MS = 15_000;

		public bool Minimize;
		public bool RestoreFirst;
		public DateTime Since;
		public DateTime? Reached;

		// The hold for a restore (minimize false) or minimize about to be posted; current is the window's hold so far, if
		// any, and isMinimized the window's state now, before the new one is posted. restorePending: a restore of the
		// prewarm has not been seen carried out, even if its own hold is over (it timed out)
		public static PrewarmTransitionHold Next(PrewarmTransitionHold? current, bool minimize, bool isMinimized, DateTime now, bool restorePending = false)
		{
			bool restoreFirst = false;
			if (minimize)
			{
				// Still minimized with a restore to come: that restore is carried out first
				restoreFirst = isMinimized && (restorePending || (current.HasValue && !current.Value.Minimize && !current.Value.Reached.HasValue));
				// A minimize hold still waiting for its restore keeps waiting
				restoreFirst |= current.HasValue && current.Value.Minimize && current.Value.RestoreFirst;
			}

			return new PrewarmTransitionHold { Minimize = minimize, RestoreFirst = restoreFirst, Since = now, Reached = null };
		}

		// One look at the window; true once the hold is done
		public bool Step(bool isMinimized, DateTime now)
		{
			if (this.RestoreFirst)
			{
				if (!isMinimized)
				{
					this.RestoreFirst = false;
				}
			}
			else if (!this.Reached.HasValue && (isMinimized == this.Minimize))
			{
				this.Reached = now;
			}

			return (this.Reached.HasValue && ((now - this.Reached.Value).TotalMilliseconds >= PrewarmTransitionHold.HOLD_MS))
				|| ((now - this.Since).TotalMilliseconds >= PrewarmTransitionHold.TIMEOUT_MS);
		}
	}

	// Minimizes posted by the prewarm (ShowWindowAsync, carried out by the client's own thread) until the window is seen
	// minimized, for PENDING_MS at most. A switch to such a client finds it not minimized yet, so no restore would be
	// posted, and the minimize would then land on the client in front.
	// A minimize posted while the window was minimized with the prewarm's restore of it not seen carried out (restoreFirst:
	// Minimize all or a Ctrl+click shortly after a prewarm to a busy client, the setting turned off, a hung client) is
	// carried out after that restore. It is pending until the window has been seen up and then minimized again, for
	// RESTORE_FIRST_PENDING_MS at most (as its transitions hold); or, never seen up, until RESTORE_BOUND_MS after that
	// restore was posted: by then the client's thread has carried out the restore and the minimize queued behind it
	// between two looks (lab, r016: 2 ms apart, the client never drew in between), so seen minimized then, nothing of the
	// prewarm is queued for it any more. EVE-O can't see that pair carried out (the window is minimized before and after,
	// and no call of the kinds EVE-O makes on a client window shows it), so the bound is what the thread physically needs:
	// a busy minimized client carries a restore out within RESTORE_CARRY_OUT_MS of the post (lab, r016: 16-216 ms, with
	// the client busy 200 ms at a time), and its first frame (PrewarmTiming.FIRST_FRAME_MS) comes on top as margin.
	sealed class PrewarmReminimizes
	{
		public const int PENDING_MS = 2000;
		public const int RESTORE_FIRST_PENDING_MS = PrewarmTransitionHold.TIMEOUT_MS;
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
				return (now - this.At).TotalMilliseconds >= (this.RestoreFirst ? PrewarmReminimizes.RESTORE_FIRST_PENDING_MS : PrewarmReminimizes.PENDING_MS);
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

	// The minimizes EVE-O sent and stopped waiting for (WindowManager.MinimizeWindow's timeout: the client busy or hung past
	// it). The message stays queued, and the client carries it out when it next reads its queue: a switch back to it before
	// then would find it up, post no restore, and have it minimized while in front. So a switch to a client with one of
	// these still pending queues a restore behind it, as for a minimize of the prewarm (see
	// ThumbnailManager.SwitchActiveClient). Forgotten once the client is seen minimized, is gone, or after PENDING_MS.
	// The same record serves the minimizes EVE-O posted without waiting (the lazy minimize's): a busy client carries one out
	// late as well (ThumbnailManager._postedMinimizes)
	sealed class LateMinimizes
	{
		public const int PENDING_MS = PrewarmTransitionHold.TIMEOUT_MS;
		// For the minimizes EVE-O posted without waiting: a client can be busy for long, and a note left on a client that is up
		// does no harm (the restore a switch then queues changes nothing for it)
		public const int POSTED_PENDING_MS = 60_000;

		private struct Entry
		{
			public DateTime At;
			// The window was minimized when the minimize was posted: a restore may be queued ahead of it (the refresh-minimized
			// hotkey's, to a busy client), so the window being minimized at a look doesn't show it carried out. It does once
			// the window has been seen up and then minimized again
			public bool NeedsUp;
			public bool SeenUp;
		}

		private readonly Dictionary<IntPtr, Entry> _sent = new Dictionary<IntPtr, Entry>();
		private readonly int _pendingMs;

		public LateMinimizes(int pendingMs = LateMinimizes.PENDING_MS)
		{
			this._pendingMs = pendingMs;
		}

		public int Count => this._sent.Count;

		// wasMinimized: the window was minimized when the minimize was posted
		public void Sent(IntPtr handle, DateTime now, bool wasMinimized = false)
		{
			this._sent[handle] = new Entry { At = now, NeedsUp = wasMinimized, SeenUp = false };
		}

		public void Observe(Func<IntPtr, bool> isGone, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			foreach (var entry in this._sent.ToList())
			{
				if (((now - entry.Value.At).TotalMilliseconds >= this._pendingMs) || isGone(entry.Key))
				{
					this._sent.Remove(entry.Key);
				}
				else if (!isMinimized(entry.Key))
				{
					Entry seen = entry.Value;
					seen.SeenUp = true;
					this._sent[entry.Key] = seen;
				}
				else if (!entry.Value.NeedsUp || entry.Value.SeenUp)
				{
					this._sent.Remove(entry.Key);
				}
			}
		}

		// A switch to this client: true if a minimize of it may still be to come; forgotten either way (the restore the switch
		// queues behind it covers it)
		public bool TakePending(IntPtr handle, DateTime now)
		{
			if (!this._sent.TryGetValue(handle, out Entry entry))
			{
				return false;
			}
			this._sent.Remove(handle);
			return (now - entry.At).TotalMilliseconds < this._pendingMs;
		}
	}

	// How long one Minimize all waits for clients to carry out the minimize message, in all (each wait is bounded by
	// WindowManager.MINIMIZE_TIMEOUT_MS on its own, so four hung clients held EVE-O up for 4 s). What is left of it is each
	// next wait's bound; once it is spent, the remaining clients get a posted minimize (ShowWindowAsync) that doesn't wait,
	// recorded as a late minimize like one that timed out (see ThumbnailManager.MinimizeWaiting)
	sealed class MinimizeBudget
	{
		public const int TOTAL_MS = 1000;

		private int _spentMs;

		public bool IsSpent => this._spentMs >= MinimizeBudget.TOTAL_MS;

		// What the next wait may take at most
		public int RemainingMs => Math.Max(0, MinimizeBudget.TOTAL_MS - this._spentMs);

		public void Spend(int ms)
		{
			this._spentMs += Math.Max(0, ms);
		}
	}

	// Minimize all while a restore of the prewarm may still be queued for some clients (see
	// ThumbnailManager.MinimizeAllAfterPrewarmRestores): the other clients wait, looked at every POLL_MS, while for one of
	// these clients
	// - it has been seen up since the press (its restore carried out) and not minimized again yet: the minimize queued
	//   behind that restore is still to come (the client may be in its first frame, and the client in front, once
	//   minimized, would hand it the focus); or
	// - it has not been seen up, and its restore may still be queued (PrewarmReminimizes.RestoreMayBeQueued: less than
	//   RESTORE_BOUND_MS since that restore was posted). After that, never seen up: its thread carried out the restore
	//   and the minimize behind it between two looks (lab, r016), or it is hung and carries both out later, back to back
	//   as they are queued, or with the client up without activation (SW_SHOWNOACTIVATE) long after the client in front
	//   was minimized, when Windows has handed the focus on already.
	// MAX_MS after the press at most, whatever happens (a client hung in its first frame).
	// Each client ends as done (seen up, then minimized again), bound (never seen up; the bound is over), cap (MAX_MS) or
	// gone (closed).
	sealed class PrewarmMinimizeAllWait
	{
		public const int MAX_MS = 1500;
		public const int POLL_MS = 20;

		public enum Outcome { Waiting, Done, Bound, Cap, Gone }

		private sealed class Client
		{
			public IntPtr Handle;
			public DateTime RestorePostedAt;
			public bool SeenUp;
			public Outcome Outcome;
		}

		private readonly List<Client> _clients;
		private readonly DateTime _pressAt;

		public PrewarmMinimizeAllWait(IEnumerable<(IntPtr Handle, DateTime RestorePostedAt)> clients, DateTime pressAt)
		{
			this._pressAt = pressAt;
			this._clients = clients.GroupBy(c => c.Handle).Select(g => new Client { Handle = g.Key, RestorePostedAt = g.Max(c => c.RestorePostedAt), Outcome = Outcome.Waiting }).ToList();
		}

		public List<IntPtr> Handles => this._clients.Select(c => c.Handle).ToList();

		public bool Waiting => this._clients.Any(c => c.Outcome == Outcome.Waiting);

		// One look at the clients; true while the others still wait
		public bool Observe(Func<IntPtr, bool> isGone, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			foreach (Client client in this._clients.Where(c => c.Outcome == Outcome.Waiting))
			{
				if (isGone(client.Handle))
				{
					client.Outcome = Outcome.Gone;
				}
				else if (!isMinimized(client.Handle))
				{
					client.SeenUp = true;
				}
				else if (client.SeenUp)
				{
					client.Outcome = Outcome.Done;
				}
				else if (!PrewarmReminimizes.RestoreMayBeQueued(client.RestorePostedAt, now))
				{
					client.Outcome = Outcome.Bound;
				}
			}

			if ((now - this._pressAt).TotalMilliseconds >= PrewarmMinimizeAllWait.MAX_MS)
			{
				foreach (Client client in this._clients.Where(c => c.Outcome == Outcome.Waiting))
				{
					client.Outcome = Outcome.Cap;
				}
			}
			return this.Waiting;
		}

		// For the log: how this client ended, whether it was seen up, and how long before the press its restore was posted
		public (Outcome Outcome, bool SeenUp, int RestorePostedMs) Result(IntPtr handle)
		{
			Client client = this._clients.FirstOrDefault(c => c.Handle == handle);
			return (client == null) ? (Outcome.Waiting, false, 0)
				: (client.Outcome, client.SeenUp, (int)(this._pressAt - client.RestorePostedAt).TotalMilliseconds);
		}

		public static string Name(Outcome outcome)
		{
			switch (outcome)
			{
				case Outcome.Done: return "done";
				case Outcome.Bound: return "bound";
				case Outcome.Cap: return "cap";
				case Outcome.Gone: return "gone";
				default: return "waiting";
			}
		}
	}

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

	// The foreground on a client the prewarm restored (or, after Minimize all, one of the prewarm's clients) without a
	// switch to it: a steal, not a switch. Seen on the lab PC (r015, local-021): a client that carried out a minimize while
	// a switch's activation was pending was activated by Windows during that minimize and never deactivated after it:
	// minimized, it stayed its thread's active window. The prewarm's restore of such a client (SW_SHOWNOACTIVATE) brought
	// its thread to the foreground: the client in front was deactivated, GetForegroundWindow returned the restored client,
	// which itself got no WM_ACTIVATE. EVE-O took that as a switch and minimized the client in front. The prewarm doesn't
	// restore such a client (WindowManager.IsActiveInOwnThread); this guard is for any steal that happens anyway. Rule:
	// within WINDOW_MS after the restore was seen carried out (15 s at most while it isn't), the foreground moves to the
	// client, and since it was armed EVE-O started no activation (a cycle key, a thumbnail, a client's own hotkey), and no
	// mouse button, Alt or Windows key was seen down from the last look before the change (less INPUT_MARGIN_MS) on: a
	// steal. A user's click on a partly visible client, Alt+Tab or the taskbar all need one of those, so they stay
	// switches. After Minimize all the prewarm's clients stay armed until the next switch. An activation counts for the
	// window EVE-O activated. Seen in live play (r025): the prewarm restored the main group's next client, and a
	// millisecond later the other group's key switched to a client on another monitor; Windows gave the foreground to the
	// restored client instead, and the key's own activation and press made that a switch. So an activation EVE-O started
	// for another window (since the arming) doesn't make it one, and neither does the input that started it: a button, Alt
	// or Windows key pressed no later than PRESS_MARGIN_MS after that activation (the key's own modifier, the thumbnail
	// click) and seen down no later than ACTIVATION_MS after it. A steal, handed back to the window EVE-O activated while
	// EVE-O still has that window in front or is switching to it (a later switch to another client, such as a click EVE-O
	// followed, supersedes it). An activation for the client itself, or one EVE-O can't attribute (all clients shown), is
	// still a switch, as is a press later than that margin (a click on the client, Alt+Tab), whenever it comes. A switch's
	// own restore superseded by a later switch (Kind.Superseded), with the prewarm on or off. Seen on the lab PC (r028,
	// r029): a key to a minimized client, then another group's key 1 ms later. The first activation's SetForegroundWindow
	// and restore wait in that client's queue while it is busy (2 to 20 ms; 415 to 435 ms when it hitches) and the second
	// brings its own client to the front; carried out then, they take the foreground from it. So each activation EVE-O
	// starts (Activating) arms the client of the activation before it, if that is another client and still minimized (its
	// restore not seen carried out): the foreground on it is judged by the rules above, the later activation's window being
	// the one EVE-O activated. The client's own activation with nothing after it stays a switch, and so does a later
	// activation of it or the user's input. A steal handed back while the client is still minimized leaves it armed: its
	// restore, carried out after that, can take the foreground once more. Such a client, left by that later switch or never
	// switched to, is minimized only once seen up and not in the foreground (MinimizeWhenUp): a minimize queued behind its
	// restore would be carried out right after it, with the client perhaps in the foreground. The same for a client that
	// was up when EVE-O activated it (Minimize inactive clients off, a priority client, the client restored ahead, one on
	// another monitor): stalled at its switch, it takes its activation only when it next reads its queue, after EVE-O has
	// switched on (seen in the calibration recording, SW-10: 4 of 306 switches on the busy grid, 150 to 600 ms late, once
	// holding the front for 418 ms; EVE-O then followed it, and with Minimize inactive clients minimized the newer target).
	// An up client shows no restore to wait for, so it is armed only while its activation is younger than
	// LATE_ACTIVATION_MS, still up and not the foreground (that activation not carried out yet) at the next activation
	// EVE-O starts; then as above.
	sealed class PrewarmStealGuard
	{
		public const int WINDOW_MS = 1000;
		public const int TIMEOUT_MS = PrewarmTransitionHold.TIMEOUT_MS;
		public const int INPUT_MARGIN_MS = 50;
		// An activation EVE-O started for another window explains a steal seen up to this long after it, and the input
		// seen meanwhile (a busy client takes its activation only when it next reads its queue)
		public const int ACTIVATION_MS = 500;
		// The input of such an activation was pressed before it (the cycle key's or hotkey's modifier), or at about the same
		// time (the thumbnail click, whose activation comes at the button's press). Its press may be seen a little after
		// the activation: the poller that sees it (MouseReleaseGate) looks every 4 ms, but on a busy PC its thread can be
		// scheduled some ms late, while the UI thread already runs the activation. A press that soon after the key is no
		// reaction to anything the key changed on screen (the restored client shows only once the client in front is
		// minimized, 20 ms after the switch at the earliest, and a visual reaction takes 150 ms or more). The same size as
		// INPUT_MARGIN_MS, which allows for the same kind of timing on the looks
		public const int PRESS_MARGIN_MS = 50;
		// A hand-back that hasn't moved the foreground away by then counts as not taken
		public const int HANDBACK_WAIT_MS = 500;
		// The activation of a client that was up, not carried out yet at the next activation EVE-O starts: armed while it is
		// younger than this (SW-10: carried out 150 to 600 ms late)
		public const int LATE_ACTIVATION_MS = 1000;

		public enum Kind { Restore, MinimizeAll, Superseded }

		public enum Verdict
		{
			// Not armed, or already the client in front: nothing to do
			None,
			// A switch: EVE-O started an activation, or the user gave input; disarmed
			Switch,
			// A steal, first seen now
			Steal,
			// Still the same steal, already handled
			Held,
			// Handed back HANDBACK_WAIT_MS ago and the foreground is still on the client
			HandBackNotTaken,
		}

		public struct Judgement
		{
			public Verdict Verdict;
			public Kind Kind;
			public DateTime ArmedAt;
			public DateTime? RestoredSeenAt;
			// The foreground before it moved to the client (IntPtr.Zero: none)
			public IntPtr Before;
			// A steal that came with an activation EVE-O started for another window, which EVE-O still has in front or is
			// switching to: that window, to hand the foreground back to (IntPtr.Zero: none; back to the client in front)
			public IntPtr ActivatedFor;
			// Kind.Superseded: armed for the activation of a client up at its switch, not for a restore (for the log)
			public bool WasUp;
		}

		private sealed class Arming
		{
			public Kind Kind;
			public DateTime ArmedAt;
			public DateTime? RestoredSeenAt;
			// Kind.Superseded for the activation of a client up at its switch (see LateActivationPending)
			public bool WasUp;
			// Since the arming: an activation of this client, or one not attributed to a window
			public bool Activated;
			// Since the arming: the last activation EVE-O started for another window, and when
			public IntPtr OtherActivationFor;
			public DateTime? OtherActivationAt;
			public DateTime? StolenAt;
			public bool HandedBack;

			// Input last seen down at lastDown, last pressed at lastPress, is taken for the key or click of an activation
			// for another window: pressed no later than PRESS_MARGIN_MS after it, and not seen down later than ACTIVATION_MS
			// after it. A later press (a click on this client, Alt+Tab to it) is the user's own
			public bool InputForOther(DateTime lastDown, DateTime lastPress)
			{
				return this.OtherActivationAt.HasValue
					&& (lastPress <= this.OtherActivationAt.Value.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS))
					&& (lastDown <= this.OtherActivationAt.Value.AddMilliseconds(PrewarmStealGuard.ACTIVATION_MS));
			}
		}

		private readonly Dictionary<IntPtr, Arming> _armed = new Dictionary<IntPtr, Arming>();
		// The foreground at the last look, the one before it, and the last look at which the foreground was not the current one
		private IntPtr _foreground;
		private IntPtr _before;
		private DateTime _changeFrom = DateTime.MinValue;
		private DateTime _lastLook = DateTime.MinValue;
		// The client of the last activation EVE-O started, while its restore from that activation hasn't been seen carried
		// out (IntPtr.Zero: none, or it wasn't minimized), and when
		private IntPtr _restoring;
		private DateTime _restoringAt;
		// The activations EVE-O started so far, and the client of the last one (IntPtr.Zero: not attributed), when, and
		// whether that client was up then (no restore posted)
		private int _activations;
		private IntPtr _lastActivated;
		private DateTime _lastActivatedAt;
		private bool _lastActivatedUp;
		// The clients to minimize once seen up (MinimizeWhenUp), and since when
		private readonly Dictionary<IntPtr, DateTime> _minimizeWhenUp = new Dictionary<IntPtr, DateTime>();

		public bool IsArmed => this._armed.Count > 0;

		// Something to look after at each look: an arming, a restore of the last activation to come, a minimize to post
		public bool IsWatching => (this._armed.Count > 0) || (this._restoring != IntPtr.Zero) || (this._minimizeWhenUp.Count > 0);

		public int Activations => this._activations;

		public bool IsArmedFor(IntPtr handle)
		{
			return this._armed.ContainsKey(handle);
		}

		// EVE-O started an activation of clients it can't name one by one (all clients shown)
		public void Activated()
		{
			this.Activated(IntPtr.Zero, DateTime.MinValue);
		}

		// EVE-O started an activation of this client (a key, a thumbnail, a client's own hotkey)
		public void Activated(IntPtr handle, DateTime now)
		{
			foreach (var entry in this._armed)
			{
				if ((handle == IntPtr.Zero) || (handle == entry.Key))
				{
					entry.Value.Activated = true;
				}
				else
				{
					entry.Value.OtherActivationFor = handle;
					entry.Value.OtherActivationAt = now;
				}
			}

			this._activations++;
			this._lastActivated = handle;
			this._lastActivatedAt = now;
			this._lastActivatedUp = false;
			this._restoring = IntPtr.Zero;
			if (handle == IntPtr.Zero)
			{
				this._minimizeWhenUp.Clear();
			}
			else
			{
				this._minimizeWhenUp.Remove(handle);
			}
		}

		// EVE-O starts an activation of this client (a key, a thumbnail, a client's own hotkey, a handover), before it:
		// minimized, the client is minimized now, so the activation posts a restore of it; foreground, the foreground window
		// now. The client of the activation before, if it is another one, is armed: superseded by this one (see above), if
		// it is still minimized with its restore to come, or if it was up at its activation, less than LATE_ACTIVATION_MS
		// ago, and is still up and not the foreground (its activation not carried out yet). That client; IntPtr.Zero if none
		public IntPtr Activating(IntPtr handle, bool minimized, IntPtr foreground, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			IntPtr superseded = IntPtr.Zero;
			bool wasUp = false;
			if ((handle != IntPtr.Zero) && (this._restoring != IntPtr.Zero) && (this._restoring != handle) && isMinimized(this._restoring))
			{
				superseded = this._restoring;
			}
			else if ((handle != IntPtr.Zero) && PrewarmStealGuard.LateActivationPending(this._lastActivated, this._lastActivatedUp, this._lastActivatedAt, handle, foreground, isMinimized, now))
			{
				superseded = this._lastActivated;
				wasUp = true;
			}

			if (superseded != IntPtr.Zero)
			{
				// A look: the foreground's next change is judged from here on
				this.Track(foreground, now);
				this._armed[superseded] = new Arming { Kind = Kind.Superseded, ArmedAt = now, WasUp = wasUp };
			}

			// Counts for every arming, the new one too: this activation is for another window
			this.Activated(handle, now);
			if (handle != IntPtr.Zero)
			{
				this._lastActivatedUp = !minimized;
			}
			if (minimized && (handle != IntPtr.Zero))
			{
				this._restoring = handle;
				this._restoringAt = now;
			}
			return superseded;
		}

		// A restore of this client was posted after its activation was refused (a mouse hotkey's switch, see
		// ThumbnailManager.GoOnAfterRefusal), with the client up at the activation: from now it is the client whose restore is
		// still to come, so a later activation EVE-O starts arms it as superseded, as for a client minimized at its activation
		public void RestorePosted(IntPtr handle, DateTime now)
		{
			if (handle != IntPtr.Zero)
			{
				if (this._lastActivated == handle)
				{
					this._lastActivatedUp = false;
				}
				this._restoring = handle;
				this._restoringAt = now;
			}
		}

		// The activation of the client last activated, up then (lastUp) at lastAt, may still be to come at an activation of
		// another client (handle) now: less than LATE_ACTIVATION_MS ago, the client still up and not the foreground
		public static bool LateActivationPending(IntPtr last, bool lastUp, DateTime lastAt, IntPtr handle, IntPtr foreground, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			return (last != IntPtr.Zero) && (last != handle) && lastUp && ((now - lastAt).TotalMilliseconds < PrewarmStealGuard.LATE_ACTIVATION_MS)
				&& (foreground != last) && !isMinimized(last);
		}

		// The switch of an activation EVE-O started, carried out later (the thumbnail path activates on a pool thread
		// first): activations is Activations just after it. The last activation EVE-O started since, if for another client,
		// has superseded it (not one EVE-O can't attribute: all clients shown)
		public bool SupersededSince(int activations, IntPtr handle)
		{
			return (this._activations != activations) && (this._lastActivated != handle) && (this._lastActivated != IntPtr.Zero);
		}

		// Armed as superseded, with its restore not seen carried out yet
		public bool AwaitsRestore(IntPtr handle)
		{
			return this._armed.TryGetValue(handle, out Arming arming) && (arming.Kind == Kind.Superseded) && !arming.RestoredSeenAt.HasValue;
		}

		// This client is to be minimized (Minimize inactive clients) once it has been seen up, and not while it has the
		// foreground (see TakeMinimizeDue)
		public void MinimizeWhenUp(IntPtr handle, DateTime now)
		{
			this._minimizeWhenUp[handle] = now;
		}

		// The clients whose minimize may be posted now: up, neither the foreground (a steal is handed back first) nor the
		// client in front, with a window in front (see PrewarmHandover). Each is returned once. One gone, in front (EVE-O
		// switched to it) or not seen up within TIMEOUT_MS is dropped
		public IReadOnlyList<IntPtr> TakeMinimizeDue(IntPtr foreground, IntPtr active, Func<IntPtr, bool> isMinimized, Func<IntPtr, bool> isGone, DateTime now)
		{
			if (this._minimizeWhenUp.Count == 0)
			{
				return Array.Empty<IntPtr>();
			}

			var due = new List<IntPtr>();
			foreach (var entry in this._minimizeWhenUp.ToList())
			{
				if (isGone(entry.Key) || (entry.Key == active) || ((now - entry.Value).TotalMilliseconds >= PrewarmStealGuard.TIMEOUT_MS))
				{
					this._minimizeWhenUp.Remove(entry.Key);
				}
				else if ((foreground != IntPtr.Zero) && (foreground != entry.Key) && !isMinimized(entry.Key)
					&& !(this._armed.TryGetValue(entry.Key, out Arming arming) && arming.StolenAt.HasValue))
				{
					this._minimizeWhenUp.Remove(entry.Key);
					due.Add(entry.Key);
				}
			}
			return due;
		}

		// The prewarm posted a restore of this client
		public void ArmRestore(IntPtr handle, DateTime now)
		{
			this._armed[handle] = new Arming { Kind = Kind.Restore, ArmedAt = now };
		}

		// Minimize all: the prewarm's clients, until the next switch
		public void ArmMinimizeAll(IEnumerable<IntPtr> handles, DateTime now)
		{
			foreach (IntPtr handle in handles.Where(h => h != IntPtr.Zero))
			{
				this._armed[handle] = new Arming { Kind = Kind.MinimizeAll, ArmedAt = now };
			}
		}

		// A switch: after Minimize all no longer
		public void Switched()
		{
			foreach (var entry in this._armed.Where(e => e.Value.Kind == Kind.MinimizeAll).ToList())
			{
				this._armed.Remove(entry.Key);
			}
		}

		public void Disarm(IntPtr handle)
		{
			this._armed.Remove(handle);
		}

		// The prewarm off: its own armings go; a switch's restore superseded by a later switch is still looked after
		public void ClearPrewarm()
		{
			if (this._armed.Count == 0)
			{
				return;
			}

			foreach (var entry in this._armed.Where(e => e.Value.Kind != Kind.Superseded).ToList())
			{
				this._armed.Remove(entry.Key);
			}
		}

		// The foreground handed back to the client in front after a steal (ok: Windows allowed it)
		public void HandedBack(IntPtr handle, bool ok)
		{
			if (!ok)
			{
				this._armed.Remove(handle);
			}
			else if (this._armed.TryGetValue(handle, out Arming arming))
			{
				arming.HandedBack = true;
			}
		}

		// One look at the windows (every stack timer tick): the foreground, and the armed clients' state
		public void Observe(IntPtr foreground, Func<IntPtr, bool> isMinimized, Func<IntPtr, bool> isGone, DateTime now)
		{
			this.Track(foreground, now);
			if ((this._restoring != IntPtr.Zero)
				&& (isGone(this._restoring) || !isMinimized(this._restoring) || ((now - this._restoringAt).TotalMilliseconds >= PrewarmStealGuard.TIMEOUT_MS)))
			{
				this._restoring = IntPtr.Zero;
			}

			foreach (var entry in this._armed.ToList())
			{
				Arming arming = entry.Value;
				if (isGone(entry.Key))
				{
					this._armed.Remove(entry.Key);
					continue;
				}

				if (!arming.RestoredSeenAt.HasValue && !isMinimized(entry.Key))
				{
					arming.RestoredSeenAt = now;
					if ((arming.Kind == Kind.Superseded) && arming.HandedBack)
					{
						// Handed back while still minimized: its restore, carried out since, activates it once more, a steal of
						// its own if it has the foreground again (not the hand-back left untaken)
						arming.StolenAt = null;
						arming.HandedBack = false;
					}
				}

				if (arming.StolenAt.HasValue)
				{
					if (foreground != entry.Key)
					{
						// That steal is over (handed back, or the client minimized and the focus gone on). After Minimize all,
						// and for a superseded restore not seen carried out yet, the client stays armed for the next one
						if ((arming.Kind == Kind.MinimizeAll) || ((arming.Kind == Kind.Superseded) && !arming.RestoredSeenAt.HasValue))
						{
							arming.StolenAt = null;
							arming.HandedBack = false;
						}
						else
						{
							this._armed.Remove(entry.Key);
						}
					}
					continue;
				}

				if ((arming.Kind != Kind.MinimizeAll) && (foreground != entry.Key)
					&& ((arming.RestoredSeenAt.HasValue && ((now - arming.RestoredSeenAt.Value).TotalMilliseconds >= PrewarmStealGuard.WINDOW_MS))
						|| ((now - arming.ArmedAt).TotalMilliseconds >= PrewarmStealGuard.TIMEOUT_MS)))
				{
					this._armed.Remove(entry.Key);
				}
			}
		}

		// What the foreground on this window is. active: the client EVE-O has in front; lastInput: when a mouse button, Alt
		// or Windows key was last seen down (null: never); lastPress: when one of them last went down (null: taken as
		// lastInput, the latest it can be); switching: the client of a switch EVE-O started and hasn't carried out yet (the
		// thumbnail path activates on a pool thread first; IntPtr.Zero: none)
		public Judgement Judge(IntPtr foreground, IntPtr active, DateTime? lastInput, DateTime now, DateTime? lastPress = null, IntPtr switching = default(IntPtr))
		{
			this.Track(foreground, now);
			var judgement = new Judgement { Verdict = Verdict.None, Before = this._before };
			if ((foreground == IntPtr.Zero) || !this._armed.TryGetValue(foreground, out Arming arming))
			{
				return judgement;
			}

			judgement.Kind = arming.Kind;
			judgement.ArmedAt = arming.ArmedAt;
			judgement.RestoredSeenAt = arming.RestoredSeenAt;
			judgement.WasUp = arming.WasUp;
			if (foreground == active)
			{
				// EVE-O has switched to it already
				this._armed.Remove(foreground);
				return judgement;
			}

			if (arming.StolenAt.HasValue)
			{
				// Handled already. The user's input or an activation EVE-O started for it since makes it theirs: a switch
				if (arming.Activated || (lastInput.HasValue && (lastInput.Value > arming.StolenAt.Value) && !arming.InputForOther(lastInput.Value, lastPress ?? lastInput.Value)))
				{
					this._armed.Remove(foreground);
					judgement.Verdict = Verdict.Switch;
					return judgement;
				}

				judgement.Verdict = (arming.HandedBack && ((now - arming.StolenAt.Value).TotalMilliseconds >= PrewarmStealGuard.HANDBACK_WAIT_MS))
					? Verdict.HandBackNotTaken : Verdict.Held;
				return judgement;
			}

			if (arming.Activated
				|| (lastInput.HasValue && (lastInput.Value.AddMilliseconds(PrewarmStealGuard.INPUT_MARGIN_MS) >= this._changeFrom) && !arming.InputForOther(lastInput.Value, lastPress ?? lastInput.Value)))
			{
				this._armed.Remove(foreground);
				judgement.Verdict = Verdict.Switch;
				return judgement;
			}

			// With an activation EVE-O started for another window shortly before the change (or after it), the foreground
			// goes back to that window, while EVE-O still has it in front or is switching to it. After a later switch to
			// another client (a click EVE-O followed, Alt+Tab) it goes back to the client in front, as for any steal
			if (arming.OtherActivationAt.HasValue && (arming.OtherActivationAt.Value.AddMilliseconds(PrewarmStealGuard.ACTIVATION_MS) >= this._changeFrom)
				&& ((arming.OtherActivationFor == active) || (arming.OtherActivationFor == switching)))
			{
				judgement.ActivatedFor = arming.OtherActivationFor;
			}
			arming.StolenAt = now;
			judgement.Verdict = Verdict.Steal;
			return judgement;
		}

		// A steal of the stolen client just judged: the window the foreground goes back to, IntPtr.Zero if none (not handled,
		// as a switch EVE-O didn't start). The window EVE-O activated (judgement.ActivatedFor), whichever client had the
		// foreground before; otherwise the client in front (active), if the foreground was on it or on none before. Only a
		// client (isClient: one EVE-O previews, so not one gone) that is up, and never the stolen client itself
		public static IntPtr HandBackTo(Judgement judgement, IntPtr stolen, IntPtr active, Func<IntPtr, bool> isClient, Func<IntPtr, bool> isMinimized)
		{
			bool activated = (judgement.ActivatedFor != IntPtr.Zero) && isClient(judgement.ActivatedFor);
			IntPtr front = activated ? judgement.ActivatedFor : active;
			if ((front == IntPtr.Zero) || (front == stolen) || !isClient(front) || isMinimized(front)
				|| ((judgement.Before != front) && (judgement.Before != IntPtr.Zero) && !(activated && isClient(judgement.Before))))
			{
				return IntPtr.Zero;
			}
			return front;
		}

		// Follows the foreground from look to look: when it changes, the change happened after the last look
		private void Track(IntPtr foreground, DateTime now)
		{
			if (foreground != this._foreground)
			{
				this._before = this._foreground;
				this._foreground = foreground;
				this._changeFrom = this._lastLook;
			}
			this._lastLook = now;
		}
	}

	// A key (a cycle key, a client's own hotkey), before EVE-O works out where it goes (see
	// ThumbnailManager.FollowForegroundAtKey): the foreground on another client than the one EVE-O has in front, from a
	// switch EVE-O didn't start (a click into it, Alt+Tab, Windows handing the focus on), is followed first, as the
	// thumbnail refresh follows it at its next round. Only the foreground changes EVE-O didn't cause itself: after EVE-O's
	// own SetForegroundWindow the foreground is its client, or none while that activation is on its way, so another client
	// in front is the user's (or Windows refused EVE-O's), except for the cases left out here
	static class ForegroundFollow
	{
		// Why the foreground is not followed at a key; null if it is. Left as before: no foreground window (a switch's
		// activation on its way: keys faster than a switch completes chain as the player means them); the client in front
		// already; not a client (another application's window, EVE-O's own); a minimized client (the client just left can be
		// activated by Windows for a moment as it carries out its minimize, and a client that takes a queued activation
		// before its restore is minimized then too); the client of a switch EVE-O started and hasn't carried out
		// (switchPending: a pick activated on the pool thread first, which this key supersedes); a client the steal guard
		// has armed (a late activation or restore of an earlier switch's client, or a client restored ahead: judged at the
		// next look, which knows this key's activation, so the key's own modifier doesn't count as the user's input for it)
		public static string AtKeyRejected(IntPtr foreground, IntPtr active, bool isClient, bool isMinimized, IntPtr switchPending, bool armed)
		{
			if (foreground == IntPtr.Zero)
			{
				return "no_foreground";
			}
			if (foreground == active)
			{
				return "front";
			}
			if (!isClient)
			{
				return "not_client";
			}
			if (isMinimized)
			{
				return "minimized";
			}
			if (foreground == switchPending)
			{
				return "switch_pending";
			}
			if (armed)
			{
				return "armed";
			}
			return null;
		}
	}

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

	// Ctrl+click on the thumbnail of the client in front, whose minimize waits for the prewarm's minimizes first (see
	// ThumbnailManager.ThumbnailDeactivated). What the user does meanwhile is later than the Ctrl+click and wins, as it
	// did when the minimize came at the click: after a switch (away from the client, which minimized it already, or
	// away and back) or an activation EVE-O started (a plain click on the same thumbnail to undo it, a key, a client's
	// own hotkey), or once the client came to the foreground when it wasn't at the click, it is not minimized.
	sealed class PrewarmFrontMinimize
	{
		private int _switches;
		private int _activations;

		// A switch happened (ThumbnailManager.PrewarmAfterSwitch)
		public void Switched()
		{
			this._switches++;
		}

		// EVE-O started an activation of a client (a key, a thumbnail, a client's own hotkey), switch or not
		public void Activated()
		{
			this._activations++;
		}

		// At the click
		public (int Switches, int Activations, bool WasForeground) Note(bool isForeground)
		{
			return (this._switches, this._activations, isForeground);
		}

		// After the wait: why the minimize is no longer wanted (switch, activation, foreground); null if it still is
		public string Undone((int Switches, int Activations, bool WasForeground) click, bool isForeground)
		{
			if (this._switches != click.Switches)
			{
				return "switch";
			}
			if (this._activations != click.Activations)
			{
				return "activation";
			}
			if (!click.WasForeground && isForeground)
			{
				return "foreground";
			}
			return null;
		}
	}

	// After a Ctrl+click on the thumbnail of the client in front has minimized it (see ThumbnailManager.ThumbnailDeactivated).
	// Seen in live play (r025): the click gives EVE-O's thumbnail the foreground, so once the client in front is minimized
	// Windows doesn't hand the foreground to the next window down, as it does when the user minimizes the client in front: a
	// hook reported a foreground event for the priority client on top, but GetForegroundWindow, polled every 10 ms, stayed on
	// EVE-O's thumbnail for 3.5 s, until the next key. EVE-O follows only a client in the foreground, so its active client,
	// highlight, prewarm and priority boost stayed on the minimized client, while the keys went to the thumbnail. With
	// priority clients up (never minimized) the focus can't go to none of the clients. So, if the client in front had the
	// foreground until the click (AtClick, from the looks before it, see Seen), for WAIT_MS after that minimize, at each look:
	// - a client other than the minimized one in the foreground (Windows handed it over): followed at once, as any switch
	//   EVE-O didn't start (Follow)
	// - EVE-O's own window or no window in the foreground: the client that was next down under the client in front, if still
	//   up and one EVE-O keeps up (see TargetRejected), gets it through the switch's own activation, as Windows would have
	//   given it (HandOver)
	// - another application's window in the foreground, the minimized client back in front, a switch or an activation
	//   EVE-O started (the user's later key or click wins), or WAIT_MS over whatever the foreground: nothing more (Done,
	//   with Why for the log)
	sealed class PrewarmFrontHandover
	{
		public const int WAIT_MS = 1000;

		public enum Foreground { None, Own, Client, Other }

		public enum Step { Nothing, Wait, Follow, HandOver, Done }

		private bool _pending;
		private IntPtr _minimized;
		private DateTime _at;
		private string _noTarget;
		// Before a Ctrl+click (see Seen): the window in the foreground at the last look that saw one, and whether the last
		// look saw none
		private IntPtr _seen;
		private bool _lastLookSawNone;

		// The client that was next down under the client in front (IntPtr.Zero: none, or not one to hand over to)
		public IntPtr Target { get; private set; }

		// After Done: why nothing more was done, one token for the log (no_client_next or why the client next down was
		// not taken, other_application, restored, timed_out)
		public string Why { get; private set; }

		// The last look before the Ctrl+click saw no foreground window (see Seen), for the log
		public bool LookSawNone { get; private set; }

		public bool Pending => this._pending;

		// One look at the foreground (UpdatePrewarm, every stack timer tick), kept for the next Ctrl+click (see AtClick). A
		// look that sees no foreground window keeps the window seen before it. Seen on the lab PC (r034, r035: 2 of 72
		// Ctrl+clicks on the thumbnail of the client in front with no handover line, the thumbnail left in the foreground):
		// the click takes the foreground from the client in front at the button's press, when Windows makes EVE-O's thread
		// the foreground one with no window active yet (GetForegroundWindow NULL, 1 to 5 ms) until that thread reads the
		// click and activates the thumbnail. A stack timer tick already running at the press looks in between and sees
		// none; taken as the foreground before the click, the client in front hadn't had it, and nothing was armed
		public void Seen(IntPtr foreground)
		{
			this._lastLookSawNone = (foreground == IntPtr.Zero);
			if (foreground != IntPtr.Zero)
			{
				this._seen = foreground;
			}
		}

		// At a Ctrl+click on the thumbnail of the client in front (front; foregroundNow: the foreground now, the thumbnail's
		// as a rule): Had, that client had the foreground until the click (seen at the last look that saw a window, or in
		// the foreground still); SawNone, the last look saw none (the click's own change of the foreground, see Seen)
		public (bool Had, bool SawNone) AtClick(IntPtr front, IntPtr foregroundNow)
		{
			bool had = (front != IntPtr.Zero) && ((this._seen == front) || (foregroundNow == front));
			return (had, this._lastLookSawNone);
		}

		// May the client next down under the client in front get the foreground after that minimize? null if it may, or why
		// not, one token for the log. Never one of the prewarm's clients (prewarmed, in its grace period, or a minimize of it
		// pending) or the client just left (its lazy minimize pending): EVE-O is about to minimize those. With Minimize
		// inactive clients on, every other client up that isn't a priority client is one EVE-O minimizes too (such as one the
		// refresh-minimized hotkey brought up), so only a priority client
		public static string TargetRejected(bool minimizeInactive, bool isPriority, bool keptByPrewarm, bool reminimizePending, bool lazyMinimizePending)
		{
			if (keptByPrewarm || reminimizePending)
			{
				return "next_prewarm";
			}
			if (lazyMinimizePending)
			{
				return "next_minimizing";
			}
			if (minimizeInactive && !isPriority)
			{
				return "next_not_priority";
			}
			return null;
		}

		// The client in front was minimized by the Ctrl+click; target: the client next down under it to hand over to, if
		// any; noTarget: without one, why (for Why; null: no client next down); lookSawNone: AtClick's SawNone (for the log)
		public void Minimized(IntPtr minimized, IntPtr target, DateTime now, string noTarget = null, bool lookSawNone = false)
		{
			this._pending = true;
			this._minimized = minimized;
			this.Target = target;
			this._noTarget = noTarget;
			this._at = now;
			this.Why = null;
			this.LookSawNone = lookSawNone;
		}

		// A switch (EVE-O's or the user's): nothing more to do
		public void Switched()
		{
			this._pending = false;
		}

		// EVE-O started an activation (a key, a thumbnail, a client's own hotkey): that later action wins, before its switch
		// is carried out (the thumbnail path activates on a pool thread first)
		public void Activated()
		{
			this._pending = false;
		}

		public void Clear()
		{
			this._pending = false;
		}

		public int SinceMs(DateTime now)
		{
			return (int)(now - this._at).TotalMilliseconds;
		}

		// One look: what the foreground is (foregroundHandle: the window, for a client)
		public Step Look(Foreground foreground, IntPtr foregroundHandle, DateTime now)
		{
			if (!this._pending)
			{
				return Step.Nothing;
			}

			if ((now - this._at).TotalMilliseconds >= PrewarmFrontHandover.WAIT_MS)
			{
				// Over, whatever the foreground is now (a look can come late: a steal handled first, EVE-O stopped a while)
				return this.Done("timed_out");
			}

			switch (foreground)
			{
				case Foreground.Client:
					if (foregroundHandle == this._minimized)
					{
						return this.Done("restored");
					}
					this._pending = false;
					return Step.Follow;
				case Foreground.Own:
				case Foreground.None:
					if (this.Target == IntPtr.Zero)
					{
						return this.Done(this._noTarget ?? "no_client_next");
					}
					this._pending = false;
					return Step.HandOver;
				case Foreground.Other:
					return this.Done("other_application");
				default:
					return Step.Wait;
			}
		}

		private Step Done(string why)
		{
			this._pending = false;
			this.Why = why;
			return Step.Done;
		}
	}

	// The client in front minimized and restored again without a switch (the user's own minimize, or a Ctrl+click on its
	// thumbnail, then a restore from the taskbar or its thumbnail): that restore is followed by EVE's first frame, as a
	// switch's is, so the next prewarm waits for it too (PrewarmTiming). A switch's own restore is left to the switch.
	struct PrewarmFrontRestore
	{
		private bool _upSeen;
		private bool _minimizedSeen;

		// A switch: the new client's own restore, if any, is counted by the switch
		public void Switched()
		{
			this._upSeen = false;
			this._minimizedSeen = false;
		}

		// EVE-O minimized the client in front (Ctrl+click on its thumbnail)
		public void Minimized()
		{
			this._minimizedSeen = true;
		}

		// One look at the client in front; true when it is up again after a minimize since the switch
		public bool Observe(bool isMinimized)
		{
			if (isMinimized)
			{
				this._minimizedSeen |= this._upSeen;
				return false;
			}

			this._upSeen = true;
			bool restored = this._minimizedSeen;
			this._minimizedSeen = false;
			return restored;
		}
	}

	// One client restored or kept restored by the prewarm, from its prewarm line to its kept or wasted line
	sealed class PrewarmEpisode
	{
		public IntPtr Handle;
		public string Title;
		public DateTime At;
		// restored (the prewarm posted the restore) or kept_restored (it was not minimized; only kept from being minimized)
		public string How;
		// Its restore has been seen carried out
		public bool SeenRestored;
		// When its restore was first seen carried out (null: not seen yet, or kept restored)
		public DateTime? SeenRestoredAt;
		// In the grace period: when it ends
		public DateTime GraceDue;

		// Seen not minimized now
		public void SeenUp(DateTime now)
		{
			if (!this.SeenRestored)
			{
				this.SeenRestored = true;
				this.SeenRestoredAt = now;
			}
		}

		// When the first frame after the prewarm's restore is over, if that restore was seen carried out; null otherwise (kept
		// restored, or not seen)
		public DateTime? FirstFrameDue => ((this.How == "restored") && this.SeenRestoredAt.HasValue)
			? this.SeenRestoredAt.Value.AddMilliseconds(PrewarmTiming.FIRST_FRAME_MS) : (DateTime?)null;

		// Lag from when the prewarm restore was posted to when it was first seen carried out; null if not seen or kept restored
		public int? SeenLagMs => ((this.How == "restored") && this.SeenRestoredAt.HasValue)
			? (int?)Math.Max(0, (int)(this.SeenRestoredAt.Value - this.At).TotalMilliseconds) : null;
	}

	// The prewarmed clients (the ones the most likely cycle key reaches next, nearest first) and the ones in their grace
	// period (oldest first). They change only through Begin, Release, Resume and End, each writing one log line, so every
	// prewarm line is followed, for that client, by exactly one kept or wasted line:
	//   prewarm (Begin) [released (Release) [resumed (Resume)]...] then kept or wasted (End)
	// With one client ahead (UnminimizeNextInCycleDepth 1) there is at most one of each.
	sealed class PrewarmLedger
	{
		// client, action, reason, detail (key=value pairs; a title, if any, last)
		private readonly Action<string, string, string, string> _write;
		private readonly List<PrewarmEpisode> _prewarmed = new List<PrewarmEpisode>();
		private readonly List<PrewarmEpisode> _grace = new List<PrewarmEpisode>();

		public PrewarmLedger(Action<string, string, string, string> write)
		{
			this._write = write;
		}

		// Copies, safe to change the ledger while going through them
		public List<PrewarmEpisode> Prewarmed => this._prewarmed.ToList();
		public List<PrewarmEpisode> Grace => this._grace.ToList();
		// Every episode: the prewarmed clients, then the ones in their grace period
		public List<PrewarmEpisode> All => this._prewarmed.Concat(this._grace).ToList();

		public int PrewarmedCount => this._prewarmed.Count;
		public int GraceCount => this._grace.Count;

		// Clients up because of the prewarm: the prewarmed ones plus the ones in their grace period
		public int Restored => this._prewarmed.Count + this._grace.Count;

		public bool IsEmpty => (this._prewarmed.Count == 0) && (this._grace.Count == 0);

		public bool IsPrewarmed(IntPtr handle)
		{
			return this._prewarmed.Any(e => e.Handle == handle);
		}

		public bool IsGrace(PrewarmEpisode episode)
		{
			return this._grace.Contains(episode);
		}

		// The episode of this client, prewarmed or in its grace period; null if none
		public PrewarmEpisode Find(IntPtr handle)
		{
			if (handle == IntPtr.Zero)
			{
				return null;
			}
			return this._prewarmed.FirstOrDefault(e => e.Handle == handle) ?? this._grace.FirstOrDefault(e => e.Handle == handle);
		}

		// A new prewarm (reason restored or kept restored). Should this client already have an episode (prewarmed, or in its
		// grace period), that one is closed first, so none is left open
		public PrewarmEpisode Begin(IntPtr handle, string title, bool restored, bool seenRestored, string detail, DateTime now)
		{
			PrewarmEpisode open;
			while ((open = this.Find(handle)) != null)
			{
				this.End(open, false, "superseded", "", now);
			}

			var episode = new PrewarmEpisode
			{
				Handle = handle, Title = title, At = now, How = restored ? "restored" : "kept_restored",
				SeenRestored = seenRestored, SeenRestoredAt = (restored && seenRestored) ? now : (DateTime?)null
			};
			this._prewarmed.Add(episode);
			this._write(title, "prewarm", restored ? "restored" : "kept restored", detail);
			return episode;
		}

		// A prewarmed client is no longer wanted ahead: into its grace period, until due. The caller has ended the oldest in
		// their grace period before, if there were graceCap of them already (minimized again: replaced); should there still be,
		// the oldest are closed here, so the grace period never holds more than graceCap
		public void Release(PrewarmEpisode episode, string reason, string detail, DateTime due, DateTime now, int graceCap = 1)
		{
			if ((episode == null) || !this._prewarmed.Contains(episode))
			{
				return;
			}
			while ((this._grace.Count > 0) && (this._grace.Count >= Math.Max(1, graceCap)))
			{
				this.End(this._grace[0], false, "replaced", "reminimized=0", now);
			}

			this._prewarmed.Remove(episode);
			episode.GraceDue = due;
			this._grace.Add(episode);
			this._write(episode.Title, "released", reason, PrewarmLedger.Join("since_prewarm_ms=" + PrewarmLedger.Ms(now - episode.At), detail));
		}

		// A client in its grace period is wanted ahead again: prewarmed again as it is, no new prewarm line. The caller then
		// releases the prewarmed clients no longer wanted (with one client ahead: the one prewarmed meanwhile)
		public void Resume(PrewarmEpisode episode, string detail, DateTime now)
		{
			if ((episode == null) || !this._grace.Contains(episode))
			{
				return;
			}

			this._grace.Remove(episode);
			this._prewarmed.Add(episode);
			this._write(episode.Title, "resumed", "prediction again", PrewarmLedger.Join("since_prewarm_ms=" + PrewarmLedger.Ms(now - episode.At), detail));
		}

		// The end of an episode: kept (a switch landed on it) or wasted (minimized again, dropped, closed, ...)
		public void End(PrewarmEpisode episode, bool kept, string reason, string detail, DateTime now)
		{
			if (episode == null)
			{
				return;
			}

			bool wasGrace = this._grace.Contains(episode);
			if (!this._prewarmed.Remove(episode) && !this._grace.Remove(episode))
			{
				// Ended already
				return;
			}

			string head = "since_prewarm_ms=" + PrewarmLedger.Ms(now - episode.At);
			if (kept)
			{
				head += " how=" + (wasGrace ? "grace" : episode.How);
				if (episode.SeenLagMs.HasValue)
				{
					head += " seen_lag_ms=" + episode.SeenLagMs.Value;
				}
			}
			else if (wasGrace)
			{
				head += " in_grace=1";
			}
			this._write(episode.Title, kept ? "kept" : "wasted", reason, PrewarmLedger.Join(head, detail));
		}

		private static int Ms(TimeSpan span)
		{
			return (int)span.TotalMilliseconds;
		}

		private static string Join(string a, string b)
		{
			return string.IsNullOrEmpty(b) ? a : (a + " " + b);
		}
	}
}
