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
	// Window stack order and sinking clients in cycle order
	sealed partial class ThumbnailManager
	{
        // Keeps the stacked clients in cycle order, by window z-order only (no activation, no input):
        // - once a switch has completed, the client just left sinks to the bottom of the run of clients below it, never
        //   past a non-EVE window, so over a cycle the stack becomes: current, next, the one after, ...
        // - the clients the keys would switch to next (every group's forward and backward key and every client's own
        //   hotkey, such as a fleet commander's; see PredictNextClients) are placed directly under the window on top of
        //   their stack, the most likely first, at most STACK_MAX_DEPTH deep. A stack is the pile of clients on one spot
        //   (usually one monitor), so a client on another monitor goes under the last client shown there. This repairs
        //   the order at once after any detour (FC hotkey, another group's key, backward key, alt-tab)
        // SetActive can then uncover the next client at the key press even while it is busy. Moves happen only while the
        // active client really is in front, and only under an EVE client's window that is on top, so they stay hidden.
        // Another program's window previewed through ExecutablesToPreview (such as a browser) may cover the clients only
        // in part, so with one in front nothing sinks, and a stack with one on top is left alone. Runs on the UI thread
        // every STACK_TIMER_MS.
        private void KeepStackOrder()
        {
#if !LINUX
            IntPtr foreground = this._windowManager.GetForegroundWindowHandle();
            if ((foreground != IntPtr.Zero) && (foreground != this._activeClient.Handle) && this._thumbnailViews.ContainsKey(foreground))
            {
                if (!this._prewarmFrontHandover.Pending && !this._prewarmSteal.IsArmedFor(foreground) && !this.MinimizePendingFor(foreground))
                {
                    this.FollowForeground(foreground);
                }
            }

            if (!this._configuration.CycleKeepStackOrder)
            {
                this._stackSettled = null;
                return;
            }

            IntPtr active = this._activeClient.Handle;
            if ((active == IntPtr.Zero) || !this._thumbnailViews.ContainsKey(active) || (foreground != active))
            {
                this._stackSettled = null;
                return;
            }

            // Another program's window in front: the clients left sink no further, since they would show where it doesn't
            // cover them
            if (this._otherProgramWindows.Contains(active))
            {
                this._stackPendingSinks.Clear();
            }

            // Only within the new client's stack: a client left for one on another monitor stays on top of its own
            // monitor, and steps aside when a key brings up the client prepared under it
            foreach (IntPtr left in this._stackPendingSinks.ToList())
            {
                this._stackSettled = null;
                this._stackPendingSinks.Remove(left);
                if ((left != active) && this._thumbnailViews.ContainsKey(left) && this._windowManager.Overlaps(left, active))
                {
                    this.SinkClient(left);
                }
            }

            var predictions = this.PredictNextClients();
            var targets = new List<IThumbnailView>();
            var seen = new HashSet<IntPtr>();
            if (this.PrewarmEnabled)
            {
                foreach (IThumbnailView chainView in this.PredictPrewarmChain(this._activeClient, this.PrewarmDepth))
                {
                    if ((chainView.Id != active) && !this._windowManager.IsWindowMinimized(chainView.Id) && seen.Add(chainView.Id))
                    {
                        targets.Add(chainView);
                    }
                }
            }
            foreach (IThumbnailView next in predictions.Select(p => p.View))
            {
                if ((next.Id != active) && !this._windowManager.IsWindowMinimized(next.Id) && seen.Add(next.Id))
                {
                    targets.Add(next);
                }
            }

            if (targets.Count == 0)
            {
                this._stackSettled = null;
                return;
            }

            // One look at the z-order for all of them. A tick that moved nothing, with the predictions and the look as they
            // were then, would find the same and move nothing again
            StackSnapshot snapshot = this._windowManager.CaptureStackSnapshot(targets.Select(t => t.Id).ToList());
            var settled = this._stackSettled;
            if (settled.HasValue && ReferenceEquals(settled.Value.Predictions, predictions) && snapshot.IsSameAs(settled.Value.Snapshot))
            {
                return;
            }

            bool moved = false;

            // Window on top of a stack -> that window and the clients placed under it so far, top first (see ClientStacks.Pile)
            var piles = new Dictionary<IntPtr, List<IntPtr>>();
            foreach (IThumbnailView next in targets)
            {
                // Left alone when already on top of its stack, or another application's window is on top (also a previewed
                // one), or its pile is full; nothing to move when the pile so far lies over it already
                IntPtr[] above = snapshot.GetWindowsAbove(next.Id);
                var spot = ClientStacks.Pile(piles, next.Id, above,
                    w => this._thumbnailViews.ContainsKey(w) && !this._otherProgramWindows.Contains(w), ThumbnailManager.STACK_MAX_DEPTH);
                if ((spot == null) || spot.Value.InPlace)
                {
                    continue;
                }

                IntPtr under = spot.Value.Under;

                // The move is carried out by the client's own thread; don't queue repeats while that client is busy
                if (this._stackLastPrestack.TryGetValue(next.Id, out var last) && (last.Under == under)
                    && ((this._clock.UtcNow - last.At).TotalMilliseconds < ThumbnailManager.STACK_REPEAT_MS))
                {
                    moved = true;
                    continue;
                }

                moved = true;
                this._windowManager.PlaceBelowNoActivate(next.Id, under);
                if (this._stackLastPrestack.Count > 64)
                {
                    this._stackLastPrestack.Clear();
                }
                this._stackLastPrestack[next.Id] = (under, this._clock.UtcNow);
            }

            // A move still waiting to be carried out (or to be repeated) is looked at again next tick
            if (moved)
            {
                this._stackSettled = null;
            }
            else
            {
                this._stackSettled = (predictions, snapshot);
            }
#endif
        }

        private void SinkClient(IntPtr handle)
        {
            IntPtr lowest = this._windowManager.GetLowestClientInRunBelow(handle, h => this._thumbnailViews.ContainsKey(h));
            if (lowest != IntPtr.Zero)
            {
                this._windowManager.PlaceBelowNoActivate(handle, lowest);
            }
            else
            {
                IntPtr active = this._activeClient.Handle;
                if ((active != IntPtr.Zero) && (active != handle) && !this._windowManager.IsWindowMinimized(active) && this._windowManager.Overlaps(handle, active))
                {
                    this._windowManager.PlaceBelowNoActivate(handle, active);
                }
            }
        }

	}
}
