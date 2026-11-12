using System;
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

			DateTime notBefore = PrewarmTiming.EarliestPrewarm(this._clock.UtcNow, true);
			if (notBefore > this._prewarmNotBefore)
			{
				this._prewarmNotBefore = notBefore;
				this._prewarmFrontWasMinimized = true;
				this._prewarmFrontStallMs = 0;
				this._prewarmSettleMs = PrewarmTiming.SettleMs(true);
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
			if (!this._prewarmSteal.IsJudging)
			{
				return false;
			}

			DateTime now = this._clock.UtcNow;
			var input = this._mouseReleaseGate.ActivationInput;
			// Before the judgement, which ends the arming of a client EVE-O has in front already: the keyed client landing after a click
			// the key won over (see MinimizeClickedWhenUp)
			bool keyWonInFront = (foreground == this._activeClient.Handle) && this._prewarmSteal.IsArmedFor(foreground) && this.ClickedBackBeforeKeyedClient(foreground, now);
			PrewarmStealGuard.Judgement judgement = this._prewarmSteal.Judge(foreground, this._activeClient.Handle, input.LastDown, now, input.LastPress, this.PrewarmSwitchPending(now));
			if (keyWonInFront)
			{
				this.MinimizeClickedWhenUp(judgement.Before, foreground, now);
				this.WritePrewarmLog(this._activeClient.Title, "judged", "click back; key wins", ThumbnailManager.StolenDetail(judgement, now) + " in_front=1 front=" + this._activeClient.Title);
			}
			switch (judgement.Verdict)
			{
				case PrewarmStealGuard.Verdict.Held:
					return true;
				case PrewarmStealGuard.Verdict.Switch:
					// One row per arming: the judgement ended it. Why the foreground on it counts as a switch, which EVE-O follows
					if (this._thumbnailViews.TryGetValue(foreground, out IThumbnailView switchedTo))
					{
						this.WritePrewarmLog(switchedTo.Title, "judged", judgement.SwitchWhy, ThumbnailManager.StolenDetail(judgement, now)
							+ " last_input_ms=" + ThumbnailManager.MsSince(input.LastDown, now) + " last_press_ms=" + ThumbnailManager.MsSince(input.LastPress, now)
							+ " front=" + this._activeClient.Title);
					}
					return false;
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
			this.WriteStealGuardRows();
			this.MinimizeSupersededUp(foreground, now);
			this.PrewarmForegroundStolen(foreground);
		}

		// After each look of the steal guard, before MinimizeSupersededUp: what it noted for the log since the last one. A client armed for
		// a restore a foreground on another client overtook (armed,overtaken), and a client listed to be minimized once up
		// (deferred minimize,registered; via named only where EVE-O passes it). Each once
		private void WriteStealGuardRows()
		{
			foreach (var armed in this._prewarmSteal.TakeOvertakenArmings())
			{
				if (this._thumbnailViews.TryGetValue(armed.Key, out IThumbnailView view))
				{
					this.WritePrewarmLog(view.Title, "armed", "overtaken", "back_on_left=" + (armed.Value.BackOnClientLeft ? "1" : "0") + " by="
						+ (this._thumbnailViews.TryGetValue(armed.Value.By, out IThumbnailView by) ? by.Title : "0x" + armed.Value.By.ToString("X")));
				}
			}

			foreach (var registered in this._prewarmSteal.TakeMinimizesRegistered())
			{
				if (this._thumbnailViews.TryGetValue(registered.Key, out IThumbnailView view))
				{
					this.WritePrewarmLog(view.Title, "deferred minimize", "registered", (registered.Value != null) ? "via=" + registered.Value : "");
				}
			}
		}

		// The clients whose minimize waited for their superseded restore (PrewarmStealGuard.MinimizeWhenUp), up now and not
		// in the foreground: minimized as the client left by a switch is: by the lazy minimize's rounds with Use Lazy Minimize
		// on, or off with the prewarm on (MinimizesAfterHandover), or else at once (without activation, as those rounds do).
		// Each logged once, as due (how) or dropped (why)
		private void MinimizeSupersededUp(IntPtr foreground, DateTime now)
		{
			foreach (IntPtr handle in this._prewarmSteal.TakeMinimizeDue(foreground, this._activeClient.Handle, h => this._windowManager.IsWindowMinimized(h), h => !this._thumbnailViews.ContainsKey(h), now,
				(h, why) => this.WriteDeferredMinimizeDropped(h, why)))
			{
				if (!this._thumbnailViews.TryGetValue(handle, out IThumbnailView view))
				{
					continue;
				}

				string dropped = !this._configuration.MinimizeInactiveClients ? "setting_off"
					: this.IsKeptByPrewarm(handle) ? "kept_by_prewarm"
					: this._configuration.IsPriorityClient(view.Title) ? "priority"
					: this.IsOtherProgramWindow(view) ? "other_program"
					: null;
				if (dropped != null)
				{
					this.WriteDeferredMinimizeDropped(handle, dropped);
					continue;
				}

				string how;
				if (this._configuration.UseLazyMinimize)
				{
					view.SetToMinimize(true);
					how = "lazy";
				}
				else if (this.MinimizesAfterHandover)
				{
					this.MinimizeAfterHandover(view);
					how = "handover";
				}
				else
				{
					bool wasMinimized = this._windowManager.IsWindowMinimized(handle);
					this._windowManager.MinimizeWindowNoActivate(handle, this._configuration.EffectiveWindowsAnimationStyle);
					this._postedMinimizes.Sent(handle, this._clock.UtcNow, wasMinimized);
					// Queued after Minimize all's: a follow of the client queues its restore behind this one (see _minimizeAllPosted)
					this._minimizeAllPosted.Remove(handle);
					how = "now";
				}
				this.WritePrewarmLog(view.Title, "deferred minimize", "due", "how=" + how);
			}
		}

		// A client to be minimized once up, no longer (a client gone has no title to log)
		private void WriteDeferredMinimizeDropped(IntPtr handle, string why)
		{
			if (this._thumbnailViews.TryGetValue(handle, out IThumbnailView view))
			{
				this.WritePrewarmLog(view.Title, "deferred minimize", "dropped", "why=" + why);
			}
		}
	}
}
