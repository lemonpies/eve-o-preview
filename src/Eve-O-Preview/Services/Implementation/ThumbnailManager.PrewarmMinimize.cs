using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.View;

namespace EveOPreview.Services
{
	sealed partial class ThumbnailManager
	{
		// The prewarmed clients not in wanted (the single client wanted ahead now), or that may no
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
					if (reason == "other stack")
					{
						// Not restored again until the next switch: minimized, it is measured by its restored rectangle (the
						// invisible borders, a snapped window's place before the snap), up by its visible frame, so it can pass
						// the stack rule minimized and fail it up, restored and minimized again over and over
						this.DeclinePrewarm(prewarmed.Handle);
					}
					this.ReleasePrewarm(prewarmed, reason, next?.Title, now);
				}
			}
		}

		// A prewarmed client is not needed any more: minimized again once its grace period is over. Only one client
		// is in its grace period at a time: one there already is minimized now
		private void ReleasePrewarm(PrewarmEpisode episode, string reason, string nextTitle, DateTime now)
		{
			const int graceCap = PrewarmCaps.GRACE;
			while (this._prewarm.GraceCount >= graceCap)
			{
				this.ReminimizePrewarm(this._prewarm.Grace[0], "replaced", now);
			}

			this._prewarm.Release(episode, reason, "grace_ms=" + ThumbnailManager.PREWARM_GRACE_MS + " next=" + (nextTitle ?? ""),
				now.AddMilliseconds(ThumbnailManager.PREWARM_GRACE_MS), now, graceCap);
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
			this.ClearPrewarmPriorityPrepared();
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

		// A minimize the prewarm posted to this client, not seen carried out yet
		private bool IsPrewarmReminimizePending(IntPtr handle)
		{
			return (this._prewarmReminimizes.Count > 0) && this._prewarmReminimizes.IsPending(handle, this._clock.UtcNow);
		}

#if !LINUX
		// A switch to a client with a minimize from the prewarm not seen carried out. A restore an ActivateWindow of this
		// switch posted (it found the window minimized) is queued after that minimize and covers it. Otherwise
		// ActivateWindow found it not minimized and posted no restore, and the minimize would then land on the client in
		// front: a restore is queued after it. Not when a restore was posted already: the minimize may have been carried
		// out and that restore too, and a second SW_RESTORE would take a maximized client out of maximized. The steal guard
		// looks after that restore: up all the while, the client shows nothing of it (see PrewarmStealGuard.OwnRestore). Not for
		// a client already in the foreground before this activation (alreadyInFront), followed there: it has read its queue, and
		// nothing of it is behind a minimize any more. Noted all the same, the next key armed it until TIMEOUT_MS, and its minimize
		// as a client left waited that long (seed 0x3721101f7). One in front only after the activation proves nothing: Windows
		// names a client busy since it lost the foreground in front at once, before it reads its queue (rule W2b, lab run r187)
		private void ResolvePendingReminimize(IntPtr handle, string title, bool restorePosted, string via, bool alreadyInFront)
		{
			this._prewarmReminimizes.Forget(handle);
			if (restorePosted)
			{
				return;
			}

			this._windowManager.RestoreWindowAsync(handle);
			if (!alreadyInFront)
			{
				this._prewarmSteal.RestorePosted(handle, this._clock.UtcNow, behindMinimize: true, namedInFront: this._windowManager.GetForegroundWindowHandle() == handle);
			}
			this.WritePrewarmLog(title, "restore", "reminimize pending", "via=" + via);
		}
#endif

		private void ObservePrewarmReminimizes()
		{
			if (this._prewarmReminimizes.Count == 0)
			{
				return;
			}

			this._prewarmReminimizes.Observe(handle => !this._thumbnailViews.ContainsKey(handle), handle => this._windowManager.IsWindowMinimized(handle), this._clock.UtcNow);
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

#if !LINUX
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
		// pendingActivation: the client of a switch EVE-O made and the client hasn't carried out at the press (see
		// OwnSwitchMayBeQueued), as MinimizeAllClients took it. Forgotten once that client has been seen in front during the
		// waits below (its switch carried out; at each look, every PrewarmMinimizeAllWait.POLL_MS): it may have lost the front
		// again since (the hand-on of a minimize posted earlier), and its minimize is then sent, not posted with nothing of
		// EVE-O's queued
		// keyAt: when the Minimize all key arrived (MinimizeAllClients' start), before the minimizes of the prewarm's clients up
		// below, which can take the budget: a press of the user's after it undoes the wait, a hand-on of Windows' with none since
		// doesn't (IsHandOnWithNoPressSinceFrontMinimizeAsk)
		private async void MinimizeAllAfterPrewarmRestores(List<IntPtr> prewarmed, List<(IntPtr Handle, DateTime RestorePostedAt)> restoresToCome, IntPtr pendingActivation, DateTime keyAt)
		{
			List<IntPtr> toCome = restoresToCome.Select(c => c.Handle).ToList();
			var budget = new MinimizeBudget();
			foreach (IntPtr handle in prewarmed.Where(h => !toCome.Contains(h)))
			{
				this.MinimizeWaiting(handle, false, "minimize_all", budget, ownSwitch: this.OwnSwitchMayBeQueued(handle, pendingActivation));
			}
			this.PrewarmAfterMinimizeAll();

			var press = this.NotePrewarmFrontMinimize(false, keyAt);
			DateTime pressAt = this._clock.UtcNow;
			var wait = new PrewarmMinimizeAllWait(restoresToCome, pressAt);
			void LookForOwnSwitch()
			{
				if ((pendingActivation != IntPtr.Zero) && (this._windowManager.GetForegroundWindowHandle() == pendingActivation))
				{
					pendingActivation = IntPtr.Zero;
				}
			}
			await this.WaitUntilRestoredAndMinimized(wait, LookForOwnSwitch);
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
			// minimized already is skipped, as EVE-O's Minimize all does (PR #26): MinimizeWindow waits for each client to
			// take the minimize (SendMessage, or SetWindowPlacement), and for busy clients minimized already that held the
			// client in front back by about 550 ms in the lab (3-12 ms with the skip, r022). Before a client that is up is
			// minimized (it may hand the focus on), one more look: one of the prewarm's clients up now (its restore carried
			// out only after the wait, a client slower than the bound) waits for its minimize, queued behind that restore,
			// as above, until PrewarmMinimizeAllWait.MAX_MS after the press at most
			// The client in front first, as in MinimizeAllClients
			IntPtr front = this._windowManager.GetForegroundWindowHandle();
			foreach (var x in this._thumbnailViews.Reverse().OrderBy(v => (v.Key == front) ? 0 : 1).ToList())
			{
				// The list was read before the waits: a client that vanished or closed during one is left alone, its handle may be
				// another window's by now
				if (!this.IsStillPreviewed(x.Key, x.Value))
				{
					continue;
				}
				// Another program's window (a browser) is left as it is, as in MinimizeAllClients
				if (prewarmed.Contains(x.Key) || toCome.Contains(x.Key) || this._otherProgramWindows.Contains(x.Key) || this._windowManager.IsWindowMinimized(x.Key))
				{
					continue;
				}
				// A "Never minimize" client is left up
				if (this._configuration.IsPriorityClient(x.Value.Title))
				{
					continue;
				}
				if (!await this.WaitForPrewarmClientsUpLate(restoresToCome, pressAt, press, LookForOwnSwitch))
				{
					return;
				}
				// Minimized, vanished or closed during that wait: skipped too
				if (!this.IsStillPreviewed(x.Key, x.Value) || this._windowManager.IsWindowMinimized(x.Key))
				{
					continue;
				}
				LookForOwnSwitch();
				OwnSwitchQueued ownSwitch = this.OwnSwitchMayBeQueued(x.Value.Id, pendingActivation);
				// As in MinimizeAllClients: the clients with a restore of the prewarm to come are not among these
				this.AfterMinimizeAllsMinimize(x.Value, this.MinimizeWaiting(x.Value.Id, false, "minimize_all", budget, x.Key == front, ownSwitch), ownSwitch);
			}
		}

		private bool IsStillPreviewed(IntPtr handle, IThumbnailView view)
		{
			return this._thumbnailViews.TryGetValue(handle, out IThumbnailView now) && ReferenceEquals(now, view);
		}

		// Minimize all, before a client that is up is minimized: the clients with the prewarm's restore to come that are up
		// now wait until they are minimized again (PrewarmMinimizeAllWait.MAX_MS after the press at most), logged as waited,
		// minimize all late. false if the user switched or EVE-O started an activation meanwhile: then the rest is not
		// minimized (skip, minimize all undone). eachLook: run at every look of the wait (see WaitUntilRestoredAndMinimized)
		private async Task<bool> WaitForPrewarmClientsUpLate(List<(IntPtr Handle, DateTime RestorePostedAt)> restoresToCome, DateTime pressAt, (int Switches, int Activations, bool WasForeground) press, Action eachLook)
		{
			var up = restoresToCome.Where(c => this._thumbnailViews.ContainsKey(c.Handle) && !this._windowManager.IsWindowMinimized(c.Handle)).ToList();
			if (up.Count == 0)
			{
				return true;
			}

			DateTime from = this._clock.UtcNow;
			var wait = new PrewarmMinimizeAllWait(up, pressAt);
			await this.WaitUntilRestoredAndMinimized(wait, eachLook);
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

		// Looks at the clients every PrewarmMinimizeAllWait.POLL_MS until the wait is over (see PrewarmMinimizeAllWait);
		// eachLook, if any, at every look too (MinimizeAllAfterPrewarmRestores: is the pending activation's client in front)
		private async Task WaitUntilRestoredAndMinimized(PrewarmMinimizeAllWait wait, Action eachLook)
		{
			while (true)
			{
				eachLook?.Invoke();
				if (!wait.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), this._clock.UtcNow))
				{
					break;
				}
				await this._clock.Delay(PrewarmMinimizeAllWait.POLL_MS);
			}
		}
#endif
	}
}
