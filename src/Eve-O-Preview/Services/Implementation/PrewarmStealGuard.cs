using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// The foreground on a client the prewarm restored (or, after Minimize all, one of the prewarm's clients) without a switch
	// to it: a steal, not a switch. Seen on the lab PC (r015, local-021): a client that carried out a minimize while a
	// switch's activation was pending was activated by Windows during that minimize and never deactivated after it: minimized,
	// it stayed its thread's active window. The prewarm's restore of such a client (SW_SHOWNOACTIVATE) brought its thread to
	// the foreground: the client in front was deactivated, GetForegroundWindow returned the restored client, which itself got
	// no WM_ACTIVATE. EVE-O took that as a switch and minimized the client in front. The prewarm doesn't restore such a client
	// (WindowManager.IsActiveInOwnThread); this guard is for any steal that happens anyway. Rule: within WINDOW_MS after the
	// restore was seen carried out (15 s at most while it isn't), the foreground moves to the client, and since it was armed
	// EVE-O started no activation (a cycle key, a thumbnail, a client's own hotkey), and no mouse button, Alt or Windows key
	// was seen down from the last look before the change (less INPUT_MARGIN_MS) on: a steal. For a superseded client, or with
	// a press since the arming, input counts from the last look before the foreground left a window (_leftFrom, see
	// InputFrom). A user's click on a partly visible client, Alt+Tab or the taskbar all need one of those, so they stay
	// switches. After Minimize all the prewarm's clients stay armed until the next switch (not Windows' hand-on of a minimize
	// Minimize all asked for, see Switched). An activation counts for the window EVE-O activated. Seen in live play (r025):
	// the prewarm restored the main group's next client, and a millisecond later the other group's key switched to a client on
	// another monitor; Windows gave the foreground to the restored client instead, and the key's own activation and press made
	// that a switch. So an activation EVE-O started for another window (since the arming) doesn't make it one, and neither
	// does the input that started it: a button, Alt or Windows key pressed no later than PRESS_MARGIN_MS after that activation
	// (the key's own modifier, the thumbnail click) and seen down no later than ACTIVATION_MS after it. A steal, handed back
	// to the window EVE-O activated while EVE-O still has that window in front or is switching to it (a later switch to
	// another client, such as a click EVE-O followed, supersedes it). An activation for the client itself, or one EVE-O can't
	// attribute (all clients shown), is still a switch, as is a press later than that margin (a click on the client, Alt+Tab),
	// whenever it comes. A switch's own restore superseded by a later switch (Kind.Superseded), with the prewarm on or off.
	// Seen on the lab PC (r028, r029): a key to a minimized client, then another group's key 1 ms later. The first
	// activation's SetForegroundWindow and restore wait in that client's queue while it is busy (2 to 20 ms; 415 to 435 ms
	// when it hitches) and the second brings its own client to the front; carried out then, they take the foreground from it.
	// So each activation EVE-O starts (Activating) arms the client of the activation before it, if that is another client and
	// still minimized (its restore not seen carried out): the foreground on it is judged by the rules above, the later
	// activation's window being the one EVE-O activated. The client's own activation with nothing after it stays a switch, and
	// so does a later activation of it or the user's input. A steal handed back while the client is still minimized leaves it
	// armed: its restore, carried out after that, can take the foreground once more. Such a client, left by that later switch
	// or never switched to, is minimized only once seen up and not in the foreground (MinimizeWhenUp): a minimize queued
	// behind its restore would be carried out right after it, with the client perhaps in the foreground. This arming can
	// outlive its restore: a restore carried out and minimized again between two looks (the UI thread waiting inside Minimize
	// all, seed 0x3720f22b7) shows nothing here. Minimize all ends it where it can tell: a client it saw up and minimized,
	// with nothing of EVE-O's queued behind that (RestoreOver). Otherwise the client is armed at the next activation, up to
	// TIMEOUT_MS. So a user's click must not pass for the restore: on a busy client it empties the foreground at its press,
	// and the input counts from the last look before that (InputFrom). Except a click pressed while a later activation for
	// another window may have left the foreground on none: such a press proves nothing, and the last look before the change
	// counts, so the click can be judged a steal. The same for a client that was up when EVE-O activated it (Minimize inactive
	// clients off, a priority client, the client restored ahead, one on another monitor): stalled at its switch, it takes its
	// activation only when it next reads its queue, after EVE-O has switched on (seen in the calibration recording, SW-10: 4
	// of 306 switches on the busy grid, 150 to 600 ms late, once holding the front for 418 ms; EVE-O then followed it, and
	// with Minimize inactive clients minimized the newer target). An up client shows no restore to wait for, so it is armed
	// only while its activation is younger than LATE_ACTIVATION_MS, still up and not the foreground (that activation not
	// carried out yet) at the next activation EVE-O starts, or older with no window in front since (see OwnRestore); then as
	// above, except that its minimize waits for that arming to end (up already, it shows nothing of the activation still
	// queued). A client a refused switch goes on to (RestorePosted) counts as activated then, up.
	sealed partial class PrewarmStealGuard
	{
		public const int WINDOW_MS = 1000;
		public const int TIMEOUT_MS = PrewarmTransitionHold.TIMEOUT_MS;
		public const int INPUT_MARGIN_MS = 50;
		// An activation EVE-O started for another window explains a steal seen up to this long after it, and the input
		// seen meanwhile (a busy client takes its activation only when it next reads its queue)
		public const int ACTIVATION_MS = 500;
		// The input of such an activation was pressed before it (the cycle key's or hotkey's modifier), or at about the same
		// time (the thumbnail click, whose activation comes at the button's press). Its press may be seen a little after
		// the activation: the poller that sees it (MouseReleaseGate) looks every 16 ms, but on a busy PC its thread can be
		// scheduled some ms late, while the UI thread already runs the activation. A press that soon after the key is no
		// reaction to anything the key changed on screen (the restored client shows only once the client in front is
		// minimized, 20 ms after the switch at the earliest, and a visual reaction takes 150 ms or more). The same size as
		// INPUT_MARGIN_MS, which allows for the same kind of timing on the looks
		public const int PRESS_MARGIN_MS = 50;
		// A click on any client pressed no later than this after a key: the key wins, the keyed client lands and is followed (see
		// NoteClickBack). A human choice reaction takes about this long, so that click can't be a reaction to the target not coming:
		// the player chose it before the key's result could be seen. Lab run r213: a client on another monitor clicked 151 ms after a
		// key, its target hitching 500 ms. A later click is the player's new choice
		public const int CLICK_AFTER_KEY_MS = 250;
		// A hand-back that hasn't moved the foreground away by then counts as not taken
		public const int HANDBACK_WAIT_MS = 500;
		// The activation of a client that was up, not carried out yet at the next activation EVE-O starts: armed while it is
		// younger than this (SW-10: carried out 150 to 600 ms late)
		public const int LATE_ACTIVATION_MS = 1000;

		public enum Kind { Restore, MinimizeAll, Superseded }

		public enum Verdict
		{
			// Not armed, or already the client in front: nothing to do
			None,
			// A switch: EVE-O started an activation, or the user gave input; disarmed
			Switch,
			// A steal, first seen now
			Steal,
			// Still the same steal, already handled
			Held,
			// Handed back HANDBACK_WAIT_MS ago and the foreground is still on the client
			HandBackNotTaken,
		}

		public struct Judgement
		{
			public Verdict Verdict;
			public Kind Kind;
			public DateTime ArmedAt;
			public DateTime? RestoredSeenAt;
			// The foreground before it moved to the client (IntPtr.Zero: none)
			public IntPtr Before;
			// A steal that came with an activation EVE-O started for another window, which EVE-O still has in front or is
			// switching to: that window, to hand the foreground back to (IntPtr.Zero: none; back to the client in front)
			public IntPtr ActivatedFor;
			// That activation came after the last look before the change: Before is what it took the foreground from, however long ago that
			// look, not what the client took it from (see HandBackTo)
			public bool BeforeLeftByActivation;
			// Kind.Superseded: armed for the activation of a client up at its switch, not for a restore (for the log)
			public bool WasUp;
			// Minimize all's minimize waits behind the restore that took the foreground: nothing to hand back (see OwnRestore)
			public bool MinimizeBehind;
			// Armed at a look for a restore overtaken by no activation of EVE-O's (see OwnRestore; for the log)
			public bool Overtaken;
			// Verdict.Switch: the rule that made it one (for the log): activated, input, overtaken no input, activated after steal,
			// input after steal
			public string SwitchWhy;
		}

		private sealed class Arming
		{
			public Kind Kind;
			public DateTime ArmedAt;
			public DateTime? RestoredSeenAt;
			// Kind.Superseded for the activation of a client up at its switch (see LateActivationPending)
			public bool WasUp;
			// Its restore waits behind a minimize the client hasn't carried out: being up shows nothing of it (see OwnRestore)
			public bool BehindMinimize;
			// Minimize all posted its minimize behind the restore, and no activation came since (see OwnRestore)
			public bool MinimizeBehind;
			// Armed for a restore behind the one that landed (see ArmRestoreBehind), and when the key that asked for that restore was
			// pressed: its bound counts from there, not from the latest such key of any client (see RestoreBehindOver)
			public bool RestoreBehind;
			public DateTime RestoreBehindAt;
			// Armed at a look for a foreground that came to another client: when the restore overtaken was asked for (see OwnRestore)
			public DateTime? OvertakenAfter;
			// That client is the one the activation left
			public bool BackOnClientLeft;
			// A click released after this brought the foreground to that client, when the activation overtaken started, and the last press on any
			// client the key of this client wins over (see NoteClickBack)
			public DateTime ClickFrom;
			public DateTime KeyAt;
			public DateTime KeyWinsUntil;
			// That came by a click the key wins over (see NoteClickBack; null: not noted yet)
			public bool? ClickedBack;
			// Since the arming: an activation of this client, or one not attributed to a window
			public bool Activated;
			// Since the arming: the last activation EVE-O started for another window, and when
			public IntPtr OtherActivationFor;
			public DateTime? OtherActivationAt;
			public DateTime? StolenAt;
			public bool HandedBack;

			// Input last seen down at lastDown, last pressed at lastPress, is taken for the key or click of an activation
			// for another window: pressed no later than PRESS_MARGIN_MS after it, and not seen down later than ACTIVATION_MS
			// after it. A later press (a click on this client, Alt+Tab to it) is the user's own
			public bool InputForOther(DateTime lastDown, DateTime lastPress)
			{
				return this.OtherActivationAt.HasValue
					&& (lastPress <= this.OtherActivationAt.Value.AddMilliseconds(PrewarmStealGuard.PRESS_MARGIN_MS))
					&& (lastDown <= this.OtherActivationAt.Value.AddMilliseconds(PrewarmStealGuard.ACTIVATION_MS));
			}
		}

		private readonly Dictionary<IntPtr, Arming> _armed = new Dictionary<IntPtr, Arming>();
		// The foreground at the last look, the one before it, and the last look at which the foreground was not the current one
		private IntPtr _foreground;
		private IntPtr _before;
		private DateTime _changeFrom = DateTime.MinValue;
		private DateTime _lastLook = DateTime.MinValue;
		// The last look before the foreground last left a window: _changeFrom, or earlier for a foreground coming from none
		private DateTime _leftFrom = DateTime.MinValue;
		// The client of the last activation EVE-O started, while its restore from that activation hasn't been seen carried
		// out (IntPtr.Zero: none, or it wasn't minimized), and when
		private IntPtr _restoring;
		private DateTime _restoringAt;
		// The activations EVE-O started so far, and the client of the last one (IntPtr.Zero: not attributed), when, and
		// whether that client was up then (no restore posted)
		private int _activations;
		private IntPtr _lastActivated;
		private DateTime _lastActivatedAt;
		private bool _lastActivatedUp;
		// The clients to minimize once seen up (MinimizeWhenUp), and since when
		private readonly Dictionary<IntPtr, DateTime> _minimizeWhenUp = new Dictionary<IntPtr, DateTime>();
		// For the prewarm log: the clients of _minimizeWhenUp new since the last take, and the way each came there (null: not named;
		// see TakeMinimizesRegistered)
		private readonly Dictionary<IntPtr, string> _minimizeWhenUpNew = new Dictionary<IntPtr, string>();

		public bool IsArmed => this._armed.Count > 0;

		// Something to look after at each look: an arming, a restore of the last activation to come, a minimize to post, the
		// activation of a client up then, which may yet show a restore to come, a restore the prewarm left queued
		public bool IsWatching => (this._armed.Count > 0) || (this._restoring != IntPtr.Zero) || (this._minimizeWhenUp.Count > 0) || this.UpActivationOpen
			|| (this._prewarmRestoresLeft.Count > 0) || (this._upActivationsLeft.Count > 0) || (this._restoresBehindMinimize.Count > 0);

		public int Activations => this._activations;

		public bool IsArmedFor(IntPtr handle)
		{
			return this._armed.ContainsKey(handle);
		}

		// EVE-O started an activation of clients it can't name one by one (all clients shown)
		public void Activated()
		{
			this.Activated(IntPtr.Zero, DateTime.MinValue);
		}

		// EVE-O started an activation of this client (a key, a thumbnail, a client's own hotkey)
		public void Activated(IntPtr handle, DateTime now)
		{
			foreach (var entry in this._armed)
			{
				entry.Value.MinimizeBehind = false;
				if ((handle == IntPtr.Zero) || (handle == entry.Key))
				{
					entry.Value.Activated = true;
				}
				else
				{
					entry.Value.OtherActivationFor = handle;
					entry.Value.OtherActivationAt = now;
					// That key is no longer the latest switch, and nothing wins over this one (see NoteClickBack)
					entry.Value.ClickedBack = false;
				}
			}

			this.ForgetUpActivationLeft(handle);
			this._activations++;
			this._lastActivated = handle;
			this._lastActivatedAt = now;
			this._lastActivatedUp = false;
			this._lastActivationOver = false;
			this._lastActivationFrontAt = null;
			this._noForegroundSinceActivation = null;
			this._restoring = IntPtr.Zero;
			this._restoringBehindMinimize = false;
			this._overtakenBy = IntPtr.Zero;
			if (handle == IntPtr.Zero)
			{
				this._minimizeWhenUp.Clear();
				this._minimizeWhenUpNew.Clear();
			}
			else
			{
				this._minimizeWhenUp.Remove(handle);
				this._minimizeWhenUpNew.Remove(handle);
			}
		}

		// EVE-O starts an activation of this client (a key, a thumbnail, a client's own hotkey, a handover), before it:
		// minimized, the client is minimized now, so the activation posts a restore of it; foreground, the foreground window
		// now. The client of the activation before, if it is another one, is armed: superseded by this one (see above), if
		// it is still minimized with its restore to come, or if it was up at its activation, less than LATE_ACTIVATION_MS
		// ago, and is still up and not the foreground (its activation not carried out yet), or the foreground with the player's press
		// (lastPress) the only thing known to have brought it there (UpActivationBehindAClick). That client; IntPtr.Zero if none
		public IntPtr Activating(IntPtr handle, bool minimized, IntPtr foreground, Func<IntPtr, bool> isMinimized, DateTime now, DateTime? lastPress = null)
		{
			IntPtr superseded = IntPtr.Zero;
			bool wasUp = false;
			bool behindMinimize = false;
			if ((handle != IntPtr.Zero) && (this._restoring != IntPtr.Zero) && (this._restoring != handle) && (this._restoringBehindMinimize || isMinimized(this._restoring)))
			{
				superseded = this._restoring;
				behindMinimize = this._restoringBehindMinimize;
			}
			else if ((handle != IntPtr.Zero) && (PrewarmStealGuard.LateActivationPending(this._lastActivated, this._lastActivatedUp, this._lastActivatedAt, handle, foreground, isMinimized, now)
				|| this.UpActivationAwaited(handle, foreground, isMinimized)))
			{
				superseded = this._lastActivated;
				wasUp = true;
			}
			else if ((handle != IntPtr.Zero) && this.UpActivationBehindAClick(handle, foreground, lastPress, now))
			{
				// The click came before this activation, which wins over it: as the input of an activation for another window
				// (Arming.InputForOther), it makes no switch of the landing
				superseded = this._lastActivated;
				wasUp = true;
			}

			if (superseded != IntPtr.Zero)
			{
				// A look: the foreground's next change is judged from here on
				this.Track(foreground, now);
				this._armed[superseded] = new Arming { Kind = Kind.Superseded, ArmedAt = now, WasUp = wasUp, BehindMinimize = behindMinimize };
			}

			// Before the activation below ends what is known of the restores to come (see IsRestoreBehindRestore)
			if (minimized && (handle != IntPtr.Zero) && this.RestoreToCome(handle, now))
			{
				this._restoreBehindRestore = handle;
				this._restoreBehindRestoreAt = now;
				this._restoreBehindArmed = false;
				// A key to a client already armed for a restore behind one of its own: that restore counts from this key too
				if (this._armed.TryGetValue(handle, out Arming behind) && behind.RestoreBehind)
				{
					behind.RestoreBehindAt = now;
				}
			}

			// Counts for every arming, the new one too: this activation is for another window
			this.Activated(handle, now);
			this._leftAtActivation = foreground;
			this._keyAt = now;
			this._lastKey = (handle, now);
			if (handle != IntPtr.Zero)
			{
				this._lastActivatedUp = !minimized;
			}
			if (minimized && (handle != IntPtr.Zero))
			{
				this._restoring = handle;
				this._restoringAt = now;
			}
			return superseded;
		}

		// A restore of this client was posted after its activation was refused (a mouse hotkey's switch, see
		// ThumbnailManager.GoOnAfterRefusal), with the client up at the activation: from now it is the client whose restore is
		// still to come, so a later activation EVE-O starts arms it as superseded, as for a client minimized at its activation.
		// And the client last activated, up, as an activation of it would leave it: its activation may still be to come once it is
		// up. (seed 17): a restore queued earlier put the client up while the activation the fallback asked for
		// (FallbackRefusedFront) waited behind its first frame, about 500 ms; the next activation EVE-O started found it neither
		// minimized nor the foreground, and only LateActivationPending arms such a client. behindMinimize: the restore waits
		// behind a minimize the client hasn't carried out (see OwnRestore), as for a key to a client with a minimize of the
		// prewarm pending (ResolvePendingReminimize). namedInFront: the client is the foreground already, named by Windows at this
		// very activation, which proves nothing of its queue (see NamedInFront). afterKey: posted for the key of the last
		// activation, after the wait for a refusal's minimize; otherwise this is where the switch starts (see _keyAt)
		public void RestorePosted(IntPtr handle, DateTime now, bool behindMinimize = false, bool namedInFront = false, bool afterKey = false)
		{
			if (handle != IntPtr.Zero)
			{
				if (!afterKey)
				{
					this._keyAt = now;
				}
				this._lastActivated = handle;
				this._lastActivatedAt = now;
				this._lastActivatedUp = true;
				this._lastActivationOver = false;
				this._lastActivationFrontAt = null;
				this._noForegroundSinceActivation = null;
				this._restoring = handle;
				this._restoringAt = now;
				this._restoringBehindMinimize = behindMinimize;
				this._restoringNamedInFront = namedInFront;
				this._overtakenBy = IntPtr.Zero;
			}
		}

		// The activation of the client last activated, up then (lastUp) at lastAt, may still be to come at an activation of
		// another client (handle) now: less than LATE_ACTIVATION_MS ago, the client still up and not the foreground
		public static bool LateActivationPending(IntPtr last, bool lastUp, DateTime lastAt, IntPtr handle, IntPtr foreground, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			return (last != IntPtr.Zero) && (last != handle) && lastUp && ((now - lastAt).TotalMilliseconds < PrewarmStealGuard.LATE_ACTIVATION_MS)
				&& (foreground != last) && !isMinimized(last);
		}

		// The switch of an activation EVE-O started, carried out later (the thumbnail path activates on a pool thread
		// first): activations is Activations just after it. The last activation EVE-O started since, if for another client,
		// has superseded it (not one EVE-O can't attribute: all clients shown)
		public bool SupersededSince(int activations, IntPtr handle)
		{
			return (this._activations != activations) && (this._lastActivated != handle) && (this._lastActivated != IntPtr.Zero);
		}

		// Armed as superseded, with its restore not seen carried out yet
		public bool AwaitsRestore(IntPtr handle)
		{
			return this._armed.TryGetValue(handle, out Arming arming) && (arming.Kind == Kind.Superseded) && !arming.RestoredSeenAt.HasValue;
		}

		// This client is to be minimized (Minimize inactive clients) once it has been seen up, and not while it has the
		// foreground (see TakeMinimizeDue). Called again for a client already listed, it counts from now. via: the way it came here,
		// for the log of a client new to the list (null: not named)
		public void MinimizeWhenUp(IntPtr handle, DateTime now, string via = null)
		{
			if (!this._minimizeWhenUp.ContainsKey(handle))
			{
				this._minimizeWhenUpNew[handle] = via;
			}
			this._minimizeWhenUp[handle] = now;
		}

		// For the prewarm log, at each look before TakeMinimizeDue: the clients MinimizeWhenUp listed since the last take, once each
		public IReadOnlyList<KeyValuePair<IntPtr, string>> TakeMinimizesRegistered()
		{
			if (this._minimizeWhenUpNew.Count == 0)
			{
				return Array.Empty<KeyValuePair<IntPtr, string>>();
			}

			var registered = this._minimizeWhenUpNew.ToList();
			this._minimizeWhenUpNew.Clear();
			return registered;
		}

		// The clients whose minimize may be posted now: up, neither the foreground (a steal is handed back first) nor the client
		// in front, with a window in front (see PrewarmHandover). Not while it is armed for the activation of a client up at its
		// switch (WasUp): up already, it shows nothing of that activation, which may still be queued; a minimize posted now
		// would be carried out right after it, the client minimized in front (rule W5b, r101; seed 17). The same while its
		// restore waits behind a minimize (BehindMinimize). Due once that arming is over: its steal handled, or WINDOW_MS after
		// it was seen up. Each is returned once. One gone, in front (EVE-O switched to it) or not due within TIMEOUT_MS is
		// dropped, and told to dropped with why (gone, in_front, timeout), for the log
		public IReadOnlyList<IntPtr> TakeMinimizeDue(IntPtr foreground, IntPtr active, Func<IntPtr, bool> isMinimized, Func<IntPtr, bool> isGone, DateTime now,
			Action<IntPtr, string> dropped = null)
		{
			if (this._minimizeWhenUp.Count == 0)
			{
				return Array.Empty<IntPtr>();
			}

			var due = new List<IntPtr>();
			foreach (var entry in this._minimizeWhenUp.ToList())
			{
				bool gone = isGone(entry.Key);
				if (gone || (entry.Key == active))
				{
					this._minimizeWhenUp.Remove(entry.Key);
					dropped?.Invoke(entry.Key, gone ? "gone" : "in_front");
				}
				else if ((foreground != IntPtr.Zero) && (foreground != entry.Key) && !isMinimized(entry.Key)
					&& !(this._armed.TryGetValue(entry.Key, out Arming arming) && (arming.StolenAt.HasValue || arming.WasUp || arming.BehindMinimize)))
				{
					this._minimizeWhenUp.Remove(entry.Key);
					due.Add(entry.Key);
				}
				else if ((now - entry.Value).TotalMilliseconds >= PrewarmStealGuard.TIMEOUT_MS)
				{
					this._minimizeWhenUp.Remove(entry.Key);
					dropped?.Invoke(entry.Key, "timeout");
				}
			}
			return due;
		}

		// The prewarm posted a restore of this client. An arming for a superseded switch's restore, not seen carried out, stays: that restore
		// lands ahead of this one, and the arming knows the later activation it goes back to (seed 0x3721bac12: replaced here, the landing had
		// no window to go back to and was followed, the client of the player's last key left behind it). It takes over the last activation, if
		// that is another client's, as ArmRestoreBehind does: that key's modifier or button, still down when the restore takes the foreground,
		// says nothing of this landing (InputForOther), and the steal goes back to the key's client
		public void ArmRestore(IntPtr handle, DateTime now)
		{
			if (!this.AwaitsRestore(handle))
			{
				bool otherActivation = (this._lastActivated != IntPtr.Zero) && (this._lastActivated != handle);
				this._armed[handle] = new Arming
				{
					Kind = Kind.Restore,
					ArmedAt = now,
					OtherActivationFor = otherActivation ? this._lastActivated : IntPtr.Zero,
					OtherActivationAt = otherActivation ? this._lastActivatedAt : (DateTime?)null,
				};
			}
		}

		// Minimize all: the prewarm's clients, until the next switch. Not Windows handing the foreground on from a client Minimize all
		// minimized, which EVE-O follows as a switch it didn't start: the caller doesn't call Switched for that
		public void ArmMinimizeAll(IEnumerable<IntPtr> handles, DateTime now)
		{
			foreach (IntPtr handle in handles.Where(h => h != IntPtr.Zero))
			{
				this._armed[handle] = new Arming { Kind = Kind.MinimizeAll, ArmedAt = now };
			}
		}

		// A switch: after Minimize all no longer. Not the hand-on of Minimize all's own minimize (see
		// ThumbnailManager.IsHandOnWithNoPressSinceFrontMinimizeAsk)
		public void Switched()
		{
			foreach (var entry in this._armed.Where(e => e.Value.Kind == Kind.MinimizeAll).ToList())
			{
				this._armed.Remove(entry.Key);
			}
		}

		public void Disarm(IntPtr handle)
		{
			this._armed.Remove(handle);
		}

		// The prewarm off: its own armings go; a switch's restore superseded by a later switch is still looked after. A restore
		// of the prewarm's not seen carried out is still queued all the same (see _prewarmRestoresLeft)
		public void ClearPrewarm()
		{
			if (this._armed.Count == 0)
			{
				return;
			}

			foreach (var entry in this._armed.Where(e => e.Value.Kind != Kind.Superseded).ToList())
			{
				if ((entry.Value.Kind == Kind.Restore) && !entry.Value.RestoredSeenAt.HasValue)
				{
					this._prewarmRestoresLeft[entry.Key] = entry.Value.ArmedAt;
				}
				this._armed.Remove(entry.Key);
			}
		}

		// The foreground handed back to the client in front after a steal (ok: Windows allowed it)
		public void HandedBack(IntPtr handle, bool ok)
		{
			if (!ok)
			{
				this._armed.Remove(handle);
			}
			else if (this._armed.TryGetValue(handle, out Arming arming))
			{
				arming.HandedBack = true;
			}
		}

		// One look at the windows (every stack timer tick): the foreground, and the armed clients' state
		public void Observe(IntPtr foreground, Func<IntPtr, bool> isMinimized, Func<IntPtr, bool> isGone, DateTime now)
		{
			this.Track(foreground, now);
			this.ObserveRestoring(foreground, isMinimized, isGone, now);
			this.ObservePrewarmRestoresLeft(isMinimized, isGone, now);
			this.ObserveUpActivationsLeft(isMinimized, isGone, now);
			this.ObserveRestoresBehindMinimize(isMinimized, isGone, now);

			foreach (var entry in this._armed.ToList())
			{
				Arming arming = entry.Value;
				if (isGone(entry.Key))
				{
					this._armed.Remove(entry.Key);
					continue;
				}

				if (arming.BehindMinimize && (isMinimized(entry.Key) || (foreground == entry.Key)))
				{
					arming.BehindMinimize = false;
				}

				if (!arming.RestoredSeenAt.HasValue && !arming.BehindMinimize && !isMinimized(entry.Key))
				{
					arming.RestoredSeenAt = now;
					if ((arming.Kind == Kind.Superseded) && arming.HandedBack)
					{
						// Handed back while still minimized: its restore, carried out since, activates it once more, a steal of
						// its own if it has the foreground again (not the hand-back left untaken)
						arming.StolenAt = null;
						arming.HandedBack = false;
					}
				}

				if (arming.StolenAt.HasValue)
				{
					if (foreground != entry.Key)
					{
						// That steal is over (handed back, or the client minimized and the focus gone on). After Minimize all,
						// and for a superseded restore not seen carried out yet, the client stays armed for the next one
						if ((arming.Kind == Kind.MinimizeAll) || ((arming.Kind == Kind.Superseded) && !arming.RestoredSeenAt.HasValue))
						{
							arming.StolenAt = null;
							arming.HandedBack = false;
						}
						else
						{
							this._armed.Remove(entry.Key);
						}
					}
					continue;
				}

				if ((arming.Kind != Kind.MinimizeAll) && (foreground != entry.Key)
					&& ((arming.RestoredSeenAt.HasValue && ((now - arming.RestoredSeenAt.Value).TotalMilliseconds >= PrewarmStealGuard.WINDOW_MS))
						|| ((now - arming.ArmedAt).TotalMilliseconds >= PrewarmStealGuard.TIMEOUT_MS)
						|| RestoreBehindOver(arming, now)))
				{
					this.KeepUpActivationLeft(entry.Key, arming);
					this._armed.Remove(entry.Key);
				}
			}
		}

		// What the foreground on this window is. active: the client EVE-O has in front; lastInput: when a mouse button, Alt
		// or Windows key was last seen down (null: never); lastPress: when one of them last went down (null: taken as
		// lastInput, the latest it can be); switching: the client of a switch EVE-O started and hasn't carried out yet (the
		// thumbnail path activates on a pool thread first; IntPtr.Zero: none)
		public Judgement Judge(IntPtr foreground, IntPtr active, DateTime? lastInput, DateTime now, DateTime? lastPress = null, IntPtr switching = default(IntPtr))
		{
			this.Track(foreground, now);
			var judgement = new Judgement { Verdict = Verdict.None, Before = this._before };
			this.TakeUpActivationLeft(foreground, lastPress ?? lastInput, now);
			if ((foreground == IntPtr.Zero) || !this._armed.TryGetValue(foreground, out Arming arming))
			{
				return judgement;
			}

			judgement.Kind = arming.Kind;
			judgement.ArmedAt = arming.ArmedAt;
			judgement.RestoredSeenAt = arming.RestoredSeenAt;
			judgement.WasUp = arming.WasUp;
			judgement.MinimizeBehind = arming.MinimizeBehind;
			judgement.Overtaken = arming.OvertakenAfter.HasValue;
			// In the foreground, it has read its queue
			arming.BehindMinimize = false;
			if (foreground == active)
			{
				// EVE-O has switched to it already
				this._armed.Remove(foreground);
				return judgement;
			}

			if (PrewarmStealGuard.OvertakenByNoInput(arming, lastInput, lastPress))
			{
				this._armed.Remove(foreground);
				judgement.Verdict = Verdict.Switch;
				judgement.SwitchWhy = "overtaken no input";
				return judgement;
			}

			if (arming.StolenAt.HasValue)
			{
				// Handled already. The user's input or an activation EVE-O started for it since makes it theirs: a switch
				if (arming.Activated || (lastInput.HasValue && (lastInput.Value > arming.StolenAt.Value) && !arming.InputForOther(lastInput.Value, lastPress ?? lastInput.Value)
					&& !this.IsPressOfCtrlClick(lastPress ?? lastInput.Value)))
				{
					this._armed.Remove(foreground);
					judgement.Verdict = Verdict.Switch;
					judgement.SwitchWhy = arming.Activated ? "activated after steal" : "input after steal";
					return judgement;
				}

				// Minimize all's minimize is on its way to it (MinimizeBehind): that takes the foreground from it, not a hand-back
				judgement.Verdict = (arming.HandedBack && !arming.MinimizeBehind && ((now - arming.StolenAt.Value).TotalMilliseconds >= PrewarmStealGuard.HANDBACK_WAIT_MS))
					? Verdict.HandBackNotTaken : Verdict.Held;
				return judgement;
			}

			if (arming.Activated
				|| (lastInput.HasValue && (lastInput.Value.AddMilliseconds(PrewarmStealGuard.INPUT_MARGIN_MS) >= this.InputFrom(arming, lastPress ?? lastInput.Value)) && !arming.InputForOther(lastInput.Value, lastPress ?? lastInput.Value)
					&& !this.IsPressOfCtrlClick(lastPress ?? lastInput.Value)))
			{
				this._armed.Remove(foreground);
				judgement.Verdict = Verdict.Switch;
				judgement.SwitchWhy = arming.Activated ? "activated" : "input";
				return judgement;
			}

			// With an activation EVE-O started for another window shortly before the change (or after it), the foreground
			// goes back to that window, while EVE-O still has it in front or is switching to it. After a later switch to
			// another client (a click EVE-O followed, Alt+Tab) it goes back to the client in front, as for any steal
			if (arming.OtherActivationAt.HasValue && (arming.OtherActivationAt.Value.AddMilliseconds(PrewarmStealGuard.ACTIVATION_MS) >= this._changeFrom)
				&& ((arming.OtherActivationFor == active) || (arming.OtherActivationFor == switching)))
			{
				judgement.ActivatedFor = arming.OtherActivationFor;
				judgement.BeforeLeftByActivation = arming.OtherActivationAt.Value >= this._changeFrom;
			}
			arming.StolenAt = now;
			judgement.Verdict = Verdict.Steal;
			return judgement;
		}

		// A steal of the stolen client just judged: the window the foreground goes back to, IntPtr.Zero if none (not handled, as a switch
		// EVE-O didn't start). The window EVE-O activated (judgement.ActivatedFor), whichever client had the foreground before; otherwise
		// the client in front (active), if the foreground was on it or on none before. Only a client (isClient: one EVE-O previews, so
		// not one gone) that is up, and never the stolen client itself. Another program's window before the steal isn't handed back from,
		// unless the key moved it there: the window EVE-O activated took the foreground from it, and no look saw that client's stay of 10
		// ms before the stale landing took it (seed 0x37216ec60)
		public static IntPtr HandBackTo(Judgement judgement, IntPtr stolen, IntPtr active, Func<IntPtr, bool> isClient, Func<IntPtr, bool> isMinimized)
		{
			bool activated = (judgement.ActivatedFor != IntPtr.Zero) && isClient(judgement.ActivatedFor);
			IntPtr front = activated ? judgement.ActivatedFor : active;
			if ((front == IntPtr.Zero) || (front == stolen) || !isClient(front) || isMinimized(front)
				|| ((judgement.Before != front) && (judgement.Before != IntPtr.Zero) && !(activated && (isClient(judgement.Before) || judgement.BeforeLeftByActivation))))
			{
				return IntPtr.Zero;
			}
			return front;
		}

		// The look input counts from for the foreground on this client (less INPUT_MARGIN_MS): the last look before the change. For
		// a superseded client, or with a press since the arming, the last look before the foreground left a window: a click on a
		// busy client empties the foreground at its press, and the client takes it only when it next reads its queue, the button up
		// long before. A click into a client the prewarm restored, 494 ms before it landed (seed 0x3720f16b7), or into one armed by
		// Minimize all, 383 ms before (0x3721101cb), was taken for a steal: handed back, or minimized in front. Older input proves
		// nothing there: a mouse button's Minimize all empties the foreground itself. Nor when an activation EVE-O started for
		// another window can have emptied it: then a press in between proves nothing
		private DateTime InputFrom(Arming arming, DateTime press)
		{
			bool emptiedByActivation = arming.OtherActivationAt.HasValue && (arming.OtherActivationAt.Value >= this._leftFrom);
			return (((arming.Kind == Kind.Superseded) || (press > arming.ArmedAt)) && !emptiedByActivation) ? this._leftFrom : this._changeFrom;
		}

		// Follows the foreground from look to look: when it changes, the change happened after the last look
		private void Track(IntPtr foreground, DateTime now)
		{
			if (foreground != this._foreground)
			{
				if (this._foreground != IntPtr.Zero)
				{
					this._leftFrom = this._lastLook;
				}
				this._before = this._foreground;
				this._foreground = foreground;
				this._changeFrom = this._lastLook;
				if ((this._restoring != IntPtr.Zero) && (foreground != IntPtr.Zero) && (foreground != this._restoring))
				{
					this._overtakenBy = foreground;
				}
			}
			if (foreground == this._lastActivated)
			{
				if (!this._lastActivationOver)
				{
					this._lastActivationFrontAt = now;
				}
				this._lastActivationOver = true;
			}
			this._lastLook = now;
		}
	}
}
