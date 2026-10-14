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
#if LINUX
			int activation = this._prewarmSteal.Activations;
#endif

			// Picked by its own hotkey or thumbnail: remembered for PredictNextClients, and uncovered at once like the
			// client of a cycle key (see UncoverAtKey)
#if !LINUX
			(IntPtr[] Above, bool Sunk) uncovered = (new IntPtr[0], false);
			// The row written for this pick, for the line that follows it when Windows refuses the switch
			((DateTime KeyTime, bool DownAtKey, long SinceReleaseAtKey) Press, string From, string Stack, long? QueuedMs)? picked = null;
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
				long? queuedMs = (via == "hotkey") ? (long?)HotkeyHandler.LastQueuedMs : null;
				ThumbnailManager.WriteCycleLog(press, press.KeyTime, "", 1, from, view.Title, "", this._lastStackMove, "picked", queuedMs: queuedMs);
				picked = (press, from, this._lastStackMove, queuedMs);
#endif
			}

			IntPtr upAtPick = this._windowManager.IsWindowMinimized(view.Id) ? IntPtr.Zero : view.Id;
#if LINUX
			// Did the ActivateWindow below post a restore (see SwitchActiveClient); read on its own thread
			bool restorePosted = false;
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
#else
			IThumbnailView left = this.GetActiveClient();
			this._mouseSwitch = byMouse;
			try
			{
				this.SwitchActiveClient(view.Id, view.Title);
			}
			finally
			{
				this._mouseSwitch = false;
			}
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
			}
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
#endif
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

	}
}
