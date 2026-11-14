using System;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// Prewarm foreground steal detection and hand-back handling
	sealed partial class ThumbnailManager
	{
#if !LINUX
		// A steal, just seen:
		// - after Minimize all (until the next switch): not a switch, so the client is neither restored nor kept up; its
		//   minimize from the prewarm is queued already, or one is posted now. The same for a superseded restore with Minimize
		//   all's minimize queued behind it (judgement.MinimizeBehind): nothing to post, and nothing to hand back, unless Minimize
		//   all left the client in front up (FrontLeftUpByMinimizeAll)
		// - otherwise, from the client in front while it is up (the foreground was on it, or on none, before): the
		//   foreground goes back to it through the switch's own activation (ActivateWindow), and the stolen client back
		//   under it, still restored ahead. Windows may refuse that (foreground lock, LastForegroundRefused): then EVE-O
		//   minimizes the stolen client with the bounded minimize message (posted instead while it is still minimized, its restore
		//   not seen: that restore may still be queued) and marks the prewarm declined, so Windows
		//   activates the next window down (the client in front) and the user's client stays active. Another client there
		//   instead is not followed: back to the client in front, and the client handed on to minimized once up and not in front,
		//   with Minimize inactive clients (BackFromTheWindowHandedOnTo). A restore still queued behind
		//   the one that landed brings the client back up: it stays armed for that one (PrewarmStealGuard.ArmRestoreBehind)
		// - the same with an activation EVE-O started for another client (judgement.ActivatedFor: another group's key, a
		//   thumbnail, a client's own hotkey; while that client is still in front or being switched to): back to that
		//   client while it is up, whichever client had the foreground before
		// - a switch's restore superseded by a later switch (Kind.Superseded, the prewarm on or off): as the two above, the
		//   later switch's client being the one EVE-O activated; the stolen client is minimized once up, with Minimize
		//   inactive clients (MinimizeSupersededUp)
		// - a click on the client the key left, or on any client within PrewarmStealGuard.CLICK_AFTER_KEY_MS of the key, before
		//   the keyed client was up (ClickedBackBeforeKeyedClient): not handled here, the key wins, and the client clicked is minimized once
		//   up, with Minimize inactive clients (MinimizeClickedWhenUp)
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

			bool minimizeBehind = judgement.MinimizeBehind && !this.FrontLeftUpByMinimizeAll();
			if ((judgement.Kind == PrewarmStealGuard.Kind.MinimizeAll) || ((judgement.Kind == PrewarmStealGuard.Kind.Restore) && this._prewarmAfterMinimizeAll) || minimizeBehind)
			{
				bool posted = false;
				if (!minimizeBehind && !this._windowManager.IsWindowMinimized(stolen) && !this._prewarmReminimizes.IsPending(stolen, now))
				{
					posted = this.PostPrewarmMinimize(view, false, now, out bool _, true);
				}
				this.WritePrewarmLog(view.Title, "stolen", "minimize all", ThumbnailManager.StolenDetail(judgement, now) + " reminimized=" + (posted ? "1" : "0"));
				return true;
			}

			IntPtr front = PrewarmStealGuard.HandBackTo(judgement, stolen, this._activeClient.Handle, h => this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h));
			bool keyWon = (front != IntPtr.Zero) && this.ClickedBackBeforeKeyedClient(stolen, now);
			if ((front == IntPtr.Zero) || keyWon || !this._thumbnailViews.TryGetValue(front, out IThumbnailView frontView))
			{
				if (keyWon)
				{
					this.MinimizeClickedWhenUp(judgement.Before, stolen, now);
				}
				// Not handled: followed as a switch EVE-O didn't start. Once per steal, the arming ends here
				this.WritePrewarmLog(view.Title, "judged", (front == IntPtr.Zero) ? "no hand-back target" : keyWon ? "click back; key wins" : "front gone",
					ThumbnailManager.StolenDetail(judgement, now) + " front=" + this._activeClient.Title);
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

			// Minimize all has taken it down: refused or not, it stays down. Accepted as a switch, its restore undid the key, the client up
			// in front after it (seed 0x3721408f2: landed in the read that carried out that minimize, the client in front a "Never
			// minimize" one, the setting off)
			if (this.LeftByMinimizeAll(stolen))
			{
				this.WritePrewarmLog(view.Title, "stolen", "not handed back", ThumbnailManager.StolenDetail(judgement, now) + " foreground_refused=1 minimized_by_minimize_all=1 front=" + frontView.Title);
				return true;
			}

			bool canReminimizeStolen = !this._configuration.IsPriorityClient(view.Title) && !this.IsOtherProgramWindow(view);
			bool shouldReminimizeStolen = canReminimizeStolen
				&& ((judgement.Kind == PrewarmStealGuard.Kind.Restore)
					|| ((judgement.Kind == PrewarmStealGuard.Kind.Superseded) && !judgement.WasUp)
					|| this._configuration.MinimizeInactiveClients);

			if (shouldReminimizeStolen)
			{
				this.DeclinePrewarm(stolen);
				// Named in front while still minimized, its restore not seen: that restore may still be queued (a busy client), and a
				// sent minimize, carried out at its next read, would go ahead of it (r132): the client up in front, unarmed, followed.
				// Posted, it goes behind the restore (r136, OwnSwitchQueued.Pending) and hands the foreground on once carried out
				OwnSwitchQueued restoreToCome = (!judgement.RestoredSeenAt.HasValue && this._windowManager.IsWindowMinimized(stolen))
					? OwnSwitchQueued.Pending : OwnSwitchQueued.No;
				bool minimized = this.MinimizeWaiting(stolen, false, "refused", ownSwitch: restoreToCome);
				if (minimized)
				{
					this._prewarmSteal.ArmRestoreBehind(stolen, this._clock.UtcNow);
				}
				PrewarmEpisode episode = this._prewarm.Find(stolen);
				if (episode != null)
				{
					this._prewarm.End(episode, false, "refused steal", ThumbnailManager.ReminimizeDetail(minimized, false), now);
				}
				this.WritePrewarmLog(view.Title, "stolen", "not handed back", ThumbnailManager.StolenDetail(judgement, now) + " foreground_refused=1 reminimized=" + (minimized ? "1" : "0") + " front=" + frontView.Title);
				if (minimized)
				{
					this.BackFromTheWindowHandedOnTo(stolen, front, frontView.Title, now);
				}
				return true;
			}

			if (this.FallbackRefusedFront(front, frontView.Title, stolen))
			{
				this.WritePrewarmLog(view.Title, "stolen", "not handed back", ThumbnailManager.StolenDetail(judgement, now) + " foreground_refused=1 fallback=1 front=" + frontView.Title);
				return true;
			}

			// No comma in the reason: the prewarm log's columns are split on commas
			this.WritePrewarmLog(view.Title, "stolen", "not handed back; fallback failed", ThumbnailManager.StolenDetail(judgement, now) + " foreground_refused=1 front=" + frontView.Title);
			this.AcceptPrewarmSteal(stolen, view.Title);
			return true;
		}

		// The client in front is a window Minimize all left up, a "Never minimize" client or another program's: it has no minimize queued, so a stale landing
		// behind Minimize all's minimize is handed back to it as any other steal
		private bool FrontLeftUpByMinimizeAll()
		{
			IntPtr active = this._activeClient.Handle;
			return (this.IsNeverMinimized(active) || this._otherProgramWindows.Contains(active)) && !this._windowManager.IsWindowMinimized(active);
		}

		// The stolen client minimized after a refused hand-back: Windows activates the next window down, and that need not be the
		// client in front. A move of another client queued earlier and carried out after the steal can have put that client between the
		// two (seed 0x3720f2996), and another program's previewed window can lie there (0x3720f0a81): followed as a switch, it was the
		// player's new client, one they never chose, and the client in front was minimized as one left. So a client handed on to past
		// the client in front goes the way of a refused hand-back (FallbackRefusedFront): the minimize and the restore bring the client
		// in front back, whatever Windows refused. Not for a window EVE-O doesn't follow, nor after a press since the steal: the
		// foreground is then the player's own. The client handed on to is a client left, and goes the way of one with Minimize inactive
		// clients (HandedOnLeftUp). That setting acts only at a switch, on the client it leaves (SwitchActiveClient), and on the
		// clients listed to be minimized once up (MinimizeSupersededUp); no pass looks at the other clients up. This one EVE-O never
		// follows (FallbackRefusedFront names it the refused front), so no switch leaves it: it stayed up behind the client in front,
		// its restore landing over it (seed 0x37211e29a). The same as a client that lands in a refused switch's minimize wait
		// (MinimizeForRefusal)
		private void BackFromTheWindowHandedOnTo(IntPtr stolen, IntPtr front, string frontTitle, DateTime stolenAt)
		{
			IntPtr handedOn = this._windowManager.GetForegroundWindowHandle();
			DateTime? lastPress = this._mouseReleaseGate.ActivationInput.LastPress;
			if ((handedOn == front) || (handedOn == stolen) || !this._thumbnailViews.TryGetValue(handedOn, out IThumbnailView view) || (lastPress > stolenAt))
			{
				return;
			}

			bool wentOn = this.FallbackRefusedFront(front, frontTitle, handedOn);
			string leftUp = wentOn ? this.HandedOnLeftUp(view) : "fallback_failed";
			if (leftUp == null)
			{
				this._prewarmSteal.MinimizeWhenUp(handedOn, this._clock.UtcNow, "handed_on");
			}
			this.WritePrewarmLog(view.Title, "stolen", "handed on past the client in front", "fallback=" + (wentOn ? "1" : "0")
				+ ((leftUp == null) ? " minimize=when_up" : " minimize=0 left_up=" + leftUp) + " front=" + frontTitle);
		}

		// Why the client handed on to stays up (null: minimized once up and not in front, MinimizeSupersededUp asking the same again then):
		// - fallback_failed (the caller's): the client in front didn't come back, the foreground stays on this one and is followed
		// - setting_off: Minimize inactive clients is off
		// - priority: a "Never minimize" client
		// - other_program: another program's window, which Minimize inactive clients leaves as it is
		// - kept_by_prewarm: the prewarm keeps it up as the next in the cycle
		private string HandedOnLeftUp(IThumbnailView view)
		{
			return !this._configuration.MinimizeInactiveClients ? "setting_off"
				: this._configuration.IsPriorityClient(view.Title) ? "priority"
				: this.IsOtherProgramWindow(view) ? "other_program"
				: this.IsKeptByPrewarm(view.Id) ? "kept_by_prewarm"
				: null;
		}

		// The design rule: the key wins. The foreground came back to the client the key left by a click on it, before the keyed
		// client was up: the keyed client restores to the front and stays up, and EVE-O follows it, keeping picture, keyboard
		// and EVE-O aligned. A button still down counts as that click. Only that click: after Alt+Tab back, a later click on the
		// client changes nothing (see NoteClickBack). A steal can come before the tick that notes it. The same for a click on
		// any other client within PrewarmStealGuard.CLICK_AFTER_KEY_MS of the key: no reaction to the target not coming
		private bool ClickedBackBeforeKeyedClient(IntPtr stolen, DateTime now)
		{
			this.NoteClickBack(now);
			return this._prewarmSteal.ClickedBack(stolen);
		}

		// The key won over a click (ClickedBackBeforeKeyedClient), and its client is up in front: the client clicked, the foreground before the
		// landing (clicked), goes as a superseded client does, minimized once up and not in front with Minimize inactive clients, as the lazy
		// minimize and the handover have it (MinimizeSupersededUp). Seed 0x3720fb788: a refused key, the click 200 ms after it, and the profile
		// turned Minimize inactive clients on between the two; the keyed client landed as EVE-O's client in front already, and the client clicked
		// stayed up past the checkpoint. Not the client EVE-O has in front: the switch to the keyed client leaves that one
		private void MinimizeClickedWhenUp(IntPtr clicked, IntPtr keyed, DateTime now)
		{
			if ((clicked == IntPtr.Zero) || (clicked == keyed) || (clicked == this._activeClient.Handle) || !this._thumbnailViews.ContainsKey(clicked))
			{
				return;
			}

			this._prewarmSteal.MinimizeWhenUp(clicked, now, "click_back");
		}

		// The buttons right after an arming tell how the foreground came back (PrewarmStealGuard.NoteClickBack): a later click
		// overwrites the last release, which is all a look at the steal would find
		private void NoteClickBack(DateTime now)
		{
			this._prewarmSteal.NoteClickBack(() => this.LastClickRelease(now), this._mouseReleaseGate.ActivationInput.LastPress);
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
				+ " before=" + ((judgement.Before == IntPtr.Zero) ? "none" : "0x" + judgement.Before.ToString("X"))
				+ (judgement.Overtaken ? " overtaken=1" : "");
		}

		// For the log: ms from then to now; -1 if never
		private static int MsSince(DateTime? then, DateTime now)
		{
			return then.HasValue ? (int)(now - then.Value).TotalMilliseconds : -1;
		}
#endif
	}
}
