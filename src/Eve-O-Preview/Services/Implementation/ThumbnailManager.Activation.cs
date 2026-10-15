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
				this._uncoveredMoved = false;
				return (new IntPtr[0], false);
			}

			IntPtr[] above = this._windowManager.GetWindowsAbove(target);
			this._windowManager.RaiseNoActivate(target);
			this._uncoveredMoved = above.Length > 0;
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

        private bool MinimizePendingFor(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return false;
            }

            DateTime now = this._clock.UtcNow;
            return ((this._postedMinimizes.Count > 0) && this._postedMinimizes.IsPending(handle, now))
                || ((this._lateMinimizes.Count > 0) && this._lateMinimizes.IsPending(handle, now));
        }

		// restorePosted: an ActivateWindow for this switch on another thread (the thumbnail path, LINUX path only now) posted a restore already.
		// keepLeftUp: the client being left is not minimized (a steal EVE-O follows, see AcceptPrewarmSteal)
		private void SwitchActiveClient(IntPtr foregroundClientHandle, string foregroundClientTitle, bool restorePosted = false, bool keepLeftUp = false)
		{
			// Check if any actions are needed
			this._foregroundRefusal = "";
			if ((this._activeClient.Handle == foregroundClientHandle)
				&& (this._windowManager.GetForegroundWindowHandle() == foregroundClientHandle))
			{
#if !LINUX
				this._uncoveredMoved = false;
#endif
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
            bool seenHung = this.SeenHungRecently(foregroundClientHandle);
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
#if !LINUX
                if (this._uncoveredMoved && (this._activeClient.Handle != IntPtr.Zero) && (this._activeClient.Handle != foregroundClientHandle))
                {
                    this._windowManager.RaiseNoActivate(this._activeClient.Handle);
                }
#endif
#if !LINUX
                this._uncoveredMoved = false;
#endif
                this.InvalidatePredictionsCache();
                return;
            }
#if !LINUX
            this._uncoveredMoved = false;
#endif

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
