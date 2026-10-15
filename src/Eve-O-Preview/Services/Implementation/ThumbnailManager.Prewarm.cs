using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using MediatR;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Rectangle = System.Drawing.Rectangle;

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

        // Unminimize next in cycle (UnminimizeNextInCycle, with MinimizeInactiveClients), on the stack timer. A switch to a
        // minimized client pays EVE's first frame after the restore (about half a second, with the client's message queue
        // blocked), and the stack order (KeepStackOrder, UncoverAtKey) can't help a minimized client. So once a switch has
        // settled with the new client in front (PREWARM_AFTER_HIT_MS after a switch that landed on a client up and past its
        // first frame; after a switch that had to restore the new client, PrewarmTiming.FIRST_FRAME_MS for that client's
        // own first frame, then PrewarmTiming.SETTLE_MS), the client the cycle key will most likely switch to next (the first
        // cycle-key prediction of PredictNextClients) is restored without activation, directly under the client in front,
        // if it lands on that client's stack. With UnminimizeNextInCycleDepth above 1 the clients that key reaches after 2
        // and 3 presses too (PrewarmChain), one restore at a time (PrewarmStagger). They take the stall in the background;
        // at the key the client is only raised, as without minimizing. Minimize inactive clients and lazy minimize leave
        // them alone. A client no longer wanted ahead is minimized again after PREWARM_GRACE_MS, unless it is in front or wanted
        // again by then. Nothing while the hotkeys are toggled off, after Minimize all or a Ctrl+click on the client in
        // front (until the next switch) or while the refresh-minimized hotkey's clients are up. Window state and z-order
        // only (ShowWindowAsync, SetWindowPos, the compositor's transitions flag): no activation, no input, nothing inside
        // any client. Every step is logged to EVE-O-Preview-prewarm.csv.
        // The check runs every PREWARM_CHECK_MS; afterHit: run now by the one-shot timer after a hit (see
        // PrewarmAfterHitTick), the same check with the same gates
        private bool UpdatePrewarm(bool afterHit = false)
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
                this._prewarmStagger.Clear();
                this._prewarmFrontHandover.Clear();
                this.CancelPrewarmAfterHit();
                this._prewarmRestoreTimer.Stop();
                // A switch's restore superseded by a later switch is looked after with the setting off too (see
                // PrewarmStealGuard), and the input watched only while one is armed
                this.LookAfterSupersededRestores();
                this._mouseReleaseGate.WatchActivationInput = this._prewarmSteal.IsArmed || this._activationPending.IsPending;
                return false;
            }

            this.ObservePrewarmFrontRestore();

            // Every tick: the foreground handover of the last switch, the restore in flight (more than one client ahead
            // only), and a client restored ahead that took the foreground without a switch (handled here, then nothing
            // else this tick)
            DateTime now = this._clock.UtcNow;
            IntPtr foreground = this._windowManager.GetForegroundWindowHandle();
            IntPtr active = this._activeClient.Handle;
            this._prewarmFrontHandover.Seen(foreground);
            this._prewarmHandover.Observe(foreground, active, now);
            this._mouseReleaseGate.WatchActivationInput = true;
            this._prewarmSteal.Observe(foreground, h => this._windowManager.IsWindowMinimized(h), h => !this._thumbnailViews.ContainsKey(h), now);
            this.MinimizeSupersededUp(foreground, now);
            if (this._prewarmStagger.InFlight)
            {
                this._prewarmStagger.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), now);
            }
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

            // The clients wanted ahead: the most likely cycle key's chain, up to the depth (with depth 1: the one client the
            // cycle key will most likely switch to next)
            int depth = this.PrewarmDepth;
            List<IThumbnailView> wanted = this.PredictPrewarmChain(this._activeClient, depth);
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
            // More clients up than the depth allows (a client kept up at a switch, or clients released during a handover):
            // the oldest in their grace period minimized again now, not during a handover. Never with depth 1
            if (!handover)
            {
                this.EnforcePrewarmCaps(depth, now);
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

                bool? priorityResult = this.NotePrewarmPriorityPrepared(view, active, blocked, now);
                if (priorityResult.HasValue)
                {
                    if (!priorityResult.Value)
                    {
                        return false;
                    }
                    continue;
                }

                // A minimize the prewarm posted to it and not seen carried out yet counts as minimized: it is restored once
                // that minimize is done, not kept restored now and then minimized under the prewarm. A minimized client
                // that is still its thread's active window would take the foreground when restored (see
                // PrewarmStealGuard): not restored ahead until a switch to it has cleared that
                string skip = blocked ?? this.PrewarmBlockReason(view, active)
                    ?? (this._prewarmReminimizes.IsPending(view.Id, now) ? "reminimize pending" : null)
                    ?? ((this._windowManager.IsWindowMinimized(view.Id) && this._windowManager.IsActiveInOwnThread(view.Id)) ? "active in its thread" : null);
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
                if (!minimized && this._otherProgramWindows.Contains(view.Id))
                {
                    // Another program's window (a browser) that is up: EVE-O doesn't minimize it (see SwitchActiveClient),
                    // so there is nothing to keep it from, and it isn't minimized again later as a client kept up is
                    continue;
                }
                if (minimized && (depth > 1) && this._prewarmStagger.Blocks)
                {
                    // One restore in flight at a time, the nearer clients first: nothing further this check
                    this._prewarmStagger.Held(view.Id, now);
                    return false;
                }
                if (!this.MakeRoomForPrewarm(depth, handover, now))
                {
                    return false;
                }

                string detail = "since_switch_ms=" + (int)(now - this._prewarmSwitchAt).TotalMilliseconds
                    + " settle_ms=" + this._prewarmSettleMs
                    + " front_was_minimized=" + (this._prewarmFrontWasMinimized ? "1" : "0")
                    + " first_frame_ms=" + PrewarmTiming.FirstFrameAllowanceMs(this._prewarmFrontWasMinimized)
                    + " front_stall_ms=" + this._prewarmFrontStallMs
                    + this.PrewarmAfterHitDetail(now, afterHit)
                    + this.PrewarmAheadDetail(i + 1, depth)
                    + ((minimized && (depth > 1)) ? " stagger_ms=" + this._prewarmStagger.TakeHeldMs(view.Id, now) : "")
                    + " front=" + this._activeClient.Title;
                if (minimized)
                {
                    // Lands directly under the nearest client ahead of it that is up, or under the client in front;
                    // KeepStackOrder keeps the most likely next client directly under the client in front
                    IntPtr under = active;
                    for (int j = i - 1; j >= 0; j--)
                    {
                        if (this._prewarm.IsPrewarmed(wanted[j].Id) && !this._windowManager.IsWindowMinimized(wanted[j].Id))
                        {
                            under = wanted[j].Id;
                            break;
                        }
                    }
                    this.HoldPrewarmTransitions(view.Id, view.Title, false, now);
                    this._windowManager.ShowWindowNoActivate(view.Id);
                    this._windowManager.PlaceBelowNoActivate(view.Id, under);
                    this._prewarmSteal.ArmRestore(view.Id, now);
                    if (depth > 1)
                    {
                        this._prewarmStagger.Posted(view.Id, now);
                    }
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

        private int PrewarmSettleMs => this._configuration?.UnminimizeNextInCycleSettleMs ?? PrewarmTiming.SETTLE_MS;
        // For the prewarm lines: which client ahead this is (1: the next one), and the depth
        private string PrewarmAheadDetail(int ahead, int depth)
        {
            return " ahead=" + ahead + " depth=" + depth;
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
            PrewarmEpisode episode = this._prewarm.Begin(view.Id, view.Title, restored, !this._windowManager.IsWindowMinimized(view.Id), detail, now);
            view.SetToMinimize(false);
            if (restored && !episode.SeenRestored)
            {
                this.StartPrewarmRestoreTimer();
            }
        }

        private void StartPrewarmRestoreTimer()
        {
            if (!this._prewarmRestoreTimer.IsEnabled)
            {
                this._prewarmRestoreTimer.Start();
            }
        }

        // After a prewarm restore is posted: re-checks that client every 25 ms with IsWindowMinimized until it is seen up,
        // calling SeenUp at once so the first-frame allowance is counted from when the restore actually happened rather
        // than when the next regular check runs. Bounded by RESTORE_BOUND_MS or when the episode ends.
        private void PrewarmRestoreTimerTick()
        {
            DateTime now = this._clock.UtcNow;
            bool pending = false;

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
                else
                {
                    pending = true;
                }
            }

            if (this._prewarmStagger.InFlight)
            {
                this._prewarmStagger.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), now);
            }

            if (!pending)
            {
                this._prewarmRestoreTimer.Stop();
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

        // Not prewarmed again until the next switch. With depth 1 only the last such client, as before the depth existed
        private void DeclinePrewarm(IntPtr handle)
        {
            if (this.PrewarmDepth <= 1)
            {
                this._prewarmDeclined.Clear();
            }
            this._prewarmDeclined.Add(handle);
        }

        // The refresh-minimized hotkey, with the prewarm on or off: true for a client left minimized because it is still its
        // thread's active window (see PrewarmStealGuard); logged as a skip
        private bool PrewarmRefreshSkips(IThumbnailView view)
        {
            if (view.IsPreventPreviews() || !this._windowManager.IsActiveInOwnThread(view.Id))
            {
                return false;
            }

            this.WritePrewarmLog(view.Title, "skip", "active in its thread", "refresh=1 front=" + this._activeClient.Title);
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
            DateTime notBefore = this._clock.UtcNow.AddMilliseconds(this.PrewarmSettleMs);
            if (notBefore > this._prewarmNotBefore)
            {
                this._prewarmNotBefore = notBefore;
                this._prewarmSettleMs = this.PrewarmSettleMs;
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
