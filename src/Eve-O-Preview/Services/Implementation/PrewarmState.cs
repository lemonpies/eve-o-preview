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
	// A minimize posted while the window was minimized with the prewarm's restore of it not seen carried out (restoreFirst:
	// Minimize all or a Ctrl+click shortly after a prewarm to a busy client, the setting turned off, a hung client) is
	// carried out after that restore, and the window is up in between (its first frame). So it is pending until the
	// window has been seen up and then minimized again, for RESTORE_FIRST_PENDING_MS at most (as its transitions hold).
	sealed class PrewarmReminimizes
	{
		public const int PENDING_MS = 2000;
		public const int RESTORE_FIRST_PENDING_MS = PrewarmTransitionHold.TIMEOUT_MS;

		private struct Entry
		{
			public DateTime At;
			public bool RestoreFirst;
			public bool SeenUp;

			public bool Expired(DateTime now)
			{
				return (now - this.At).TotalMilliseconds >= (this.RestoreFirst ? PrewarmReminimizes.RESTORE_FIRST_PENDING_MS : PrewarmReminimizes.PENDING_MS);
			}
		}

		private readonly Dictionary<IntPtr, Entry> _posted = new Dictionary<IntPtr, Entry>();

		public int Count => this._posted.Count;

		public void Posted(IntPtr handle, DateTime now, bool restoreFirst = false)
		{
			this._posted[handle] = new Entry { At = now, RestoreFirst = restoreFirst, SeenUp = false };
		}

		public void Forget(IntPtr handle)
		{
			this._posted.Remove(handle);
		}

		// Drops the windows gone, seen minimized (after having been seen up, for restoreFirst), or past their time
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
				else if (!entry.Value.RestoreFirst || entry.Value.SeenUp)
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

		// The windows whose minimize waits for a restore of the prewarm not yet seen carried out (restoreFirst, not seen up)
		public List<IntPtr> PendingRestoreFirst(DateTime now)
		{
			return this._posted.Where(entry => entry.Value.RestoreFirst && !entry.Value.SeenUp && !entry.Value.Expired(now)).Select(entry => entry.Key).ToList();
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

	// The foreground on a client the prewarm restored (or, after Minimize all, one of the prewarm's clients) without a
	// switch to it: a steal, not a switch.
	// Seen on the lab PC (r015, local-021): a client that carried out a minimize while a switch's activation was pending
	// was activated by Windows during that minimize and never deactivated after it: minimized, it stayed its thread's
	// active window. The prewarm's restore of such a client (SW_SHOWNOACTIVATE) brought its thread to the foreground: the
	// client in front was deactivated, GetForegroundWindow returned the restored client, which itself got no WM_ACTIVATE.
	// EVE-O took that as a switch and minimized the client in front. The prewarm doesn't restore such a client
	// (WindowManager.IsActiveInOwnThread); this guard is for any steal that happens anyway.
	// Rule: within WINDOW_MS after the restore was seen carried out (15 s at most while it isn't), the foreground moves to
	// the client, and since it was armed EVE-O started no activation (a cycle key, a thumbnail, a client's own hotkey),
	// and no mouse button, Alt or Windows key was seen down from the last look before the change (less INPUT_MARGIN_MS)
	// on: a steal. A user's click on a partly visible client, Alt+Tab or the taskbar all need one of those, so they stay
	// switches. After Minimize all the prewarm's clients stay armed until the next switch.
	sealed class PrewarmStealGuard
	{
		public const int WINDOW_MS = 1000;
		public const int TIMEOUT_MS = PrewarmTransitionHold.TIMEOUT_MS;
		public const int INPUT_MARGIN_MS = 50;
		// A hand-back that hasn't moved the foreground away by then counts as not taken
		public const int HANDBACK_WAIT_MS = 500;

		public enum Kind { Restore, MinimizeAll }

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
		}

		private sealed class Arming
		{
			public Kind Kind;
			public DateTime ArmedAt;
			public DateTime? RestoredSeenAt;
			public int Activations;
			public DateTime? StolenAt;
			public bool HandedBack;
		}

		private readonly Dictionary<IntPtr, Arming> _armed = new Dictionary<IntPtr, Arming>();
		private int _activations;
		// The foreground at the last look, the one before it, and the last look at which the foreground was not the current one
		private IntPtr _foreground;
		private IntPtr _before;
		private DateTime _changeFrom = DateTime.MinValue;
		private DateTime _lastLook = DateTime.MinValue;

		public bool IsArmed => this._armed.Count > 0;

		public bool IsArmedFor(IntPtr handle)
		{
			return this._armed.ContainsKey(handle);
		}

		// EVE-O started an activation of a client (a key, a thumbnail, a client's own hotkey)
		public void Activated()
		{
			this._activations++;
		}

		// The prewarm posted a restore of this client
		public void ArmRestore(IntPtr handle, DateTime now)
		{
			this._armed[handle] = new Arming { Kind = Kind.Restore, ArmedAt = now, Activations = this._activations };
		}

		// Minimize all: the prewarm's clients, until the next switch
		public void ArmMinimizeAll(IEnumerable<IntPtr> handles, DateTime now)
		{
			foreach (IntPtr handle in handles.Where(h => h != IntPtr.Zero))
			{
				this._armed[handle] = new Arming { Kind = Kind.MinimizeAll, ArmedAt = now, Activations = this._activations };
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

		public void Clear()
		{
			this._armed.Clear();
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
				}

				if (arming.StolenAt.HasValue)
				{
					if (foreground != entry.Key)
					{
						// That steal is over (handed back, or the client minimized and the focus gone on)
						if (arming.Kind == Kind.Restore)
						{
							this._armed.Remove(entry.Key);
						}
						else
						{
							arming.StolenAt = null;
							arming.HandedBack = false;
						}
					}
					continue;
				}

				if ((arming.Kind == Kind.Restore) && (foreground != entry.Key)
					&& ((arming.RestoredSeenAt.HasValue && ((now - arming.RestoredSeenAt.Value).TotalMilliseconds >= PrewarmStealGuard.WINDOW_MS))
						|| ((now - arming.ArmedAt).TotalMilliseconds >= PrewarmStealGuard.TIMEOUT_MS)))
				{
					this._armed.Remove(entry.Key);
				}
			}
		}

		// What the foreground on this window is. active: the client EVE-O has in front; lastInput: when a mouse button, Alt
		// or Windows key was last seen down (null: never)
		public Judgement Judge(IntPtr foreground, IntPtr active, DateTime? lastInput, DateTime now)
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
			if (foreground == active)
			{
				// EVE-O has switched to it already
				this._armed.Remove(foreground);
				return judgement;
			}

			if (arming.StolenAt.HasValue)
			{
				// Handled already. The user's input or an activation EVE-O started since makes it theirs: a switch
				if ((this._activations != arming.Activations) || (lastInput.HasValue && (lastInput.Value > arming.StolenAt.Value)))
				{
					this._armed.Remove(foreground);
					judgement.Verdict = Verdict.Switch;
					return judgement;
				}

				judgement.Verdict = (arming.HandedBack && ((now - arming.StolenAt.Value).TotalMilliseconds >= PrewarmStealGuard.HANDBACK_WAIT_MS))
					? Verdict.HandBackNotTaken : Verdict.Held;
				return judgement;
			}

			if ((this._activations != arming.Activations)
				|| (lastInput.HasValue && (lastInput.Value.AddMilliseconds(PrewarmStealGuard.INPUT_MARGIN_MS) >= this._changeFrom)))
			{
				this._armed.Remove(foreground);
				judgement.Verdict = Verdict.Switch;
				return judgement;
			}

			arming.StolenAt = now;
			judgement.Verdict = Verdict.Steal;
			return judgement;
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
