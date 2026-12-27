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
		// - while the player goes back and forth between two clients, the one to go back to goes first (see PutReturnFirst)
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
			this.NoteStackFront(active);

			// Another program's window in front: the clients left sink no further, since they would show where it doesn't
			// cover them
			if (this._otherProgramWindows.Contains(active))
			{
				this._stackPendingSinks.Clear();
			}

			// Only within the new client's stack: a client left for one on another monitor stays on top of its own
			// monitor, and steps aside when a key brings up the client prepared under it
			bool sank = false;
			foreach (IntPtr left in this._stackPendingSinks.ToList())
			{
				this._stackSettled = null;
				this._stackPendingSinks.Remove(left);
				if ((left != active) && this._thumbnailViews.ContainsKey(left) && this._windowManager.Overlaps(left, active))
				{
					this.SinkClient(left);
					sank = true;
				}
			}

			// Only EVE clients are placed under the window on top of their stack: another program's window the keys would
			// switch to next (a browser in a cycle group) is left where it is
			var predictions = this.PredictNextClients();
			var targets = new List<IThumbnailView>();
			var seen = new HashSet<IntPtr>();
			if (this.PrewarmEnabled)
			{
				foreach (IThumbnailView chainView in this.PredictPrewarmChain(this._activeClient))
				{
					if ((chainView.Id != active) && !this._otherProgramWindows.Contains(chainView.Id)
						&& !this._windowManager.IsWindowMinimized(chainView.Id) && seen.Add(chainView.Id))
					{
						targets.Add(chainView);
					}
				}
			}
			foreach (IThumbnailView next in predictions.Select(p => p.View))
			{
				if ((next.Id != active) && !this._otherProgramWindows.Contains(next.Id)
					&& !this._windowManager.IsWindowMinimized(next.Id) && seen.Add(next.Id))
				{
					targets.Add(next);
				}
			}
			this.PutReturnFirst(targets);

			if (targets.Count == 0)
			{
				this._stackSettled = null;
				return;
			}

			// The look at the z-order is the costly part (calls per window from the top down, every preview among them): a
			// settled stack with the same predictions and clients to place is looked at again only after STACK_LOOK_MS
			IntPtr[] ids = targets.Select(t => t.Id).ToArray();
			long now = this._clock.Milliseconds;
			var settled = this._stackSettled;
			bool unchanged = settled.HasValue && ReferenceEquals(settled.Value.Predictions, predictions) && ids.SequenceEqual(settled.Value.Targets);
			if (unchanged && ((now - settled.Value.At) < ThumbnailManager.STACK_LOOK_MS))
			{
				return;
			}

			// One look at the z-order for all of them. A look that moved nothing, with the predictions and the look as they
			// were then, would find the same and move nothing again
			StackSnapshot snapshot = this._windowManager.CaptureStackSnapshot(ids);
			if (unchanged && snapshot.IsSameAs(settled.Value.Snapshot))
			{
				this._stackSettled = (predictions, ids, snapshot, now);
				return;
			}

			bool moved = false;

			// Window on top of a stack -> that window and the clients placed under it so far, top first (see ClientStacks.Pile)
			var piles = new Dictionary<IntPtr, List<IntPtr>>();
			// The clients of this look not in place: until one is, a client beside the pile's clients (not under them) is in
			// place too, so a stack whose window on top covers clients side by side settles (see ClientStacks.Pile)
			var displaced = new HashSet<IntPtr>();
			foreach (IThumbnailView next in targets)
			{
				// Left alone when already on top of its stack, or another application's window is on top (also a previewed
				// one), or its pile is full; nothing to move when the pile so far lies over it already
				IntPtr[] above = snapshot.GetWindowsAbove(next.Id);
				var spot = ClientStacks.Pile(piles, next.Id, above,
					w => this._thumbnailViews.ContainsKey(w) && !this._otherProgramWindows.Contains(w), ThumbnailManager.STACK_MAX_DEPTH, displaced);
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

			// A move still waiting to be carried out (or to be repeated), a sink just posted among them, is looked at again
			// next tick
			if (moved || sank)
			{
				this._stackSettled = null;
			}
			else
			{
				this._stackSettled = (predictions, ids, snapshot, now);
			}
#endif
		}

#if !LINUX
		// Counts the switches in a row that went straight back to the client just left. Only a client that really is in
		// front counts, so a switch Windows refused doesn't; a switch to any other client ends the run at once
		private void NoteStackFront(IntPtr active)
		{
			if (this._stackFront == active)
			{
				return;
			}

			this._stackReturns = (this._stackLeft == active) ? this._stackReturns + 1 : 0;
			this._stackLeft = this._stackFront;
			this._stackFront = active;
		}

		// The keys' ranking puts the next client in the same direction first (KeyRanking), so each switch back would have two
		// clients over its target, and the one between could show for a frame while they sink. Going back and forth, the client
		// to go back to is placed directly under the one in front instead: nothing lies between the two. Only the order of the
		// clients the keys go to changes, and only here: the priority boost and the prewarm keep the keys' ranking, so with the
		// prewarm on the client it prepares stays first
		private void PutReturnFirst(List<IThumbnailView> targets)
		{
			if ((this._stackReturns < ThumbnailManager.STACK_RETURNS) || this.PrewarmEnabled)
			{
				return;
			}

			int at = targets.FindIndex(t => t.Id == this._stackLeft);
			if (at > 0)
			{
				IThumbnailView back = targets[at];
				targets.RemoveAt(at);
				targets.Insert(0, back);
			}
		}

		private void SinkClient(IntPtr handle)
		{
			// Only EVE clients sink: another program's window (a browser) over the new client, or the one just left, stays
			// where it is
			if (this._otherProgramWindows.Contains(handle))
			{
				return;
			}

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
#endif

	}
}
