using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View;

namespace EveOPreview.Services
{
	sealed partial class ThumbnailManager
	{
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

        // A switch has happened (the active client is the new one): landed on a prewarmed client, or on one in its grace
        // period; the client left is kept restored if PrewarmKeepsLeftClient said so. The next prewarm waits for the switch
        // to settle: after a hit PREWARM_AFTER_HIT_MS (and the rest of the new client's first frame, if the prewarm's
        // restore of it was seen carried out less than that ago), after a switch that had to restore the new client its
        // first frame and PrewarmTiming.SETTLE_MS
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
            this._prewarmNotBefore = PrewarmTiming.EarliestPrewarm(now, sw.WasMinimized, frontFirstFrameDue, this.PrewarmSettleMs);
            this._prewarmSettleMs = PrewarmTiming.SettleMs(sw.WasMinimized, this.PrewarmSettleMs);
            this._prewarmFrontStallMs = sw.WasMinimized ? 0 : Math.Max(0, (int)(this._prewarmNotBefore - now).TotalMilliseconds - ThumbnailManager.PREWARM_AFTER_HIT_MS);
            // After a hit the prewarm may start sooner than the next regular check
            if (this._prewarmNotBefore < this._prewarmNextCheck)
            {
                this._prewarmNextCheck = this._prewarmNotBefore;
            }
            // A cycle key or client hotkey that landed on a client the prewarm had up: the next prewarm on the one-shot
            // timer, right at the earliest prewarm, since a regular check may have run meanwhile and put the next one up to
            // PREWARM_CHECK_MS later (see PrewarmAfterHit). Any other switch cancels it
            bool hit = this.PrewarmEnabled && ((sw.Via == "key") || ((sw.Via == "hotkey") && (this.PrewarmDepth >= 2))) && !sw.WasMinimized && !sw.LeftMinimized && ((landed != null) || this.IsPrewarmPriorityHit(left));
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
            this.ClearPrewarmPriorityPrepared();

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
	}
}
