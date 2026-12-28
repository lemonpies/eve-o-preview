using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Services.Implementation;

namespace EveOPreview.Services
{
	// What a client's preview can show from the game log (game-log design, section 4). Most urgent first: GameLogRanking has the
	// order. The two invites are one place in that order and one tick box, but only the fleet join line ends the fleet's. Ratting
	// idle is no line of the log: the hub makes it when a client that had bounty ticks has none for GameLogHub.RattingIdleAfter.
	public enum GameLogMarkerKind
	{
		Disconnected,
		Decloak,
		Aggression,
		OutOfAmmo,
		InviteFleet,
		InviteConversation,
		AutopilotArrived,
		RattingIdle,
		BountyTicks,
		// The status effects (status-effects design, sections 1 and 2): a timer from the last line that renewed them, no end line. The
		// neutralizer and the nosferatu are those on the client (their symbols and tick boxes differ, their life and rank do not); the ones
		// the client runs itself give none. GameLogRanking has their places
		WarpScramble,
		WarpDisruption,
		DidntWarp,
		NeutralizerOnYou,
		NosferatuOnYou,
		// Two effects that came as a bleed: Taking damage, whose symbol shows where its Symbol box is ticked, and the Decloak effect, Decloaked's
		// bleed, with no icon of its own. Taking damage runs GameLogHub.UnderFireLife
		// from the last hit that renewed it. The Decloak effect comes from the same line as the Decloak marker, with a tick box of its
		// own, and ends as that marker does: when its client is brought to the front (GameLogHub.IsUntilFocus, GameLogFocusMarkers)
		UnderFire,
		DecloakEffect,
		// the ECM jam on the client (a status effect, GameLogHub.EcmJammedLife from the last jam line), and the two fleet moves the character
		// took, a fleet warp it followed and a regroup (GameLogHub.FleetWarpLife and FleetRegroupLife); a fleet warp a bubble held is Didn't
		// warp instead (GameLogWarpPairing)
		EcmJammed,
		FleetWarp,
		FleetRegroup,
		// The cycle group mark of a preview left out of its cycle group: no line of the log, the preview itself hands it (the overlay adds it
		// to its row), a symbol only, ranked by its place in the Status markers list
		CycleGroup
	}

	// The tick boxes of design 4.1. The ISK counter has text and no marker, Ratting idle a marker that is no line of the log; both are
	// made from the bounty tick lines and are off by default. From WarpScramble on they are the status effects, and so is UnderFire.
	// The neutralizer and the nosferatu have a box each (the Neuts and Nosferatu rows), and DecloakEffect is the Decloak effect's box,
	// beside the Decloak marker's
	public enum GameLogFeature
	{
		SystemName,
		Disconnected,
		Decloak,
		AutopilotArrived,
		OutOfAmmo,
		Invites,
		Aggression,
		UnderFire,
		BountyTicks,
		IskCounter,
		RattingIdle,
		WarpScramble,
		WarpDisruption,
		DidntWarp,
		NeutralizerOnYou,
		NosferatuOnYou,
		DecloakEffect,
		// each status's box, the marker of its own name
		EcmJammed,
		FleetWarp,
		FleetRegroup,
		// The incoming and outgoing damage meter: text and no marker, both directions under the one box
		DamageMeter
	}

	// One active marker, as the hub gives it to the overlay. Life is how long it stays in all, Remaining what is left of that.
	// UntilFocus: the marker ends when its client is looked at, not on
	// a clock. The hub hands it for as long as nothing but the client's own news ends it (GameLogHub.IsUntilFocus), and its Life and
	// Remaining are only what it shows once the client is in front (GameLogHub.FrontLife); GameLogFocusMarkers, in the preview, makes
	// the times the overlay gets. Serial says which firing it is: the same value is the same news, a new one restarts the rule. LineTime is
	// the time EVE wrote in its line (UTC, whole seconds), null when the marker comes from no line: only the rule on invites asks for it.
	public readonly struct GameLogMarker
	{
		public GameLogMarker(GameLogMarkerKind kind, TimeSpan life, TimeSpan remaining)
			: this(kind, life, remaining, false, 0)
		{
		}

		public GameLogMarker(GameLogMarkerKind kind, TimeSpan life, TimeSpan remaining, bool untilFocus, long serial, DateTime? lineTime = null)
		{
			this.Kind = kind;
			this.Life = life;
			this.Remaining = remaining;
			this.UntilFocus = untilFocus;
			this.Serial = serial;
			this.LineTime = lineTime;
		}

		public GameLogMarkerKind Kind { get; }

		public TimeSpan Life { get; }

		public TimeSpan Remaining { get; }

		public bool UntilFocus { get; }

		public long Serial { get; }

		public DateTime? LineTime { get; }
	}

	// The preview's half of the until-focus rule: which of the hub's UntilFocus markers show now, by whether the client is in front. The
	// hub keeps no word of switching; the preview knows whether its client's window has the foreground (ThumbnailView.IsFrontClient; the
	// client used last has not while a browser is in front) and is asked at every refresh, so a marker goes the moment its client comes to
	// the front and not at the hub's next read. Each firing (Serial) goes
	// through three phases: Waiting: it fired while the client was in the back. It has no end of its own and ends when the client is in
	// front. InFront: it fired while the client was in front. It shows GameLogHub.FrontLife, counted from when the preview first saw it.
	// If the client goes to the back inside that time the marker is Waiting again: from then on it is news nobody has read. Done: looked
	// at, or its time in front is over. It stays gone until the hub hands another firing of the kind. A kind the hub no longer hands (a
	// jump, the client's own clear, a tick box off, the client gone) is forgotten at once. The overlay ends an icon at its time, so a
	// Waiting marker is handed with an end that stays the same at every call and comes round again every GameLogHub.WaitingLife less
	// GameLogHub.WaitingRenewBefore: a carrier span only, it never reaches its end.
	//
	// A line is read after it was written (EVE's own buffer, then the reader's pace), so a client can be looked at, and left again, before
	// its marker comes. For an invite, and for no other kind (EndsWithVisit), the rule therefore goes by when the line was written
	// (GameLogMarker.LineTime) against when the client last came to the front (Look): an invite from before that is one the player went to
	// that client for, and it does not wait for another look. Read after the client was left it is Done at once; read while the client is
	// still in front it shows as InFront does, and is Done when the client goes to the back. An invite written while the client was in front
	// already keeps the rule above. EVE writes whole seconds, rounded down, and by its own clock, so an invite written just after the visit
	// can count as before it. That is why every other kind keeps the rule above whatever its line's time: the player may not know of it yet,
	// and an alert must never end unseen.
	public sealed class GameLogFocusMarkers
	{
		private enum Phase
		{
			Waiting,
			InFront,
			Done
		}

		private sealed class Firing
		{
			public long Serial;
			public Phase Phase;
			public DateTime End;
			// InFront only: an invite from before the client came to the front, so the client going to the back ends the marker
			public bool EndsWithVisit;
		}

		private readonly Func<DateTime> _clock;
		private readonly Func<DateTime> _utcClock;
		private readonly Dictionary<GameLogMarkerKind, Firing> _firings = new Dictionary<GameLogMarkerKind, Firing>();
		private IReadOnlyList<GameLogMarker> _handed = new GameLogMarker[0];
		// When the hub's list was handed: at a later refresh a marker with a clock has that much less time left, so no look moves its end
		private DateTime _handedAt;
		// Counts what a call changed in the markers shown: a phase, or the end of a marker that waits
		private int _changes;
		// Whether the client was in front at the last look, and when it last came to the front (UTC): null until it was seen there
		private bool _isInFront;
		private DateTime? _cameToFront;

		// clock times what is shown and may be any clock that only moves forward; utcClock is the PC's UTC, which the lines' times are held against
		public GameLogFocusMarkers(Func<DateTime> clock, Func<DateTime> utcClock)
		{
			this._clock = clock;
			this._utcClock = utcClock;
		}

		// True while the hub's list holds a marker the front client can end: only then does the preview ask again at its refresh
		public bool HasUntilFocus { get; private set; }

		// Whether the client is in front now, to be told also while no marker waits: an invite read later is judged by it
		public void Look(bool front)
		{
			if (front && !this._isInFront)
			{
				this._cameToFront = this._utcClock();
			}

			this._isInFront = front;
		}

		// The hub's list as it is handed, and what shows of it now
		public IReadOnlyList<GameLogMarker> Take(IReadOnlyList<GameLogMarker> markers, bool front)
		{
			this._handed = markers ?? new GameLogMarker[0];
			this._handedAt = this._clock();
			this.HasUntilFocus = this._handed.Any(marker => marker.UntilFocus);
			this.Judge(front);
			return this.Shown();
		}

		// The same list again, at a refresh: what shows now when that changed since the last call, null when it did not
		public IReadOnlyList<GameLogMarker> Update(bool front)
		{
			int before = this._changes;
			this.Judge(front);
			return (this._changes == before) ? null : this.Shown();
		}

		private void Judge(bool front)
		{
			this.Look(front);
			DateTime now = this._clock();
			HashSet<GameLogMarkerKind> handed = new HashSet<GameLogMarkerKind>();
			foreach (GameLogMarker marker in this._handed.Where(marker => marker.UntilFocus))
			{
				handed.Add(marker.Kind);
				if (!this._firings.TryGetValue(marker.Kind, out Firing firing) || (firing.Serial != marker.Serial))
				{
					firing = new Firing { Serial = marker.Serial };
					this._firings[marker.Kind] = firing;
					GameLogFocusMarkers.Begin(firing, front, this.EndsWithVisit(marker), now);
					this._changes++;
				}
				else if (GameLogFocusMarkers.Move(firing, front, now))
				{
					this._changes++;
				}
			}

			foreach (GameLogMarkerKind gone in this._firings.Keys.Where(kind => !handed.Contains(kind)).ToList())
			{
				this._firings.Remove(gone);
			}
		}

		// An invite from before the client last came to the front: that visit was the player's answer to it
		private bool EndsWithVisit(GameLogMarker marker)
		{
			return (marker.Kind is GameLogMarkerKind.InviteFleet or GameLogMarkerKind.InviteConversation) && (marker.LineTime <= this._cameToFront);
		}

		private static void Begin(Firing firing, bool front, bool endsWithVisit, DateTime now)
		{
			if (front)
			{
				firing.Phase = Phase.InFront;
				firing.End = now + GameLogHub.FrontLife;
				firing.EndsWithVisit = endsWithVisit;
			}
			else if (endsWithVisit)
			{
				firing.Phase = Phase.Done;
			}
			else
			{
				GameLogFocusMarkers.Wait(firing, now);
			}
		}

		private static void Wait(Firing firing, DateTime now)
		{
			firing.Phase = Phase.Waiting;
			firing.End = now + GameLogHub.WaitingLife;
		}

		// True when what shows of the firing changed
		private static bool Move(Firing firing, bool front, DateTime now)
		{
			switch (firing.Phase)
			{
				case Phase.Waiting:
					if (front)
					{
						firing.Phase = Phase.Done;
						return true;
					}

					if ((firing.End - now) < GameLogHub.WaitingRenewBefore)
					{
						GameLogFocusMarkers.Wait(firing, now);
						return true;
					}

					return false;
				case Phase.InFront:
					if ((now >= firing.End) || (!front && firing.EndsWithVisit))
					{
						firing.Phase = Phase.Done;
						return true;
					}

					if (!front)
					{
						GameLogFocusMarkers.Wait(firing, now);
						return true;
					}

					return false;
				default:
					return false;
			}
		}

		private IReadOnlyList<GameLogMarker> Shown()
		{
			DateTime now = this._clock();
			TimeSpan gone = now - this._handedAt;
			List<GameLogMarker> shown = new List<GameLogMarker>();
			foreach (GameLogMarker marker in this._handed)
			{
				if (!marker.UntilFocus)
				{
					shown.Add((gone <= TimeSpan.Zero) ? marker : new GameLogMarker(marker.Kind, marker.Life, marker.Remaining - gone, false, marker.Serial));
				}
				else if (this._firings.TryGetValue(marker.Kind, out Firing firing) && (firing.Phase != Phase.Done))
				{
					TimeSpan life = (firing.Phase == Phase.InFront) ? GameLogHub.FrontLife : GameLogHub.WaitingLife;
					shown.Add(new GameLogMarker(marker.Kind, life, firing.End - now, true, marker.Serial));
				}
			}

			return shown;
		}
	}

	// One open client as the hub knows it: its window, and what the reader needs of it
	public sealed class GameLogHubClient
	{
		public GameLogHubClient(IntPtr window, string name, DateTime startUtc)
		{
			this.Window = window;
			this.Client = new GameLogClient(name, startUtc);
		}

		public IntPtr Window { get; }

		public GameLogClient Client { get; }
	}

	// One preview's window as the thumbnail manager sees it, which GameLogRunner makes the hub's clients of. Character is null while the
	// window has none yet (the login screen)
	public sealed class GameLogWindow
	{
		public GameLogWindow(IntPtr window, int processId, string character, bool isOtherProgram)
		{
			this.Window = window;
			this.ProcessId = processId;
			this.Character = character;
			this.IsOtherProgram = isOtherProgram;
		}

		public IntPtr Window { get; }

		public int ProcessId { get; }

		public string Character { get; }

		public bool IsOtherProgram { get; }
	}

	// The switches the hub works by, as plain input (ThumbnailManager.GameLog.cs reads them from the settings). They are the
	// same for every character.
	public sealed class GameLogHubSettings
	{
		private readonly HashSet<GameLogFeature> _features;

		public GameLogHubSettings(bool mainSwitch, IEnumerable<GameLogFeature> features)
		{
			this.MainSwitch = mainSwitch;
			this._features = new HashSet<GameLogFeature>(features);
		}

		public bool MainSwitch { get; }

		// Main switch off, or all tick boxes off: nothing is read (design 1.5)
		public bool AnyOn => this.MainSwitch && (this._features.Count > 0);

		// A feature of the status markers is on, not only the system name: the runner then polls the Gamelogs faster (GameLogRunner.FastPollEvery)
		public bool AnyMarkerOn => this.MainSwitch && ((this._features.Count > 1) || ((this._features.Count == 1) && !this._features.Contains(GameLogFeature.SystemName)));

		// The same switches: the runner reads at once when they changed, even while it leaves its polls out (design 1.5)
		public bool SameAs(GameLogHubSettings other)
		{
			return (other != null) && (this.MainSwitch == other.MainSwitch) && this._features.SetEquals(other._features);
		}

		public bool IsOn(GameLogFeature feature)
		{
			return this.MainSwitch && this._features.Contains(feature);
		}
	}
}
