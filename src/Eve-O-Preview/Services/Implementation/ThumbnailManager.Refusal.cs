#if !LINUX
using System;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// Windows SetForegroundWindow refusal recovery and fallback
	sealed partial class ThumbnailManager
	{
		// Windows refused the SetForegroundWindow of a switch (the foreground lock): true if the switch goes on all the same.
		// A refusal leaves the client only active in its own thread, and a window that is minimized is restored by the restore
		// ActivateWindow posts, which brings it to the front (the lab, r068: mouse-release-wait). For any switch (mouse or key):
		// - a client that was minimized is restored already: the switch goes on as one that restored it
		// - a client that is up, shown and not cloaked is minimized by the minimize message EVE-O sends for its other minimizes,
		//   and then restored through ActivateWindow, as above; the client comes back with a new first frame (it is flagged so,
		//   see PrewarmAfterSwitch). Not a priority client, never minimized by EVE-O, nor another program's window, nor one
		//   that didn't carry out a minimize lately (the wait for the message holds the UI thread up)
		// - a client that doesn't carry out the minimize message in time has MinimizeWindowAsync posted by MinimizeWaiting, and
		//   would be left minimized by it once it reads its queue: a restore is posted behind it and the switch goes on, so the
		//   client ends restored
		// The client left keeps the foreground until the restore is carried out: that is noted (_refusedFront), so the follow of
		// the foreground doesn't take it for the user's switch back (for as long as RefusedFollowOver says), and the steal guard
		// looks after the restore as for any switch's. If the refusal cannot go on or is refused too, the switch is dropped and
		// the client left is raised again.
		// The outcome is in _foregroundRefusal for the cycle log and, for a mouse hotkey, in the mouse hotkey log.
		// handBack: the fallback of a refused hand-back (FallbackRefusedFront), which no key of the player's started
		private bool GoOnAfterRefusal(IntPtr handle, string title, bool seenHung, ref bool restorePosted, ref (bool WasMinimized, string Via, bool LeftMinimized) prewarmSwitch, bool byMouse = false, bool handBack = false)
		{
			this._foregroundRefusal = ThumbnailManager.REFUSED;

			IntPtr front = this._windowManager.GetForegroundWindowHandle();
			// The window that held the foreground at the refusal, for the row below (front can move to a client that landed)
			IntPtr frontAtRefusal = front;
			string how;
			bool goOn = false;
			bool behindMinimize = false;
			IThumbnailView view = this.GetClientByPointer(handle);
			if (restorePosted || this._windowManager.LastActivateRestored)
			{
				this._foregroundRefusal = ThumbnailManager.REFUSED_RESTORE;
				how = "it was minimized, restored";
				goOn = true;
			}
			else if (!handBack && (handle == this._restoreBehindMinimizeFor) && !this._windowManager.IsWindowMinimized(handle))
			{
				// This switch's restore is queued already, behind a minimize the client hasn't carried out (RestoreBehindPendingMinimize, just
				// before the activation): the switch goes on on that one. A minimize of its own kept the UI thread for the client's whole
				// bound and queued a second restore the guard knew nothing of (seed 0x3721252fa: it brought the client back up in front after
				// the hand-back's minimize of the first one's landing)
				this._foregroundRefusal = ThumbnailManager.REFUSED_RESTORE;
				how = "up, its restore queued behind its minimize";
				restorePosted = true;
				behindMinimize = true;
				prewarmSwitch.WasMinimized = true;
				goOn = true;
			}
			else if ((view == null) || this.IsOtherProgramWindow(view) || this._configuration.IsPriorityClient(title))
			{
				how = "dropped (a priority client or another program's window isn't minimized to come back)";
			}
			else if (!this._windowManager.IsShownAndNotCloaked(handle))
			{
				how = "dropped (the window is hidden or cloaked)";
			}
			else if (seenHung)
			{
				how = "dropped (the client didn't carry out a minimize lately)";
			}
			else if (!this.MinimizeForRefusal(handle, ref front, handBack, out bool playersClick) && !playersClick)
			{
				// MinimizeWaiting posted MinimizeWindowAsync when the wait timed out, which would be carried out later with the switch
				// dropped: a restore behind it, so the client ends restored, the switch going on (the restore, carried out then, brings it
				// to the front). The note of the late minimize is forgotten: the restore covers it. A minimize sent while the client is
				// still up would come ahead of both, and that restore undo it: noted (OwnSwitchMayBeQueued). The steal guard notes the
				// restore as RestoreBehindPendingMinimize's: still to come until the client has been seen minimized and then up. A later
				// key that overtakes this switch arms the client as superseded, and Minimize all then posts its minimize behind that
				// restore (AwaitsSupersededRestoreBehindMinimize). Before, it sent the message, carried out ahead of the restore, and
				// posted one more with a note held for LateMinimizes.KEY_HOLD_MINIMIZED_MS only: the client, hung past that, came up in
				// front, was followed as a switch, and a restore went behind Minimize all's minimize (seed 0x3721110d0 of the nightly of
				// 2026-11-11)
				DateTime late = this._clock.UtcNow;
				this._seenHung[handle] = late;
				this._windowManager.RestoreWindowAsync(handle);
				this._activationPending.QueuedBehindMinimize(handle, late);
				this._prewarmSteal.RestoreQueuedBehindMinimize(handle, late);
				this._lateMinimizes.TakePending(handle, late);
				restorePosted = true;
				behindMinimize = true;
				this._foregroundRefusal = ThumbnailManager.REFUSED_FALLBACK_LATE;
				how = "minimize not carried out in time, restore queued behind it";
				prewarmSwitch.WasMinimized = true;
				goOn = true;
			}
			else if (playersClick)
			{
				// The hand-back is over: no restore, which would take the foreground from the client the player chose. That client
				// is followed at the next look, and the client this minimize was for is a client left. Handled all the same: not
				// a steal to accept
				this._windowManager.LastForegroundRefused = false;
				this.WriteRefusalLog(title, true, "the player's click took the foreground", frontAtRefusal, handBack);
				return true;
			}
			else
			{
				// Minimized now: this activation posts the restore (the foreground it asks for is refused again, as before)
				this._windowManager.LastForegroundRefused = false;
				this._windowManager.ActivateWindow(handle, this._configuration.EffectiveWindowsAnimationStyle, true);
				goOn = this._windowManager.LastActivateRestored || !this._windowManager.LastForegroundRefused;
				this._foregroundRefusal = goOn ? ThumbnailManager.REFUSED_FALLBACK : ThumbnailManager.REFUSED_FALLBACK_FAILED;
				how = goOn ? "minimized and restored" : "dropped (not restored after the minimize)";
				if (goOn)
				{
					// It goes through a minimize and a restore: a new first frame
					prewarmSwitch.WasMinimized = true;
				}
			}

			if (goOn)
			{
				// From now: the waits above (the minimize message) are over
				DateTime now = this._clock.UtcNow;
				this._windowManager.LastForegroundRefused = false;
				// Its restore is still to be carried out: the steal guard looks after it, and the client in front now isn't
				// followed back to until it has been
				this._prewarmSteal.RestorePosted(handle, now, behindMinimize, afterKey: !handBack);
				if ((front != IntPtr.Zero) && (front != handle))
				{
					this._refusedFront = front;
					this._refusedTarget = handle;
					this._refusedAt = now;
					this._refusedRestoreBehindMinimize = behindMinimize;
					// Armed, the restore that lands after a press on the client left is handed back as a steal, not followed, the
					// prewarm on or off: only a press ends the hold past REFUSED_FOLLOW_MS (RefusedFollowOver), and the player's press
					// beats what is queued. With the prewarm off the arming is also what keeps the input watched
					this._prewarmSteal.RestoreOvertakenBy(front);
				}
			}

			if (byMouse)
			{
				MouseHotkeyHook.Note("foreground refused", title + ": " + how);
			}
			this.WriteRefusalLog(title, goOn, how, frontAtRefusal, handBack);
			return goOn;
		}

		// One prewarm row for every refusal, whatever the input (a key, a mouse hotkey, a pick, a follow, a hand-back): which way it
		// went (how: the drop's cause too, which the cycle log's foreground_refused=1 doesn't tell apart) and what held the
		// foreground, the usual cause of a refusal (review matrix p01). The client's title, or the window's handle when it isn't a
		// client: nothing more is read of another program's window
		private void WriteRefusalLog(string title, bool goOn, string how, IntPtr front, bool handBack)
		{
			string frontName = (front == IntPtr.Zero) ? "none"
				: this._thumbnailViews.TryGetValue(front, out IThumbnailView frontView) ? frontView.Title
				: "0x" + front.ToString("X");
			this.WritePrewarmLog(title, "refused", goOn ? "went on" : "dropped", "foreground_refused=" + this._foregroundRefusal
				+ (handBack ? " hand_back=1" : "") + " how=" + how + " front=" + frontName);
		}

		// The refused switch's minimize of a client up, waited for. The foreground can land meanwhile: a click on a busy client,
		// made before the key, took it 273 ms into a 513 ms wait in seed 0x3720f09e6, and that client, never followed, stayed up
		// behind the client switched to. The key came after that click, so the client goes the way of the client the switch
		// leaves: the window the switch is taken from from now (front), minimized once up and not in front. Not after a press of
		// the player's during the wait (past PRESS_MARGIN_MS, for the key's own): a choice later than the key. A hand-back
		// (handBack) has no key: a press that can have brought the foreground there, before the wait or in it
		// (IsPressBehindLanding), is taken for the click that landed, and that client for the player's (playersClick). With only
		// an older press, or none, nothing ties the landing to the player, and it goes as above
		private bool MinimizeForRefusal(IntPtr handle, ref IntPtr front, bool handBack, out bool playersClick)
		{
			playersClick = false;
			DateTime askedAt = this._clock.UtcNow;
			bool carriedOut = this.MinimizeWaiting(handle, false, "refused");
			IntPtr landed = this._windowManager.GetForegroundWindowHandle();
			if ((landed != IntPtr.Zero) && (landed != front) && (landed != handle) && (landed != this._activeClient.Handle) && this._thumbnailViews.ContainsKey(landed))
			{
				DateTime? press = this._mouseReleaseGate.ActivationInput.LastPress;
				if (handBack && press.HasValue && this._prewarmSteal.IsPressBehindLanding(press.Value))
				{
					playersClick = true;
				}
				else if (!(press > askedAt.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS)))
				{
					front = landed;
					this._prewarmSteal.MinimizeWhenUp(landed, this._clock.UtcNow);
				}
			}
			return carriedOut;
		}

		// Every stack timer tick: the client of a refused switch has the foreground, or is gone, or too long has passed. And the
		// steal guard's notes: of the last Ctrl+click on a preview, and of a click, due the tick after its arming
		private void ObserveRefusedTarget()
		{
			this._prewarmSteal.NoteCtrlClick(this._lastCtrlClick);
			this.NoteClickBack(this._clock.UtcNow);
			if ((this._refusedTarget != IntPtr.Zero) && ((this._windowManager.GetForegroundWindowHandle() == this._refusedTarget)
				|| !this._thumbnailViews.ContainsKey(this._refusedTarget) || this.RefusedFollowOver()))
			{
				this._refusedTarget = this._refusedFront = IntPtr.Zero;
			}
		}

		// REFUSED_FOLLOW_MS have passed, and the restore of the client switched to isn't known to be still queued. That restore can
		// be behind the client's hitch: in seed 0x37210cb74 the follow went back to the client left after 500 ms, the client
		// switched to, still up with its restore queued, took the lazy minimize of a client left, and its restore landed 1,137 ms
		// after the refusal with that minimize right behind it: minimized in front. The steal guard knows when the restore has
		// landed, and bounds it (TIMEOUT_MS). A press since is the player's own, stronger than anything queued. The client up shows
		// nothing of a restore behind the one that put it up (seeds 0x3721248d6 and 0x372126fb2: the refused key's restore behind an
		// earlier switch's or the prewarm's): the guard's note of it counts as that restore, as long as it can be queued
		// (IsRestoreBehindRestore). Nor does the client up after an earlier restore of it, queued ahead of the minimize this
		// refusal's restore went behind (_refusedRestoreBehindMinimize)
		private bool RefusedFollowOver()
		{
			DateTime now = this._clock.UtcNow;
			bool restoreToCome = this._prewarmSteal.IsRestoring(this._refusedTarget) || this._prewarmSteal.IsRestoreBehindRestore(this._refusedTarget, now)
				|| (this._refusedRestoreBehindMinimize && ((now - this._refusedAt).TotalMilliseconds < PrewarmStealGuard.TIMEOUT_MS));
			return ((now - this._refusedAt).TotalMilliseconds >= ThumbnailManager.REFUSED_FOLLOW_MS)
				&& (!restoreToCome || (this._mouseReleaseGate.ActivationInput.LastPress > this._refusedAt));
		}

		// The restore GoOnAfterRefusal posted for _refusedTarget waits behind a minimize the client hadn't carried out. The steal guard
		// takes the client seen minimized and then up for that restore landed (IsRestoring ends), but an earlier switch's restore queued
		// ahead of the minimize puts it up the same way: in seed 0x37241a9f8 the follow then went to the client left 723 ms after the
		// refusal, the client switched to took its lazy minimize behind the refusal's restore, and was minimized at the checkpoint. Held
		// as to come until the client is in front (ObserveRefusedTarget), a press, or TIMEOUT_MS, the guard's own bound for a restore
		private bool _refusedRestoreBehindMinimize;

		// A client that didn't carry out a minimize EVE-O waited for lately (_seenHung)
		private bool SeenHungRecently(IntPtr handle)
		{
			return this._seenHung.TryGetValue(handle, out DateTime at) && ((this._clock.UtcNow - at).TotalMilliseconds < ThumbnailManager.HUNG_MS);
		}

		// The foreground is on the client a refused switch left, before the restore posted for the client switched to has been
		// carried out (see GoOnAfterRefusal): not a switch back to it
		private bool RefusedSwitchInFlight(IntPtr foreground)
		{
			if (this._refusedTarget == IntPtr.Zero)
			{
				return false;
			}

			if ((foreground == this._refusedTarget) || !this._thumbnailViews.ContainsKey(this._refusedTarget) || this.RefusedFollowOver())
			{
				this._refusedTarget = this._refusedFront = IntPtr.Zero;
				return false;
			}

			return foreground == this._refusedFront;
		}

		// Fallback for a refused hand-back of a prewarm steal: minimize and restore the client that was in front
		private bool FallbackRefusedFront(IntPtr front, string title, IntPtr stolen)
		{
			if ((this._refusedTarget == front) || this._prewarmSteal.AwaitsRestore(front))
			{
				DateTime now = this._clock.UtcNow;
				// The note is of the restore of the refused switch's own client
				this._refusedRestoreBehindMinimize &= this._refusedTarget == front;
				this._refusedFront = stolen;
				this._refusedTarget = front;
				this._refusedAt = now;
				return true;
			}

			bool restorePosted = this._windowManager.IsWindowMinimized(front);
			(bool WasMinimized, string Via, bool LeftMinimized) prewarmSwitch = default;
			return this.GoOnAfterRefusal(front, title, this.SeenHungRecently(front), ref restorePosted, ref prewarmSwitch, handBack: true);
		}
	}
}
#endif
