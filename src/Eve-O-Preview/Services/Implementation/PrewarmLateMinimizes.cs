using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// The minimizes EVE-O stopped waiting for (WindowManager.MinimizeWindow's timeout: the client busy or hung past it) and
	// posted instead via MinimizeWindowAsync (ShowWindowAsync SW_MINIMIZE, see ThumbnailManager.MinimizeWaiting). The posted
	// minimize stays queued, and the client carries it out when it next reads its queue: a switch back to it before then
	// would find it up, post no restore, and have it minimized while in front. So a switch to a client with one of these
	// still pending queues a restore behind it, as for a minimize of the prewarm (see ThumbnailManager.SwitchActiveClient).
	// Forgotten once the client is seen minimized, is gone, or after PENDING_MS. The same record serves the minimizes EVE-O
	// posted without waiting (the lazy minimize's): a busy client carries one out late as well (ThumbnailManager._postedMinimizes)
	sealed class LateMinimizes
	{
		public const int PENDING_MS = PrewarmTransitionHold.TIMEOUT_MS;
		// For the minimizes EVE-O posted without waiting: a client can be busy for long, and a note left on a client that is up
		// does no harm (the restore a switch then queues changes nothing for it)
		public const int POSTED_PENDING_MS = 60_000;
		// At a key (HoldsAtKey), and at the refresh's and the stack tick's follow (IsPending): how long a minimize posted to
		// a window that was minimized already still holds the follow off. The client up in front after that is the user's (a
		// click, Alt+Tab), not one carrying out a restore queued ahead of the minimize (row 4)
		public const int KEY_HOLD_MINIMIZED_MS = 700;

		private struct Entry
		{
			public DateTime At;
			public DateTime AskedAt;
			// The window was minimized when the minimize was posted: a restore may be queued ahead of it (the refresh-minimized
			// hotkey's, to a busy client), so the window being minimized at a look doesn't show it carried out. It does once
			// the window has been seen up and then minimized again
			public bool NeedsUp;
			public bool SeenUp;
			// The left and the right button were up when the minimize was asked, so a release later is of a click made after
			// it, not of the click that asked for it (a preview's click acts on the press). When one was down, a release counts
			// only after a press seen since the ask (HoldsAtKey)
			public bool ButtonsUpAtAsk;
		}

		private readonly Dictionary<IntPtr, Entry> _sent = new Dictionary<IntPtr, Entry>();
		private readonly int _pendingMs;

		public LateMinimizes(int pendingMs = LateMinimizes.PENDING_MS)
		{
			this._pendingMs = pendingMs;
		}

		public int Count => this._sent.Count;

		// wasMinimized: the window was minimized when the minimize was posted; askedAt: when the minimize was asked, if
		// waited for before being recorded as late (defaults to now); buttonsUpAtAsk: the left and the right button were up
		// then (false: down, or not looked at: a click ends the hold at a key only after a press since the ask, see HoldsAtKey)
		public void Sent(IntPtr handle, DateTime now, bool wasMinimized = false, DateTime? askedAt = null, bool buttonsUpAtAsk = false)
		{
			this._sent[handle] = new Entry { At = now, AskedAt = askedAt ?? now, NeedsUp = wasMinimized, SeenUp = false, ButtonsUpAtAsk = buttonsUpAtAsk };
		}

		public void Observe(Func<IntPtr, bool> isGone, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			foreach (var entry in this._sent.ToList())
			{
				if (((now - entry.Value.At).TotalMilliseconds >= this._pendingMs) || isGone(entry.Key))
				{
					this._sent.Remove(entry.Key);
				}
				else if (!isMinimized(entry.Key))
				{
					Entry seen = entry.Value;
					seen.SeenUp = true;
					this._sent[entry.Key] = seen;
				}
				else if (!entry.Value.NeedsUp || entry.Value.SeenUp)
				{
					this._sent.Remove(entry.Key);
				}
			}
		}

		// A switch to this client: true if a minimize of it may still be to come; forgotten either way (the restore the switch
		// queues behind it covers it)
		public bool TakePending(IntPtr handle, DateTime now)
		{
			if (!this._sent.TryGetValue(handle, out Entry entry))
			{
				return false;
			}
			this._sent.Remove(handle);
			return (now - entry.At).TotalMilliseconds < this._pendingMs;
		}

		// Whether a minimize of this client is still on its way, without taking or removing it. lastPress: when input of the user's last went down (null: never, while
		// watched; see MouseReleaseGate.ActivationInput); a press later than the minimize was asked (past PrewarmStealGuard.PRESS_MARGIN_MS) is the user switching to it
		// on purpose, so FollowForeground follows it and RestoreBehindPendingMinimize queues a restore behind the minimize. A minimize posted to a window that was
		// minimized already holds for KEY_HOLD_MINIMIZED_MS only, as at a key: the client up in front after that is the user's, not one carrying out a restore queued
		// ahead of the minimize. Before, the note held the follow for as long as the record lasts (POSTED_PENDING_MS for a lazy round's), and a client brought to the
		// front with no press (another program's activation) was never followed and the client the user left never minimized (seeds 0x372387400 and 0x37244a187). The
		// record stays, so a switch to the client still queues its restore behind the minimize (TakePending)
		public bool IsPending(IntPtr handle, DateTime now, DateTime? lastPress = null)
		{
			if ((handle == IntPtr.Zero) || !this._sent.TryGetValue(handle, out Entry entry))
			{
				return false;
			}

			double ageMs = (now - entry.At).TotalMilliseconds;
			return (ageMs < this._pendingMs) && !(entry.NeedsUp && (ageMs >= LateMinimizes.KEY_HOLD_MINIMIZED_MS))
				&& !(lastPress.HasValue && (lastPress.Value > entry.AskedAt.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS)));
		}

		// At a key (ThumbnailManager.FollowForegroundAtKey): whether a minimize of this client still holds the follow off, so the key goes
		// on from EVE-O's active client. As IsPending without the press (the key's own is one: a mouse button, Alt), and shorter: a
		// minimize posted to a window that was minimized already holds for KEY_HOLD_MINIMIZED_MS (as there), and none holds once the user
		// clicked: lastRelease (when the left or the right button last came up; null: down now, or never) later than PRESS_MARGIN_MS after
		// the minimize was asked. With a button down at the ask (a preview's click, which acts on the press), the next release is that
		// click's own, so a release counts only once lastPress (as for IsPending; watched while a record is kept) shows a press later than
		// that margin and not later than the release: the user's click since, pressed then released. A press after the last release (the
		// key's own Alt or mouse button, or an earlier such key) is no click, so the hold stays; a click followed by an Alt key is held
		// too, until the refresh's follow ('s side). The record stays either way, so a switch to the client still queues its restore
		// behind the minimize (TakePending)
		public bool HoldsAtKey(IntPtr handle, DateTime now, DateTime? lastRelease, DateTime? lastPress = null)
		{
			if ((handle == IntPtr.Zero) || !this._sent.TryGetValue(handle, out Entry entry))
			{
				return false;
			}

			double ageMs = (now - entry.At).TotalMilliseconds;
			if ((ageMs >= this._pendingMs) || (entry.NeedsUp && (ageMs >= LateMinimizes.KEY_HOLD_MINIMIZED_MS)))
			{
				return false;
			}

			DateTime clickAfter = entry.AskedAt.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS);
			if (!lastRelease.HasValue || (lastRelease.Value <= clickAfter))
			{
				return true;
			}
			// The press timed no later than the release: a click, pressed then released (one timed at the same instant as its
			// press, a click between two looks, counts too)
			bool clickSinceAsk = entry.ButtonsUpAtAsk
				|| (lastPress.HasValue && (lastPress.Value > clickAfter) && (lastPress.Value <= lastRelease.Value));
			return !clickSinceAsk;
		}
	}
}
