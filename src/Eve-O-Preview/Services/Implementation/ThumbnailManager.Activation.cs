using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Client activation, minimize/show all, following foreground, client switching and click activations
	sealed partial class ThumbnailManager
	{
		public void SetActive(KeyValuePair<IntPtr, IThumbnailView> newClient, bool byMouse = false)
		{
			IThumbnailView oldClient = this.GetActiveClient();
			this._prewarmFrontMinimize.Activated();
			this._prewarmFrontHandover.Activated();
			this.NotePrewarmActivation(newClient.Key, this._clock.UtcNow);
			this.NotePrewarmSwitchStart(newClient.Key, "key");

#if !LINUX
			var uncovered = this.UncoverAtKey(newClient.Key);
			bool uncoveredMoved = uncovered.Above.Length > 0;
#else
			bool uncoveredMoved = false;
#endif

			// Only this switch is the mouse hotkey's, not the follow of the client in front before it (see CycleNextClient)
			this.SwitchActiveClient(newClient.Key, newClient.Value.Title, false, false, uncoveredMoved, byMouse);
#if !LINUX
			if (!this._windowManager.LastForegroundRefused)
			{
				this.QueueSinksAfterSwitch(uncovered);
			}
			else
			{
				this.UndoUncover(newClient.Key, uncovered);
			}
#endif

			this.UpdateHighlightAfterSwitch(oldClient, newClient.Value);
		}

		private void UpdateHighlightAfterSwitch(IThumbnailView oldClient, IThumbnailView newClient)
		{
			if (!this._windowManager.LastForegroundRefused)
			{
				if ((oldClient != null) && (oldClient.Id != newClient.Id))
				{
					oldClient.ClearBorder();
				}
				newClient.SetHighlight();
				newClient.Refresh(false);
			}
			else
			{
				oldClient?.SetHighlight();
				oldClient?.Refresh(false);
				if (newClient != oldClient)
				{
					newClient.ClearBorder();
				}
			}
		}

#if !LINUX
		// At the key (a cycle key, a client's own hotkey or its thumbnail): the new client comes up without activation and
		// every EVE client window over it sinks away right now (a previewed window of another program over it stays where it
		// is, see SinkClient), each moved by its own thread, so a click just after the key
		// lands on the new client even while that client is still busy. Usually KeepStackOrder has put it directly under
		// the window on top of its stack (the client being left, or the last client shown on another monitor), so only
		// that window and the clients prepared in between for other keys move; a client that wasn't prepared is uncovered
		// the same way, however deep it lies. A window of another application over it: nothing extra is moved and the
		// switch works as before. The new window is another program's (previewed, not an EVE client): it is raised, and
		// nothing over it sinks, now or once the switch has completed (see KeepStackOrder).

		// Sunk: nothing left over the new window to sink once the switch has completed
		private (IntPtr[] Above, bool Sunk) UncoverAtKey(IntPtr target)
		{
			IntPtr leaving = this._activeClient.Handle;
			if (!this._configuration.CycleKeepStackOrder || (target == leaving))
			{
				return (new IntPtr[0], false);
			}

			IntPtr[] above = this._windowManager.GetWindowsAbove(target);
			this._windowManager.RaiseNoActivate(target);
			if ((above.Length > 0) && this._otherProgramWindows.Contains(target) && above.All(w => this._thumbnailViews.ContainsKey(w)))
			{
				this._lastStackMove = "other";
				return (above, true);
			}
			bool sunk = false;
			if ((above.Length > 0) && above.All(w => this._thumbnailViews.ContainsKey(w))
				&& ((above[0] != leaving) || (this._windowManager.GetForegroundWindowHandle() == leaving)))
			{
				// The lowest first, the window on top last
				for (int i = above.Length - 1; i >= 0; i--)
				{
					this.SinkClient(above[i]);
				}
				sunk = true;
			}
			this._lastStackMove = sunk ? ((above.Length == 1) ? "sink" : "sink" + above.Length) : ((above.Length == 0) ? "top" : "skip");
			return (above, sunk);
		}

		// Clients still over the new one sink once the switch has completed (KeepStackOrder); the ones sunk already don't
		private void QueueSinksAfterSwitch((IntPtr[] Above, bool Sunk) uncovered)
		{
			foreach (IntPtr w in uncovered.Above.Where(w => this._thumbnailViews.ContainsKey(w)))
			{
				this._stackPendingSinks.Remove(w);
				if (!uncovered.Sunk)
				{
					this._stackPendingSinks.Add(w);
				}
			}
		}

		// Windows refused the switch and it was dropped (GoOnAfterRefusal): the client brought up at the key goes back beneath every
		// window that was over it. The client left, raised again by SwitchActiveClient, doesn't cover it from another monitor, nor the
		// parts of it that another program's window covered. The EVE clients sunk at the key come back over it in their order; another
		// program's window is never moved, only gone beneath
		private void UndoUncover(IntPtr target, (IntPtr[] Above, bool Sunk) uncovered)
		{
			if (uncovered.Above.Length == 0)
			{
				return;
			}

			// The windows that were over it, top first, with the client left, when it was one of them, where its raise put it: on top,
			// or directly beneath the window in front when that one was over it (a raise without activation goes no higher). A client
			// left that wasn't over it (minimized, or on another monitor) is no window to go beneath: a minimized one is at the bottom
			// of the z-order until its own thread carries out its raise, and what is placed beneath it before that ends up there
			IntPtr left = this._activeClient.Handle;
			List<IntPtr> over = uncovered.Above.ToList();
			int leftAt = over.IndexOf(left);
			if ((leftAt >= 0) && this._thumbnailViews.ContainsKey(left))
			{
				int front = over.IndexOf(this._windowManager.GetForegroundWindowHandle());
				over.RemoveAt(leftAt);
				over.Insert((front >= 0) && (front < leftAt) ? front + 1 : 0, left);
			}

			// For another program's window UncoverAtKey sinks nothing, whatever it says of Sunk
			bool sunk = uncovered.Sunk && !this._otherProgramWindows.Contains(target);
			IntPtr under = IntPtr.Zero;
			foreach (IntPtr w in over)
			{
				if (sunk && (w != left) && this._thumbnailViews.ContainsKey(w) && !this._otherProgramWindows.Contains(w))
				{
					if (under == IntPtr.Zero)
					{
						this._windowManager.RaiseNoActivate(w);
					}
					else
					{
						this._windowManager.PlaceBelowNoActivate(w, under);
					}
				}
				under = w;
			}

			if (under != IntPtr.Zero)
			{
				this._windowManager.PlaceBelowNoActivate(target, under);
			}
		}
#endif

		public void MinimizeAllClients()
		{
			// When the key arrived, before anything below can wait (see MinimizeAllAfterPrewarmRestores)
			DateTime keyAt = this._clock.UtcNow;
			this.MarkBackgroundMinimizeUsed();
			// When a switch is pending to a minimized EVE client (not another program's window), post MinimizeWindowAsync
			// (ShowWindowAsync SW_MINIMIZE) so it queues behind its own posted restore. Not a "Never minimize" client, left up as
			// below: its restore comes, and a steal of it that EVE-O follows would queue one more behind this minimize (seed
			// 0x3720f0a0e)
			var pendingToMinimize = new List<IntPtr>();
			if (this._activationPending.IsPending && !this._otherProgramWindows.Contains(this._activationPending.Handle)
				&& !this.IsNeverMinimized(this._activationPending.Handle) && this._windowManager.IsWindowMinimized(this._activationPending.Handle))
			{
				pendingToMinimize.Add(this._activationPending.Handle);
			}

			foreach (IntPtr handle in this._thumbnailViews.Keys)
			{
				if (!this._otherProgramWindows.Contains(handle) && !pendingToMinimize.Contains(handle) && !this.IsNeverMinimized(handle)
					&& this._windowManager.IsWindowMinimized(handle) && this._prewarmSteal.AwaitsOwnRestore(handle))
				{
					pendingToMinimize.Add(handle);
				}
			}

			// The client of that switch, when it is up: its minimize below is posted while the switch may still be queued
			// (OwnSwitchMayBeQueued; taken before the note is cleared)
			IntPtr pendingActivation = this._activationPending.IsPending ? this._activationPending.Handle : IntPtr.Zero;
			DateTime now = this._clock.UtcNow;
			bool buttonsUp = ThumbnailManager.ClickButtonsUp();
			foreach (IntPtr handle in pendingToMinimize)
			{
				this._windowManager.MinimizeWindowAsync(handle);
				this._postedMinimizes.Sent(handle, now, wasMinimized: true, buttonsUpAtAsk: buttonsUp);
				this.NoteMinimizeAllPosted(handle, now);
				this._mouseReleaseGate.WatchActivationInput = true;
				this._prewarmSteal.MinimizeQueuedBehind(handle);
				this.WritePrewarmLog(this._thumbnailViews.TryGetValue(handle, out IThumbnailView pendingView) ? pendingView.Title : "", "minimize", "minimize all pending", "was_minimized=1");
			}

			this._activationPending.Clear();
			// The prewarm's clients first, so the client in front, once minimized, doesn't hand focus to one of them
			List<IntPtr> prewarmed = this.PrewarmBeforeMinimizeAll();
#if !LINUX
			// A restore of the prewarm to come: the others wait while it may still be queued, or until that client, seen up,
			// is minimized again
			List<(IntPtr Handle, DateTime RestorePostedAt)> restoresToCome = this.PrewarmRestoresToCome();
			if (restoresToCome.Count > 0)
			{
				this.MinimizeAllAfterPrewarmRestores(prewarmed, restoresToCome, pendingActivation, keyAt);
				return;
			}
#endif
			var budget = new MinimizeBudget();
			foreach (IntPtr handle in prewarmed)
			{
				this.MinimizeWaiting(handle, false, "minimize_all", budget, ownSwitch: this.OwnSwitchMayBeQueued(handle, pendingActivation));
			}
			// The client in front goes first of the rest, and with the message's own bound, not what is left of the budget: a
			// minimize posted instead is carried out later, and the focus would not be handed on at this point. The prewarm's
			// clients stay before it (above): its minimize hands the focus on to the client below, and that must not be one of them
			IntPtr front = this._windowManager.GetForegroundWindowHandle();
			foreach (var x in _thumbnailViews.Reverse().OrderBy(v => (v.Key == front) ? 0 : 1).ToList())
			{
				// Another program's window (a browser) is left as it is (the prewarm's own clients are minimized again above)
				if (prewarmed.Contains(x.Key) || this._otherProgramWindows.Contains(x.Key))
				{
					continue;
				}
				// A "Never minimize" client is left up
				if (this._configuration.IsPriorityClient(x.Value.Title))
				{
					continue;
				}
				// EVE-O's PR #26: a client minimized already is skipped (its minimize would wait for a busy client for nothing)
				if (this._windowManager.IsWindowMinimized(x.Value.Id))
				{
					continue;
				}
				OwnSwitchQueued ownSwitch = this.OwnSwitchMayBeQueued(x.Value.Id, pendingActivation);
				this.AfterMinimizeAllsMinimize(x.Value, this.MinimizeWaiting(x.Value.Id, false, "minimize_all", budget, x.Key == front, ownSwitch), ownSwitch);
			}
			this.PrewarmAfterMinimizeAll();
		}

		// What Minimize all's minimize of a client up leaves the steal guard:
		// - carried out, nothing of EVE-O's queued behind it: seen up just above and minimized, no restore of its own is to come
		// - not carried out in time: the minimize is on its way, and the foreground on that client lasts only until it reads it. Windows
		// promoted a client the guard had handed back from to the front while Minimize all held the UI thread (seed 0x37213dd3a): the
		// look after it took that for a hand-back not taken, accepted the steal, and the restore behind the late minimize brought the
		// client back up after the key that took it down
		private void AfterMinimizeAllsMinimize(IThumbnailView view, bool carriedOut, OwnSwitchQueued ownSwitch)
		{
			if (!carriedOut)
			{
				this._prewarmSteal.MinimizeQueuedBehind(view.Id);
			}
			else if (ownSwitch == OwnSwitchQueued.No)
			{
				this._prewarmSteal.RestoreOver(view.Id);
				this.MinimizedByMinimizeAll(view);
			}
		}

		private bool IsNeverMinimized(IntPtr handle)
		{
			return this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) && this._configuration.IsPriorityClient(view.Title);
		}

		public bool AllPreviewsHidden => this._hideAllPreviews;

		public void ToggleHideAllPreviews()
		{
			_hideAllPreviews = !_hideAllPreviews;
			this._forcedRefresh.Request();
			// Counts as one tick of the hide delay, as it always has (see RefreshThumbnails)
			RefreshThumbnails(timerTick: true);
		}
		public void RefreshMinimizedClients()
		{
			// refresh then minimize all clients if not priority clients and it minimize all setting set
			if (this._configuration.MinimizeInactiveClients)
			{
				this.MarkBackgroundMinimizeUsed();
				IntPtr foregroundWindowHandle = this._windowManager.GetForegroundWindowHandle();

				// The foreground window can be NULL in certain circumstances, such as when a window is losing activation.
				// It is safer to just skip this refresh round than to do something while the system state is undefined
				if (foregroundWindowHandle == IntPtr.Zero)
				{
					return;
				}

				// Nothing is prewarmed until the clients restored here are minimized again (see EndPrewarmRefresh); a client
				// prewarmed already is not minimized, so the refresh leaves it alone
				this._prewarmRefreshRunning = true;

				// The client of EVE-O's own switch, its activation still pending, is left alone: its restore and activation are
				// queued already, and marked here, the next round would post its minimize behind them, so the client just switched
				// to ends minimized in front. Unmarked, nothing stays behind: if it turns out not to be the front, the switch away
				// from it minimizes it as any client left. The same for the client of a refused switch, which has no such note: its
				// restore is queued all the same, and brings it to the front (PrewarmStealGuard.IsRestoring, which outlasts
				// _refusedTarget: a press ends that one, and a busy client's restore can land later)
				IntPtr pendingActivation = this._activationPending.IsPending ? this._activationPending.Handle : IntPtr.Zero;

				// Not another program's window (a browser): left as it is
				var views = this._thumbnailViews.Where(o => o.Value.Id != foregroundWindowHandle && o.Value.Id != pendingActivation && !this._prewarmSteal.IsRestoring(o.Value.Id) && !o.Value.IsPreventPreviews() && !_configuration.IsPriorityClient(o.Value.Title) && !this._otherProgramWindows.Contains(o.Key)
					&& _windowManager.IsWindowMinimized(o.Value.Id)).ToList();
				// A client still its thread's active window would take the foreground when restored (see PrewarmStealGuard): left
				// minimized, with the prewarm off too. So is a client that restores to maximized, which would come to the front
				// (the lab, r310)
				views = views.Where(entry => !this.PrewarmRefreshSkips(entry.Value)).ToList();
				foreach (var entry in views)
				{
					IThumbnailView view = entry.Value;
					this._windowManager.ShowWindowNoActivate(view.Id);
				}
				foreach (var entry in views)
				{
					IThumbnailView view = entry.Value;
					view.SetToMinimize(true);
				}
			}

		}

		// At a key, MinimizeHoldsAtKey instead
		private bool MinimizePendingFor(IntPtr handle)
		{
			if (handle == IntPtr.Zero)
			{
				return false;
			}

			DateTime now = this._clock.UtcNow;
			DateTime? lastPress = this._mouseReleaseGate.ActivationInput.LastPress;
			// A click button down or let go since that press may have been down at the ask, the press only its first look
			if (lastPress >= this.LastClickRelease(now))
			{
				lastPress = this.PressAgainstMinimize(lastPress);
			}
			return (((this._postedMinimizes.Count > 0) && this._postedMinimizes.IsPending(handle, now, lastPress))
				|| ((this._lateMinimizes.Count > 0) && this._lateMinimizes.IsPending(handle, now, lastPress)))
				&& this.MinimizeHoldsPastCtrlClick(handle);
		}

		// A press as LateMinimizes.IsPending is to read it. That counts a press only past PRESS_MARGIN_MS after the minimize was
		// asked, for the key whose switch asked it, its press seen a little late. Later than that margin after the last
		// activation it is no key's own: any press after the ask counts, moved on by the margin for IsPending. Before, Alt+Tab
		// to a client within the margin of its lazy minimize (seed 0x3720f1c6e: carried out between two looks, so the note
		// stayed on the client up in front) was not followed for as long as that note lasts, and the next key went on from the
		// client before. A Ctrl+click in the margin handed the foreground to a client whose minimize then stood (0x37210c7ea).
		// Alt held since before the watch came on reads as such a press at its first look: the client is then followed and
		// restored behind its minimize, as after a press past the margin
		private DateTime? PressAgainstMinimize(DateTime? press)
		{
			return (press.HasValue && this._prewarmSteal.IsPastLastActivation(press.Value)) ? press.Value.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS) : press;
		}

		// A minimize of this client EVE-O posted, or stopped waiting for, that may still be to come (LateMinimizes.IsPending with
		// no press), and the player's click since it was asked (LateMinimizes.HoldsAtKey no longer holds, as at a key): the client
		// in front is the one the player clicked into, and RestoreBehindPendingMinimize takes that minimize. A press with no click
		// (Alt) says nothing of this client: one up in front by the restore of EVE-O's own switch, queued ahead of Minimize all's
		// minimize, is left to that minimize (Review2P02MinimizeAllUndoneTests, MinimizeAllUndone904Tests)
		private bool ClickedIntoBeforeItsMinimize(IntPtr handle)
		{
			DateTime now = this._clock.UtcNow;
			DateTime? lastRelease = this.LastClickRelease(now);
			DateTime? lastPress = this._mouseReleaseGate.ActivationInput.LastPress;
			return ClickedSinceTheAsk(this._postedMinimizes) || ClickedSinceTheAsk(this._lateMinimizes);

			bool ClickedSinceTheAsk(LateMinimizes minimizes)
			{
				return (minimizes.Count > 0) && minimizes.IsPending(handle, now) && !minimizes.HoldsAtKey(handle, now, lastRelease, lastPress);
			}
		}

		// restorePosted: an ActivateWindow for this switch on another thread (the thumbnail path, LINUX path only now) posted a restore already.
		// keepLeftUp: the client being left is not minimized (a steal EVE-O follows, see AcceptPrewarmSteal)
		private void SwitchActiveClient(IntPtr foregroundClientHandle, string foregroundClientTitle, bool restorePosted = false, bool keepLeftUp = false)
		{
			this.SwitchActiveClient(foregroundClientHandle, foregroundClientTitle, restorePosted, keepLeftUp, false, false);
		}

		// followsForeground: the follow of a client found in front (ThumbnailManager.Follow.cs). The Linux build then starts no
		// wmctrl for it: the window is in front already, and a wmctrl that failed would drop the follow
		private void SwitchActiveClient(IntPtr foregroundClientHandle, string foregroundClientTitle, bool restorePosted, bool keepLeftUp, bool uncoveredMoved, bool byMouse, bool followsForeground = false)
		{
			// Check if any actions are needed
			this._foregroundRefusal = "";
			if ((this._activeClient.Handle == foregroundClientHandle)
				&& (this._windowManager.GetForegroundWindowHandle() == foregroundClientHandle))
			{
				// Nothing about the switch changed, but a minimize of this very client may still be on its way: a busy client in
				// front, its Ctrl+click or Minimize all minimize not carried out in time (MinimizeWaiting), which the refresh's
				// follow lets through only after the player's press (MinimizePendingFor). After a click into it the restore behind
				// it is still owed: before, the client the player had just clicked into carried out that minimize and ended
				// minimized
				if (this.ClickedIntoBeforeItsMinimize(foregroundClientHandle))
				{
					this.RestoreBehindPendingMinimize(foregroundClientHandle, "switch");
#if !LINUX
					// No activation of this switch comes to end it
					this._restoreBehindMinimizeFor = IntPtr.Zero;
#endif
				}
				return;
			}

			// The client being left, while it still has the foreground: the activation below takes it
			this.KeepFocusMarkersOf(this._activeClient.Handle);

			// The cycle groups' places first (KeepPlace): the prewarm's decisions below (PrewarmKeepsLeftClient) follow them
			this.NoteCycleGroupPlaces(this._activeClient);

			// Before the new client is restored: was it minimized, and did EVE-O start this switch (see PrewarmAfterSwitch)
			var prewarmSwitch = this.TakePrewarmSwitchStart(foregroundClientHandle, foregroundClientTitle);
			bool reminimizePending = this.IsPrewarmReminimizePending(foregroundClientHandle);
#if !LINUX
			// Before the pending minimize below is dealt with: a client that didn't carry out a minimize lately is hung or busy
			bool seenHung = this.SeenHungRecently(foregroundClientHandle);
			// Before the activation: Windows can name a busy client in front at once (see ResolvePendingReminimize)
			bool alreadyInFront = reminimizePending && (this._windowManager.GetForegroundWindowHandle() == foregroundClientHandle);
#endif
			// A switch EVE-O didn't start (EVE-O's own ones did this at their activation, see NotePrewarmActivation)
			this.RestoreBehindPendingMinimize(foregroundClientHandle, "switch");

			this._windowManager.LastForegroundRefused = false;
#if LINUX
			if (!followsForeground || (this._windowManager.GetForegroundWindowHandle() != foregroundClientHandle)
				|| this._windowManager.IsWindowMinimized(foregroundClientHandle))
			{
				this._windowManager.ActivateWindow(foregroundClientHandle, this.WindowTitleOf(foregroundClientHandle, foregroundClientTitle), true);
			}
#else
			this._windowManager.ActivateWindow(foregroundClientHandle, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif

#if LINUX
            if (this._windowManager.LastForegroundRefused)
#else
			if (this._windowManager.LastForegroundRefused && !this.GoOnAfterRefusal(foregroundClientHandle, foregroundClientTitle, seenHung, ref restorePosted, ref prewarmSwitch, byMouse))
#endif
			{
#if !LINUX
				if (uncoveredMoved && this._thumbnailViews.ContainsKey(this._activeClient.Handle) && (this._activeClient.Handle != foregroundClientHandle))
				{
					this._windowManager.RaiseNoActivate(this._activeClient.Handle);
				}
				this._restoreBehindMinimizeFor = IntPtr.Zero;
#endif
				this.InvalidatePredictionsCache();
				return;
			}

#if !LINUX
			this._restoreBehindMinimizeFor = IntPtr.Zero;
#endif
			this.NoteCycleGroupPlaces((foregroundClientHandle, foregroundClientTitle));

#if !LINUX
			if (reminimizePending)
			{
				this.ResolvePendingReminimize(foregroundClientHandle, foregroundClientTitle, restorePosted || this._windowManager.LastActivateRestored, prewarmSwitch.Via, alreadyInFront);
				// Either way the client goes through that minimize and a restore: a new first frame
				prewarmSwitch.WasMinimized = true;
			}
#endif

			// The client being left is the next one in the cycle from the new client: kept restored (see UpdatePrewarm)
			(IntPtr Handle, string Title) left = this._activeClient;
			bool keepLeft = this.PrewarmKeepsLeftClient((foregroundClientHandle, foregroundClientTitle));

			// Minimize the currently active client if needed; not another program's window (a browser), which is left as it is, nor
			// a window with no live preview (closed, or in its vanish grace): its handle may be another window's by now
			if (this._configuration.MinimizeInactiveClients && this._thumbnailViews.ContainsKey(this._activeClient.Handle)
				&& !this._configuration.IsPriorityClient(this._activeClient.Title) && !keepLeft && !keepLeftUp
				&& !this._otherProgramWindows.Contains(this._activeClient.Handle)
				&& (this._activeClient.Handle != foregroundClientHandle))
			{
				var view = GetClientByPointer(this._activeClient.Handle);
#if !LINUX
				if (this._prewarmSteal.AwaitsRestore(this._activeClient.Handle) || (this._refusedTarget != IntPtr.Zero)
					|| (this._prewarmSteal.AwaitsOwnRestore(this._activeClient.Handle) && this._windowManager.IsWindowMinimized(this._activeClient.Handle)))
#else
                if (this._prewarmSteal.AwaitsRestore(this._activeClient.Handle)
                    || (this._prewarmSteal.AwaitsOwnRestore(this._activeClient.Handle) && this._windowManager.IsWindowMinimized(this._activeClient.Handle)))
#endif
				{
					// Its restore from its own switch is still to come (or its activation, up at its switch, and no look
					// since), or a refused switch's restore is still in flight (the client left keeps foreground until
					// target takes it): minimized once seen up and not in the foreground (see PrewarmStealGuard)
					this._prewarmSteal.MinimizeWhenUp(this._activeClient.Handle, this._clock.UtcNow, "switch");
				}
				else if (!this.LeftByItsCtrlClick(this._activeClient.Handle) && !this.LeftByMinimizeAll(this._activeClient.Handle))
				{
					if ((this._activeClient.Handle != IntPtr.Zero) && (foregroundClientHandle != IntPtr.Zero)
						&& this._windowManager.Overlaps(this._activeClient.Handle, foregroundClientHandle))
					{
						this._windowManager.PlaceBelowNoActivate(this._activeClient.Handle, foregroundClientHandle);
					}

					if (_configuration.UseLazyMinimize)
					{
						view?.SetToMinimize(true);
					}
					else if ((view != null) && this.PrewarmEnabled)
					{
						this.MinimizeAfterHandover(view);
					}
					else
					{
						bool wasMinimized = this._windowManager.IsWindowMinimized(this._activeClient.Handle);
						this._windowManager.MinimizeWindowNoActivate(this._activeClient.Handle, this._configuration.EffectiveWindowsAnimationStyle);
						this._postedMinimizes.Sent(this._activeClient.Handle, this._clock.UtcNow, wasMinimized, buttonsUpAtAsk: ThumbnailManager.ClickButtonsUp());
						this._mouseReleaseGate.WatchActivationInput = true;
						this.WritePrewarmLog(this._activeClient.Title, "minimize", "switch", "was_minimized=" + (wasMinimized ? "1" : "0"));
					}
				}
			}
			// The client just left sinks to the bottom of the client stack once the switch has completed (KeepStackOrder)
			if (this._activeClient.Handle != foregroundClientHandle)
			{
				this._stackPendingSinks.Remove(this._activeClient.Handle);
				this._stackPendingSinks.Add(this._activeClient.Handle);
			}
			this._activeClient = (foregroundClientHandle, foregroundClientTitle);
			this._minimizedByCtrlClick = IntPtr.Zero;
			this._minimizedByMinimizeAll.Clear();
			this.InvalidatePredictionsCache();
			// The client in front now is never one to minimize lazily: a flag left from a switch away from it (switched back
			// before the lazy minimize's round) would minimize it under the next window that comes to the front. Not cleared
			// on "is the foreground" in MinimizeRequiredClients: the client just left can still be the foreground while this
			// switch's activation is on its way
			this.GetClientByPointer(foregroundClientHandle)?.SetToMinimize(false);
			// The markers that stay until their client is looked at end here, or, while the client has not taken the foreground yet, at the
			// thumbnail refresh or the switch away from it, whichever comes first
			this.KeepFocusMarkersOf(foregroundClientHandle);
			// The client left hears of it now: back in front before the next refresh, its time in front is a new one
			if (left.Handle != foregroundClientHandle)
			{
				this.KeepFocusMarkersOf(left.Handle);
			}

			this.WakeGameLogForSwitch();
			// A preview hidden while its client is in front gets no refresh then
			if (this._configuration.HideActiveClientThumbnail || this._hideAllPreviews)
			{
				this.GetClientByPointer(foregroundClientHandle)?.Refresh(false);
			}
			this.NoteActivationPending(foregroundClientHandle);

			this.PrewarmAfterSwitch(left, keepLeft, prewarmSwitch);
			this.UpdatePriorityBoost();

			this.SaveForegroundClientLayout(foregroundClientHandle, foregroundClientTitle);

			// The previews come back with the switch, not up to one tick later (only a look, see CheckPreviewLayers)
			this.CheckPreviewLayers("switch");
		}

		// Asks a client's preview now whether its until-focus markers end (IGameLogPreview.KeepFocusMarkers). A client that comes to the front
		// and is left again between two thumbnail refreshes (ThumbnailRefreshPeriod) is in front at none of them, and its marker would go on
		// waiting: so each activation asks for the client being left before it takes the foreground from it
		private void KeepFocusMarkersOf(IntPtr handle)
		{
			(this.GetClientByPointer(handle) as IGameLogPreview)?.KeepFocusMarkers();
		}

		// Checks whether currently active window belongs to an EVE client or its thumbnail
		private bool IsClientWindowActive(IntPtr windowHandle)
		{
			if (windowHandle == IntPtr.Zero)
			{
				return false;
			}

			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				IThumbnailView view = entry.Value;

				if (view.IsKnownHandle(windowHandle))
				{
					return true;
				}
			}

			return false;
		}

	}
}
