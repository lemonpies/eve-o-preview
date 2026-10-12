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
        // own first frame, then PREWARM_SETTLE_MS), the client the cycle key will most likely switch to next (the first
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

        // Clients kept ahead at most (UnminimizeNextInCycleDepth, 1-3)
        private int PrewarmDepth => PrewarmPace.ClampDepth(this._configuration.UnminimizeNextInCycleDepth);

        // The clients to keep ahead of the given client, count at most: the one the cycle key will most likely switch to
        // next (the priority boost's "next"), then where that same key goes from there, and so on (see PrewarmChain)
        private List<IThumbnailView> PredictPrewarmChain((IntPtr Handle, string Title) front, int count)
        {
            var key = this.PredictNextClients(front).FirstOrDefault(p => p.Order != null);
            if (key.View == null)
            {
                return new List<IThumbnailView>();
            }

            this._thumbnailViews.TryGetValue(front.Handle, out IThumbnailView frontView);
            return PrewarmChain.Build(key.View, view => this.FindNextClient(key.Order, key.IsForwards, (view.Id, view.Title))?.Client.Value, frontView, count);
        }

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

        // After a hit: the one-shot timer set for the earliest prewarm (see PrewarmAfterHit)
        private void StartPrewarmAfterHitTimer()
        {
            this._prewarmAfterHitTimer.Stop();
            int waitMs = this._prewarmAfterHit.WaitMs(this._clock.UtcNow);
            if (waitMs > 0)
            {
                this._prewarmAfterHitTimer.Interval = TimeSpan.FromMilliseconds(waitMs);
                this._prewarmAfterHitTimer.Start();
            }
        }

        // No prewarm on the one-shot timer: a new key, the setting off, a profile switch, the client in front closed,
        // EVE-O closing. The regular checks go on
        private void CancelPrewarmAfterHit()
        {
            if (this._prewarmAfterHit.Armed || this._prewarmAfterHitTimer.IsEnabled)
            {
                this._prewarmAfterHit.Cancel();
                this._prewarmAfterHitTimer.Stop();
            }
        }

        // The one-shot timer after a hit: the regular check, run now (on the UI thread, as the stack timer's). Stopped at
        // the gates of a switch not settled yet: run again shortly (see PrewarmAfterHit)
        private void PrewarmAfterHitTick()
        {
            this._prewarmAfterHitTimer.Stop();
            switch (this._prewarmAfterHit.Fire(this._clock.UtcNow))
            {
                case PrewarmAfterHit.Tick.Early:
                    // The system timer fired before the due time: never earlier than that
                    this.StartPrewarmAfterHitTimer();
                    break;
                case PrewarmAfterHit.Tick.Due:
                    if (this.UpdatePrewarm(true) && this._prewarmAfterHit.NotSettled(this._clock.UtcNow).HasValue)
                    {
                        this.StartPrewarmAfterHitTimer();
                    }
                    break;
            }
        }

        // Why this client may not be prewarmed under the client in front; null if it may
        private string PrewarmBlockReason(IThumbnailView view, IntPtr front)
        {
            if (this._configuration.IsPriorityClient(view.Title))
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

        // The prewarmed clients not in wanted (the clients wanted ahead now: the chain up to the depth), or that may no
        // longer be prewarmed, go into their grace period. Not the one that has the foreground (skipForeground;
        // IntPtr.Zero: none skipped)
        private void ReleaseUnwantedPrewarm(List<IThumbnailView> wanted, IntPtr skipForeground, DateTime now)
        {
            IThumbnailView next = wanted.FirstOrDefault();
            foreach (PrewarmEpisode prewarmed in this._prewarm.Prewarmed)
            {
                if ((skipForeground != IntPtr.Zero) && (prewarmed.Handle == skipForeground))
                {
                    continue;
                }

                IThumbnailView view = wanted.FirstOrDefault(v => v.Id == prewarmed.Handle);
                string reason = (next == null) ? "no prediction"
                    : (view == null) ? "prediction moved"
                    : this._hotkeyHold.IsToggledOff ? "hotkeys off"
                    : this.PrewarmBlockReason(view, this._activeClient.Handle);
                if (reason != null)
                {
                    this.ReleasePrewarm(prewarmed, reason, next?.Title, now);
                }
            }
        }

        // A prewarmed client is not needed any more: minimized again once its grace period is over. With depth 1 only one
        // client is in its grace period at a time: one there already is minimized now. With more, at most depth of them:
        // the oldest over that is minimized now, or once a switch's foreground handover is over (EnforcePrewarmCaps)
        private void ReleasePrewarm(PrewarmEpisode episode, string reason, string nextTitle, DateTime now)
        {
            int depth = this.PrewarmDepth;
            int graceCap = PrewarmCaps.Grace(depth);
            while (this._prewarm.GraceCount >= graceCap)
            {
                if ((depth > 1) && this.PrewarmHandoverInProgress(now))
                {
                    break;
                }
                this.ReminimizePrewarm(this._prewarm.Grace[0], "replaced", now);
            }

            this._prewarm.Release(episode, reason, "grace_ms=" + ThumbnailManager.PREWARM_GRACE_MS + " next=" + (nextTitle ?? ""),
                now.AddMilliseconds(ThumbnailManager.PREWARM_GRACE_MS), now, (depth > 1) ? int.MaxValue : graceCap);
        }

        // Clients up because of the prewarm over what the depth allows (PrewarmCaps): the oldest in their grace period are
        // minimized again (replaced). Not called during a switch's foreground handover
        private void EnforcePrewarmCaps(int depth, DateTime now)
        {
            while ((this._prewarm.GraceCount > 0)
                && ((this._prewarm.GraceCount > PrewarmCaps.Grace(depth)) || (this._prewarm.Restored > PrewarmCaps.Total(depth))))
            {
                this.ReminimizePrewarm(this._prewarm.Grace[0], "replaced", now);
            }
        }

        // Room for one more client up because of the prewarm (PrewarmCaps): the oldest in their grace period are minimized
        // again to make it, but not during a switch's foreground handover. false: no room now
        private bool MakeRoomForPrewarm(int depth, bool handover, DateTime now)
        {
            while (this._prewarm.Restored + 1 > PrewarmCaps.Total(depth))
            {
                if ((this._prewarm.GraceCount == 0) || handover)
                {
                    return false;
                }
                this.ReminimizePrewarm(this._prewarm.Grace[0], "replaced", now);
            }
            return true;
        }

        private bool PrewarmHandoverInProgress(DateTime now)
        {
            return this._prewarmHandover.InProgress(this._windowManager.GetForegroundWindowHandle(), this._activeClient.Handle, now);
        }

        // Minimizes a client the prewarm restored or kept restored, and ends its episode (wasted, for this reason). true
        // if a minimize was posted
        private bool ReminimizePrewarm(PrewarmEpisode episode, string reason, DateTime now)
        {
            if (!this._thumbnailViews.TryGetValue(episode.Handle, out IThumbnailView view))
            {
                this._prewarm.End(episode, false, "closed", "reminimized=0", now);
                return false;
            }

            bool posted = this.PostPrewarmMinimize(view, !episode.SeenRestored, now, out bool wasMinimized, restorePostedAt: episode.At);
            this._prewarm.End(episode, false, reason, ThumbnailManager.ReminimizeDetail(posted, wasMinimized), now);
            return posted;
        }

        // Posts a minimize without activation to a client the prewarm restored or kept restored; not to the client in
        // front, and only while minimize inactive clients is on (never a priority client). restorePending: the prewarm's
        // restore of it has not been seen carried out; restorePostedAt: when that restore was posted (the episode's
        // prewarm). evenInForeground: also when it has the foreground (after Minimize all, see HandlePrewarmSteal). true if
        // posted
        private bool PostPrewarmMinimize(IThumbnailView view, bool restorePending, DateTime now, out bool wasMinimized, bool evenInForeground = false, DateTime? restorePostedAt = null)
        {
            wasMinimized = false;
            IntPtr handle = view.Id;
            if ((handle == this._activeClient.Handle) || (!evenInForeground && (handle == this._windowManager.GetForegroundWindowHandle()))
                || !this._configuration.MinimizeInactiveClients || this._configuration.IsPriorityClient(view.Title))
            {
                return false;
            }

            wasMinimized = this._windowManager.IsWindowMinimized(handle);
            this.HoldPrewarmTransitions(handle, view.Title, true, now, restorePending);
            // ShowWindowAsync(SW_SHOWMINNOACTIVE) only: the window's own transitions flag covers it (the style's, or the
            // hold above), and the system-wide animation setting is left alone
            this._windowManager.MinimizeWindowNoActivate(handle, AnimationStyle.NoAnimationEve);
            // Still minimized with the prewarm's restore to come: carried out after that restore (see PrewarmReminimizes)
            this._prewarmReminimizes.Posted(handle, now, wasMinimized && restorePending, restorePostedAt);
            return true;
        }

        private static string ReminimizeDetail(bool posted, bool wasMinimized)
        {
            return "reminimized=" + (posted ? "1" : "0") + (posted ? " was_minimized=" + (wasMinimized ? "1" : "0") : "");
        }

        // The setting went off: the prewarmed clients and the ones in their grace period are minimized again now (or only
        // forgotten, when minimize inactive clients went off)
        private void DropPrewarm(string reason, bool reminimize)
        {
            DateTime now = this._clock.UtcNow;
            foreach (PrewarmEpisode episode in this._prewarm.All)
            {
                if (reminimize)
                {
                    this.ReminimizePrewarm(episode, reason, now);
                }
                else
                {
                    this._prewarm.End(episode, false, reason, "reminimized=0", now);
                }
            }
        }

        // Is the client prewarmed, or in its grace period (minimize inactive clients and lazy minimize leave it alone)
        private bool IsKeptByPrewarm(IntPtr handle)
        {
            return this._prewarm.Find(handle) != null;
        }

        // At a switch, before the client being left is minimized: is it one of the clients wanted ahead of the new one (with
        // depth 1: the client the cycle key will most likely switch to from the new one), and may it be prewarmed? Then it
        // is kept restored instead of being minimized and restored again (a group of two clients, or back and forth; with a
        // larger depth, a group no larger than the depth + 1)
        private bool PrewarmKeepsLeftClient((IntPtr Handle, string Title) newClient)
        {
            if (!this.PrewarmEnabled)
            {
                return false;
            }

            // Not another program's window (a browser): it isn't minimized when left (see SwitchActiveClient), so there is
            // nothing to keep it from
            IntPtr left = this._activeClient.Handle;
            if ((left == IntPtr.Zero) || (left == newClient.Handle) || !this._thumbnailViews.TryGetValue(left, out IThumbnailView view)
                || this._hotkeyHold.IsToggledOff || this._prewarmRefreshRunning || this._windowManager.IsWindowMinimized(left)
                || this._prewarmReminimizes.IsPending(left, this._clock.UtcNow) || this._otherProgramWindows.Contains(left))
            {
                return false;
            }

            return this.PredictPrewarmChain(newClient, this.PrewarmDepth).Any(v => v.Id == left) && (this.PrewarmBlockReason(view, newClient.Handle) == null);
        }

        // EVE-O starts an activation of this client (a cycle key, its thumbnail or own hotkey, a handover), before anything
        // activates it: for the steal guard, which also arms the client of the activation before, if that one's restore is
        // still to come, or its activation (up at its switch: late activation, SW-10) (see PrewarmStealGuard). With the
        // prewarm off too; the input is then watched while it is armed
        private void NotePrewarmActivation(IntPtr handle, DateTime now)
        {
            this.RestoreBehindPendingMinimize(handle, "activation");

            IntPtr superseded = this._prewarmSteal.Activating(handle, this._windowManager.IsWindowMinimized(handle), this._windowManager.GetForegroundWindowHandle(),
                h => this._windowManager.IsWindowMinimized(h), now);
            if ((superseded == IntPtr.Zero) || !this._thumbnailViews.TryGetValue(superseded, out IThumbnailView view))
            {
                return;
            }

            this._mouseReleaseGate.WatchActivationInput = true;
            // Minimized: armed for its restore; up: for its activation (see PrewarmStealGuard.LateActivationPending)
            this.WritePrewarmLog(view.Title, "armed", this._windowManager.IsWindowMinimized(superseded) ? "superseded restore" : "superseded activation",
                "by=" + (this._thumbnailViews.TryGetValue(handle, out IThumbnailView by) ? by.Title : ""));
        }

        // A switch EVE-O starts (a cycle key, or a client's thumbnail or own hotkey): noted before anything restores the
        // new client, for TakePrewarmSwitchStart. With the prewarm off too, for the steal guard's superseded restores (see
        // PrewarmSwitchPending); TakePrewarmSwitchStart uses it only with the prewarm on
        private void NotePrewarmSwitchStart(IntPtr handle, string via)
        {
            if ((handle == IntPtr.Zero) || (handle == this._activeClient.Handle))
            {
                return;
            }

            this._prewarmSwitchStart = (handle, this._windowManager.IsWindowMinimized(handle), via, this._clock.UtcNow);
        }

        // The client of a switch EVE-O started (NotePrewarmSwitchStart) whose SwitchActiveClient hasn't run yet: the
        // thumbnail path activates on a pool thread first. IntPtr.Zero if none
        private IntPtr PrewarmSwitchPending(DateTime now)
        {
            var start = this._prewarmSwitchStart;
            return ((start.Handle != IntPtr.Zero) && ((now - start.At).TotalMilliseconds < ThumbnailManager.PREWARM_SWITCH_START_MS)) ? start.Handle : IntPtr.Zero;
        }

        // At a switch, before ActivateWindow: was the new client minimized when the switch began, and how did it start
        // (key, thumbnail, other). A switch EVE-O didn't start (a click in the window, alt-tab, Windows handing focus
        // over) is found only after Windows has brought the client up, so it counts as having restored it, unless the
        // prewarm kept it up or it is a priority client (never minimized by EVE-O). LeftMinimized: such a switch with the
        // client being left minimized, i.e. the user minimized the client in front and Windows handed focus to the next
        // window down
        private (bool WasMinimized, string Via, bool LeftMinimized) TakePrewarmSwitchStart(IntPtr handle, string title)
        {
            var start = this._prewarmSwitchStart;
            this._prewarmSwitchStart = (IntPtr.Zero, false, null, default(DateTime));
            if (!this.PrewarmActive)
            {
                return (false, "", false);
            }

            DateTime now = this._clock.UtcNow;
            if ((start.Handle == handle) && ((now - start.At).TotalMilliseconds < ThumbnailManager.PREWARM_SWITCH_START_MS))
            {
                return (start.WasMinimized, start.Via, false);
            }

            bool wasMinimized;
            if (this._windowManager.IsWindowMinimized(handle))
            {
                wasMinimized = true;
            }
            else
            {
                var view = this.GetClientByPointer(handle);
                bool pendingLazyMinimize = (view != null) && view.IsMinimizeIfRequired();
                if (pendingLazyMinimize || (this._activeClient.Handle == IntPtr.Zero) || this._otherProgramWindows.Contains(handle))
                {
                    wasMinimized = false;
                }
                else
                {
                    wasMinimized = !this.IsKeptByPrewarm(handle) && !this._configuration.IsPriorityClient(title);
                }
            }
            IntPtr left = this._activeClient.Handle;
            bool leftMinimized = (left != IntPtr.Zero) && (left != handle) && this._thumbnailViews.ContainsKey(left) && this._windowManager.IsWindowMinimized(left);
            return (wasMinimized, "other", leftMinimized);
        }

        // A minimize the prewarm posted to this client, not seen carried out yet
        private bool IsPrewarmReminimizePending(IntPtr handle)
        {
            return (this._prewarmReminimizes.Count > 0) && this._prewarmReminimizes.IsPending(handle, this._clock.UtcNow);
        }

        // A switch to a client with a minimize from the prewarm not seen carried out. A restore an ActivateWindow of this
        // switch posted (it found the window minimized) is queued after that minimize and covers it. Otherwise
        // ActivateWindow found it not minimized and posted no restore, and the minimize would then land on the client in
        // front: a restore is queued after it. Not when a restore was posted already: the minimize may have been carried
        // out and that restore too, and a second SW_RESTORE would take a maximized client out of maximized
        private void ResolvePendingReminimize(IntPtr handle, string title, bool restorePosted, string via)
        {
            this._prewarmReminimizes.Forget(handle);
            if (restorePosted)
            {
                return;
            }

            this._windowManager.RestoreWindowAsync(handle);
            this.WritePrewarmLog(title, "restore", "reminimize pending", "via=" + via);
        }

        private void ObservePrewarmReminimizes()
        {
            if (this._prewarmReminimizes.Count == 0)
            {
                return;
            }

            this._prewarmReminimizes.Observe(handle => !this._thumbnailViews.ContainsKey(handle), handle => this._windowManager.IsWindowMinimized(handle), this._clock.UtcNow);
        }

        // The client in front minimized and restored again without a switch: the next prewarm waits for its first frame
        // after that restore, as after a switch that restored it (see PrewarmFrontRestore). Every stack timer tick, so a
        // quick minimize and restore is seen too
        private void ObservePrewarmFrontRestore()
        {
            IntPtr active = this._activeClient.Handle;
            if ((active == IntPtr.Zero) || !this._thumbnailViews.ContainsKey(active) || !this._prewarmFrontRestore.Observe(this._windowManager.IsWindowMinimized(active)))
            {
                return;
            }

            DateTime notBefore = PrewarmTiming.EarliestPrewarm(this._clock.UtcNow, true);
            if (notBefore > this._prewarmNotBefore)
            {
                this._prewarmNotBefore = notBefore;
                this._prewarmFrontWasMinimized = true;
                this._prewarmFrontStallMs = 0;
                this._prewarmSettleMs = PrewarmTiming.SettleMs(true);
            }
        }

        // A switch has happened (the active client is the new one): landed on a prewarmed client, or on one in its grace
        // period; the client left is kept restored if PrewarmKeepsLeftClient said so. The next prewarm waits for the switch
        // to settle: after a hit PREWARM_AFTER_HIT_MS (and the rest of the new client's first frame, if the prewarm's
        // restore of it was seen carried out less than that ago), after a switch that had to restore the new client its
        // first frame and PREWARM_SETTLE_MS
        private void PrewarmAfterSwitch((IntPtr Handle, string Title) left, bool keepLeft, (bool WasMinimized, string Via, bool LeftMinimized) sw)
        {
            DateTime now = this._clock.UtcNow;
            this._prewarmFrontMinimize.Switched();
            this._prewarmFrontRestore.Switched();
            this._prewarmFrontHandover.Switched();
            this._prewarmHandover.Switched(now);
            this._prewarmSteal.Switched();
            this._prewarmStagger.Switched();

            PrewarmEpisode landed = this._prewarm.Find(this._activeClient.Handle);
            DateTime? frontFirstFrameDue = sw.WasMinimized ? null : landed?.FirstFrameDue;
            this._prewarmSwitchAt = now;
            this._prewarmFrontWasMinimized = sw.WasMinimized;
            this._prewarmNotBefore = PrewarmTiming.EarliestPrewarm(now, sw.WasMinimized, frontFirstFrameDue);
            this._prewarmSettleMs = PrewarmTiming.SettleMs(sw.WasMinimized);
            this._prewarmFrontStallMs = sw.WasMinimized ? 0
                : Math.Max(0, (int)(this._prewarmNotBefore - now).TotalMilliseconds - ThumbnailManager.PREWARM_AFTER_HIT_MS);
            // After a hit the prewarm may start sooner than the next regular check
            if (this._prewarmNotBefore < this._prewarmNextCheck)
            {
                this._prewarmNextCheck = this._prewarmNotBefore;
            }
            // A cycle key that landed on a client the prewarm had up: the next prewarm on the one-shot timer, right at the
            // earliest prewarm, since a regular check may have run meanwhile and put the next one up to PREWARM_CHECK_MS
            // later (see PrewarmAfterHit). Any other switch cancels it
            bool hit = this.PrewarmEnabled && (sw.Via == "key") && !sw.WasMinimized && !sw.LeftMinimized && (landed != null);
            if (this._prewarmAfterHit.Switched(hit, now, this._prewarmNotBefore).HasValue)
            {
                this.StartPrewarmAfterHitTimer();
            }
            else
            {
                this._prewarmAfterHitTimer.Stop();
            }
            this._prewarmAfterMinimizeAll = false;
            this._prewarmAfterFrontMinimize = false;
            this._prewarmDeclined.Clear();
            this._prewarmSkipsLogged.Clear();

            if (landed != null)
            {
                if (sw.LeftMinimized)
                {
                    // Not picked: the user minimized the client in front, and Windows gave focus to the window below
                    this._prewarm.End(landed, false, "front minimized", "via=" + sw.Via, now);
                }
                else
                {
                    // restored_seen: the prewarm's restore had been carried out before the switch (0: the key came first)
                    bool seenRestored = landed.SeenRestored || !sw.WasMinimized;
                    this._prewarm.End(landed, true, this._prewarm.IsGrace(landed) ? "grace" : "prewarmed",
                        "via=" + sw.Via + " restored_seen=" + (seenRestored ? "1" : "0"), now);
                }
            }

            if (keepLeft && this._thumbnailViews.TryGetValue(left.Handle, out IThumbnailView view))
            {
                // The prewarmed clients no longer wanted ahead go into their grace period now (with depth 1: the one
                // prewarmed, which the client left replaces)
                int depth = this.PrewarmDepth;
                List<IThumbnailView> wanted = this.PredictPrewarmChain(this._activeClient, depth);
                this.ReleaseUnwantedPrewarm(wanted, IntPtr.Zero, now);
                int ahead = wanted.FindIndex(v => v.Id == left.Handle) + 1;
                this.SetPrewarmed(view, false, "since_switch_ms=0 left=1" + this.PrewarmAheadDetail(ahead, depth) + " front=" + this._activeClient.Title, now);
            }
        }

        // Minimize all: nothing is prewarmed until the next switch. The prewarm's clients (still in the ledger, see
        // PrewarmAfterMinimizeAll) are minimized first; their handles
        private List<IntPtr> PrewarmBeforeMinimizeAll()
        {
            this._prewarmAfterMinimizeAll = true;

            // A transitions hold waiting for a restore now waits for the minimize (after the restore, if that is still to
            // come)
            DateTime now = this._clock.UtcNow;
            foreach (IntPtr handle in this._prewarmTransitionHolds.Keys.ToList())
            {
                this._prewarmTransitionHolds[handle] = PrewarmTransitionHold.Next(this._prewarmTransitionHolds[handle], true, this._windowManager.IsWindowMinimized(handle), now);
            }

            return this._prewarm.All
                .Where(e => this._thumbnailViews.ContainsKey(e.Handle))
                .Select(e => e.Handle)
                .ToList();
        }

        // After Minimize all's own minimizes: a restore posted by the prewarm and not carried out yet is carried out after
        // them (a no-op on a window still minimized), and the client would come up again untracked. A minimize queued
        // behind it covers that; the prewarm's episodes end here
        private void PrewarmAfterMinimizeAll()
        {
            DateTime now = this._clock.UtcNow;
            // Until the next switch, the foreground on one of the prewarm's clients is not a switch (see PrewarmStealGuard)
            if (this.PrewarmActive)
            {
                this._prewarmSteal.ArmMinimizeAll(this._prewarm.All.Select(e => e.Handle).Concat(this._prewarmReminimizes.Pending(now)), now);
            }
            foreach (PrewarmEpisode episode in this._prewarm.All)
            {
                this.ReminimizePrewarm(episode, "minimize all", now);
            }
        }

        // Ctrl+click on the thumbnail of the client in front: the prewarm's clients are minimized again first, so Windows
        // doesn't hand focus to one of them, and nothing is prewarmed until the next switch. The handles for the caller
        // to wait on: every minimize of the prewarm not seen carried out, so the ones just posted, the ones posted
        // shortly before (grace over, replaced) and those an earlier Ctrl+click is still waiting on (a double click,
        // which finds the ledger empty)
        private List<IntPtr> PrewarmBeforeFrontMinimize(IntPtr handle)
        {
            if ((this._prewarm.IsEmpty && (this._prewarmReminimizes.Count == 0))
                || ((handle != this._activeClient.Handle) && (handle != this._windowManager.GetForegroundWindowHandle())))
            {
                return new List<IntPtr>();
            }

            DateTime now = this._clock.UtcNow;
            bool hadEpisodes = !this._prewarm.IsEmpty;
            foreach (PrewarmEpisode episode in this._prewarm.All)
            {
                this.ReminimizePrewarm(episode, "front minimized", now);
            }

            List<IntPtr> waitFor = this._prewarmReminimizes.Pending(now).Where(h => h != handle).ToList();
            if (hadEpisodes || (waitFor.Count > 0))
            {
                // Also while waiting: a client prewarmed meanwhile would be the one Windows hands focus to
                this._prewarmAfterFrontMinimize = true;
            }
            return waitFor;
        }

        // Until these clients are minimized (or gone), PREWARM_FRONT_MINIMIZE_WAIT_MS at most; a client in its first-frame
        // stall carries out a minimize only once that is over. One still minimized with the prewarm's restore to come
        // (see PrewarmReminimizes) doesn't hold it up: Windows doesn't hand focus to a minimized window, and that restore
        // doesn't activate
        private async Task WaitUntilMinimized(List<IntPtr> handles)
        {
            DateTime until = this._clock.UtcNow.AddMilliseconds(ThumbnailManager.PREWARM_FRONT_MINIMIZE_WAIT_MS);
            while (handles.Any(h => this._thumbnailViews.ContainsKey(h) && !this._windowManager.IsWindowMinimized(h)) && (this._clock.UtcNow < until))
            {
                await this._clock.Delay(ThumbnailManager.PREWARM_FRONT_MINIMIZE_POLL_MS);
            }
        }

        // Minimize all: the clients with a restore of the prewarm to come (minimized, the restore not seen carried out),
        // with when it was posted: the prewarmed client or the one in its grace period, and those whose minimize from the
        // prewarm waits for such a restore (PrewarmReminimizes). None unless the prewarm is on or still has something to
        // finish. Minimize all waits only for the ones whose restore may still be queued (PrewarmMinimizeAllWait); a
        // minimize from the prewarm that can't be pending any more (lab, r016: a restore and the minimize queued behind it
        // at an earlier Minimize all, carried out between two looks, and then kept pending for 15 s) is dropped before
        // (PrewarmReminimizes.Observe)
        private List<(IntPtr Handle, DateTime RestorePostedAt)> PrewarmRestoresToCome()
        {
            var clients = new List<(IntPtr Handle, DateTime RestorePostedAt)>();
            if (!this.PrewarmActive)
            {
                return clients;
            }

            DateTime now = this._clock.UtcNow;
            foreach (PrewarmEpisode episode in this._prewarm.All)
            {
                if ((episode.How == "restored") && !episode.SeenRestored && this._thumbnailViews.ContainsKey(episode.Handle)
                    && this._windowManager.IsWindowMinimized(episode.Handle))
                {
                    clients.Add((episode.Handle, episode.At));
                }
            }
            foreach (var pending in this._prewarmReminimizes.PendingRestoreFirst(now))
            {
                if (!clients.Any(c => c.Handle == pending.Handle) && this._thumbnailViews.ContainsKey(pending.Handle)
                    && this._windowManager.IsWindowMinimized(pending.Handle))
                {
                    clients.Add(pending);
                }
            }
            return clients;
        }

        // Minimize all while a restore of the prewarm may still be queued (a busy client carries it out up to a few hundred
        // ms after it was posted, then its first frame blocks it): Minimize all's own minimize is a no-op on the window
        // still minimized, the restore lands later, and the minimize queued behind it only after the first frame.
        // Minimizing the client in front meanwhile hands the focus to that client, the one still up, and EVE-O then
        // followed it as a switch (lab, r015 and local-021: 8 of 44 cases). So: the prewarm's clients that are up are
        // minimized now, the others get their minimize queued behind the restore (PrewarmAfterMinimizeAll), and every
        // other client waits while one of those has been seen up and not minimized again yet, or has not been seen up
        // with its restore maybe still queued (see PrewarmMinimizeAllWait: RESTORE_BOUND_MS after the restore's post;
        // PrewarmMinimizeAllWait.MAX_MS at most). What the user does meanwhile wins, as for the Ctrl+click
        // (PrewarmFrontMinimize): after a switch or an activation EVE-O started, the rest is not minimized. Nothing is
        // prewarmed until the next switch; a foreground on one of these clients meanwhile or later is not a switch
        // (PrewarmStealGuard)
        private async void MinimizeAllAfterPrewarmRestores(List<IntPtr> prewarmed, List<(IntPtr Handle, DateTime RestorePostedAt)> restoresToCome)
        {
            List<IntPtr> toCome = restoresToCome.Select(c => c.Handle).ToList();
            var budget = new MinimizeBudget();
            foreach (IntPtr handle in prewarmed.Where(h => !toCome.Contains(h)))
            {
                this.MinimizeWaiting(handle, false, "minimize_all", budget);
            }
            this.PrewarmAfterMinimizeAll();

            var press = this._prewarmFrontMinimize.Note(false);
            DateTime pressAt = this._clock.UtcNow;
            var wait = new PrewarmMinimizeAllWait(restoresToCome, pressAt);
            await this.WaitUntilRestoredAndMinimized(wait);
            DateTime now = this._clock.UtcNow;
            int waitedMs = (int)(now - pressAt).TotalMilliseconds;

            string undone = this._prewarmFrontMinimize.Undone(press, false);
            if (undone != null)
            {
                this.WritePrewarmLog(this._activeClient.Title, "skip", "minimize all undone", "by=" + undone + " waited_ms=" + waitedMs);
                return;
            }

            foreach (IntPtr handle in toCome)
            {
                if (this._thumbnailViews.TryGetValue(handle, out IThumbnailView view))
                {
                    var result = wait.Result(handle);
                    this.WritePrewarmLog(view.Title, "waited", "minimize all", "waited_ms=" + waitedMs
                        + " done=" + ((result.Outcome == PrewarmMinimizeAllWait.Outcome.Done) ? "1" : "0")
                        + " end=" + PrewarmMinimizeAllWait.Name(result.Outcome)
                        + " seen_up=" + (result.SeenUp ? "1" : "0")
                        + " restore_posted_ms=" + result.RestorePostedMs
                        + " bound_ms=" + PrewarmReminimizes.RESTORE_BOUND_MS);
                }
            }

            // The rest as before; the prewarm's clients have their minimize already (one still to come is queued). A client
            // minimized already is skipped, as heavy's Minimize all does (PR #26): MinimizeWindow waits for each client to
            // take the minimize (SendMessage, or SetWindowPlacement), and for busy clients minimized already that held the
            // client in front back by about 550 ms in the lab (3-12 ms with the skip, r022). Before a client that is up is
            // minimized (it may hand the focus on), one more look: one of the prewarm's clients up now (its restore carried
            // out only after the wait, a client slower than the bound) waits for its minimize, queued behind that restore,
            // as above, until PrewarmMinimizeAllWait.MAX_MS after the press at most
            // The client in front first, as in MinimizeAllClients
            IntPtr front = this._windowManager.GetForegroundWindowHandle();
            foreach (var x in this._thumbnailViews.Reverse().OrderBy(v => (v.Key == front) ? 0 : 1).ToList())
            {
                // Another program's window (a browser) is left as it is, as in MinimizeAllClients
                if (prewarmed.Contains(x.Key) || toCome.Contains(x.Key) || this._otherProgramWindows.Contains(x.Key) || this._windowManager.IsWindowMinimized(x.Key))
                {
                    continue;
                }
                if (!await this.WaitForPrewarmClientsUpLate(restoresToCome, pressAt, press))
                {
                    return;
                }
                // Minimized during that wait: skipped too
                if (this._windowManager.IsWindowMinimized(x.Key))
                {
                    continue;
                }
                this.MinimizeWaiting(x.Value.Id, false, "minimize_all", budget, x.Key == front);
            }
        }

        // Minimize all, before a client that is up is minimized: the clients with the prewarm's restore to come that are up
        // now wait until they are minimized again (PrewarmMinimizeAllWait.MAX_MS after the press at most), logged as waited,
        // minimize all late. false if the user switched or EVE-O started an activation meanwhile: then the rest is not
        // minimized (skip, minimize all undone)
        private async Task<bool> WaitForPrewarmClientsUpLate(List<(IntPtr Handle, DateTime RestorePostedAt)> restoresToCome, DateTime pressAt, (int Switches, int Activations, bool WasForeground) press)
        {
            var up = restoresToCome.Where(c => this._thumbnailViews.ContainsKey(c.Handle) && !this._windowManager.IsWindowMinimized(c.Handle)).ToList();
            if (up.Count == 0)
            {
                return true;
            }

            DateTime from = this._clock.UtcNow;
            var wait = new PrewarmMinimizeAllWait(up, pressAt);
            await this.WaitUntilRestoredAndMinimized(wait);
            DateTime now = this._clock.UtcNow;
            string undone = this._prewarmFrontMinimize.Undone(press, false);
            if (undone != null)
            {
                this.WritePrewarmLog(this._activeClient.Title, "skip", "minimize all undone", "by=" + undone + " waited_ms=" + (int)(now - pressAt).TotalMilliseconds);
                return false;
            }

            foreach (var client in up)
            {
                if (this._thumbnailViews.TryGetValue(client.Handle, out IThumbnailView view))
                {
                    var result = wait.Result(client.Handle);
                    this.WritePrewarmLog(view.Title, "waited", "minimize all late", "waited_ms=" + (int)(now - from).TotalMilliseconds
                        + " done=" + ((result.Outcome == PrewarmMinimizeAllWait.Outcome.Done) ? "1" : "0")
                        + " end=" + PrewarmMinimizeAllWait.Name(result.Outcome)
                        + " since_press_ms=" + (int)(now - pressAt).TotalMilliseconds
                        + " restore_posted_ms=" + result.RestorePostedMs);
                }
            }
            return true;
        }

        // Looks at the clients every PrewarmMinimizeAllWait.POLL_MS until the wait is over (see PrewarmMinimizeAllWait)
        private async Task WaitUntilRestoredAndMinimized(PrewarmMinimizeAllWait wait)
        {
            while (wait.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), this._clock.UtcNow))
            {
                await this._clock.Delay(PrewarmMinimizeAllWait.POLL_MS);
            }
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

        // Is the foreground on this client a steal and not a switch (see PrewarmStealGuard)? Then it is handled here, and the
        // caller doesn't treat it as a switch: true. Every stack timer tick (UpdatePrewarm) and thumbnail refresh; only while
        // the guard is armed (the prewarm restored a client, Minimize all with the prewarm's clients, or a switch's restore
        // superseded by a later switch)
        private bool PrewarmForegroundStolen(IntPtr foreground)
        {
#if LINUX
            return false;
#else
            if (!this._prewarmSteal.IsArmed)
            {
                return false;
            }

            DateTime now = this._clock.UtcNow;
            var input = this._mouseReleaseGate.ActivationInput;
            PrewarmStealGuard.Judgement judgement = this._prewarmSteal.Judge(foreground, this._activeClient.Handle, input.LastDown, now, input.LastPress, this.PrewarmSwitchPending(now));
            switch (judgement.Verdict)
            {
                case PrewarmStealGuard.Verdict.Held:
                    return true;
                case PrewarmStealGuard.Verdict.Steal:
                    return this.HandlePrewarmSteal(foreground, judgement, now);
                case PrewarmStealGuard.Verdict.HandBackNotTaken:
                    this._prewarmSteal.Disarm(foreground);
                    if (this._thumbnailViews.TryGetValue(foreground, out IThumbnailView view))
                    {
                        this.WritePrewarmLog(view.Title, "stolen", "hand-back not taken", ThumbnailManager.StolenDetail(judgement, now) + " front=" + this._activeClient.Title);
                        this.AcceptPrewarmSteal(foreground, view.Title);
                    }
                    return true;
                default:
                    return false;
            }
#endif
        }

        // With the prewarm off, the steal guard's look at each stack timer tick, only while it has something to look after
        // (a switch's restore superseded by a later switch, see PrewarmStealGuard): as UpdatePrewarm's with it on
        private void LookAfterSupersededRestores()
        {
            if (!this._prewarmSteal.IsWatching)
            {
                return;
            }

            DateTime now = this._clock.UtcNow;
            IntPtr foreground = this._windowManager.GetForegroundWindowHandle();
            this._prewarmSteal.Observe(foreground, h => this._windowManager.IsWindowMinimized(h), h => !this._thumbnailViews.ContainsKey(h), now);
            this.MinimizeSupersededUp(foreground, now);
            this.PrewarmForegroundStolen(foreground);
        }

        // The clients whose minimize waited for their superseded restore (PrewarmStealGuard.MinimizeWhenUp), up now and not
        // in the foreground: minimized as the client left by a switch is, by the lazy minimize, or else at once (without
        // activation, as the lazy minimize does)
        private void MinimizeSupersededUp(IntPtr foreground, DateTime now)
        {
            foreach (IntPtr handle in this._prewarmSteal.TakeMinimizeDue(foreground, this._activeClient.Handle, h => this._windowManager.IsWindowMinimized(h), h => !this._thumbnailViews.ContainsKey(h), now))
            {
                if (!this._configuration.MinimizeInactiveClients || this.IsKeptByPrewarm(handle) || !this._thumbnailViews.TryGetValue(handle, out IThumbnailView view)
                    || this._configuration.IsPriorityClient(view.Title) || this.IsOtherProgramWindow(view))
                {
                    continue;
                }

                if (this._configuration.UseLazyMinimize)
                {
                    view.SetToMinimize(true);
                }
                else
                {
                    bool wasMinimized = this._windowManager.IsWindowMinimized(handle);
                    this._windowManager.MinimizeWindowNoActivate(handle, this._configuration.EffectiveWindowsAnimationStyle);
                    this._postedMinimizes.Sent(handle, this._clock.UtcNow, wasMinimized);
                }
            }
        }

#if !LINUX
        // A steal, just seen:
        // - after Minimize all (until the next switch): not a switch, so the client is neither restored nor kept up; its
        //   minimize from the prewarm is queued already, or one is posted now
        // - otherwise, from the client in front while it is up (the foreground was on it, or on none, before): the
        //   foreground goes back to it through the switch's own activation (ActivateWindow), and the stolen client back
        //   under it, still restored ahead. Windows may refuse that (foreground lock, LastForegroundRefused): then EVE-O
        //   follows Windows (AcceptPrewarmSteal), so the keys go on from the window that has the keyboard, but the client
        //   that was in front is not minimized
        // - the same with an activation EVE-O started for another client (judgement.ActivatedFor: another group's key, a
        //   thumbnail, a client's own hotkey; while that client is still in front or being switched to): back to that
        //   client while it is up, whichever client had the foreground before
        // - a switch's restore superseded by a later switch (Kind.Superseded, the prewarm on or off): as the two above, the
        //   later switch's client being the one EVE-O activated; the stolen client is minimized once up, with Minimize
        //   inactive clients (MinimizeSupersededUp)
        // - anything else (the client in front minimized, or the foreground on another application before; see
        //   PrewarmStealGuard.HandBackTo): not handled here; as a switch EVE-O didn't start, as before
        // After a hand-back the stolen client goes back under the window on top of its own stack (see PlaceStolenBack)
        private bool HandlePrewarmSteal(IntPtr stolen, PrewarmStealGuard.Judgement judgement, DateTime now)
        {
            if (!this._thumbnailViews.TryGetValue(stolen, out IThumbnailView view))
            {
                this._prewarmSteal.Disarm(stolen);
                return false;
            }

            if ((judgement.Kind == PrewarmStealGuard.Kind.MinimizeAll) || ((judgement.Kind == PrewarmStealGuard.Kind.Restore) && this._prewarmAfterMinimizeAll))
            {
                bool posted = false;
                if (!this._windowManager.IsWindowMinimized(stolen) && !this._prewarmReminimizes.IsPending(stolen, now))
                {
                    posted = this.PostPrewarmMinimize(view, false, now, out bool _, true);
                }
                this.WritePrewarmLog(view.Title, "stolen", "minimize all", ThumbnailManager.StolenDetail(judgement, now) + " reminimized=" + (posted ? "1" : "0"));
                return true;
            }

            IntPtr front = PrewarmStealGuard.HandBackTo(judgement, stolen, this._activeClient.Handle, h => this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h));
            if ((front == IntPtr.Zero) || !this._thumbnailViews.TryGetValue(front, out IThumbnailView frontView))
            {
                this._prewarmSteal.Disarm(stolen);
                return false;
            }

            this._windowManager.LastForegroundRefused = false;
            this._windowManager.ActivateWindow(front, this._configuration.EffectiveWindowsAnimationStyle, true);
            bool refused = this._windowManager.LastForegroundRefused;
            this._prewarmSteal.HandedBack(stolen, !refused);
            if (!refused)
            {
                string placed = this.PlaceStolenBack(stolen, front);
                this.WritePrewarmLog(view.Title, "stolen", (judgement.Kind != PrewarmStealGuard.Kind.Superseded) ? "handed back" : judgement.WasUp ? "superseded activation" : "superseded restore",
                    ThumbnailManager.StolenDetail(judgement, now) + " foreground_refused=0 placed=" + placed + " front=" + frontView.Title);
                return true;
            }

            this.WritePrewarmLog(view.Title, "stolen", "not handed back", ThumbnailManager.StolenDetail(judgement, now) + " foreground_refused=1 front=" + frontView.Title);
            this.AcceptPrewarmSteal(stolen, view.Title);
            return true;
        }

        // After a hand-back: the stolen client back under the window on top of its own stack, as KeepStackOrder anchors.
        // Returned for the log:
        // - front: the window handed back to is on its stack (the client in front, as before): under that window
        // - stack: that window is on another stack (another group's client on another monitor), and the stolen client is
        //   on top of its own: under the client window next down under it, the one it covers since the steal (placed
        //   under the window handed back to, it would stay above every window of its own monitor)
        // - none: left where it is (under a window already; or the window next down under it is another application's, or
        //   one of the prewarm's clients, which would then be on top instead)
        private string PlaceStolenBack(IntPtr stolen, IntPtr front)
        {
            if (this._windowManager.Overlaps(stolen, front))
            {
                this._windowManager.PlaceBelowNoActivate(stolen, front);
                return "front";
            }

            if (this._windowManager.GetWindowsAbove(stolen).Length > 0)
            {
                return "none";
            }
            IntPtr top = this._windowManager.GetFirstVisibleWindowBelow(stolen);
            if ((top == IntPtr.Zero) || !this._thumbnailViews.ContainsKey(top) || this.IsKeptByPrewarm(top) || this._prewarmReminimizes.IsPending(top, this._clock.UtcNow))
            {
                return "none";
            }
            this._windowManager.PlaceBelowNoActivate(stolen, top);
            return "stack";
        }

        // Windows keeps the foreground on the stolen client: a switch to it (kept, via=stolen), with the client that was in
        // front left up (not minimized)
        private void AcceptPrewarmSteal(IntPtr stolen, string title)
        {
            this._prewarmSwitchStart = (stolen, true, "stolen", this._clock.UtcNow);
            this.SwitchActiveClient(stolen, title, false, true);
        }

        private static string StolenDetail(PrewarmStealGuard.Judgement judgement, DateTime now)
        {
            return "armed=" + ((judgement.Kind == PrewarmStealGuard.Kind.Restore) ? "restore" : (judgement.Kind == PrewarmStealGuard.Kind.Superseded) ? "superseded" : "minimize_all")
                + " since_armed_ms=" + (int)(now - judgement.ArmedAt).TotalMilliseconds
                + " since_restored_ms=" + (judgement.RestoredSeenAt.HasValue ? ((int)(now - judgement.RestoredSeenAt.Value).TotalMilliseconds).ToString() : "-1")
                + " before=" + ((judgement.Before == IntPtr.Zero) ? "none" : "0x" + judgement.Before.ToString("X"));
        }
#endif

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
            DateTime notBefore = this._clock.UtcNow.AddMilliseconds(ThumbnailManager.PREWARM_SETTLE_MS);
            if (notBefore > this._prewarmNotBefore)
            {
                this._prewarmNotBefore = notBefore;
                this._prewarmSettleMs = ThumbnailManager.PREWARM_SETTLE_MS;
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
