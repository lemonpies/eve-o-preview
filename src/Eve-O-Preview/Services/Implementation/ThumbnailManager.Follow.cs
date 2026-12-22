using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.ComponentModel;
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
			if (this._windowManager.IsWindowMinimized(foreground))
			{
				return;
			}

			if (this.ActivationHoldsForeground(foreground, "refresh"))
			{
				return;
			}

			if (this.MinimizePendingFor(foreground))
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

			// A refresh can come before the stack timer's next look
			this._prewarmSteal.NoteCtrlClick(this._lastCtrlClick);
			if (!string.IsNullOrEmpty(title) && !this.PrewarmForegroundStolen(foreground))
			{
				(IntPtr Handle, string Title) old = this._activeClient;
				this.SwitchActiveClient(foreground, title, false, false, false, false, followsForeground: true);
				// One row when the active client really moved, as the key's follow writes (not on every look at the client in
				// front already, nor at the first client, nor for a refused switch that was dropped): a client EVE-O minimized
				// or left behind for a switch the user made can be told from one of EVE-O's own (review matrix p01)
				if ((old.Handle != IntPtr.Zero) && (old.Handle != foreground) && (this._activeClient.Handle == foreground))
				{
					this.WritePrewarmLog(title, "followed", "at look", "from=" + old.Title);
				}
			}
		}

		// A minimize MinimizePendingFor found pending, with the last Ctrl+click on a preview as the press (LateMinimizes.IsPending).
		// EVE-O got that click itself, so it counts even when the input watch missed it (a click between two of its looks,
		// MouseReleaseGate.POLL_MS): before, the client Windows handed the foreground to was not followed, no restore went behind
		// its minimize, and it ended minimized. KeepStackOrder's follow goes through it too
		private bool MinimizeHoldsPastCtrlClick(IntPtr handle)
		{
			DateTime now = this._clock.UtcNow;
			DateTime? click = this.PressAgainstMinimize(this._lastCtrlClick);
			return this._postedMinimizes.IsPending(handle, now, click) || this._lateMinimizes.IsPending(handle, now, click);
		}

		// A key (a cycle key, or a client's own hotkey or thumbnail: via), before EVE-O works out where it goes: the
		// foreground on another client than the one EVE-O has in front, from a switch EVE-O didn't start, is followed
		// first, as the thumbnail refresh would at its next round (ThumbnailRefreshPeriod, 500 ms by default). Before, a
		// key within that time went on from the client EVE-O had in front before (SW-08: 5 to 6, Alt+Tab to 5, the key went
		// to 7), and with Minimize inactive EVE clients the client the user had brought to the front stayed up behind the
		// new one. Not followed (see ForegroundFollow.AtKeyRejected): no foreground window (a switch's activation on its
		// way: fast keys chain as before), a minimized client, the client of a pick EVE-O activated and hasn't switched to
		// yet (this key supersedes it, see PickSuperseded), a client the steal guard has armed (a late activation or
		// restore of an earlier switch's client, a client restored ahead: left to the guard's next look, unless the player's
		// click brought it there, which that look would call a switch: PrewarmStealGuard.IsBroughtByAPress). A Ctrl+click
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
				this.WriteFollowRejected(foreground, via, "refused_in_flight");
				return;
			}
#endif
			// The same for the client of a switch whose activation is still on its way: the key goes on from that client
			if (this.ActivationHoldsForeground(foreground, via))
			{
				return;
			}

			// A client whose minimize EVE-O still has pending: the key goes on from EVE-O's active client (a cycle key on a
			// mouse button or with Alt is itself a watched press, so lastPress alone doesn't end it here; a key that targets this
			// client restores it via NotePrewarmActivation -> RestoreBehindPendingMinimize). For a shorter time than the
			// refresh's follow, and not after the user's click (MinimizeHoldsAtKey)
			if (this.MinimizeHoldsAtKey(foreground, via))
			{
				return;
			}

			bool isClient = this._thumbnailViews.TryGetValue(foreground, out IThumbnailView view) && !string.IsNullOrEmpty(view.Title);
			bool armed = this._prewarmSteal.IsArmedFor(foreground)
				&& !this._prewarmSteal.IsBroughtByAPress(foreground, this._mouseReleaseGate.ActivationInput.LastPress, this._clock.UtcNow);
			string rejected = ForegroundFollow.AtKeyRejected(foreground, this._activeClient.Handle, isClient, isClient && this._windowManager.IsWindowMinimized(foreground),
				this.PrewarmSwitchPending(this._clock.UtcNow), armed);
			if (rejected != null)
			{
				// No foreground, the client in front already, or not a client (another application, EVE-O's own): no row, as
				// they come with most keys and no other client was in front
				if ((rejected == "minimized") || (rejected == "switch_pending") || (rejected == "armed"))
				{
					this.WriteFollowRejected(foreground, via, rejected);
				}
				return;
			}

			string from = this._activeClient.Title;
			if (this._prewarmFrontHandover.Pending && this.PrewarmFrontHandoverLook(foreground))
			{
				return;
			}
			// Its highlight goes now, not at the next refresh (the key's own switch clears the followed client's)
			IThumbnailView left = this.GetActiveClient();
			this.SwitchActiveClient(foreground, view.Title, false, false, false, false, followsForeground: true);
			left?.ClearBorder();
			this.WritePrewarmLog(view.Title, "followed", "at key", "via=" + via + " from=" + from);
		}

		// A client in front that the key doesn't follow, so the key goes on from EVE-O's active client (front): one row per key,
		// so the cycle log's from= can be told from the client the user had in front (review matrix p05)
		private void WriteFollowRejected(IntPtr foreground, string via, string reason)
		{
			string title = this._thumbnailViews.TryGetValue(foreground, out IThumbnailView view) ? view.Title : "";
			this.WritePrewarmLog(title, "skip", "follow rejected", "via=" + via + " reason=" + reason + " front=" + this._activeClient.Title);
		}

	}
}
