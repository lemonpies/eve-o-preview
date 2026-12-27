using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	sealed partial class ThumbnailManager
	{
		private void ThumbnailViewFocused(IntPtr id)
		{
			if ((id == this._hoveredThumbnail) || !this._thumbnailViews.TryGetValue(id, out IThumbnailView view) || !view.IsActive)
			{
				return;
			}

			// The pointer is over this thumbnail now, even if another one still has the hover effect: e.g. this one was
			// shown on top of it under a resting pointer, and the other one's mouse-leave comes later or never
			this.EndHoverEffect();
			// At most one preview is zoomed: any other that is (left so by a path that skipped its zoom's end) is put back
			this.UnzoomAll(null);

			this._hoveredThumbnail = id;

			view.SetTopMost(true);
			view.SetOpacity(1.0);

			if (this._configuration.ThumbnailZoomEnabled && !view.IsPreventPreviews())
			{
				this.ThumbnailZoomIn(view);
			}
		}

		// Puts back every zoomed preview but `keep`: none may stay enlarged without the hover, nor beside another's
		private void UnzoomAll(IThumbnailView keep)
		{
			foreach (IThumbnailView view in this._thumbnailViews.Values.ToList())
			{
				if (view.IsZoomed && view != keep)
				{
					this.ThumbnailZoomOut(view);
				}
			}
		}

		private void ThumbnailViewLostFocus(IntPtr id)
		{
			// A late mouse-leave from a thumbnail the hover effect has already moved away from is ignored
			if (id != this._hoveredThumbnail)
			{
				return;
			}

			this.EndHoverEffect();
		}

		// Ends the hover effect, if a thumbnail has it
		private void EndHoverEffect()
		{
			if (this._thumbnailViews.TryGetValue(this._hoveredThumbnail, out IThumbnailView view))
			{
				// Whatever the setting says now: a zoom the setting's change left on must end too (a no-op when not zoomed)
				this.ThumbnailZoomOut(view);

				view.SetOpacity(this._configuration.GetThumbnailOpacity(view.Title));
			}

			this._hoveredThumbnail = IntPtr.Zero;
		}

		private void ThumbnailActivated(IntPtr id, string via = "thumbnail")
		{
			IThumbnailView view = this._thumbnailViews[id];
			if ((via == "hotkey") && !this.IsNameCurrent(id))
			{
				// The entry's window shows another title since the last refresh, which takes the key from it: it goes nowhere, as a cycle
				// key passes the window over. A click on the preview is on what it shows, and goes on
				return;
			}

			// A client's own hotkey on a mouse button (the switch comes later, see GoOnAfterRefusal)
			bool byMouse = (via == "hotkey") && HotkeyHandler.PressedByMouse;
			this.CancelWaitingCycle(view.Title);
			// The later pick wins over a client's own hotkey still waiting for the mouse release (see PickAfterMouseRelease)
			this.CancelWaitingPick(view.Title);
			// A client the user brought to the front since EVE-O's last look is the one this pick leaves (with a thumbnail
			// click EVE-O's thumbnail has the foreground: nothing to follow)
			this.FollowForegroundAtKey(via);
			this._prewarmFrontMinimize.Activated();
			this._prewarmFrontHandover.Activated();
			this.NotePrewarmActivation(view.Id, this._clock.UtcNow);
#if LINUX
			int activation = this._prewarmSteal.Activations;
#endif

			// Picked by its own hotkey or thumbnail: remembered for PredictNextClients, and uncovered at once like the
			// client of a cycle key (see UncoverAtKey). Every pick is the snapshot's last pick, not only those of a client with a hotkey
			this._lastPickedTitle = view.Title;
			if (this._configuration.GetClientHotkey(view.Title) != Keys.None)
			{
				this._clientPickLastUse[view.Title] = ++this._keyUses;
				this.InvalidatePredictionsCache();
			}

			// A client's own hotkey while a click is in progress (a button down, or up less than the settle time) switches once
			// the click is over, as a cycle key does (see PickAfterMouseRelease). A click on a preview has ended its own click
			bool waits = (via == "hotkey") && !this._mouseReleaseGate.IsSafeToSwitch(ThumbnailManager.CYCLE_MOUSE_RELEASE_SETTLE_MS);

#if !LINUX
			(IntPtr[] Above, bool Sunk) uncovered = (new IntPtr[0], false);
			// The row written for this pick, for the line that follows it when Windows refuses the switch
			((DateTime KeyTime, bool DownAtKey, long SinceReleaseAtKey) Press, string From, string Stack, long? QueuedMs)? picked = null;
#endif
			if (view.Id != this._activeClient.Handle)
			{
				this.NotePrewarmSwitchStart(view.Id, via);
#if !LINUX
				var press = (KeyTime: this._clock.Now, DownAtKey: MouseReleaseGate.IsClickButtonDown(), SinceReleaseAtKey: this._mouseReleaseGate.MsSinceRelease());
				string from = this._activeClient.Title;
				this._lastStackMove = "";
				// A pick that waits moves the stack once its wait is over, as a cycle key does (CycleNextClient): a move now could
				// disturb the click
				if (!waits)
				{
					uncovered = this.UncoverAtKey(view.Id);
				}
				long? queuedMs = (via == "hotkey") ? (long?)HotkeyHandler.LastQueuedMs : null;
				ThumbnailManager.WriteCycleLog(press, press.KeyTime, "", 1, from, view.Title, "", this._lastStackMove, "picked", queuedMs: queuedMs);
				picked = (press, from, this._lastStackMove, queuedMs);
#endif
			}
			else
			{
				this.ResumePrewarmAfterUserAction(this._clock.UtcNow);
			}

			if (waits)
			{
				this.PickAfterMouseRelease(view, SwitchToPicked);
				return;
			}

			SwitchToPicked();

			// The switch to the client picked, at the key or once the click is over
			void SwitchToPicked()
			{
#if !LINUX
				if (waits && (view.Id != this._activeClient.Handle))
				{
					this._lastStackMove = "";
					uncovered = this.UncoverAtKey(view.Id);
					if (picked != null)
					{
						picked = (picked.Value.Press, picked.Value.From, this._lastStackMove, picked.Value.QueuedMs);
					}
				}
#endif
				IntPtr upAtPick = this._windowManager.IsWindowMinimized(view.Id) ? IntPtr.Zero : view.Id;
#if LINUX
				// Did the ActivateWindow below post a restore (see SwitchActiveClient); read on its own thread
				bool restorePosted = false;
				// Before that thread takes the foreground from the client being left: SwitchActiveClient asks too late for it here
				this.KeepFocusMarkersOf(this._activeClient.Handle);
				this._platform.Run(() =>
					{
						this._windowManager.ActivateWindow(view.Id, view.WindowTitle, true);
						restorePosted = this._windowManager.LastActivateRestored;
					})
					.ContinueWith((task) =>
					{
						// This code should be executed on UI thread
						// Another client's activation EVE-O started meanwhile (another key right after this one) came first:
						// its switch stands, and this client isn't switched to or activated again (see PickSuperseded)
						if (this._prewarmSteal.SupersededSince(activation, view.Id))
						{
							this.PickSuperseded(view, restorePosted);
							return;
						}
						IThumbnailView left = this.GetActiveClient();
						this.SwitchActiveClient(view.Id, view.Title, restorePosted, false, false, byMouse);
						this.UpdateHighlightAfterSwitch(left, view);
						if (!this._windowManager.LastForegroundRefused)
						{
							this.UpdateClientLayouts(upAtPick);
						}
					}, TaskScheduler.FromCurrentSynchronizationContext());
#else
				IThumbnailView left = this.GetActiveClient();
				this.SwitchActiveClient(view.Id, view.Title, false, false, uncovered.Above.Length > 0, byMouse);
				this.UpdateHighlightAfterSwitch(left, view);

				// The pick's row was written at the key, before Windows took the activation: a refusal gets a line of its own
				if ((picked != null) && (this._foregroundRefusal.Length > 0))
				{
					DateTime now = this._clock.Now;
					ThumbnailManager.WriteCycleLog(picked.Value.Press, now, "", 1, picked.Value.From, view.Title, this._foregroundRefusal, picked.Value.Stack, "picked", queuedMs: picked.Value.QueuedMs);
				}
				if (!this._windowManager.LastForegroundRefused)
				{
					this.QueueSinksAfterSwitch(uncovered);
					this.UpdateClientLayouts(upAtPick);
				}
				else
				{
					this.UndoUncover(view.Id, uncovered);
				}
#endif
			}
		}

		// The client picked by its own hotkey that waits for the mouse release, or null; a later pick cancels it, and a cycle key
		// pressed meanwhile waits for it (CycleAfterMouseRelease)
		private PickWaiting _pickWaiting;
		// How often a pick's wait looks at the buttons again: it ends at most this much after the settle time, never sooner. Not
		// the cycle key's 1 ms: a client's own key pressed while a cycle key waits (the FC key during a click) would double the
		// UI thread's looks for the rest of that wait (the L1 Gate's idle cost, I11, went over its bound on harness4/suite.yaml
		// seed 14 with 1 ms)
		private const int PICK_MOUSE_RELEASE_POLL_MS = 5;

		private sealed class PickWaiting
		{
			public PickWaiting(string title, (DateTime KeyTime, bool DownAtKey, long SinceReleaseAtKey) press, long queuedMs)
			{
				this.Title = title;
				this.Press = press;
				this.QueuedMs = queuedMs;
			}

			public string Title { get; }
			public (DateTime KeyTime, bool DownAtKey, long SinceReleaseAtKey) Press { get; }
			public long QueuedMs { get; }
			public bool Cancelled { get; set; }
			// Set once the pick has switched, or ended without: a cycle key waiting for it goes on then, on a later turn of the
			// UI thread's loop, not inside the pick's own call
			public TaskCompletionSource<bool> Done { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		}

		// A client's own hotkey pressed while a click is in progress: EVE fires a button on its release, so a switch before it
		// takes the focus from the client the click was made in and the click is lost (measured for cycle keys, section 1; the
		// review matrix, bin 3 of p04, found the hotkey pick without the wait). The switch waits until the button has been up
		// CYCLE_MOUSE_RELEASE_SETTLE_MS, at most CYCLE_MOUSE_RELEASE_MAX_WAIT_MS, as a cycle key's does. The follow, the
		// prewarm's note and the "picked" row were done at the key; the stack moves come after the wait. The prewarm waits too
		// (_isWaitingForMouseRelease). Only the left and right buttons are waited for, so a middle or side button hotkey isn't
		// held back by its own press
		private async void PickAfterMouseRelease(IThumbnailView view, Action switchToPicked)
		{
			var waiting = new PickWaiting(view.Title,
				(KeyTime: this._clock.Now, DownAtKey: MouseReleaseGate.IsClickButtonDown(), SinceReleaseAtKey: this._mouseReleaseGate.MsSinceRelease()),
				HotkeyHandler.LastQueuedMs);
			this._pickWaiting = waiting;
			try
			{
				await this._mouseReleaseGate.WaitUntilSafeAsync(ThumbnailManager.CYCLE_MOUSE_RELEASE_SETTLE_MS, ThumbnailManager.CYCLE_MOUSE_RELEASE_MAX_WAIT_MS,
					ThumbnailManager.PICK_MOUSE_RELEASE_POLL_MS);
				// Cancelled by a later pick, or the client gone meanwhile: no switch
				if (waiting.Cancelled || !this._thumbnailViews.TryGetValue(view.Id, out IThumbnailView current) || !ReferenceEquals(current, view))
				{
					return;
				}

				switchToPicked();
			}
			finally
			{
				if (ReferenceEquals(this._pickWaiting, waiting))
				{
					this._pickWaiting = null;
				}
				waiting.Done.TrySetResult(true);
			}
		}

		// A client picked by its own hotkey or thumbnail wins over a pick still waiting for the mouse release: the later pick is
		// the player's choice, as a pick wins over a waiting cycle key (CancelWaitingCycle). Written as the cycle log's
		// cancelled row: to is the client picked now, target the client of the pick cancelled
		private void CancelWaitingPick(string pickedClient)
		{
			PickWaiting waiting = this._pickWaiting;
			if ((waiting == null) || waiting.Cancelled)
			{
				return;
			}

			waiting.Cancelled = true;
			this._pickWaiting = null;
			ThumbnailManager.WriteCycleLog(waiting.Press, this._clock.Now, "", 1, this._activeClient.Title, pickedClient, "", "", "cancelled", waiting.QueuedMs, null, waiting.Title);
		}

#if LINUX
        // A client picked by its thumbnail or own hotkey whose switch an activation EVE-O started for another client (a key
        // right after it) superseded: that key's switch ran first, while this one waited for the activation on the pool
        // thread. Seen on the lab PC (r029): run then, this switch activated the client a second time, and it took the
        // foreground from the later key's client once its thread got to it. Now the client ends as when the keys come far
        // enough apart for its switch to run first: not activated again, its group's place noted (KeepPlace, then the
        // client in front's again), and with Minimize inactive clients minimized as the client that later switch left, once
        // up (its restore from the pool thread may still be queued; should it take the foreground, the steal guard armed at
        // that later activation hands it back, see PrewarmStealGuard)
        private void PickSuperseded(IThumbnailView view, bool restorePosted)
        {
            // Not switched to: no longer a switch EVE-O started (PrewarmSwitchPending), so the foreground on it later is
            // followed at a key as any other (see FollowForegroundAtKey)
            if (this._prewarmSwitchStart.Handle == view.Id)
            {
                this._prewarmSwitchStart = (IntPtr.Zero, false, null, default(DateTime));
            }

            if (!this._thumbnailViews.ContainsKey(view.Id) || (view.Id == this._activeClient.Handle))
            {
                return;
            }

            this.NoteCycleGroupPlaces((view.Id, view.Title));
            this.NoteCycleGroupPlaces(this._activeClient);
            bool minimize = this._configuration.MinimizeInactiveClients && !this._configuration.IsPriorityClient(view.Title) && !this.IsKeptByPrewarm(view.Id)
                && !this.IsOtherProgramWindow(view);
            if (minimize)
            {
                this._prewarmSteal.MinimizeWhenUp(view.Id, this._clock.UtcNow);
            }
            this.WritePrewarmLog(view.Title, "skip", "superseded switch", "restore_posted=" + (restorePosted ? "1" : "0") + " minimize=" + (minimize ? "1" : "0") + " front=" + this._activeClient.Title);
            this.RefreshThumbnails();
        }
#endif

		// When a preview last took a Ctrl+click (see MinimizeHoldsPastCtrlClick)
		private DateTime? _lastCtrlClick;

		// Ctrl+Shift+click switches to the last previewed window of another program that was in front (ExecutablesToPreview,
		// such as a browser): a window EVE-O doesn't preview is never activated or restored by it
		private void NoteSwitchOutTarget(IntPtr foreground)
		{
			if (this._otherProgramWindows.Contains(foreground))
			{
				this._externalApplication = foreground;
			}
		}

		private async void ThumbnailDeactivated(IntPtr id, bool switchOut)
		{
			if (switchOut)
			{
				// Only while that window is still previewed: once it has closed or lost its preview, nothing is switched to
				if (!this._otherProgramWindows.Contains(this._externalApplication))
				{
					return;
				}
				// No SwitchActiveClient for this one: the client in front is left here
				this.KeepFocusMarkersOf(this._activeClient.Handle);
#if LINUX
				// The window's own title: Wine compatibility mode's wmctrl finds a window by its title, and a null title drops
				// the switch (WineActivateWindow)
				this._windowManager.ActivateWindow(this._externalApplication, this.WindowTitleOf(this._externalApplication, null), true);
#else
				this._windowManager.ActivateWindow(this._externalApplication, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif
			}
			else
			{
				if (!this._thumbnailViews.TryGetValue(id, out IThumbnailView view))
				{
					return;
				}

				// Ctrl+click is not among the uses allowed on another program's window ("Nothing else on other programs'
				// windows"): its preview takes no minimize and no prewarm bookkeeping
				if (this.IsOtherProgramWindow(view))
				{
					return;
				}

				DateTime clickedAt = this._clock.UtcNow;
				this._lastCtrlClick = clickedAt;

				// The client in front had the foreground until this click, which gave it to the thumbnail (see
				// PrewarmFrontHandover; a look during the click's own change of the foreground doesn't count, see Seen)
				var atClick = this._prewarmFrontHandover.AtClick(view.Id, this._windowManager.GetForegroundWindowHandle());
				bool frontHadForeground = this.PrewarmEnabled && (view.Id == this._activeClient.Handle) && atClick.Had;

				// The client in front: Windows would activate the next window down once it is minimized, which is the
				// prewarmed client. The prewarm's clients are minimized first (see PrewarmBeforeFrontMinimize)
				List<IntPtr> reminimized = this.PrewarmBeforeFrontMinimize(view.Id);
				if (reminimized.Count > 0)
				{
					// Undone meanwhile (a switch, or an activation such as a plain click on the same thumbnail): not
					// minimized, as the later action would have won when the minimize came at the click
					var click = this.NotePrewarmFrontMinimize(this._windowManager.GetForegroundWindowHandle() == view.Id, clickedAt);
					DateTime clickAt = this._clock.UtcNow;
					await this.WaitUntilMinimized(reminimized);
					if (!this._thumbnailViews.ContainsKey(view.Id))
					{
						return;
					}

					string undone = this._prewarmFrontMinimize.Undone(click, this._windowManager.GetForegroundWindowHandle() == view.Id);
					if (undone != null)
					{
						this.WritePrewarmLog(view.Title, "skip", "front minimize undone", "by=" + undone + " waited_ms=" + (int)(this._clock.UtcNow - clickAt).TotalMilliseconds);
						return;
					}
				}

				var next = (frontHadForeground && !this._windowManager.IsWindowMinimized(view.Id)) ? this.PrewarmHandoverTarget(view.Id) : (IntPtr.Zero, null);
				// Posted (or sent and posted once more) when EVE-O's own switch to the client may still be queued: the click's
				// minimize then comes after it
				bool minimized = this.MinimizeWaiting(view.Id, true, "ctrl_click", ownSwitch: this.OwnSwitchMayBeQueued(view.Id));
				if (this.PrewarmEnabled && (view.Id == this._activeClient.Handle))
				{
					if (!minimized)
					{
						// Not carried out within the timeout (the client busy or hung): the handover assumes the client
						// minimized when the call returns, so none is armed; the client may still minimize later
						this.WritePrewarmLog(view.Title, "handover", "none", "since_minimize_ms=0 why=minimize_late front=" + view.Title);
					}
					else
					{
						// A restore of it without a switch is followed by its first frame (see ObservePrewarmFrontRestore)
						this._prewarmFrontRestore.Minimized();
						if (frontHadForeground)
						{
							this._prewarmFrontHandover.Minimized(view.Id, next.Target, this._clock.UtcNow, next.Rejected, atClick.SawNone);
						}
						else
						{
							// Another window had the foreground before the click: nothing to follow or hand over (logged, so every
							// Ctrl+click on the client in front has its handover line)
							this.WritePrewarmLog(view.Title, "handover", "none", "since_minimize_ms=0 why=not_foreground front=" + view.Title);
						}
					}
				}
				if (!this.PrewarmFrontHandoverLook(this._windowManager.GetForegroundWindowHandle()))
				{
					this.RefreshThumbnails();
				}
			}
		}

		// The first client below the client in front (the window Windows activates when the client in front is minimized
		// while it has the foreground, and the clients below it) that EVE-O keeps up (PrewarmFrontHandover.TargetRejected:
		// with Minimize inactive clients on, a priority client), walked past the clients EVE-O is about to minimize (the
		// client just left, its lazy minimize pending, directly under the client in front). The walk stops at the first
		// window that isn't a client. IntPtr.Zero if there is none, with why the first client was not taken (null: no
		// client next down)
		private (IntPtr Target, string Rejected) PrewarmHandoverTarget(IntPtr front)
		{
			string firstRejected = null;
			IntPtr below = front;
			// Each step lands on a client, so at most one step per client
			for (int step = 0; step < this._thumbnailViews.Count; step++)
			{
				below = this._windowManager.GetFirstVisibleWindowBelow(below);
				if ((below == IntPtr.Zero) || !this._thumbnailViews.TryGetValue(below, out IThumbnailView view))
				{
					break;
				}

				string rejected = PrewarmFrontHandover.TargetRejected(this._configuration.MinimizeInactiveClients, this._configuration.IsPriorityClient(view.Title),
					this.IsKeptByPrewarm(below), this._prewarmReminimizes.IsPending(below, this._clock.UtcNow), view.IsMinimizeIfRequired());
				if (rejected == null)
				{
					return (below, null);
				}
				firstRejected = firstRejected ?? rejected;
			}

			return (IntPtr.Zero, firstRejected);
		}

		// Why EVE-O doesn't follow the client Windows handed the foreground to after a Ctrl+click minimized the client in
		// front (PrewarmFrontHandover.FollowRejected); null if it does
		private string PrewarmFollowRejected(IntPtr client)
		{
			if (!this._thumbnailViews.TryGetValue(client, out IThumbnailView view) || (view == null))
			{
				return null;
			}

			return PrewarmFrontHandover.FollowRejected(this.IsKeptByPrewarm(client), this._prewarmReminimizes.IsPending(client, this._clock.UtcNow), view.IsMinimizeIfRequired());
		}

		// After a Ctrl+click minimized the client in front, one look at the foreground (see PrewarmFrontHandover): a client
		// Windows handed it to is followed at once, unless EVE-O is about to minimize it; then, or with EVE-O's own window
		// still in front, the first client below the client in front EVE-O keeps up gets it. true if EVE-O switched
		private bool PrewarmFrontHandoverLook(IntPtr foreground)
		{
			if (!this._prewarmFrontHandover.Pending)
			{
				return false;
			}

			PrewarmFrontHandover.Foreground kind = (foreground == IntPtr.Zero) ? PrewarmFrontHandover.Foreground.None
				: this._thumbnailViews.ContainsKey(foreground) ? PrewarmFrontHandover.Foreground.Client
				: (this.IsClientWindowActive(foreground) || this.IsOwnWindow(foreground)) ? PrewarmFrontHandover.Foreground.Own
				: PrewarmFrontHandover.Foreground.Other;
			DateTime now = this._clock.UtcNow;
			// look_saw_none: the last look before the click saw no foreground window (see PrewarmFrontHandover.Seen)
			string since = "since_minimize_ms=" + this._prewarmFrontHandover.SinceMs(now) + (this._prewarmFrontHandover.LookSawNone ? " look_saw_none=1" : "");
			string front = " front=" + this._activeClient.Title;
			IntPtr target = this._prewarmFrontHandover.Target;
			string clientRejected = (kind == PrewarmFrontHandover.Foreground.Client) ? this.PrewarmFollowRejected(foreground) : null;
			switch (this._prewarmFrontHandover.Look(kind, foreground, now, clientRejected))
			{
				case PrewarmFrontHandover.Step.Follow:
					string followedTitle = this._thumbnailViews[foreground].Title;
					this.RefreshThumbnails();
					// After the refresh's follow, which can still decline it (a minimize pending for it): followed=0 then
					bool followed = this._activeClient.Handle == foreground;
					this.WritePrewarmLog(followedTitle, "handover", "followed", since + " followed=" + (followed ? "1" : "0") + front);
					return followed;
				case PrewarmFrontHandover.Step.HandOver:
					if (!this._thumbnailViews.TryGetValue(target, out IThumbnailView view) || this._windowManager.IsWindowMinimized(target))
					{
						this.WritePrewarmLog(this._activeClient.Title, "handover", "none", since + " why=next_gone" + front);
						return false;
					}
					this.NotePrewarmActivation(target, now);
					this.NotePrewarmSwitchStart(target, "handover");
					this._windowManager.LastForegroundRefused = false;
					this.SwitchActiveClient(target, view.Title);
					// The refusal's outcome as the cycle log writes it (GoOnAfterRefusal clears LastForegroundRefused when the switch
					// goes on), and whether the switch was made: a refused switch to a priority client is dropped
					string refusal = (this._foregroundRefusal.Length > 0) ? this._foregroundRefusal : (this._windowManager.LastForegroundRefused ? ThumbnailManager.REFUSED : "0");
					string handedOver = (this._activeClient.Handle == target) ? "handed over" : "not handed over";
					// why=<token>_followed: Windows handed the foreground to a client EVE-O is about to minimize, not followed
					string why = (this._prewarmFrontHandover.Why != null) ? " why=" + this._prewarmFrontHandover.Why : "";
					this.WritePrewarmLog(view.Title, "handover", handedOver, since + " foreground_refused=" + refusal + why + front);
					this.RefreshThumbnails();
					return true;
				case PrewarmFrontHandover.Step.Done:
					this.WritePrewarmLog(this._activeClient.Title, "handover", "none", since + " why=" + this._prewarmFrontHandover.Why + front);
					return false;
				default:
					return false;
			}
		}

	}
}
