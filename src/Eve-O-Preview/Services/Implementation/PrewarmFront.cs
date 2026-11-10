using System;
using System.Linq;

namespace EveOPreview.Services
{
	// Ctrl+click on the thumbnail of the client in front, whose minimize waits for the prewarm's minimizes first (see
	// ThumbnailManager.ThumbnailDeactivated). What the user does meanwhile is later than the Ctrl+click and wins, as it
	// did when the minimize came at the click: after a switch (away from the client, which minimized it already, or
	// away and back) or an activation EVE-O started (a plain click on the same thumbnail to undo it, a key, a client's
	// own hotkey), or once the client came to the foreground when it wasn't at the click, it is not minimized.
	sealed class PrewarmFrontMinimize
	{
		private int _switches;
		private int _activations;

		// A switch happened (ThumbnailManager.PrewarmAfterSwitch)
		public void Switched()
		{
			this._switches++;
		}

		// EVE-O started an activation of a client (a key, a thumbnail, a client's own hotkey), switch or not
		public void Activated()
		{
			this._activations++;
		}

		// At the click
		public (int Switches, int Activations, bool WasForeground) Note(bool isForeground)
		{
			return (this._switches, this._activations, isForeground);
		}

		// After the wait: why the minimize is no longer wanted (switch, activation, foreground); null if it still is
		public string Undone((int Switches, int Activations, bool WasForeground) click, bool isForeground)
		{
			if (this._switches != click.Switches)
			{
				return "switch";
			}
			if (this._activations != click.Activations)
			{
				return "activation";
			}
			if (!click.WasForeground && isForeground)
			{
				return "foreground";
			}
			return null;
		}
	}

	// After a Ctrl+click on the thumbnail of the client in front has minimized it (see ThumbnailManager.ThumbnailDeactivated).
	// Seen in live play (r025): the click gives EVE-O's thumbnail the foreground, so once the client in front is minimized
	// Windows doesn't hand the foreground to the next window down, as it does when the user minimizes the client in front: a
	// hook reported a foreground event for the priority client on top, but GetForegroundWindow, polled every 10 ms, stayed on
	// EVE-O's thumbnail for 3.5 s, until the next key. EVE-O follows only a client in the foreground, so its active client,
	// highlight, prewarm and priority boost stayed on the minimized client, while the keys went to the thumbnail. With
	// priority clients up (never minimized) the focus can't go to none of the clients. So, if the client in front had the
	// foreground until the click (AtClick, from the looks before it, see Seen), for WAIT_MS after that minimize, at each look:
	// - a client other than the minimized one in the foreground (Windows handed it over): followed at once, as any switch
	// EVE-O didn't start (Follow), unless EVE-O is about to minimize it (the client just left, its lazy minimize pending,
	// or one of the prewarm's, see TargetRejected): then the first client below the client in front EVE-O keeps up gets it
	// (HandOver, Why <token>_followed), or with none nothing more (Done, Why <token>_followed). Seen in the lab (r223,
	// r224, r226: 3 of 42 Ctrl+clicks of ctrl-click-front-prewarm case 2): a Ctrl+click 150 ms after a cycle key, before
	// the lazy minimize of the client just left landed; Windows handed that client the foreground, and following it put it
	// back in front
	// - EVE-O's own window or no window in the foreground: the first client below the client in front EVE-O keeps up (see
	//   TargetRejected), if still up, gets it through the switch's own activation, as Windows would have given it
	//   (HandOver)
	// - another application's window in the foreground, the minimized client back in front, a switch or an activation
	//   EVE-O started (the user's later key or click wins), or WAIT_MS over whatever the foreground: nothing more (Done,
	//   with Why for the log)
	sealed class PrewarmFrontHandover
	{
		public const int WAIT_MS = 1000;

		public enum Foreground { None, Own, Client, Other }

		public enum Step { Nothing, Wait, Follow, HandOver, Done }

		private bool _pending;
		private IntPtr _minimized;
		private DateTime _at;
		private string _noTarget;
		// Before a Ctrl+click (see Seen): the window in the foreground at the last look that saw one, and whether the last
		// look saw none
		private IntPtr _seen;
		private bool _lastLookSawNone;

		// The first client below the client in front EVE-O keeps up (IntPtr.Zero: none, or not one to hand over to)
		public IntPtr Target { get; private set; }

		// After Done: why nothing more was done, one token for the log (no_client_next or why the client next down was
		// not taken, other_application, restored, timed_out, or <token>_followed: Windows handed the foreground to a client
		// EVE-O is about to minimize). After HandOver: <token>_followed when the hand-over replaces following such a client,
		// null otherwise
		public string Why { get; private set; }

		// The last look before the Ctrl+click saw no foreground window (see Seen), for the log
		public bool LookSawNone { get; private set; }

		public bool Pending => this._pending;

		// One look at the foreground (UpdatePrewarm, every stack timer tick), kept for the next Ctrl+click (see AtClick). A
		// look that sees no foreground window keeps the window seen before it. Seen on the lab PC (r034, r035: 2 of 72
		// Ctrl+clicks on the thumbnail of the client in front with no handover line, the thumbnail left in the foreground):
		// the click takes the foreground from the client in front at the button's press, when Windows makes EVE-O's thread
		// the foreground one with no window active yet (GetForegroundWindow NULL, 1 to 5 ms) until that thread reads the
		// click and activates the thumbnail. A stack timer tick already running at the press looks in between and sees
		// none; taken as the foreground before the click, the client in front hadn't had it, and nothing was armed
		public void Seen(IntPtr foreground)
		{
			this._lastLookSawNone = (foreground == IntPtr.Zero);
			if (foreground != IntPtr.Zero)
			{
				this._seen = foreground;
			}
		}

		// At a Ctrl+click on the thumbnail of the client in front (front; foregroundNow: the foreground now, the thumbnail's
		// as a rule): Had, that client had the foreground until the click (seen at the last look that saw a window, or in
		// the foreground still); SawNone, the last look saw none (the click's own change of the foreground, see Seen)
		public (bool Had, bool SawNone) AtClick(IntPtr front, IntPtr foregroundNow)
		{
			bool had = (front != IntPtr.Zero) && ((this._seen == front) || (foregroundNow == front));
			return (had, this._lastLookSawNone);
		}

		// May the client next down under the client in front get the foreground after that minimize? null if it may, or why
		// not, one token for the log. Never one of the prewarm's clients (prewarmed, in its grace period, or a minimize of it
		// pending) or the client just left (its lazy minimize pending): EVE-O is about to minimize those. With Minimize
		// inactive clients on, every other client up that isn't a priority client is one EVE-O minimizes too (such as one the
		// refresh-minimized hotkey brought up), so only a priority client
		public static string TargetRejected(bool minimizeInactive, bool isPriority, bool keptByPrewarm, bool reminimizePending, bool lazyMinimizePending)
		{
			if (keptByPrewarm || reminimizePending)
			{
				return "next_prewarm";
			}
			if (lazyMinimizePending)
			{
				return "next_minimizing";
			}
			if (minimizeInactive && !isPriority)
			{
				return "next_not_priority";
			}
			return null;
		}

		// May EVE-O follow a client Windows handed the foreground to after that minimize? null if it may, or why not
		// (next_prewarm, next_minimizing): TargetRejected's test of the clients EVE-O is about to minimize. A client up that
		// isn't a priority client, with Minimize inactive clients on, is followed: once it is the active client EVE-O keeps
		// it up
		public static string FollowRejected(bool keptByPrewarm, bool reminimizePending, bool lazyMinimizePending)
		{
			return PrewarmFrontHandover.TargetRejected(false, false, keptByPrewarm, reminimizePending, lazyMinimizePending);
		}

		// The client in front was minimized by the Ctrl+click; target: the first client below it EVE-O keeps up, to hand over
		// to, if any; noTarget: without one, why (for Why; null: no client next down); lookSawNone: AtClick's SawNone (for the log)
		public void Minimized(IntPtr minimized, IntPtr target, DateTime now, string noTarget = null, bool lookSawNone = false)
		{
			this._pending = true;
			this._minimized = minimized;
			this.Target = target;
			this._noTarget = noTarget;
			this._at = now;
			this.Why = null;
			this.LookSawNone = lookSawNone;
		}

		// A switch (EVE-O's or the user's): nothing more to do
		public void Switched()
		{
			this._pending = false;
		}

		// EVE-O started an activation (a key, a thumbnail, a client's own hotkey): that later action wins, before its switch
		// is carried out (the thumbnail path activates on a pool thread first)
		public void Activated()
		{
			this._pending = false;
		}

		public void Clear()
		{
			this._pending = false;
		}

		public int SinceMs(DateTime now)
		{
			return (int)(now - this._at).TotalMilliseconds;
		}

		// One look: what the foreground is (foregroundHandle: the window, for a client); clientRejected: for a client, why
		// EVE-O doesn't follow it (FollowRejected), null if it does
		public Step Look(Foreground foreground, IntPtr foregroundHandle, DateTime now, string clientRejected = null)
		{
			if (!this._pending)
			{
				return Step.Nothing;
			}

			if ((now - this._at).TotalMilliseconds >= PrewarmFrontHandover.WAIT_MS)
			{
				// Over, whatever the foreground is now (a look can come late: a steal handled first, EVE-O stopped a while)
				return this.Done("timed_out");
			}

			switch (foreground)
			{
				case Foreground.Client:
					if (foregroundHandle == this._minimized)
					{
						return this.Done("restored");
					}
					if (clientRejected != null)
					{
						// EVE-O is about to minimize it: not followed (see the class)
						if ((this.Target == IntPtr.Zero) || (this.Target == foregroundHandle))
						{
							return this.Done(clientRejected + "_followed");
						}
						this._pending = false;
						this.Why = clientRejected + "_followed";
						return Step.HandOver;
					}
					this._pending = false;
					return Step.Follow;
				case Foreground.Own:
				case Foreground.None:
					if (this.Target == IntPtr.Zero)
					{
						return this.Done(this._noTarget ?? "no_client_next");
					}
					this._pending = false;
					return Step.HandOver;
				case Foreground.Other:
					return this.Done("other_application");
				default:
					return Step.Wait;
			}
		}

		private Step Done(string why)
		{
			this._pending = false;
			this.Why = why;
			return Step.Done;
		}
	}

	// The client in front minimized and restored again without a switch (the user's own minimize, or a Ctrl+click on its
	// thumbnail, then a restore from the taskbar or its thumbnail): that restore is followed by EVE's first frame, as a
	// switch's is, so the next prewarm waits for it too (PrewarmTiming). A switch's own restore is left to the switch.
	struct PrewarmFrontRestore
	{
		private bool _upSeen;
		private bool _minimizedSeen;

		// A switch: the new client's own restore, if any, is counted by the switch
		public void Switched()
		{
			this._upSeen = false;
			this._minimizedSeen = false;
		}

		// EVE-O minimized the client in front (Ctrl+click on its thumbnail)
		public void Minimized()
		{
			this._minimizedSeen = true;
		}

		// One look at the client in front; true when it is up again after a minimize since the switch
		public bool Observe(bool isMinimized)
		{
			if (isMinimized)
			{
				this._minimizedSeen |= this._upSeen;
				return false;
			}

			this._upSeen = true;
			bool restored = this._minimizedSeen;
			this._minimizedSeen = false;
			return restored;
		}
	}
}
