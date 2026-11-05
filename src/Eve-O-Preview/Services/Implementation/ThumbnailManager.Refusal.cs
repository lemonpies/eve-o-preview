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
		// the foreground doesn't take it for the user's switch back, and the steal guard looks after the restore as for any
		// switch's. If the refusal cannot go on or is refused too, the switch is dropped and the client left is raised again.
		// The outcome is in _foregroundRefusal for the cycle log and, for a mouse hotkey, in the mouse hotkey log
		private bool GoOnAfterRefusal(IntPtr handle, string title, bool seenHung, ref bool restorePosted, ref (bool WasMinimized, string Via, bool LeftMinimized) prewarmSwitch, bool byMouse = false)
		{
			this._foregroundRefusal = ThumbnailManager.REFUSED;

			IntPtr front = this._windowManager.GetForegroundWindowHandle();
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
			else if (!this.MinimizeWaiting(handle, false, "refused"))
			{
				// MinimizeWaiting posted MinimizeWindowAsync when the wait timed out, which would be carried out later with the
				// switch dropped: a restore behind it, so the client ends restored, the switch going on (the restore, carried out
				// then, brings it to the front). The note of the late minimize is forgotten: the restore covers it. A minimize
				// sent while the client is still up would come ahead of both, and that restore undo it: noted (OwnSwitchMayBeQueued)
				DateTime late = this._clock.UtcNow;
				this._seenHung[handle] = late;
				this._windowManager.RestoreWindowAsync(handle);
				this._activationPending.QueuedBehindMinimize(handle, late);
				this._lateMinimizes.TakePending(handle, late);
				restorePosted = true;
				behindMinimize = true;
				this._foregroundRefusal = ThumbnailManager.REFUSED_FALLBACK_LATE;
				how = "minimize not carried out in time, restore queued behind it";
				prewarmSwitch.WasMinimized = true;
				goOn = true;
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
				this._prewarmSteal.RestorePosted(handle, now, behindMinimize);
				if ((front != IntPtr.Zero) && (front != handle))
				{
					this._refusedFront = front;
					this._refusedTarget = handle;
					this._refusedAt = now;
				}
			}

			if (byMouse)
			{
				MouseHotkeyHook.Note("foreground refused", title + ": " + how);
			}
			return goOn;
		}

		// Every stack timer tick: the client of a refused switch has the foreground, or is gone, or too long has passed. And the
		// steal guard's note of a click, due the tick after its arming
		private void ObserveRefusedTarget()
		{
			this.NoteClickBack(this._clock.UtcNow);
			if ((this._refusedTarget != IntPtr.Zero) && ((this._windowManager.GetForegroundWindowHandle() == this._refusedTarget)
				|| !this._thumbnailViews.ContainsKey(this._refusedTarget) || ((this._clock.UtcNow - this._refusedAt).TotalMilliseconds >= ThumbnailManager.REFUSED_FOLLOW_MS)))
			{
				this._refusedTarget = this._refusedFront = IntPtr.Zero;
			}
		}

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

			if ((foreground == this._refusedTarget) || !this._thumbnailViews.ContainsKey(this._refusedTarget)
				|| ((this._clock.UtcNow - this._refusedAt).TotalMilliseconds >= ThumbnailManager.REFUSED_FOLLOW_MS))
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
				this._refusedFront = stolen;
				this._refusedTarget = front;
				this._refusedAt = now;
				return true;
			}

			bool restorePosted = this._windowManager.IsWindowMinimized(front);
			(bool WasMinimized, string Via, bool LeftMinimized) prewarmSwitch = default;
			return this.GoOnAfterRefusal(front, title, this.SeenHungRecently(front), ref restorePosted, ref prewarmSwitch);
		}
	}
}
#endif
