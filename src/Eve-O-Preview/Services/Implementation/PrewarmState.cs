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
	static class PrewarmTiming
	{
		public const int SETTLE_MS = 400;
		public const int FIRST_FRAME_MS = 500;

		public static int FirstFrameAllowanceMs(bool frontWasMinimized)
		{
			return frontWasMinimized ? PrewarmTiming.FIRST_FRAME_MS : 0;
		}

		public static DateTime EarliestPrewarm(DateTime switchAt, bool frontWasMinimized)
		{
			return switchAt.AddMilliseconds(PrewarmTiming.FirstFrameAllowanceMs(frontWasMinimized) + PrewarmTiming.SETTLE_MS);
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
	sealed class PrewarmReminimizes
	{
		public const int PENDING_MS = 2000;

		private readonly Dictionary<IntPtr, DateTime> _posted = new Dictionary<IntPtr, DateTime>();

		public int Count => this._posted.Count;

		public void Posted(IntPtr handle, DateTime now)
		{
			this._posted[handle] = now;
		}

		public void Forget(IntPtr handle)
		{
			this._posted.Remove(handle);
		}

		// Drops the windows seen minimized, gone, or posted PENDING_MS ago
		public void Observe(Func<IntPtr, bool> isMinimizedOrGone, DateTime now)
		{
			foreach (var entry in this._posted.ToList())
			{
				if (((now - entry.Value).TotalMilliseconds >= PrewarmReminimizes.PENDING_MS) || isMinimizedOrGone(entry.Key))
				{
					this._posted.Remove(entry.Key);
				}
			}
		}

		public bool IsPending(IntPtr handle, DateTime now)
		{
			return (handle != IntPtr.Zero) && this._posted.TryGetValue(handle, out DateTime at) && ((now - at).TotalMilliseconds < PrewarmReminimizes.PENDING_MS);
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
		// In the grace period: when it ends
		public DateTime GraceDue;
	}

	// The prewarmed client and the one in its grace period. They change only through Begin, Release, Resume and End, each
	// writing one log line, so every prewarm line is followed, for that client, by exactly one kept or wasted line:
	//   prewarm (Begin) [released (Release) [resumed (Resume)]...] then kept or wasted (End)
	sealed class PrewarmLedger
	{
		// client, action, reason, detail (key=value pairs; a title, if any, last)
		private readonly Action<string, string, string, string> _write;

		public PrewarmLedger(Action<string, string, string, string> write)
		{
			this._write = write;
		}

		public PrewarmEpisode Prewarmed { get; private set; }
		public PrewarmEpisode Grace { get; private set; }

		public IntPtr PrewarmedHandle => this.Prewarmed?.Handle ?? IntPtr.Zero;
		public IntPtr GraceHandle => this.Grace?.Handle ?? IntPtr.Zero;

		// Clients up because of the prewarm: the prewarmed one plus the one in its grace period, 0-2
		public int Restored => ((this.Prewarmed != null) ? 1 : 0) + ((this.Grace != null) ? 1 : 0);

		public bool IsEmpty => (this.Prewarmed == null) && (this.Grace == null);

		// The episode of this client, prewarmed or in its grace period; null if none
		public PrewarmEpisode Find(IntPtr handle)
		{
			if (handle == IntPtr.Zero)
			{
				return null;
			}
			if (this.PrewarmedHandle == handle)
			{
				return this.Prewarmed;
			}
			return (this.GraceHandle == handle) ? this.Grace : null;
		}

		// A new prewarm (reason restored or kept restored). The caller has released the prewarmed client before; should
		// one still be there, or this client be in its grace period, that episode is closed first, so none is left open
		public PrewarmEpisode Begin(IntPtr handle, string title, bool restored, bool seenRestored, string detail, DateTime now)
		{
			if (this.Prewarmed != null)
			{
				this.End(this.Prewarmed, false, "superseded", "", now);
			}
			if (this.GraceHandle == handle)
			{
				this.End(this.Grace, false, "superseded", "", now);
			}

			this.Prewarmed = new PrewarmEpisode { Handle = handle, Title = title, At = now, How = restored ? "restored" : "kept_restored", SeenRestored = seenRestored };
			this._write(title, "prewarm", restored ? "restored" : "kept restored", detail);
			return this.Prewarmed;
		}

		// The prewarmed client is no longer the prediction: into its grace period, until due. The caller has ended the one
		// in its grace period before (minimized again: replaced)
		public void Release(string reason, string detail, DateTime due, DateTime now)
		{
			if (this.Prewarmed == null)
			{
				return;
			}
			if (this.Grace != null)
			{
				this.End(this.Grace, false, "replaced", "reminimized=0", now);
			}

			PrewarmEpisode episode = this.Prewarmed;
			this.Prewarmed = null;
			episode.GraceDue = due;
			this.Grace = episode;
			this._write(episode.Title, "released", reason, PrewarmLedger.Join("since_prewarm_ms=" + PrewarmLedger.Ms(now - episode.At), detail));
		}

		// The client in its grace period is the prediction again: prewarmed again as it is, no new prewarm line. A client
		// prewarmed meanwhile goes into the grace period in its place (released, releaseReason)
		public void Resume(string detail, string releaseReason, string releaseDetail, DateTime releaseDue, DateTime now)
		{
			if (this.Grace == null)
			{
				return;
			}

			// Both slots change before either line is written, so prewarm_restored is right on both
			PrewarmEpisode resumed = this.Grace;
			PrewarmEpisode released = this.Prewarmed;
			this.Prewarmed = resumed;
			this.Grace = released;
			if (released != null)
			{
				released.GraceDue = releaseDue;
			}

			this._write(resumed.Title, "resumed", "prediction again", PrewarmLedger.Join("since_prewarm_ms=" + PrewarmLedger.Ms(now - resumed.At), detail));
			if (released != null)
			{
				this._write(released.Title, "released", releaseReason, PrewarmLedger.Join("since_prewarm_ms=" + PrewarmLedger.Ms(now - released.At), releaseDetail));
			}
		}

		// The end of an episode: kept (a switch landed on it) or wasted (minimized again, dropped, closed, ...)
		public void End(PrewarmEpisode episode, bool kept, string reason, string detail, DateTime now)
		{
			if (episode == null)
			{
				return;
			}

			bool wasGrace = (episode == this.Grace);
			if (episode == this.Prewarmed)
			{
				this.Prewarmed = null;
			}
			else if (wasGrace)
			{
				this.Grace = null;
			}
			else
			{
				// Ended already
				return;
			}

			string head = "since_prewarm_ms=" + PrewarmLedger.Ms(now - episode.At);
			if (kept)
			{
				head += " how=" + (wasGrace ? "grace" : episode.How);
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
