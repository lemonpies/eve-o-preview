using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// A restore EVE-O posted for a switch that has been overtaken, in the ways the window state at the next activation doesn't
	// show:
	// - Behind a minimize the client hasn't carried out (GoOnAfterRefusal, seed 359): the client stays up until it reads its
	// queue, and then carries out both in one read, so being up shows nothing of the restore. It counts as still to come until the
	// client is seen minimized or in the foreground, up to TIMEOUT_MS. The same for a key to a client with a minimize of the
	// prewarm pending (ResolvePendingReminimize, seed 0x37210dc6d): armed only for the activation of a client up, the arming ended
	// WINDOW_MS after the first look, and the client, busy for about 2.4 s, landed later, took the foreground from the client in
	// front and carried out its lazy minimize there, minimized in front. A client Windows named in front at that activation hasn't
	// shown that it read its queue: busy since it lost the foreground, it is named at once (rule W2b, lab run r187, see
	// ActivationPending), so the foreground on it counts only once it has left it, and up to ActivationPending.MAX_MS
	// (NamedInFront).
	// - Up at its activation, with a minimize queued ahead of it (the prewarm's or the lazy minimize's, seed 0x3720f1a93): a
	//   restore waits behind that minimize. A client seen minimized before its activation was seen carried out has one to come,
	//   for as long as a pending activation can last (ActivationPending.MAX_MS), so such an activation is watched that long
	//   with the prewarm off too (IsWatching). A look must see it: a client minimized since the last look, at the next
	//   activation, is taken for a Ctrl+click on it, which leaves nothing to come. A Ctrl+click a look saw looks the same: the
	//   arming then outlives it, as in PrewarmStealGuard.cs, and the user's input stays a switch.
	// - Overtaken by no activation of EVE-O's (Alt+Tab or a click on another client, seed 0x3720ef7d5): the foreground comes to another
	// client with the restore still to come, so the client is armed at that look, the foreground's client being the window activated, over
	// the prewarm's arming, if any: the activation overtaken made that one a switch. While EVE-O still has the client in front the
	// foreground on it stays its switch (Judge), and so does a foreground that came to another client without a press later than
	// PRESS_MARGIN_MS after the activation: Windows handing it on, followed once ActivationPending gave up, is no choice of the user's. A
	// click that brought the foreground back to the client the activation left is the design rule: the key wins
	// (ThumbnailManager.ClickedBackBeforeKeyedClient). That is noted right after the arming (NoteClickBack), so a click on that client
	// later, after Alt+Tab, changes nothing A client up at its activation can stay busy past LATE_ACTIVATION_MS (seed 0x3720f11f0: 1,214 ms
	// at the next key). While the looks since its activation found no window in front at all, that activation hasn't been carried out, so
	// the next activation arms it however old it is, up to ActivationPending.MAX_MS (UpActivationAwaited). Before, nothing held its
	// minimize back, and it was carried out right behind the activation, the client minimized in front A superseded restore with Minimize
	// all's minimize queued behind it (MinimizeQueuedBehind, seed 0x37210b741) takes the foreground only until the client reads that
	// minimize, and the key the player pressed last asked for exactly that. So it is judged a steal as ever, but nothing is handed back:
	// the client in front has its own minimize queued, and the hand-back's fallback held the UI thread for the client's first frame, with a
	// minimize of its own ahead of the one the key asked for. An activation after Minimize all ends this: the foreground goes back to that
	// client as for any steal So does a client in front Minimize all left up, a "Never minimize" client (seed 0x3720f5b7b): it has no
	// minimize queued, and the client that landed held the foreground from it for 2.4 s, until it read its own
	// (ThumbnailManager.HandlePrewarmSteal) The stale landing of an overtaken switch, four ways the guard lost the restore that landed:
	// - The client handed back to is still minimized with the restore of its own switch to come (seed 0x37210c77d: a client busy for
	//   1.1 s when an older restore landed): nothing was handed back, and EVE-O followed the stale landing away from the key's
	//   client. The hand-back's activation still moves the foreground off the stale client (HandBackTo: restoreToCome). It posts
	//   one more restore behind that client's own, noted as one (HandBackRestored). Not once Minimize all or a Ctrl+click came
	//   since that client's activation (IsOnItsWay): the player's later input stays stronger than what is queued
	// - A second restore behind the one that landed (a key to a client with the prewarm's restore to come, seeds 0x3720f3169 and
	//   f4b31): the hand-back refused, the stolen client was minimized and disarmed, and that restore brought it up once more,
	//   in front, with no arming left. Armed for it (ArmRestoreBehind), and handed back like the first
	// - A restore of the prewarm's still queued when the prewarm goes off (a profile switch, seed 0x37210d192): the arming goes, and
	//   with it what IsRestoreBehindRestore knew. A key to that client then put its restore behind that one, unseen, and Minimize
	//   all's minimize, sent ahead of it, was undone: the client up and in front after the key that took it down
	//   (_prewarmRestoresLeft, as long as a pending activation can last)
	// - A press that is the Ctrl+click on a preview (NoteCtrlClick, seed 0x3720f6059): it counted as the user's switch to the client that
	//   landed 12 ms before it, though EVE-O took that click itself and it moves no client to the front
	sealed partial class PrewarmStealGuard
	{
		// The prewarm went off with these of its restores not seen carried out, and when they were posted
		private readonly Dictionary<IntPtr, DateTime> _prewarmRestoresLeft = new Dictionary<IntPtr, DateTime>();
		// When a preview last took a Ctrl+click (null: none yet)
		private DateTime? _ctrlClickAt;
		// Since the last activation EVE-O started: a Minimize all
		private bool _minimizedAllSinceActivation;

		// The client of the last activation that posted its restore behind another restore of it still to come, and when
		private IntPtr _restoreBehindRestore;
		private DateTime _restoreBehindRestoreAt;
		// The clients a hand-back's activation posted one more restore for, and when
		private readonly Dictionary<IntPtr, DateTime> _handBackRestores = new Dictionary<IntPtr, DateTime>();
		// The client last armed for such a restore (see ArmRestoreBehind)
		private IntPtr _armedForRestoreBehind;
		// The restore of _restoring is a refused switch's (RestorePosted)
		private bool _restoringRefused;
		// The restore of _restoring waits behind a minimize the client hasn't carried out
		private bool _restoringBehindMinimize;
		// Windows named that client in front at its activation, and no look has seen the foreground leave it since
		private bool _restoringNamedInFront;
		// Since the activation of _restoring, the client the foreground last came to, if another one (IntPtr.Zero: none)
		private IntPtr _overtakenBy;
		// The client of the last activation has been seen in the foreground since, or ActivationPending.MAX_MS have passed
		private bool _lastActivationOver;
		// The foreground at the last activation EVE-O started
		private IntPtr _leftAtActivation;
		// The looks since the activation of a client up then found no window in front at all (null: no look yet)
		private bool? _noForegroundSinceActivation;

		// Its restore from its own activation is still to come: not minimized while still minimized
		public bool AwaitsOwnRestore(IntPtr handle) => (handle != IntPtr.Zero) && ((this._restoring == handle) || this.AwaitsRestore(handle));

		// The client of the last activation EVE-O started, or of a refused switch that went on (RestorePosted), its restore not
		// seen carried out
		public bool IsRestoring(IntPtr handle) => (handle != IntPtr.Zero) && (this._restoring == handle);

		// The switch of RestorePosted was refused and this window keeps the foreground. A look that saw it there before sees no
		// change, so this stands for one: the next look arms the client as overtaken, the prewarm on or off. With it off, looks run
		// only while something is to look after (see ThumbnailManager.GoOnAfterRefusal): the arming is what keeps the input watched
		public void RestoreOvertakenBy(IntPtr window)
		{
			this._overtakenBy = window;
		}

		// A press later than PRESS_MARGIN_MS after the last activation EVE-O started: not that activation's key or click
		public bool IsPastLastActivation(DateTime press) => press > this._lastActivatedAt.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS);

		// A press that can have brought the foreground to the client that landed: no activation's own, and no older than the last
		// look before the foreground left a window (less INPUT_MARGIN_MS), as in InputFrom: a click on a busy client empties the
		// foreground at its press. An older press, such as a click in the client in front, was over before the foreground moved
		public bool IsPressBehindLanding(DateTime press)
		{
			return this.IsPastLastActivation(press) && (press.AddMilliseconds(PrewarmStealGuard.INPUT_MARGIN_MS) >= this._leftFrom);
		}

		// A restore of this client still to come when an activation posts one more: the prewarm's, or an earlier activation's.
		// Not one of a client up at its switch (WasUp), which has none, nor after Minimize all, whose minimize is queued behind it
		private bool RestoreToCome(IntPtr handle, DateTime now)
		{
			return (this._restoring == handle) || this.PrewarmRestoreLeft(handle, now)
				|| (this._armed.TryGetValue(handle, out Arming arming) && (arming.Kind != Kind.MinimizeAll) && !arming.WasUp && !arming.RestoredSeenAt.HasValue);
		}

		// A restore of the prewarm's left queued when it went off, for as long as a pending activation can last
		private bool PrewarmRestoreLeft(IntPtr handle, DateTime now)
		{
			return this._prewarmRestoresLeft.TryGetValue(handle, out DateTime postedAt) && ((now - postedAt).TotalMilliseconds < ActivationPending.MAX_MS);
		}

		// Each look: a restore left by the prewarm is over once its client is seen up, or gone, or that time has passed
		private void ObservePrewarmRestoresLeft(Func<IntPtr, bool> isMinimized, Func<IntPtr, bool> isGone, DateTime now)
		{
			foreach (IntPtr handle in this._prewarmRestoresLeft.Keys.ToList())
			{
				if (isGone(handle) || !isMinimized(handle) || !this.PrewarmRestoreLeft(handle, now))
				{
					this._prewarmRestoresLeft.Remove(handle);
				}
			}

			foreach (var entry in this._handBackRestores.ToList())
			{
				if ((now - entry.Value).TotalMilliseconds >= ActivationPending.MAX_MS)
				{
					this._handBackRestores.Remove(entry.Key);
				}
			}
		}

		// A hand-back's activation posted one more restore of this client, behind the one of its own switch (see above). A note for
		// each client: the keys and hand-backs that follow go on to other clients (seed 0x3720f3d9c)
		public void HandBackRestored(IntPtr handle, DateTime now)
		{
			this._handBackRestores[handle] = now;
			this.RestoreBehindNoted(handle);
		}

		// A new restore behind a restore of this client: it can take the foreground as the last one did
		private void RestoreBehindNoted(IntPtr handle)
		{
			if (this._armedForRestoreBehind == handle)
			{
				this._armedForRestoreBehind = IntPtr.Zero;
			}
		}

		// A refused hand-back's minimize of this client was carried out: sent, it came ahead of a restore still queued behind the one
		// that landed, and that restore takes the foreground once more. Armed for it, once for each such restore
		public void ArmRestoreBehind(IntPtr handle, DateTime now)
		{
			if (this.IsRestoreBehindRestore(handle, now) && (this._armedForRestoreBehind != handle))
			{
				this._armedForRestoreBehind = handle;
				this._armed[handle] = new Arming { Kind = Kind.Superseded, ArmedAt = now };
			}
		}

		// Minimize all took the clients down, the client of the last activation too: no later switch stands
		public void MinimizedAll()
		{
			this._minimizedAllSinceActivation = true;
		}

		// The client of the last activation is on its way: minimized with the restore of an activation Windows allowed to come, and
		// nothing since has taken it down (Minimize all, or a Ctrl+click: a hand-back would undo the player's later input, which
		// stays stronger). A restore noted as to come can have landed between two looks: minimized again by Minimize all, nothing is
		// on its way. Not a refused switch's client (RestorePosted): one more call for it is refused as its own was, and the fallback
		// that minimized it has its restore queued already
		public bool IsOnItsWay(IntPtr handle)
		{
			return this.IsRestoring(handle) && !this._restoringRefused && !this._minimizedAllSinceActivation && !(this._ctrlClickAt > this._restoringAt);
		}

		// When a preview last took a Ctrl+click, every look: EVE-O handles that click at its press
		public void NoteCtrlClick(DateTime? at)
		{
			this._ctrlClickAt = at;
		}

		// The press of a Ctrl+click on a preview, seen by the input watch up to PRESS_MARGIN_MS either side of EVE-O taking the
		// click: it minimizes that preview's client, and can't have brought any client to the front
		private bool IsPressOfCtrlClick(DateTime press)
		{
			return this._ctrlClickAt.HasValue && (Math.Abs((press - this._ctrlClickAt.Value).TotalMilliseconds) <= PrewarmStealGuard.PRESS_MARGIN_MS);
		}

		// May the restore of an activation still be queued behind an earlier restore of this client? The client carries out the
		// earlier one, and its first frame then blocks it, about 500 ms: it is up, and in front once it has taken its activation,
		// with the later restore still waiting (seed 0x3720eeba6). Neither the window state nor the foreground shows when that
		// one is carried out, so this holds as long as a pending activation can (ActivationPending.MAX_MS). The latest such
		// activation only
		public bool IsRestoreBehindRestore(IntPtr handle, DateTime now)
		{
			return (handle != IntPtr.Zero)
				&& (((handle == this._restoreBehindRestore) && ((now - this._restoreBehindRestoreAt).TotalMilliseconds < ActivationPending.MAX_MS))
					|| (this._handBackRestores.TryGetValue(handle, out DateTime postedAt) && ((now - postedAt).TotalMilliseconds < ActivationPending.MAX_MS)));
		}

		// Minimize all saw this client up and minimized it, with nothing of EVE-O's queued behind that: the restore from its
		// own activation has landed, and none is to come. No look need have seen it up: the UI thread waits inside Minimize
		// all (seed 0x3720f22b7). Not an arming for the activation of a client up at its switch (WasUp): being up shows
		// nothing of that activation, and a minimize waited for is carried out ahead of it. Nor a restore behind a minimize
		// the client hadn't carried out: it comes after the minimize waited for, for the same reason
		public void RestoreOver(IntPtr handle)
		{
			if ((this._restoring == handle) && !this._restoringBehindMinimize)
			{
				this._restoring = IntPtr.Zero;
			}

			if (this._armed.TryGetValue(handle, out Arming arming) && (arming.Kind == Kind.Superseded) && !arming.WasUp && !arming.BehindMinimize)
			{
				this._armed.Remove(handle);
			}
		}

		// Minimize all posted a minimize of this client behind its restore still to come
		public void MinimizeQueuedBehind(IntPtr handle)
		{
			if (this._armed.TryGetValue(handle, out Arming arming) && (arming.Kind == Kind.Superseded))
			{
				arming.MinimizeBehind = true;
			}
		}

		// Each look, before the armings: what it shows of the restore of the last activation
		private void ObserveRestoring(IntPtr foreground, Func<IntPtr, bool> isMinimized, Func<IntPtr, bool> isGone, DateTime now)
		{
			this.ObserveUpActivation(foreground, isMinimized, now);
			if (this._restoring == IntPtr.Zero)
			{
				return;
			}

			if (this._restoringBehindMinimize && (isMinimized(this._restoring) || ((foreground == this._restoring) && !this.NamedInFront(now))))
			{
				this._restoringBehindMinimize = false;
			}
			else if (foreground != this._restoring)
			{
				this._restoringNamedInFront = false;
			}

			if (isGone(this._restoring) || (!this._restoringBehindMinimize && !isMinimized(this._restoring))
				|| ((now - this._restoringAt).TotalMilliseconds >= PrewarmStealGuard.TIMEOUT_MS))
			{
				this._restoring = IntPtr.Zero;
				this._restoringBehindMinimize = false;
				this._overtakenBy = IntPtr.Zero;
				return;
			}

			IntPtr overtakenBy = this._overtakenBy;
			this._overtakenBy = IntPtr.Zero;
			// A superseded arming whose key was seen again (Activated) is the key overtaken, as a Kind.Restore arming is
			bool arms = !this._armed.TryGetValue(this._restoring, out Arming armed) || (armed.Kind == Kind.Restore)
				|| ((armed.Kind == Kind.Superseded) && armed.Activated);
			if ((overtakenBy != IntPtr.Zero) && !isGone(overtakenBy) && arms)
			{
				this._armed[this._restoring] = new Arming
				{
					Kind = Kind.Superseded,
					ArmedAt = now,
					BehindMinimize = this._restoringBehindMinimize,
					OvertakenAfter = this._restoringAt,
					BackOnClientLeft = overtakenBy == this._leftAtActivation,
					OtherActivationFor = overtakenBy,
					OtherActivationAt = now,
				};
			}
		}

		// The foreground on the client of _restoring says nothing of its queue: named there at its activation, for as long as a
		// pending activation can last
		private bool NamedInFront(DateTime now)
		{
			return this._restoringNamedInFront && ((now - this._restoringAt).TotalMilliseconds < ActivationPending.MAX_MS);
		}

		// The activation of a client up then isn't over: a minimize queued ahead of it may still show a restore to come
		private bool UpActivationOpen => (this._lastActivated != IntPtr.Zero) && this._lastActivatedUp && !this._lastActivationOver;

		// The activation of a client up then, at an activation of another client (handle) now: looks saw no window in front
		// since it, and there is none now, so it is still to come. As LateActivationPending, older than LATE_ACTIVATION_MS too
		private bool UpActivationAwaited(IntPtr handle, IntPtr foreground, Func<IntPtr, bool> isMinimized)
		{
			return (this._lastActivated != handle) && this.UpActivationOpen && (foreground == IntPtr.Zero)
				&& (this._noForegroundSinceActivation == true) && !isMinimized(this._lastActivated);
		}

		// At each look: up at its activation and minimized now, with that activation not over, its restore is still to come
		private void ObserveUpActivation(IntPtr foreground, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			if (!this.UpActivationOpen)
			{
				return;
			}

			this._noForegroundSinceActivation = (foreground == IntPtr.Zero) && (this._noForegroundSinceActivation != false);
			if ((now - this._lastActivatedAt).TotalMilliseconds >= ActivationPending.MAX_MS)
			{
				this._lastActivationOver = true;
			}
			else if ((this._restoring == IntPtr.Zero) && isMinimized(this._lastActivated))
			{
				this._restoring = this._lastActivated;
				this._restoringAt = this._lastActivatedAt;
			}
		}

		// Every stack timer tick, and at a steal: how the foreground came back to the client the activation left, once for each
		// such arming, the first time after it. lastRelease: when the left or the right button last came up (null: one is
		// down). Released later than PRESS_MARGIN_MS after the activation, or still down: a click, or Alt+Tab with a click
		// right behind it, which can't be told from one. Each later click is the player's on the client already in front
		public void NoteClickBack(Func<DateTime?> lastRelease)
		{
			foreach (Arming arming in this._armed.Values)
			{
				if (arming.BackOnClientLeft && !arming.ClickedBack.HasValue)
				{
					DateTime? release = lastRelease();
					arming.ClickedBack = !release.HasValue || (release.Value > arming.OvertakenAfter.Value.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS));
				}
			}
		}

		// Armed for a foreground that a click brought back to the client the activation left (see NoteClickBack)
		public bool ClickedBack(IntPtr handle)
		{
			return this._armed.TryGetValue(handle, out Arming arming) && (arming.ClickedBack == true);
		}

		// Armed at a look for a foreground that came to another client, with no press of the user's since the activation
		private static bool OvertakenByNoInput(Arming arming, DateTime? lastInput, DateTime? lastPress)
		{
			return arming.OvertakenAfter.HasValue && !arming.StolenAt.HasValue
				&& !((lastPress ?? lastInput) > arming.OvertakenAfter.Value.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS));
		}
	}
}
