using System;

namespace EveOPreview.Services
{
	// What the game log parser makes of one line (game-log design, section 2). The set of kinds is open: a later feature adds kinds and
	// patterns in GameLogLayout, and a new consumer of the events. The status effects (status-effects design, section 1) come from
	// WarpScramble on.
	public enum GameLogEventKind
	{
		SystemChanged,
		Disconnected,
		Decloaked,
		AutopilotArrived,
		OutOfAmmo,
		InviteFleet,
		InviteConversation,
		// Ends a fleet invite (design 4). The parser has no pattern for it yet: the note has no sample of the line (question 14)
		FleetJoined,
		UnderFire,
		BountyTick,
		Aggression,
		// "Loading the ...": no marker of its own. GameLogReloadFilter uses it and it goes no further; Detail is the text behind "Loading the",
		// or the whole line of a client in another language
		ModuleLoading,
		// "Warp scramble attempt from ... to you!" and the same for a disruption: Incoming, no Detail
		WarpScramble,
		WarpDisruption,
		// A neut ("<n> GJ energy neutralized ...", the direction is the first colour of the raw line) and a nosferatu ("-<n> GJ energy
		// drained to ..." is Incoming, "+<n> GJ energy drained from ..." Outgoing): no Detail, no module and no name
		EnergyNeutralized,
		EnergyDrained,
		// The lines of a fleet warp (design 1.5), no Detail: the follow line, the bubble line and (FleetRegroup, below) the regroup line.
		// GameLogWarpPairing pairs them. DidntWarp is what that class gives for a bubble line, alone (a warp by hand) or within a second of a
		// fleet-warp line read before it (Time is then the later line's), and the hub shows its marker. A follow or regroup line with no bubble
		// line in its poll goes on at once, and the hub shows its Fleet warp or Fleet regroup marker and ends an earlier DidntWarp with a follow
		// line
		FleetWarpFollow,
		WarpBubbleBlocked,
		DidntWarp,
		// "You're jammed by <label> - <module>" (combat), the jam on the client: Incoming, no Detail, no name; and the regroup line of a fleet warp
		// ("Regrouping to <pilot>"), split from FleetWarpFollow so the two are markers of their own, held for a bubble line as it is
		EcmJammed,
		FleetRegroup,
		// The client's own hit ("<n> to ..."), for the damage meter: Amount is <n>, no Detail and no name. A hit on the client is UnderFire,
		// with its Amount
		DamageDealt
	}

	// Whose side an event is on, for the kinds that have two (a neut or nosferatu on you or by you). A value of an enum, never a name.
	public enum GameLogEventDirection
	{
		None,
		Incoming,
		Outgoing
	}

	// Time is the line's own time (EVE's UTC), good for ordering only. Detail is a short text only where a feature shows one: the
	// system name, the module name, the ISK amount; otherwise empty. Amount is the damage of a hit (UnderFire, DamageDealt), otherwise 0. It never holds a player's, corp's or ship's name, and the
	// record has no field for an inviter. Direction is None except on a neut and a nosferatu (Incoming, Outgoing) and on a scramble,
	// a disruption and an ECM jam (Incoming: only attempts on you give an event).
	public readonly struct GameLogEvent
	{
		public GameLogEvent(GameLogEventKind kind, DateTime time, string detail)
			: this(kind, time, detail, GameLogEventDirection.None)
		{
		}

		public GameLogEvent(GameLogEventKind kind, DateTime time, string detail, GameLogEventDirection direction, int amount = 0)
		{
			this.Kind = kind;
			this.Time = time;
			this.Detail = detail ?? string.Empty;
			this.Direction = direction;
			this.Amount = amount;
		}

		public GameLogEventKind Kind { get; }

		public DateTime Time { get; }

		public string Detail { get; }

		public GameLogEventDirection Direction { get; }

		public int Amount { get; }
	}
}
