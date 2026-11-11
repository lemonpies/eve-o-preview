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
	// - Overtaken by no activation of EVE-O's (Alt+Tab or a click on another client, seed 0x3720ef7d5): the foreground comes to another client with the
	// restore still to come, so the client is armed at that look, the foreground's client being the window activated, over the prewarm's arming, if
	// any: the activation overtaken made that one a switch. While EVE-O still has the client in front the foreground on it stays its switch (Judge),
	// and so does a foreground that came to another client without a press later than PRESS_MARGIN_MS after the activation: Windows handing it on,
	// followed once ActivationPending gave up, is no choice of the user's. A click that brought the foreground back to the client the activation left
	// is the design rule: the key wins (ThumbnailManager.ClickedBackBeforeKeyedClient). That is noted right after the arming (NoteClickBack), so a
	// click on that client later, after Alt+Tab, changes nothing. The same for a click on any other client up to CLICK_AFTER_KEY_MS after the
	// activation. A foreground that moves on to another client before the landing is noted anew: the last click is the one that counts A client up at
	// its activation can stay busy past LATE_ACTIVATION_MS (seed 0x3720f11f0: 1,214 ms at the next key). While the looks since its activation found no
	// window in front at all, that activation hasn't been carried out, so the next activation arms it however old it is, up to ActivationPending.MAX_MS
	// (UpActivationAwaited). Before, nothing held its minimize back, and it was carried out right behind the activation, the client minimized in front
	// A superseded restore with Minimize all's minimize queued behind it (MinimizeQueuedBehind, seed 0x37210b741) takes the foreground only until the
	// client reads that minimize, and the key the player pressed last asked for exactly that. So it is judged a steal as ever, but nothing is handed
	// back: the client in front has its own minimize queued, and the hand-back's fallback held the UI thread for the client's first frame, with a
	// minimize of its own ahead of the one the key asked for. An activation after Minimize all ends this: the foreground goes back to that client as
	// for any steal So does a client in front Minimize all left up, a "Never minimize" client (seed 0x3720f5b7b) or another program's: it has no
	// minimize queued, and the client that landed held the foreground from it for 2.4 s, until it read its own (ThumbnailManager.HandlePrewarmSteal)
	// The stale landing of an overtaken switch, three ways the guard lost the restore that landed:
	// - A second restore behind the one that landed (a key to a client with the prewarm's restore to come, seeds 0x3720f3169 and
	//   f4b31): the hand-back refused, the stolen client was minimized and disarmed, and that restore brought it up once more,
	//   in front, with no arming left. Armed for it (ArmRestoreBehind), for as long as that restore can be queued
	//   (RestoreBehindOver), and handed back like the first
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
		// Armings for the activation of a client up at its switch, over WINDOW_MS after it was seen up (see KeepUpActivationLeft)
		private readonly Dictionary<IntPtr, Arming> _upActivationsLeft = new Dictionary<IntPtr, Arming>();
		// Restores posted behind a minimize the client hadn't carried out, when, and whether a look has seen the client minimized since
		private readonly Dictionary<IntPtr, (DateTime At, bool SeenMinimized)> _restoresBehindMinimize = new Dictionary<IntPtr, (DateTime At, bool SeenMinimized)>();

		// Something for Judge at a look: an arming, or an arming kept for its landing (see KeepUpActivationLeft)
		public bool IsJudging => this.IsArmed || (this._upActivationsLeft.Count > 0);

		// The client of the last activation that posted its restore behind another restore of it still to come, and when
		private IntPtr _restoreBehindRestore;
		private DateTime _restoreBehindRestoreAt;
		// That client is armed for that restore already (see ArmRestoreBehind)
		private bool _restoreBehindArmed;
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
		// When the switch of _restoring started: a refused key's restore can be posted a second later, after the wait for its minimize
		// (seeds 0x3720f6751, 0x3720f3fb7), and the player's press isn't measured from there
		private DateTime _keyAt;
		// The client of the last activation EVE-O started, and when: the key a click can lose to (see NoteClickBack). A refused hand-back moves
		// _keyAt, for the press margin, and not this: no key started it, so it starts no bound
		private (IntPtr Client, DateTime At) _lastKey;
		// The looks since the activation of a client up then found no window in front at all (null: no look yet)
		private bool? _noForegroundSinceActivation;
		// For the prewarm log: the clients armed at a look as overtaken since the last take, the client that overtook each, and whether that
		// is the one the activation left (see TakeOvertakenArmings)
		private readonly Dictionary<IntPtr, (IntPtr By, bool BackOnClientLeft)> _overtakenNew = new Dictionary<IntPtr, (IntPtr By, bool BackOnClientLeft)>();

		// For the prewarm log, after each look: the armings ObserveRestoring made for a restore overtaken since the last take, once each
		public IReadOnlyList<KeyValuePair<IntPtr, (IntPtr By, bool BackOnClientLeft)>> TakeOvertakenArmings()
		{
			if (this._overtakenNew.Count == 0)
			{
				return Array.Empty<KeyValuePair<IntPtr, (IntPtr By, bool BackOnClientLeft)>>();
			}

			var armed = this._overtakenNew.ToList();
			this._overtakenNew.Clear();
			return armed;
		}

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

		// At a key, the foreground on this armed client before the guard's next look: a press of the player's brought it there, as that look
		// would judge (Judge): since the arming, behind the landing, and neither the input of another activation nor a Ctrl+click on a
		// preview. The key's own modifier or button says nothing: the press has to be older than PRESS_MARGIN_MS (seed 0x37212530f: a click
		// on a busy client armed by the prewarm, landed 7 ms before the key, which went on from the client left)
		public bool IsBroughtByAPress(IntPtr handle, DateTime? press, DateTime now)
		{
			return press.HasValue && ((now - press.Value).TotalMilliseconds > PrewarmStealGuard.PRESS_MARGIN_MS)
				&& this._armed.TryGetValue(handle, out Arming arming) && !arming.StolenAt.HasValue && (press.Value > arming.ArmedAt)
				&& this.IsPressBehindLanding(press.Value, this.LeftFromAtLanding(handle)) && !arming.InputForOther(press.Value, press.Value) && !this.IsPressOfCtrlClick(press.Value);
		}

		// _leftFrom as the next look will find it with this client in front (Track), for a key that comes before that look: a window the
		// last look saw in front was left after that look, and _leftFrom, from the foreground's last change, may be seconds old. A click in
		// that window, or the key's own Alt, then passed for the press that landed the client. With no window seen in front it stands
		private DateTime LeftFromAtLanding(IntPtr handle)
		{
			return ((this._foreground != IntPtr.Zero) && (this._foreground != handle)) ? this._lastLook : this._leftFrom;
		}

		// A press that can have brought the foreground to the client that landed: no activation's own, and no older than the last
		// look before the foreground left a window (less INPUT_MARGIN_MS), as in InputFrom: a click on a busy client empties the
		// foreground at its press. An older press, such as a click in the client in front, was over before the foreground moved
		public bool IsPressBehindLanding(DateTime press)
		{
			return this.IsPressBehindLanding(press, this._leftFrom);
		}

		private bool IsPressBehindLanding(DateTime press, DateTime leftFrom)
		{
			return this.IsPastLastActivation(press) && (press.AddMilliseconds(PrewarmStealGuard.INPUT_MARGIN_MS) >= leftFrom);
		}

		// A restore of this client still to come when an activation posts one more: the prewarm's, or an earlier activation's.
		// Not one of a client up at its switch (WasUp), which has none, nor after Minimize all, whose minimize is queued behind it
		private bool RestoreToCome(IntPtr handle, DateTime now)
		{
			return (this._restoring == handle) || this.PrewarmRestoreLeft(handle, now) || this._restoresBehindMinimize.ContainsKey(handle)
				|| (this._armed.TryGetValue(handle, out Arming arming) && (arming.Kind != Kind.MinimizeAll) && !arming.WasUp && !arming.RestoredSeenAt.HasValue);
		}

		// A restore posted behind a minimize the client hadn't carried out (ThumbnailManager.RestoreBehindPendingMinimize), the client up then:
		// it is still to come until the client has been seen minimized and then up, however many switches came since. Seed 0x3721248d6: the
		// client carried out the minimize, a refused key found it minimized and took its restore for the only one, and the earlier restore put
		// it up with the key's still queued. A refused switch's restore behind its minimize not carried out in time (GoOnAfterRefusal) is noted
		// the same way
		public void RestoreQueuedBehindMinimize(IntPtr handle, DateTime now)
		{
			this._restoresBehindMinimize[handle] = (now, false);
		}

		// Armed as superseded, with such a restore still to come: a later key overtook the switch that posted it. Its restore seen
		// carried out or not: a client up at its switch is marked restored at the first look, which shows nothing of a restore behind
		// a minimize (see ThumbnailManager.OwnSwitchMayBeQueued)
		public bool AwaitsSupersededRestoreBehindMinimize(IntPtr handle)
		{
			return this._restoresBehindMinimize.ContainsKey(handle) && this._armed.TryGetValue(handle, out Arming arming) && (arming.Kind == Kind.Superseded);
		}

		// Each look: such a restore is over once its client is seen up after it was seen minimized, or gone, or that time has passed
		private void ObserveRestoresBehindMinimize(Func<IntPtr, bool> isMinimized, Func<IntPtr, bool> isGone, DateTime now)
		{
			foreach (var entry in this._restoresBehindMinimize.ToList())
			{
				bool minimized = isMinimized(entry.Key);
				if (isGone(entry.Key) || (entry.Value.SeenMinimized && !minimized) || ((now - entry.Value.At).TotalMilliseconds >= ActivationPending.MAX_MS))
				{
					this._restoresBehindMinimize.Remove(entry.Key);
				}
				else if (minimized)
				{
					this._restoresBehindMinimize[entry.Key] = (entry.Value.At, true);
				}
			}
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
		}

		// An arming for the activation of a client up at its switch ends WINDOW_MS after the client was seen up, which shows nothing of
		// that activation: on a client busy longer it landed after the arming (1,228 ms after its call in seed 0x372125065) and was
		// followed as a switch. What the arming holds up ends with it: the client's minimize comes due (TakeMinimizeDue). Only the landing
		// stays judged, as the steal it is, for as long as a pending activation can last from the arming
		private void KeepUpActivationLeft(IntPtr handle, Arming arming)
		{
			if (arming.WasUp && !arming.Activated && !arming.StolenAt.HasValue)
			{
				this._upActivationsLeft[handle] = arming;
			}
		}

		// The foreground on such a client, seen now: armed again, for Judge. Not after any press of the player's past the arming's key, which
		// may have brought it there: only the last press is known, and a Ctrl+click on a preview hides the Alt of the Alt+Tab before it
		private void TakeUpActivationLeft(IntPtr foreground, DateTime? lastPress, DateTime now)
		{
			if ((foreground != IntPtr.Zero) && this._upActivationsLeft.TryGetValue(foreground, out Arming arming))
			{
				this._upActivationsLeft.Remove(foreground);
				if (((now - arming.ArmedAt).TotalMilliseconds < ActivationPending.MAX_MS) && !this._armed.ContainsKey(foreground)
					&& !(lastPress > arming.ArmedAt.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS)))
				{
					this._armed[foreground] = arming;
				}
			}
		}

		// An activation EVE-O started for this client (IntPtr.Zero: one it can't name) stands for the one left
		private void ForgetUpActivationLeft(IntPtr handle)
		{
			if (handle == IntPtr.Zero)
			{
				this._upActivationsLeft.Clear();
			}
			else
			{
				this._upActivationsLeft.Remove(handle);
			}
		}

		// Seen minimized, the client has read its queue, its activation with it: another program's activation of it 2.8 s after the arming was
		// taken for that landing and handed back (seed 0x37216d1ea), and the client, left by no switch, stayed up
		private void ObserveUpActivationsLeft(Func<IntPtr, bool> isMinimized, Func<IntPtr, bool> isGone, DateTime now)
		{
			foreach (var entry in this._upActivationsLeft.ToList())
			{
				if (isGone(entry.Key) || isMinimized(entry.Key) || ((now - entry.Value.ArmedAt).TotalMilliseconds >= ActivationPending.MAX_MS))
				{
					this._upActivationsLeft.Remove(entry.Key);
				}
			}
		}

		// A refused hand-back's minimize of this client was carried out: sent, it came ahead of a restore still queued behind the one
		// that landed, and that restore takes the foreground once more. Armed for it, once for each such restore. The refusal ended
		// the arming of the landing, so this one takes over the later activation, if that is another client's: its key's modifier
		// or button, still down, says nothing of this landing either (InputForOther)
		public void ArmRestoreBehind(IntPtr handle, DateTime now)
		{
			if (this.IsRestoreBehindRestore(handle, now) && !this._restoreBehindArmed)
			{
				this._restoreBehindArmed = true;
				bool otherActivation = (this._lastActivated != IntPtr.Zero) && (this._lastActivated != handle);
				this._armed[handle] = new Arming
				{
					Kind = Kind.Superseded,
					ArmedAt = now,
					RestoreBehind = true,
					RestoreBehindAt = this._restoreBehindRestoreAt,
					OtherActivationFor = otherActivation ? this._lastActivated : IntPtr.Zero,
					OtherActivationAt = otherActivation ? this._lastActivatedAt : (DateTime?)null,
				};
			}
		}

		// That restore can't be queued any more and wasn't seen carried out: a client not busy carried out both before the look, and
		// nothing is left to wait for. Its bound counts from the key that asked for it (RestoreBehindAt), so a key to another client
		// after it, which takes the latest such key, doesn't end it early. Held to TIMEOUT_MS, a foreground another program brought
		// to the client would pass for a steal
		private static bool RestoreBehindOver(Arming arming, DateTime now)
		{
			return arming.RestoreBehind && !arming.RestoredSeenAt.HasValue
				&& ((now - arming.RestoreBehindAt).TotalMilliseconds >= ActivationPending.MAX_MS);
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
			return (handle != IntPtr.Zero) && (handle == this._restoreBehindRestore)
				&& ((now - this._restoreBehindRestoreAt).TotalMilliseconds < ActivationPending.MAX_MS);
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

		// Minimize all posted a minimize of this client behind its restore still to come, or stopped waiting for one and posted it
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
				// Up and not in front, the client of the last activation still has that activation to take, behind the restore that put it
				// up (an earlier one's, seed 0x37212710d): as a client up at its activation, the same as RestorePosted says
				if ((this._restoring == this._lastActivated) && (foreground != this._restoring) && !isGone(this._restoring) && !isMinimized(this._restoring))
				{
					this._lastActivatedUp = true;
				}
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
			bool byClient = (overtakenBy != IntPtr.Zero) && !isGone(overtakenBy);
			if (byClient && arms)
			{
				this._armed[this._restoring] = new Arming
				{
					Kind = Kind.Superseded,
					ArmedAt = now,
					BehindMinimize = this._restoringBehindMinimize,
					OvertakenAfter = this._restoringAt,
					BackOnClientLeft = overtakenBy == this._leftAtActivation,
					ClickFrom = this._keyAt.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS),
					KeyAt = this._keyAt,
					KeyWinsUntil = (this._lastKey.Client == this._restoring) ? this._lastKey.At.AddMilliseconds(PrewarmStealGuard.CLICK_AFTER_KEY_MS) : DateTime.MinValue,
					OtherActivationFor = overtakenBy,
					OtherActivationAt = now,
				};
				this._overtakenNew[this._restoring] = (overtakenBy, overtakenBy == this._leftAtActivation);
			}
			else if (byClient && armed.OvertakenAfter.HasValue)
			{
				armed.BackOnClientLeft = overtakenBy == this._leftAtActivation;
				armed.ClickFrom = this._leftFrom;
				armed.ClickedBack = null;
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

		// The first look that saw the client of the last activation in front (null: none yet since it)
		private DateTime? _lastActivationFrontAt;

		// The activation of a client up then, at an activation of another client (handle) now, with the foreground on it: the looks since
		// it saw no window in front until one saw it there, and the player's press (lastPress) came between, later than PRESS_MARGIN_MS
		// after it (not that activation's key or click). Then the press may have brought it to the front, and that activation, still
		// queued on a busy client, takes the foreground when the client reads it. Seed 0x372404b15: a click into the client 80 ms after
		// EVE-O's call, the next key refused, and that activation landed 494 ms after it, over the client of that key; no steal was
		// registered (I6). As LateActivationPending, younger than LATE_ACTIVATION_MS
		private bool UpActivationBehindAClick(IntPtr handle, IntPtr foreground, DateTime? lastPress, DateTime now)
		{
			return (this._lastActivated != IntPtr.Zero) && (this._lastActivated != handle) && this._lastActivatedUp && (foreground == this._lastActivated)
				&& ((now - this._lastActivatedAt).TotalMilliseconds < PrewarmStealGuard.LATE_ACTIVATION_MS) && (this._noForegroundSinceActivation == true)
				&& lastPress.HasValue && this.IsPastLastActivation(lastPress.Value) && this._lastActivationFrontAt.HasValue && (lastPress.Value <= this._lastActivationFrontAt.Value);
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

		// Every stack timer tick, and at a steal: how the foreground came to the client that overtook the activation, once for each such arming,
		// the first time after it. lastRelease: when the left or the right button last came up (null: one is down). Released later than
		// PRESS_MARGIN_MS after the activation, or still down: a click, or Alt+Tab with a click right behind it, which can't be told from one.
		// Each later click is the player's on the client already in front. The key wins over that click on the client the activation left,
		// however late, and on any other client while it was pressed (lastPress, as MouseReleaseGate.ActivationInput gives it) no later than
		// CLICK_AFTER_KEY_MS after the activation. A Ctrl+click on a preview moves no client to the front, so it is no such click (seed
		// 0x372128027: Alt+Tab, then one). The press is seen up to a poll late, so a click just inside that bound can count as past it. A
		// refused switch is armed at once, ahead of any click on the client it left in front: that press stays the player's
		// (ThumbnailManager.GoOnAfterRefusal, seed 890 of the oracle's FixE1 tests). The bound is the key's: a refused hand-back's restore,
		// posted later, has none of its own, and a client no key named has none at all (see _lastKey)
		public void NoteClickBack(Func<DateTime?> lastRelease, DateTime? lastPress = null)
		{
			foreach (Arming arming in this._armed.Values)
			{
				if (arming.OvertakenAfter.HasValue && !arming.ClickedBack.HasValue)
				{
					DateTime? release = lastRelease();
					bool click = !release.HasValue || (release.Value > arming.ClickFrom);
					bool withinBound = (lastPress <= arming.KeyWinsUntil) && !this.IsPressOfCtrlClick(lastPress.Value);
					arming.ClickedBack = click && (arming.BackOnClientLeft || withinBound);
				}
			}
		}

		// Armed for a foreground that a click the key wins over brought to another client (see NoteClickBack)
		public bool ClickedBack(IntPtr handle)
		{
			return this._armed.TryGetValue(handle, out Arming arming) && (arming.ClickedBack == true);
		}

		// Armed at a look for a foreground that came to another client, with no press of the user's since the activation
		private static bool OvertakenByNoInput(Arming arming, DateTime? lastInput, DateTime? lastPress)
		{
			return arming.OvertakenAfter.HasValue && !arming.StolenAt.HasValue
				&& !((lastPress ?? lastInput) > arming.KeyAt.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS));
		}
	}
}
