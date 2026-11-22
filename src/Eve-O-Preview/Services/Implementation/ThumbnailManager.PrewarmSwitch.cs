using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View;

namespace EveOPreview.Services
{
	sealed partial class ThumbnailManager
	{
		// At a switch, before the client being left is minimized: is it the client wanted ahead of the new one (the client
		// the cycle key will most likely switch to from the new one), and may it be prewarmed? Then it is kept restored
		// instead of being minimized and restored again (a group of two clients, or back and forth)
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

			return this.PredictPrewarmChain(newClient).Any(v => v.Id == left) && (this.PrewarmBlockReason(view, newClient.Handle) == null);
		}

		// EVE-O starts an activation of this client (a cycle key, its thumbnail or own hotkey, a handover), before anything
		// activates it: for the steal guard, which also arms the client of the activation before, if that one's restore is
		// still to come, or its activation (up at its switch: late activation, SW-10) (see PrewarmStealGuard). With the
		// prewarm off too; the input is then watched while it is armed
		private void NotePrewarmActivation(IntPtr handle, DateTime now)
		{
			this.RestoreBehindPendingMinimize(handle, "activation");

			IntPtr superseded = this._prewarmSteal.Activating(handle, this._windowManager.IsWindowMinimized(handle), this._windowManager.GetForegroundWindowHandle(),
				h => this._windowManager.IsWindowMinimized(h), now, this._mouseReleaseGate.ActivationInput.LastPress);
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

		// When the Ctrl+click or the Minimize all key arrived whose wait PrewarmFrontMinimize noted last (null: none yet). Only
		// the last: a second ask during a wait (a Ctrl+click during Minimize all's) is later than the first's, and a press
		// before it is no answer to it
		private DateTime? _prewarmFrontMinimizeAskedAt;

		// PrewarmFrontMinimize's note at a Ctrl+click or a Minimize all whose minimize waits (isForeground: the client is in
		// front now), with when that click or key arrived (askedAt): see IsHandOnWithNoPressSinceFrontMinimizeAsk
		private (int Switches, int Activations, bool WasForeground) NotePrewarmFrontMinimize(bool isForeground, DateTime askedAt)
		{
			this._prewarmFrontMinimizeAskedAt = askedAt;
			return this._prewarmFrontMinimize.Note(isForeground);
		}

		// A switch EVE-O didn't start that leaves the client left minimized (Via other, LeftMinimized: Windows handing the
		// foreground on from a client a minimize left, as at PrewarmAfterSwitch's rule for _prewarmAfterMinimizeAll), with no press
		// of the user's since the noted Ctrl+click or Minimize all key (later than PRESS_MARGIN_MS after it, so not the key's own
		// Alt or button): not the user's switch, so it doesn't undo the wait of that ask (PrewarmFrontMinimize.Switched only; the
		// other notes of a switch count it). Before, Minimize all with a prewarm restore to come gave up ("skip, minimize all
		// undone") when EVE-O followed the hand-on of the minimize Minimize all itself had queued behind a busy client's restore,
		// and left the client handed the foreground up in front (review matrix bin 2, p02). A click or Alt+Tab of the user's during
		// the wait is a press, and still undoes it. Nor does it end Minimize all's armings of the steal guard
		// (PrewarmStealGuard.Switched):
		private bool IsHandOnWithNoPressSinceFrontMinimizeAsk((bool WasMinimized, string Via, bool LeftMinimized) sw)
		{
			if ((sw.Via != "other") || !sw.LeftMinimized || !this._prewarmFrontMinimizeAskedAt.HasValue)
			{
				return false;
			}

			DateTime? lastPress = this._mouseReleaseGate.ActivationInput.LastPress;
			return !(lastPress.HasValue && (lastPress.Value > this._prewarmFrontMinimizeAskedAt.Value.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS)));
		}

		// A switch has happened (the active client is the new one): landed on a prewarmed client, or on one in its grace
		// period; the client left is kept restored if PrewarmKeepsLeftClient said so. The next prewarm waits for the switch
		// to settle: after a hit PREWARM_AFTER_HIT_MS (a client still in its first frame can't take the foreground, and the
		// prewarm waits for the new client in front), after a switch that had to restore the new client its first frame and
		// PrewarmTiming.SETTLE_MS
		private void PrewarmAfterSwitch((IntPtr Handle, string Title) left, bool keepLeft, (bool WasMinimized, string Via, bool LeftMinimized) sw)
		{
			DateTime now = this._clock.UtcNow;
			bool handOn = this.IsHandOnWithNoPressSinceFrontMinimizeAsk(sw);
			if (!handOn)
			{
				this._prewarmFrontMinimize.Switched();
			}
			this._prewarmFrontRestore.Switched();
			this._prewarmFrontHandover.Switched();
			this._prewarmHandover.Switched(now);
			// Nor Minimize all's armings at that hand-on: a restore of the prewarm still on its way would land after it, unarmed, be
			// followed, and stay up in front
			if (!handOn)
			{
				this._prewarmSteal.Switched();
			}

			PrewarmEpisode landed = this._prewarm.Find(this._activeClient.Handle);
			this._prewarmSwitchAt = now;
			this._prewarmFrontWasMinimized = sw.WasMinimized;
			this._prewarmNotBefore = PrewarmTiming.EarliestPrewarm(now, sw.WasMinimized);
			this._prewarmSettleMs = PrewarmTiming.SettleMs(sw.WasMinimized);
			// Always 0 by design: after a hit the earliest prewarm is PREWARM_AFTER_HIT_MS after the switch, with no wait for the new
			// client's first frame, so the formula below gives 0. Kept for the prewarm log (front_stall_ms, which the lab reads)
			this._prewarmFrontStallMs = sw.WasMinimized ? 0 : Math.Max(0, (int)(this._prewarmNotBefore - now).TotalMilliseconds - ThumbnailManager.PREWARM_AFTER_HIT_MS);
			// After a hit the prewarm may start sooner than the next regular check
			if (this._prewarmNotBefore < this._prewarmNextCheck)
			{
				this._prewarmNextCheck = this._prewarmNotBefore;
			}
			// A cycle key or client hotkey that landed on a client the prewarm had up: the next prewarm on the one-shot
			// timer, right at the earliest prewarm, since a regular check may have run meanwhile and put the next one up to
			// PREWARM_CHECK_MS later (see PrewarmAfterHit). Any other switch cancels it
			bool hit = this.PrewarmEnabled && (sw.Via == "key") && !sw.WasMinimized && !sw.LeftMinimized && ((landed != null) || this.IsPrewarmPriorityHit(left));
			if (this._prewarmAfterHit.Switched(hit, now, this._prewarmNotBefore).HasValue)
			{
				this.StartPrewarmAfterHitTimer();
			}
			else
			{
				this._prewarmAfterHitTimer.Stop();
			}
			// After Minimize all or front minimize: Windows handing focus to the window below (a foreground change EVE-O
			// didn't make: sw.Via == "other" and sw.LeftMinimized) does not count as a switch that resumes prewarm.
			// Any switch EVE-O itself made (sw.Via != "other") resumes prewarm even to a client already up. The user's own
			// minimize of the client in front (the taskbar, the window's button, Win+Down) stops it until the next switch as a
			// Ctrl+click on its thumbnail does: otherwise the client just minimized came back up as the one ahead, and the
			// desktop was never reached
			if ((sw.Via != "other") || !sw.LeftMinimized)
			{
				this._prewarmAfterMinimizeAll = false;
				this._prewarmAfterFrontMinimize = false;
			}
			else
			{
				this._prewarmAfterFrontMinimize = true;
			}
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
				// The prewarmed client no longer wanted ahead goes into its grace period now (which the client left replaces)
				List<IThumbnailView> wanted = this.PredictPrewarmChain(this._activeClient);
				this.ReleaseUnwantedPrewarm(wanted, IntPtr.Zero, now);
				int ahead = wanted.FindIndex(v => v.Id == left.Handle) + 1;
				this.SetPrewarmed(view, false, "since_switch_ms=0 left=1" + this.PrewarmAheadDetail(ahead) + " front=" + this._activeClient.Title, now);
			}
		}

		// User activated a client that was already active in front (hotkey or thumbnail click): resumes prewarm if it was
		// suppressed after Minimize all or front minimize. The check runs at once; the gate a switch or a front restore set
		// (_prewarmNotBefore: the client in front still in its first frame) is kept, not lowered
		private void ResumePrewarmAfterUserAction(DateTime now)
		{
			if (!this._prewarmAfterMinimizeAll && !this._prewarmAfterFrontMinimize)
			{
				return;
			}

			this._prewarmAfterMinimizeAll = false;
			this._prewarmAfterFrontMinimize = false;
			this._prewarmDeclined.Clear();
			this._prewarmSkipsLogged.Clear();
			this.ClearPrewarmPriorityPrepared();
			this._prewarmNextCheck = now;
			this.UpdatePrewarm();
		}
	}
}
