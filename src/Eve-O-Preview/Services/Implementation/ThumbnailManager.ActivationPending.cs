using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.ComponentModel;
using System.Drawing;
using System.IO.Pipes;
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
		// After a switch's activation (SwitchActiveClient): the client has not taken the foreground yet (it is busy or hung, so
		// the foreground is none or another window until it reads its queue): noted, so the foreground that Windows hands to
		// another client meanwhile, as the client left is minimized, is not followed as a switch the user made (see
		// ActivationPending). Not for a switch Windows refused: GoOnAfterRefusal has its own note. The user's input is
		// watched from now, as it ends the hold
		private void NoteActivationPending(IntPtr handle)
		{
			if ((handle == IntPtr.Zero) || (this._foregroundRefusal.Length > 0) || (this._windowManager.GetForegroundWindowHandle() == handle))
			{
				this._activationPending.Clear(ActivationPending.END_SUPERSEDED, this._clock.UtcNow);
				this.WriteActivationPendingEnd();
				return;
			}

			this._activationPending.Started(handle, this._clock.UtcNow);
			this.WriteActivationPendingEnd();
			this._mouseReleaseGate.WatchActivationInput = true;
		}

		// Every stack timer tick: the client of a pending activation has the foreground, or is gone, or too long has passed
		private void ObserveActivationPending()
		{
#if !LINUX
			this.ObserveRefusedTarget();
#endif
			if (this._activationPending.IsPending)
			{
				IntPtr handle = this._activationPending.Handle;
				// With the user's input, so a press that is no key's own is noted before a key's own press takes its place
				var input = this._mouseReleaseGate.ActivationInput;
				this._activationPending.Observe(this._windowManager.GetForegroundWindowHandle(), this._thumbnailViews.ContainsKey(handle), this._clock.UtcNow,
					input.LastPress, input.LastDown);
			}
			// Also the end Minimize all made since the last tick
			this.WriteActivationPendingEnd();
		}

		// How a pending activation whose hold was logged ended, or one MAX_MS ended (ActivationPending.TakeEnded): one row, so
		// the log says how long the foreground was held back and why that ended (review matrix p01)
		private void WriteActivationPendingEnd()
		{
			if (!this._activationPending.TakeEnded(this._clock.UtcNow, out IntPtr handle, out string reason, out bool held, out int pendingMs))
			{
				return;
			}

			string title = this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) ? view.Title : "";
			this.WritePrewarmLog(title, "ended", "activation pending", "reason=" + reason + " held=" + (held ? "1" : "0") + " pending_ms=" + pendingMs);
		}

		// Is this foreground (not NULL) the fallout of an activation EVE-O started and the client hasn't carried out, rather
		// than a switch to follow? Then true, and logged once. The client in front instead is left up for now, and minimized
		// like the client a later switch superseded (MinimizeWhenUp) once the client of the activation is in front: it was in
		// front and is no longer. A key's own press (its Alt, its mouse button) doesn't end the hold (ActivationPending.Holds)
		private bool ActivationHoldsForeground(IntPtr foreground, string via)
		{
			if (!this._activationPending.IsPending)
			{
				return false;
			}

			IntPtr pending = this._activationPending.Handle;
			DateTime now = this._clock.UtcNow;
			var input = this._mouseReleaseGate.ActivationInput;
			if (!this._activationPending.Holds(foreground, this._thumbnailViews.ContainsKey(pending), now, input.LastPress, input.LastDown, this.LastClickRelease(now)))
			{
				// Its end ahead of the follow's row
				this.WriteActivationPendingEnd();
				return false;
			}

			bool isClient = this._thumbnailViews.TryGetValue(foreground, out IThumbnailView held);
			if (isClient)
			{
				this._prewarmSteal.MinimizeWhenUp(foreground, this._clock.UtcNow);
			}
			if (this._activationPending.TakeFirstHold())
			{
				int pendingMs = (int)(this._clock.UtcNow - this._activationPending.At).TotalMilliseconds;
				this.WritePrewarmLog(isClient ? held.Title : "", "skip", "activation pending", "via=" + via + " front=" + this._activeClient.Title + " pending_ms=" + pendingMs);
			}
			return true;
		}

		// Test seam for L1 test suite to inspect and verify ActivationPending holds state
		internal ActivationPending ActivationPending => this._activationPending;
	}
}
