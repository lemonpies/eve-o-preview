using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using MediatR;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Rectangle = System.Drawing.Rectangle;

namespace EveOPreview.Services
{
	// Client activation, minimize/show all, following foreground, client switching and click activations
	sealed partial class ThumbnailManager
	{
		public void SetActive(KeyValuePair<IntPtr, IThumbnailView> newClient)
		{
			System.Diagnostics.Debug.WriteLine($"SetActive {newClient.Value.Title}");

			IThumbnailView oldClient = this.GetActiveClient();
			this._prewarmFrontMinimize.Activated();
			this._prewarmFrontHandover.Activated();
			this.NotePrewarmActivation(newClient.Key, this._clock.UtcNow);
			this.NotePrewarmSwitchStart(newClient.Key, "key");

#if !LINUX
			var uncovered = this.UncoverAtKey(newClient.Key);
#endif

			// Only this switch is the mouse hotkey's, not the follow of the client in front before it (see CycleNextClient)
			this._mouseSwitch = this._mousePress;
			try
			{
				this.SwitchActiveClient(newClient.Key, newClient.Value.Title);
			}
			finally
			{
				this._mouseSwitch = false;
			}
#if !LINUX
			if (!this._windowManager.LastForegroundRefused)
			{
				this.QueueSinksAfterSwitch(uncovered);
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
		// every client window over it sinks away right now, each moved by its own thread, so a click just after the key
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
#endif

		public void MinimizeAllClients()
		{
			this.MarkBackgroundMinimizeUsed();
			// The prewarm's clients first, so the client in front, once minimized, doesn't hand focus to one of them
			List<IntPtr> prewarmed = this.PrewarmBeforeMinimizeAll();
#if !LINUX
			// A restore of the prewarm to come: the others wait while it may still be queued, or until that client, seen up,
			// is minimized again
			List<(IntPtr Handle, DateTime RestorePostedAt)> restoresToCome = this.PrewarmRestoresToCome();
			if (restoresToCome.Count > 0)
			{
				this.MinimizeAllAfterPrewarmRestores(prewarmed, restoresToCome);
				return;
			}
#endif
			var budget = new MinimizeBudget();
			foreach (IntPtr handle in prewarmed)
			{
				this.MinimizeWaiting(handle, false, "minimize_all", budget);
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
				// heavy's PR #26: a client minimized already is skipped (its minimize would wait for a busy client for nothing)
				if (this._windowManager.IsWindowMinimized(x.Value.Id))
				{
					continue;
				}
				this.MinimizeWaiting(x.Value.Id, false, "minimize_all", budget, x.Key == front);
			}
			this.PrewarmAfterMinimizeAll();
		}
		public void ToggleHideAllPreviews()
		{
			_hideAllPreviews = !_hideAllPreviews;
			this._forcedRefresh.Request();
			RefreshThumbnails();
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

				string foregroundWindowTitle = null;

				// Check if the foreground window handle is one of the known handles for client windows or their thumbnails
				bool isClientWindow = this.IsClientWindowActive(foregroundWindowHandle);
				bool isMainWindowActive = this.IsMainWindowActive(foregroundWindowHandle);

				if (foregroundWindowHandle == this._activeClient.Handle)
				{
					foregroundWindowTitle = this._activeClient.Title;
				}
				else if (this._thumbnailViews.TryGetValue(foregroundWindowHandle, out IThumbnailView foregroundView))
				{
					// This code will work only on Alt+Tab switch between clients
					foregroundWindowTitle = foregroundView.Title;
				}

                // Not another program's window (a browser): left as it is
                var views = this._thumbnailViews.Where(o => o.Value.Id != foregroundWindowHandle && !_configuration.IsPriorityClient(o.Value.Title) && !this._otherProgramWindows.Contains(o.Key)
                    && _windowManager.IsWindowMinimized(o.Value.Id)).ToList();
				// A client still its thread's active window would take the foreground when restored (see PrewarmStealGuard): left
				// minimized, with the prewarm off too
				views = views.Where(entry => !this.PrewarmRefreshSkips(entry.Value)).ToList();
				foreach (var entry in views)
				{
					IThumbnailView view = entry.Value;
					if (view.Id != foregroundWindowHandle && !view.IsPreventPreviews() )
					{
						this._windowManager.ShowWindowNoActivate(view.Id);
					}
				}
				//this._clock.Sleep(35);
				foreach (var entry in views)
				{
					IThumbnailView view = entry.Value;
					if (view.Id != foregroundWindowHandle && !view.IsPreventPreviews())
					{
                        view.SetToMinimize(true);
					}
				}
			}

		}
		public void ShowAllClients()
		{
			this._prewarmSteal.Activated();
			foreach (var x in _thumbnailViews.Reverse())
			{
#if LINUX
			this._windowManager.ActivateWindow(x.Value.Id, x.Value.WindowTitle, true);
#else
				this._windowManager.ActivateWindow(x.Value.Id, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif
			}
		}

        // The thumbnail refresh's look at the foreground (not NULL): a client in front that EVE-O doesn't have in front, a
        // switch EVE-O didn't start (a click into it, Alt+Tab, Windows handing the focus on), is followed as a switch. No
        // need to minimize EVE clients when switching out to a non-EVE window (like a thumbnail). A client the prewarm
        // restored that took the foreground without a switch, or a switch's late restore, is not one either (see
        // PrewarmForegroundStolen, which also judges the client in front)
        private void FollowForeground(IntPtr foreground)
        {
#if !LINUX
            if (this.RefusedSwitchInFlight(foreground))
            {
                return;
            }
#endif
            if (this.ActivationHoldsForeground(foreground, "refresh"))
            {
                return;
            }

            string title = null;
            if (foreground == this._activeClient.Handle)
            {
                title = this._activeClient.Title;
            }
            else if (this._thumbnailViews.TryGetValue(foreground, out IThumbnailView foregroundView))
            {
                // This code will work only on Alt+Tab switch between clients
                title = foregroundView.Title;
            }

            if (!string.IsNullOrEmpty(title) && !this.PrewarmForegroundStolen(foreground))
            {
                this.SwitchActiveClient(foreground, title);
            }
        }

        // A key (a cycle key, or a client's own hotkey or thumbnail: via), before EVE-O works out where it goes: the
        // foreground on another client than the one EVE-O has in front, from a switch EVE-O didn't start, is followed
        // first, as the thumbnail refresh would at its next round (ThumbnailRefreshPeriod, 500 ms by default). Before, a
        // key within that time went on from the client EVE-O had in front before (SW-08: 5 to 6, Alt+Tab to 5, the key went
        // to 7), and with Minimize inactive EVE clients the client the user had brought to the front stayed up behind the
        // new one. Not followed (see ForegroundFollow.AtKeyRejected): no foreground window (a switch's activation on its
        // way: fast keys chain as before), a minimized client, the client of a pick EVE-O activated and hasn't switched to
        // yet (this key supersedes it, see PickSuperseded), a client the steal guard has armed (a late activation or
        // restore of an earlier switch's client, a client restored ahead: left to the guard's next look). A Ctrl+click
        // handover waiting for its look takes its own follow step. The same window calls as the refresh's follow
        // (SwitchActiveClient)
        private void FollowForegroundAtKey(string via)
        {
            IntPtr foreground = this._windowManager.GetForegroundWindowHandle();
#if !LINUX
            // The client a refused mouse hotkey's switch left, still in front until the restore of the client switched to is
            // carried out: the key goes on from that client
            if (this.RefusedSwitchInFlight(foreground))
            {
                return;
            }
#endif
            // The same for the client of a switch whose activation is still on its way: the key goes on from that client
            if (this.ActivationHoldsForeground(foreground, via))
            {
                return;
            }

            bool isClient = this._thumbnailViews.TryGetValue(foreground, out IThumbnailView view) && !string.IsNullOrEmpty(view.Title);
            string rejected = ForegroundFollow.AtKeyRejected(foreground, this._activeClient.Handle, isClient, isClient && this._windowManager.IsWindowMinimized(foreground),
                this.PrewarmSwitchPending(this._clock.UtcNow), this._prewarmSteal.IsArmedFor(foreground));
            if (rejected != null)
            {
                return;
            }

            string from = this._activeClient.Title;
            if (this._prewarmFrontHandover.Pending && this.PrewarmFrontHandoverLook(foreground))
            {
                return;
            }
            // Its highlight goes now, not at the next refresh (the key's own switch clears the followed client's)
            IThumbnailView left = this.GetActiveClient();
            this.SwitchActiveClient(foreground, view.Title);
            left?.ClearBorder();
            this.WritePrewarmLog(view.Title, "followed", "at key", "via=" + via + " from=" + from);
        }

		// restorePosted: an ActivateWindow for this switch on another thread (the thumbnail path) posted a restore already.
		// keepLeftUp: the client being left is not minimized (a steal EVE-O follows, see AcceptPrewarmSteal)
		private void SwitchActiveClient(IntPtr foregroundClientHandle, string foregroundClientTitle, bool restorePosted = false, bool keepLeftUp = false)
		{
			// Check if any actions are needed
			this._foregroundRefusal = "";
			if ((this._activeClient.Handle == foregroundClientHandle)
				&& (this._windowManager.GetForegroundWindowHandle() == foregroundClientHandle))
			{
				return;
			}
			System.Diagnostics.Debug.WriteLine($"SwitchActiveClient {foregroundClientTitle}");

			// The cycle groups' places first (KeepPlace): the prewarm's decisions below (PrewarmKeepsLeftClient) follow them
			this.NoteCycleGroupPlaces(this._activeClient);

            // Before the new client is restored: was it minimized, and did EVE-O start this switch (see PrewarmAfterSwitch)
            var prewarmSwitch = this.TakePrewarmSwitchStart(foregroundClientHandle, foregroundClientTitle);
            bool reminimizePending = this.IsPrewarmReminimizePending(foregroundClientHandle);
#if !LINUX
            // Before the pending minimize below is dealt with: a client that didn't carry out a minimize lately is hung or busy
            bool seenHung = this._mouseSwitch && this.SeenHungRecently(foregroundClientHandle);
#endif
            // A switch EVE-O didn't start (EVE-O's own ones did this at their activation, see NotePrewarmActivation)
            this.RestoreBehindPendingMinimize(foregroundClientHandle, "switch");

            this._windowManager.LastForegroundRefused = false;
#if LINUX
   			    this._windowManager.ActivateWindow(foregroundClientHandle, this.WindowTitleOf(foregroundClientHandle, foregroundClientTitle), true);
#else
			this._windowManager.ActivateWindow(foregroundClientHandle, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif

#if LINUX
            if (this._windowManager.LastForegroundRefused)
#else
            if (this._windowManager.LastForegroundRefused && !this.GoOnAfterRefusal(foregroundClientHandle, foregroundClientTitle, seenHung, ref restorePosted, ref prewarmSwitch))
#endif
            {
                this.InvalidatePredictionsCache();
                return;
            }

            this.NoteCycleGroupPlaces((foregroundClientHandle, foregroundClientTitle));

#if !LINUX
            if (reminimizePending)
            {
                this.ResolvePendingReminimize(foregroundClientHandle, foregroundClientTitle, restorePosted || this._windowManager.LastActivateRestored, prewarmSwitch.Via);
                // Either way the client goes through that minimize and a restore: a new first frame
                prewarmSwitch.WasMinimized = true;
            }
#endif

            // The client being left is the next one in the cycle from the new client: kept restored (see UpdatePrewarm)
            (IntPtr Handle, string Title) left = this._activeClient;
            bool keepLeft = this.PrewarmKeepsLeftClient((foregroundClientHandle, foregroundClientTitle));

            // Minimize the currently active client if needed; not another program's window (a browser), which is left as it is
            if (this._configuration.MinimizeInactiveClients && !this._configuration.IsPriorityClient(this._activeClient.Title) && !keepLeft && !keepLeftUp
                && !this._otherProgramWindows.Contains(this._activeClient.Handle)
                && (this._activeClient.Handle != foregroundClientHandle))
            {
                // System.Diagnostics.Debug.WriteLine($"Calling MinimizeWindow {this._activeClient.Title}");
                //					this._windowManager.MinimizeWindow(this._activeClient.Handle, this._configuration.EffectiveWindowsAnimationStyle, false);
                var view = GetClientByPointer(this._activeClient.Handle);
                if (this._prewarmSteal.AwaitsRestore(this._activeClient.Handle))
                {
                    // Its restore from its own switch is still to come (or its activation, up at its switch, and no look
                    // since), and this switch supersedes it: minimized once seen up and not in the foreground (see
                    // PrewarmStealGuard)
                    this._prewarmSteal.MinimizeWhenUp(this._activeClient.Handle, this._clock.UtcNow);
                }
                else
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
                    else
                    {
                        bool wasMinimized = this._windowManager.IsWindowMinimized(this._activeClient.Handle);
                        this._windowManager.MinimizeWindowNoActivate(this._activeClient.Handle, this._configuration.EffectiveWindowsAnimationStyle);
                        this._postedMinimizes.Sent(this._activeClient.Handle, this._clock.UtcNow, wasMinimized);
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
			this.InvalidatePredictionsCache();
			// The client in front now is never one to minimize lazily: a flag left from a switch away from it (switched back
			// before the lazy minimize's round) would minimize it under the next window that comes to the front. Not cleared
			// on "is the foreground" in MinimizeRequiredClients: the client just left can still be the foreground while this
			// switch's activation is on its way
			this.GetClientByPointer(foregroundClientHandle)?.SetToMinimize(false);
			this.NoteActivationPending(foregroundClientHandle);

			this.PrewarmAfterSwitch(left, keepLeft, prewarmSwitch);
			this.UpdatePriorityBoost();

			this.SaveForegroundClientLayout(foregroundClientHandle, foregroundClientTitle);
        }

#if !LINUX
        // Windows refused the SetForegroundWindow of a switch (the foreground lock): true if the switch goes on all the same.
        // Windows gives the foreground to the process that got the last input, and a button the mouse hook swallowed isn't input
        // that EVE-O got: a mouse hotkey's press after the user's own input to a client (a click, a modifier key) is refused,
        // where a key registered with RegisterHotKey is not. A refusal leaves the client only active in its own thread, and a
        // window that is minimized is restored by the restore ActivateWindow posts, which brings it to the front (the lab,
        // r068: mouse-release-wait). So for a mouse hotkey's switch:
        // - a client that was minimized is restored already: the switch goes on as one that restored it
        // - a client that is up, shown and not cloaked is minimized by the minimize message EVE-O sends for its other minimizes,
        //   and then restored through ActivateWindow, as above; the client comes back with a new first frame (it is flagged so,
        //   see PrewarmAfterSwitch). Not a priority client, never minimized by EVE-O, nor another program's window, nor one
        //   that didn't carry out a minimize lately (the wait for the message holds the UI thread up)
        // - a client that doesn't carry out the minimize message in time keeps it queued, and would be left minimized by it
        //   once it reads its queue: a restore is posted behind it and the switch goes on, so the client ends restored
        // The client left keeps the foreground until the restore is carried out: that is noted (_refusedFront), so the follow of
        // the foreground doesn't take it for the user's switch back, and the steal guard looks after the restore as for any
        // switch's. A key's press is as before: dropped, logged (foreground_refused 1). The outcome is in _foregroundRefusal
        // for the cycle log and, for a mouse hotkey, in the mouse hotkey log
        private bool GoOnAfterRefusal(IntPtr handle, string title, bool seenHung, ref bool restorePosted, ref (bool WasMinimized, string Via, bool LeftMinimized) prewarmSwitch)
        {
            this._foregroundRefusal = ThumbnailManager.REFUSED;
            if (!this._mouseSwitch)
            {
                return false;
            }

            DateTime now = this._clock.UtcNow;
            IntPtr front = this._windowManager.GetForegroundWindowHandle();
            string how;
            bool goOn = false;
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
                // Its minimize stays queued and would be carried out later, with the switch dropped: a restore behind it, so the
                // client ends restored, the switch going on (the restore, carried out then, brings it to the front). The note of
                // the late minimize is forgotten: the restore covers it
                DateTime late = this._clock.UtcNow;
                this._seenHung[handle] = late;
                this._windowManager.RestoreWindowAsync(handle);
                this._lateMinimizes.TakePending(handle, late);
                restorePosted = true;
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
                now = this._clock.UtcNow;
                this._windowManager.LastForegroundRefused = false;
                // Its restore is still to be carried out: the steal guard looks after it, and the client in front now isn't
                // followed back to until it has been
                this._prewarmSteal.RestorePosted(handle, now);
                if ((front != IntPtr.Zero) && (front != handle))
                {
                    this._refusedFront = front;
                    this._refusedTarget = handle;
                    this._refusedAt = now;
                }
            }

            MouseHotkeyHook.Note("foreground refused", title + ": " + how);
            return goOn;
        }

        // After a switch's activation (SwitchActiveClient): the client has not taken the foreground yet (it is busy or hung, so
        // the foreground is none or another window until it reads its queue): noted, so the foreground that Windows hands to
        // another client meanwhile, as the client left is minimized, is not followed as a switch the user made (see
        // ActivationPending). Not for a switch Windows refused: GoOnAfterRefusal has its own note. The user's input is
        // watched from now, as it ends the hold
        private void NoteActivationPending(IntPtr handle)
        {
            if ((handle == IntPtr.Zero) || (this._foregroundRefusal.Length > 0) || (this._windowManager.GetForegroundWindowHandle() == handle))
            {
                this._activationPending.Clear();
                return;
            }

            this._activationPending.Started(handle, this._clock.UtcNow);
            this._mouseReleaseGate.WatchActivationInput = true;
        }

        // Every stack timer tick: the client of a pending activation has the foreground, or is gone, or too long has passed
        private void ObserveActivationPending()
        {
            if (this._activationPending.IsPending)
            {
                IntPtr handle = this._activationPending.Handle;
                this._activationPending.Observe(this._windowManager.GetForegroundWindowHandle(), this._thumbnailViews.ContainsKey(handle), this._clock.UtcNow);
            }
        }

        // Is this foreground (not NULL) the fallout of an activation EVE-O started and the client hasn't carried out, rather
        // than a switch to follow? Then true, and logged once. The client in front instead is left up for now, and minimized
        // like the client a later switch superseded (MinimizeWhenUp) once the client of the activation is in front: it was in
        // front and is no longer
        private bool ActivationHoldsForeground(IntPtr foreground, string via)
        {
            if (!this._activationPending.IsPending)
            {
                return false;
            }

            IntPtr pending = this._activationPending.Handle;
            if (!this._activationPending.Holds(foreground, this._thumbnailViews.ContainsKey(pending), this._clock.UtcNow, this._mouseReleaseGate.ActivationInput.LastPress))
            {
                return false;
            }

            bool isClient = this._thumbnailViews.TryGetValue(foreground, out IThumbnailView held);
            if (isClient)
            {
                this._prewarmSteal.MinimizeWhenUp(foreground, this._clock.UtcNow);
            }
            if (this._activationPending.TakeFirstHold())
            {
                this.WritePrewarmLog(isClient ? held.Title : "", "skip", "activation pending", "via=" + via + " front=" + this._activeClient.Title);
            }
            return true;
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
                this._refusedTarget = IntPtr.Zero;
                this._refusedFront = IntPtr.Zero;
                return false;
            }

            return foreground == this._refusedFront;
        }
#endif

        private void ThumbnailViewFocused(IntPtr id)
        {
            if ((id == this._hoveredThumbnail) || !this._thumbnailViews.TryGetValue(id, out IThumbnailView view) || !view.IsActive)
            {
                return;
            }

            // The pointer is over this thumbnail now, even if another one still has the hover effect: e.g. this one was
            // shown on top of it under a resting pointer, and the other one's mouse-leave comes later or never
            this.EndHoverEffect();

            this._hoveredThumbnail = id;

            view.SetTopMost(true);
            view.SetOpacity(1.0);

            if (this._configuration.ThumbnailZoomEnabled && !view.IsPreventPreviews())
            {
                this.ThumbnailZoomIn(view);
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
                if (this._configuration.ThumbnailZoomEnabled)
                {
                    this.ThumbnailZoomOut(view);
                }

                view.SetOpacity(this._configuration.ThumbnailOpacity);
            }

            this._hoveredThumbnail = IntPtr.Zero;
        }

        private void ThumbnailActivated(IntPtr id, string via = "thumbnail")
        {
            IThumbnailView view = this._thumbnailViews[id];

			System.Diagnostics.Debug.WriteLine($"ThumbnailActivated {view.Title}");

			// A client's own hotkey on a mouse button (the switch comes later, see GoOnAfterRefusal)
			bool byMouse = (via == "hotkey") && HotkeyHandler.PressedByMouse;
			this.CancelWaitingCycle(view.Title);
			// A client the user brought to the front since EVE-O's last look is the one this pick leaves (with a thumbnail
			// click EVE-O's thumbnail has the foreground: nothing to follow)
			this.FollowForegroundAtKey(via);
			this._prewarmFrontMinimize.Activated();
			this._prewarmFrontHandover.Activated();
			this.NotePrewarmActivation(view.Id, this._clock.UtcNow);
			int activation = this._prewarmSteal.Activations;

			// Picked by its own hotkey or thumbnail: remembered for PredictNextClients, and uncovered at once like the
			// client of a cycle key (see UncoverAtKey)
#if !LINUX
			(IntPtr[] Above, bool Sunk) uncovered = (new IntPtr[0], false);
			// The row written for this pick, for the line that follows it when Windows refuses the switch
			((DateTime KeyTime, bool DownAtKey, long SinceReleaseAtKey) Press, string From, string Stack)? picked = null;
#endif
			if (view.Id != this._activeClient.Handle)
			{
				if (this._configuration.GetClientHotkey(view.Title) != Keys.None)
				{
					this._clientPickLastUse[view.Title] = ++this._keyUses;
					this.InvalidatePredictionsCache();
				}
				this.NotePrewarmSwitchStart(view.Id, via);
#if !LINUX
				var press = (KeyTime: this._clock.Now, DownAtKey: MouseReleaseGate.IsClickButtonDown(), SinceReleaseAtKey: this._mouseReleaseGate.MsSinceRelease());
				string from = this._activeClient.Title;
				this._lastStackMove = "";
				uncovered = this.UncoverAtKey(view.Id);
				ThumbnailManager.WriteCycleLog(press, press.KeyTime, "", 1, from, view.Title, "", this._lastStackMove, "picked");
				picked = (press, from, this._lastStackMove);
#endif
			}

			// Did the ActivateWindow below post a restore (see SwitchActiveClient); read on its own thread
			bool restorePosted = false;
			IntPtr upAtPick = this._windowManager.IsWindowMinimized(view.Id) ? IntPtr.Zero : view.Id;
			this._platform.Run(() =>
				{
#if LINUX
					this._windowManager.ActivateWindow(view.Id, view.WindowTitle, true);
#else
					this._windowManager.ActivateWindow(view.Id, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif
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
                    this._mouseSwitch = byMouse;
                    try
                    {
                        this.SwitchActiveClient(view.Id, view.Title, restorePosted);
                    }
                    finally
                    {
                        this._mouseSwitch = false;
                    }
                    this.UpdateHighlightAfterSwitch(left, view);
#if !LINUX
                    // The pick's row was written at the key, before Windows took the activation: a refusal gets a line of its own
                    if ((picked != null) && (this._foregroundRefusal.Length > 0))
                    {
                        DateTime now = this._clock.Now;
                        ThumbnailManager.WriteCycleLog(picked.Value.Press, now, "", 1, picked.Value.From, view.Title, this._foregroundRefusal, picked.Value.Stack, "picked");
                    }
                    if (!this._windowManager.LastForegroundRefused)
                    {
                        this.QueueSinksAfterSwitch(uncovered);
                    }
#endif
                    if (!this._windowManager.LastForegroundRefused)
                    {
                        this._layoutShowTarget = upAtPick;
                        try
                        {
                            this.UpdateClientLayouts();
                        }
                        finally
                        {
                            this._layoutShowTarget = IntPtr.Zero;
                        }
                    }
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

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

		private async void ThumbnailDeactivated(IntPtr id, bool switchOut)
		{
			System.Diagnostics.Debug.WriteLine($"ThumbnailDeactivated");

			if (switchOut)
			{
#if LINUX
				this._windowManager.ActivateWindow(this._externalApplication, null, true);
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
                    var click = this._prewarmFrontMinimize.Note(this._windowManager.GetForegroundWindowHandle() == view.Id);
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
                bool minimized = this.MinimizeWaiting(view.Id, true, "ctrl_click");
                if (this.PrewarmEnabled && (view.Id == this._activeClient.Handle))
                {
                    // A restore of it without a switch is followed by its first frame (see ObservePrewarmFrontRestore)
                    if (minimized)
                    {
                        this._prewarmFrontRestore.Minimized();
                    }
                    if (!minimized)
                    {
                        // Not carried out within the timeout (the client busy or hung): the handover assumes the client
                        // minimized when the call returns, so none is armed; the client may still minimize later
                        this.WritePrewarmLog(view.Title, "handover", "none", "since_minimize_ms=0 why=minimize_late front=" + view.Title);
                    }
                    else if (frontHadForeground)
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
                if (!this.PrewarmFrontHandoverLook(this._windowManager.GetForegroundWindowHandle()))
                {
                    this.RefreshThumbnails();
                }
            }
        }

        // The client next down under the client in front (the window Windows activates when the client in front is
        // minimized while it has the foreground), if it is one EVE-O keeps up (PrewarmFrontHandover.TargetRejected: with
        // Minimize inactive clients on, a priority client); IntPtr.Zero otherwise, with why (null: no client next down)
        private (IntPtr Target, string Rejected) PrewarmHandoverTarget(IntPtr front)
        {
            IntPtr below = this._windowManager.GetFirstVisibleWindowBelow(front);
            if ((below == IntPtr.Zero) || !this._thumbnailViews.TryGetValue(below, out IThumbnailView view))
            {
                return (IntPtr.Zero, null);
            }

            string rejected = PrewarmFrontHandover.TargetRejected(this._configuration.MinimizeInactiveClients, this._configuration.IsPriorityClient(view.Title),
                this.IsKeptByPrewarm(below), this._prewarmReminimizes.IsPending(below, this._clock.UtcNow), view.IsMinimizeIfRequired());
            return (rejected == null) ? (below, null) : (IntPtr.Zero, rejected);
        }

        // After a Ctrl+click minimized the client in front, one look at the foreground (see PrewarmFrontHandover): a client
        // Windows handed it to is followed at once; with EVE-O's own window still in front, the client next down gets
        // it. true if EVE-O switched
        private bool PrewarmFrontHandoverLook(IntPtr foreground)
        {
            if (!this._prewarmFrontHandover.Pending)
            {
                return false;
            }

            PrewarmFrontHandover.Foreground kind = (foreground == IntPtr.Zero) ? PrewarmFrontHandover.Foreground.None
                : this._thumbnailViews.ContainsKey(foreground) ? PrewarmFrontHandover.Foreground.Client
                : (this.IsClientWindowActive(foreground) || this.IsMainWindowActive(foreground)) ? PrewarmFrontHandover.Foreground.Own
                : PrewarmFrontHandover.Foreground.Other;
            DateTime now = this._clock.UtcNow;
            // look_saw_none: the last look before the click saw no foreground window (see PrewarmFrontHandover.Seen)
            string since = "since_minimize_ms=" + this._prewarmFrontHandover.SinceMs(now) + (this._prewarmFrontHandover.LookSawNone ? " look_saw_none=1" : "");
            string front = " front=" + this._activeClient.Title;
            IntPtr target = this._prewarmFrontHandover.Target;
            switch (this._prewarmFrontHandover.Look(kind, foreground, now))
            {
                case PrewarmFrontHandover.Step.Follow:
                    this.WritePrewarmLog(this._thumbnailViews[foreground].Title, "handover", "followed", since + front);
                    this.RefreshThumbnails();
                    return this._activeClient.Handle == foreground;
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
                    bool refused = this._windowManager.LastForegroundRefused;
                    this.WritePrewarmLog(view.Title, "handover", "handed over", since + " foreground_refused=" + (refused ? "1" : "0") + front);
                    this.RefreshThumbnails();
                    return true;
                case PrewarmFrontHandover.Step.Done:
                    this.WritePrewarmLog(this._activeClient.Title, "handover", "none", since + " why=" + this._prewarmFrontHandover.Why + front);
                    return false;
                default:
                    return false;
            }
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

        // Check whether the currently active window belongs to EVE-O-Preview itself
        private bool IsMainWindowActive(IntPtr windowHandle)
        {
            return (this._processMonitor.GetMainProcess().Handle == windowHandle);
        }

	}
}
