using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Client prewarm: state, updates, front/reminimize tracking and logging
	sealed partial class ThumbnailManager
	{
		private bool PrewarmEnabled =>
#if LINUX
            false;
#else
			this._configuration.UnminimizeNextInCycle && this._configuration.MinimizeInactiveClients;
#endif

		// The prewarm is on, or still has something to finish (a client up because of it, a minimize it posted)
		private bool PrewarmActive => this.PrewarmEnabled || !this._prewarm.IsEmpty || (this._prewarmReminimizes.Count > 0);

		// Test seam, a field: the L1 Gate's look at the prewarm's caps (PrewarmCaps), with where it looks, the clients up
		// because of the prewarm (Restored) and the ones in their grace period (GraceCount), at the start and the end of
		// every UpdatePrewarm (see HistoryRecorder); null in production. Field seam, never a property
		internal Action<string, int, int> PrewarmCapsSeam = null;

		// The prewarm's tick (UpdatePrewarmTick) between the two looks of PrewarmCapsSeam
		private bool UpdatePrewarm(bool afterHit = false)
		{
			this.PrewarmCapsSeam?.Invoke("start", this._prewarm.Restored, this._prewarm.GraceCount);
			bool notSettled = this.UpdatePrewarmTick(afterHit);
			this.PrewarmCapsSeam?.Invoke("end", this._prewarm.Restored, this._prewarm.GraceCount);
			return notSettled;
		}

		// Unminimize next in cycle (UnminimizeNextInCycle, with MinimizeInactiveClients), on the stack timer. A switch to a
		// minimized client pays EVE's first frame after the restore (about half a second, with the client's message queue
		// blocked), and the stack order (KeepStackOrder, UncoverAtKey) can't help a minimized client. So once a switch has
		// settled with the new client in front (PREWARM_AFTER_HIT_MS after a switch that landed on a client the prewarm had
		// up, the foreground gate below holding it while that client's first frame is on; after a switch that had to restore
		// the new client, PrewarmTiming.FIRST_FRAME_MS for that client's own first frame, then PrewarmTiming.SETTLE_MS), the
		// client the cycle key will most likely switch to next (the first
		// cycle-key prediction of PredictNextClients) is restored without activation, directly under the client in front,
		// if it lands on that client's stack. It takes the stall in the background;
		// at the key the client is only raised, as without minimizing. Minimize inactive clients and lazy minimize leave
		// them alone. A client no longer wanted ahead is minimized again after PREWARM_GRACE_MS, unless it is in front or wanted
		// again by then. Nothing while the hotkeys are toggled off, after Minimize all or a Ctrl+click on the client in
		// front (until the next switch) or while the refresh-minimized hotkey's clients are up. Window state and z-order
		// only (ShowWindowAsync, SetWindowPos, the compositor's transitions flag): no activation, no input, nothing inside
		// any client. Every step is logged to EVE-O-Preview-prewarm.csv.
		// The check runs every PREWARM_CHECK_MS; afterHit: run now by the one-shot timer after a hit (see
		// PrewarmAfterHitTick), the same check with the same gates
		private bool UpdatePrewarmTick(bool afterHit)
		{
			this.UpdatePrewarmTransitionHolds();
			this.ObservePrewarmReminimizes();
			if (this._lateMinimizes.Count > 0)
			{
				this._lateMinimizes.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), this._clock.UtcNow);
			}

			if (this._postedMinimizes.Count > 0)
			{
				this._postedMinimizes.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), this._clock.UtcNow);
			}

			if (!this.PrewarmEnabled)
			{
				if (!this._prewarm.IsEmpty)
				{
					this.DropPrewarm("setting off", this._configuration.MinimizeInactiveClients);
				}
				this._prewarmSteal.ClearPrewarm();
				this._prewarmFrontHandover.Clear();
				this.CancelPrewarmAfterHit();
				// A switch's restore superseded by a later switch is looked after with the setting off too (see
				// PrewarmStealGuard), and the input watched only while one is armed or a minimize is pending
				this.LookAfterSupersededRestores();
				this._mouseReleaseGate.WatchActivationInput = this._prewarmSteal.IsJudging || this._activationPending.IsPending
					|| (this._lateMinimizes.Count > 0) || (this._postedMinimizes.Count > 0);
				return false;
			}

			this.ObservePrewarmFrontRestore();
			// Before the looks below that may end this tick and before the PREWARM_CHECK_MS gate, so a restore carried out is
			// seen at the next tick in any case (see ObservePrewarmRestores)
			this.ObservePrewarmRestores();

			// Every tick: the foreground handover of the last switch, and a client restored ahead that took the foreground
			// without a switch (handled here, then nothing else this tick)
			DateTime now = this._clock.UtcNow;
			IntPtr foreground = this._windowManager.GetForegroundWindowHandle();
			IntPtr active = this._activeClient.Handle;
			this._prewarmFrontHandover.Seen(foreground);
			this._prewarmHandover.Observe(foreground, active, now);
			this._mouseReleaseGate.WatchActivationInput = true;
			this._prewarmSteal.Observe(foreground, h => this._windowManager.IsWindowMinimized(h), h => !this._thumbnailViews.ContainsKey(h), now);
			this.WriteStealGuardRows();
			this.MinimizeSupersededUp(foreground, now);
			if (this.PrewarmForegroundStolen(foreground) || this.PrewarmFrontHandoverLook(foreground))
			{
				return false;
			}

			if (!afterHit && (now < this._prewarmNextCheck))
			{
				return false;
			}
			this._prewarmNextCheck = now.AddMilliseconds(ThumbnailManager.PREWARM_CHECK_MS);

			this.CheckPrewarmedWindows(now);

			// The client wanted ahead: the one client the cycle key will most likely switch to next
			List<IThumbnailView> wanted = this.PredictPrewarmChain(this._activeClient);
			IThumbnailView next = wanted.FirstOrDefault();
			string blocked = this._hotkeyHold.IsToggledOff ? "hotkeys off"
				: this._prewarmAfterMinimizeAll ? "minimize all"
				: this._prewarmAfterFrontMinimize ? "front minimized"
				: this._prewarmRefreshRunning ? "refresh"
				: null;

			// A client in its grace period wanted ahead again: prewarmed again as it is (if it got minimized meanwhile, it is
			// restored like any other, below)
			bool resumed = false;
			foreach (PrewarmEpisode grace in this._prewarm.Grace)
			{
				IThumbnailView view = wanted.FirstOrDefault(v => v.Id == grace.Handle);
				if ((view != null) && (blocked == null) && !this._windowManager.IsWindowMinimized(view.Id) && (this.PrewarmBlockReason(view, active) == null))
				{
					this._prewarm.Resume(grace, "front=" + this._activeClient.Title, now);
					view.SetToMinimize(false);
					resumed = true;
				}
			}

			// Prewarmed clients no longer wanted ahead, or that may no longer be prewarmed: into the grace period. Not while
			// one is in front: a switch to it (alt-tab) is noticed by the next thumbnail refresh. Right after a resume, the
			// clients it replaces go into the grace period in any case, as the client prewarmed meanwhile always did
			this.ReleaseUnwantedPrewarm(wanted, resumed ? IntPtr.Zero : foreground, now);

			// Grace period over: minimized again (not while it is in front, see above, nor during a switch's foreground
			// handover, see PrewarmHandover)
			bool handover = this._prewarmHandover.InProgress(foreground, active, now);
			foreach (PrewarmEpisode grace in this._prewarm.Grace)
			{
				if ((now >= grace.GraceDue) && (foreground != grace.Handle) && !handover)
				{
					this.ReminimizePrewarm(grace, "grace over", now);
				}
			}

			// Prewarm, once the switch has settled with the new client in front (true: not settled yet, see PrewarmAfterHit)
			if (next == null)
			{
				return false;
			}
			if ((now < this._prewarmNotBefore) || this._isWaitingForMouseRelease
				|| (active == IntPtr.Zero) || (foreground != active) || this._windowManager.IsWindowMinimized(active))
			{
				return true;
			}

			// The nearest client ahead first
			for (int i = 0; i < wanted.Count; i++)
			{
				IThumbnailView view = wanted[i];
				if (this._prewarm.IsPrewarmed(view.Id))
				{
					continue;
				}

				// Another program's window (a browser) in a cycle group is left as it is, up or minimized: it is never
				// restored ahead nor kept from being minimized, so the prewarm never minimizes it again either
				if (this._otherProgramWindows.Contains(view.Id))
				{
					continue;
				}

				bool? priorityResult = this.NotePrewarmPriorityPrepared(view, active, blocked, now);
				if (priorityResult.HasValue)
				{
					if (!priorityResult.Value)
					{
						return false;
					}
					continue;
				}

				// A minimize the prewarm posted to it and not seen carried out yet counts as minimized: it is restored once that
				// minimize is done, not kept restored now and then minimized under the prewarm. A minimized client that is still its
				// thread's active window would take the foreground when restored (see PrewarmStealGuard): not restored ahead until a
				// switch to it has cleared that. A client armed as superseded with its switch's restore still to come
				// (PrewarmStealGuard.AwaitsRestore) is not restored a second time: no episode until that restore is seen, then kept. A
				// refused hand-back's minimize, sent, came ahead of this restore, which then brought the client up behind the client in
				// front, its episode ended (refused steal). A minimized client that restores to maximized is not restored ahead either:
				// restored maximized in the background it comes to the front (the lab, r310), so the player keeps the maximized window,
				// at the cost of no prewarm for it
				string skip = blocked ?? this.PrewarmBlockReason(view, active)
					?? (this._prewarmReminimizes.IsPending(view.Id, now) ? "reminimize pending" : null)
					?? (this._prewarmSteal.AwaitsRestore(view.Id) ? "restore to come" : null)
					?? ((this._windowManager.IsWindowMinimized(view.Id) && this._windowManager.IsActiveInOwnThread(view.Id)) ? "active in its thread" : null)
					?? ((this._windowManager.IsWindowMinimized(view.Id) && this._windowManager.RestoresToMaximized(view.Id)) ? "restores maximized" : null);
				if (skip != null)
				{
					if (this._prewarmSkipsLogged.Add(view.Id.ToString("X") + "|" + skip))
					{
						this.WritePrewarmLog(view.Title, "skip", skip, "front=" + this._activeClient.Title);
					}
					if (blocked != null)
					{
						// Nothing is prewarmed now: logged for the nearest client only
						return false;
					}
					continue;
				}

				// Still in its grace period here means it got minimized meanwhile (by the user or another program)
				PrewarmEpisode minimizedGrace = this._prewarm.Find(view.Id);
				if (minimizedGrace != null)
				{
					this._prewarm.End(minimizedGrace, false, "minimized", "reminimized=0", now);
				}

				bool minimized = this._windowManager.IsWindowMinimized(view.Id);

				// No room is made here: with one client ahead, ReleaseUnwantedPrewarm above and ReleasePrewarm keep the
				// prewarm within its caps (PrewarmCaps), which the L1 Gate checks at every UpdatePrewarm (PrewarmCapsSeam)
				string detail = "since_switch_ms=" + (int)(now - this._prewarmSwitchAt).TotalMilliseconds
					+ " settle_ms=" + this._prewarmSettleMs
					+ " front_was_minimized=" + (this._prewarmFrontWasMinimized ? "1" : "0")
					+ " first_frame_ms=" + PrewarmTiming.FirstFrameAllowanceMs(this._prewarmFrontWasMinimized)
					+ " front_stall_ms=" + this._prewarmFrontStallMs
					+ this.PrewarmAfterHitDetail(now, afterHit)
					+ this.PrewarmAheadDetail(1)
					+ " front=" + this._activeClient.Title;
				if (minimized)
				{
					// Lands directly under the client in front; KeepStackOrder keeps the most likely next client directly
					// under the client in front
					IntPtr under = active;
					this.HoldPrewarmTransitions(view.Id, view.Title, false, now);
					this._windowManager.ShowWindowNoActivate(view.Id);
					this._windowManager.PlaceBelowNoActivate(view.Id, under);
					this._prewarmSteal.ArmRestore(view.Id, now);
					this.SetPrewarmed(view, true, detail, now);
				}
				else
				{
					// Not minimized (yet): only kept from being minimized
					this.SetPrewarmed(view, false, detail, now);
				}
			}
			return false;
		}
		// For the prewarm lines: which client ahead this is (1: the next one, depth is 1)
		private string PrewarmAheadDetail(int ahead)
		{
			return " ahead=" + ahead + " depth=1";
		}

		// For the prewarm lines after a hit: the time from the hit's switch to this prewarm, whether the one-shot timer ran
		// this check (timer) or a regular check did (check), and how many checks the timer has run since the hit (1: only
		// the first, at the earliest prewarm). Nothing after any other switch
		private string PrewarmAfterHitDetail(DateTime now, bool afterHit)
		{
			int? sinceHit = this._prewarmAfterHit.SinceHitMs(now);
			return sinceHit.HasValue
				? " since_hit_ms=" + sinceHit.Value + " after_hit=" + (afterHit ? "timer" : "check") + " after_hit_tries=" + this._prewarmAfterHit.Tries
				: "";
		}

		// Why this client may not be prewarmed under the client in front; null if it may
		private string PrewarmBlockReason(IThumbnailView view, IntPtr front, bool allowPriority = false)
		{
			if (!allowPriority && this._configuration.IsPriorityClient(view.Title))
			{
				return "priority";
			}
			if (view.IsExcludedFromCycleGroup)
			{
				return "excluded";
			}
			if (view.IsPreventPreviews() || this._configuration.IsThumbnailDisabled(view.Title))
			{
				return "not previewed";
			}
			if (!this._windowManager.IsShownAndNotCloaked(view.Id))
			{
				return "hidden";
			}
			if (this._prewarmDeclined.Contains(view.Id))
			{
				return "declined";
			}
			// Only on the stack of the client in front: its restored rectangle has to overlap that client by the stack
			// rule (WindowManager.Overlaps: 16 px each way and 10% of the smaller window), so a client that overlaps it only
			// in part is restored too, and shows where it sticks out
			if (!this._windowManager.OverlapsWhenRestored(view.Id, front))
			{
				return "other stack";
			}
			return null;
		}

		// restored: the prewarm posted the restore; otherwise the client was not minimized and is only kept restored
		private void SetPrewarmed(IThumbnailView view, bool restored, string detail, DateTime now)
		{
			this._prewarm.Begin(view.Id, view.Title, restored, !this._windowManager.IsWindowMinimized(view.Id), detail, now);
			view.SetToMinimize(false);
		}

		// A prewarm restore posted and not seen carried out yet: looked at with IsWindowMinimized at every stack timer tick
		// (and the after-hit timer's check), and SeenUp called at once when it is up, so the first-frame allowance is
		// counted from when the restore actually happened rather than when the next regular check (PREWARM_CHECK_MS) runs
		// (lab: r020's lag of 132 ms, r022's ~31 ms). Up to RESTORE_BOUND_MS after the post: by then a busy client has
		// carried the restore out (see PrewarmReminimizes); a later one is seen by the regular check (CheckPrewarmedWindows)
		private void ObservePrewarmRestores()
		{
			// Nothing to look at: no copy of the ledger made at every tick
			if (this._prewarm.IsEmpty)
			{
				return;
			}

			DateTime now = this._clock.UtcNow;
			foreach (PrewarmEpisode episode in this._prewarm.All)
			{
				if ((episode.How != "restored") || episode.SeenRestored)
				{
					continue;
				}

				if ((now - episode.At).TotalMilliseconds >= PrewarmReminimizes.RESTORE_BOUND_MS)
				{
					continue;
				}

				if (!this._thumbnailViews.ContainsKey(episode.Handle))
				{
					continue;
				}

				if (!this._windowManager.IsWindowMinimized(episode.Handle))
				{
					episode.SeenUp(now);
				}
			}
		}

		// A prewarmed client closed, got minimized by someone else (Ctrl+click on its thumbnail, Windows, another program)
		// or its restore was never seen carried out: no longer prewarmed, and not prewarmed again until the next switch
		private void CheckPrewarmedWindows(DateTime now)
		{
			// The ones in their grace period too, for the transitions hold of their minimize (see PostPrewarmMinimize)
			foreach (PrewarmEpisode grace in this._prewarm.Grace)
			{
				if (!this._thumbnailViews.ContainsKey(grace.Handle))
				{
					this._prewarm.End(grace, false, "closed", "reminimized=0", now);
					continue;
				}

				if (!this._windowManager.IsWindowMinimized(grace.Handle))
				{
					grace.SeenUp(now);
				}
			}

			foreach (PrewarmEpisode prewarmed in this._prewarm.Prewarmed)
			{
				if (!this._thumbnailViews.TryGetValue(prewarmed.Handle, out IThumbnailView view))
				{
					this._prewarm.End(prewarmed, false, "closed", "reminimized=0", now);
					continue;
				}

				if (!this._windowManager.IsWindowMinimized(prewarmed.Handle))
				{
					prewarmed.SeenUp(now);
					continue;
				}

				if (prewarmed.SeenRestored)
				{
					this.DeclinePrewarm(prewarmed.Handle);
					this._prewarm.End(prewarmed, false, "minimized", "reminimized=0", now);
					continue;
				}

				// Minimized while the restore is still on its way is expected, for a while. After that the client may be
				// hung with the restore still queued: a minimize is queued behind it, so it doesn't come up untracked later
				if ((now - prewarmed.At).TotalMilliseconds >= ThumbnailManager.PREWARM_TRANSITION_TIMEOUT_MS)
				{
					this.DeclinePrewarm(prewarmed.Handle);
					bool posted = this.PostPrewarmMinimize(view, true, now, out bool wasMinimized, restorePostedAt: prewarmed.At);
					this._prewarm.End(prewarmed, false, "not restored", ThumbnailManager.ReminimizeDetail(posted, wasMinimized), now);
				}
			}
		}

		// Not prewarmed again until the next switch: only the last such client
		private void DeclinePrewarm(IntPtr handle)
		{
			this._prewarmDeclined.Clear();
			this._prewarmDeclined.Add(handle);
		}

		// The refresh-minimized hotkey, with the prewarm on or off: true for a client left minimized because it is still its
		// thread's active window (see PrewarmStealGuard), or because it restores to maximized: restored maximized in the
		// background it comes to the front (the lab, r310), so the player keeps the maximized window, at the cost of no refresh
		// for it; logged as a skip
		private bool PrewarmRefreshSkips(IThumbnailView view)
		{
			if (view.IsPreventPreviews())
			{
				return false;
			}

			string skip = this._windowManager.IsActiveInOwnThread(view.Id) ? "active in its thread"
				: (this._windowManager.RestoresToMaximized(view.Id) ? "restores maximized" : null);
			if (skip == null)
			{
				return false;
			}

			this.WritePrewarmLog(view.Title, "skip", skip, "refresh=1 front=" + this._activeClient.Title);
			return true;
		}

		// The thumbnail refresh after the refresh-minimized hotkey has minimized its clients again (lazy minimize): the
		// prewarm may go on, once settled
		private void EndPrewarmRefresh()
		{
			// Not while the lazy minimize waits (the refreshed clients are still up), with UseLazyMinimize on or off
			if (!this._prewarmRefreshRunning || this._prewarmLazyMinimizeDeferred)
			{
				return;
			}

			this._prewarmRefreshRunning = false;
			DateTime notBefore = this._clock.UtcNow.AddMilliseconds(PrewarmTiming.SETTLE_MS);
			if (notBefore > this._prewarmNotBefore)
			{
				this._prewarmNotBefore = notBefore;
				this._prewarmSettleMs = PrewarmTiming.SETTLE_MS;
			}
		}

		// No minimize / restore animation from the prewarm under any style: NoAnimationEve has the flag on every client
		// already; under the other styles the window gets it for this one restore or minimize (see ClientTransitions),
		// and it is put back once the window has changed state (UpdatePrewarmTransitionHolds, PrewarmTransitionHold). The
		// system-wide setting (NoAnimationGlobal) is not used here: a restore or minimize posted to a client is carried
		// out by the client's own thread, later than a temporary system-wide switch would last, and the per-window flag
		// leaves every other window alone.
		private void HoldPrewarmTransitions(IntPtr handle, string title, bool minimize, DateTime now, bool restorePending = false)
		{
			bool isMinimized = this._windowManager.IsWindowMinimized(handle);
			if (this._clientTransitions.HoldOff(handle, title))
			{
				PrewarmTransitionHold? current = this._prewarmTransitionHolds.TryGetValue(handle, out PrewarmTransitionHold hold) ? hold : (PrewarmTransitionHold?)null;
				this._prewarmTransitionHolds[handle] = PrewarmTransitionHold.Next(current, minimize, isMinimized, now, restorePending);
			}
		}

		private void UpdatePrewarmTransitionHolds()
		{
			if (this._prewarmTransitionHolds.Count == 0)
			{
				return;
			}

			DateTime now = this._clock.UtcNow;
			foreach (var entry in this._prewarmTransitionHolds.ToList())
			{
				PrewarmTransitionHold hold = entry.Value;
				bool done = !this._thumbnailViews.ContainsKey(entry.Key) || hold.Step(this._windowManager.IsWindowMinimized(entry.Key), now);
				if (done)
				{
					this._prewarmTransitionHolds.Remove(entry.Key);
					this._clientTransitions.EndHold(entry.Key);
				}
				else
				{
					this._prewarmTransitionHolds[entry.Key] = hold;
				}
			}
		}

		// One line per prewarm step; detail starts with prewarm_restored, the number of clients restored or kept restored
		// by the prewarm after this step (the prewarmed ones and the ones in their grace period)
		private void WritePrewarmLog(string client, string action, string reason, string detail)
		{
			int restored = this._prewarm.Restored;
			PrewarmLog.Value.Write(string.Join(",", this._clock.Now.ToString("HH:mm:ss.fff"), CsvLog.Quote(client), action, reason,
				CsvLog.Quote("prewarm_restored=" + restored + ((detail.Length > 0) ? " " + detail : ""))));
		}

	}
}
