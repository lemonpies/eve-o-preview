using System;
using EveOPreview.Configuration;
using EveOPreview.View;

namespace EveOPreview.Services
{
	sealed partial class ThumbnailManager
	{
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

            DateTime notBefore = PrewarmTiming.EarliestPrewarm(this._clock.UtcNow, true, null, this.PrewarmSettleMs);
            if (notBefore > this._prewarmNotBefore)
            {
                this._prewarmNotBefore = notBefore;
                this._prewarmFrontWasMinimized = true;
                this._prewarmFrontStallMs = 0;
                this._prewarmSettleMs = PrewarmTiming.SettleMs(true, this.PrewarmSettleMs);
            }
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
	}
}
