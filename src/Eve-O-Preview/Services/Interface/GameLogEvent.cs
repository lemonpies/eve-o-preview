using System;

namespace EveOPreview.Services
{
	// What the game log parser makes of one line (game-log design, section 2). The set of kinds is open: a later feature adds kinds and
	// patterns in GameLogLayout, and a new consumer of the events. The status effects (status-effects design, section 1) are the last seven.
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
		// "Loading the ...": no marker of its own. GameLogReloadFilter uses it and it goes no further; Detail is the text behind "Loading the"
		ModuleLoading,
		// "Warp scramble attempt from ... to you!" and the same for a disruption: Incoming, no Detail
		WarpScramble,
		WarpDisruption,
		// A neut ("<n> GJ energy neutralized ...", the direction is the first colour of the raw line) and a nosferatu ("-<n> GJ energy
		// drained to ..." is Incoming, "+<n> GJ energy drained from ..." Outgoing): no Detail, no module and no name
		EnergyNeutralized,
		EnergyDrained,
		// The two lines of a fleet warp (design 1.5), no Detail: no marker of their own. GameLogWarpPairing uses them, as ModuleLoading is
		// used. DidntWarp is what that class gives when both come within a second: Time is the later line's, and the hub shows its marker.
		// A follow line no bubble line came for goes on as FleetWarpFollow after the hold, and the hub ends an earlier DidntWarp with it.
		FleetWarpFollow,
		WarpBubbleBlocked,
		DidntWarp
	}

	// Whose side an event is on, for the kinds that have two (a neut or nosferatu on you or by you). A value of an enum, never a name.
	public enum GameLogEventDirection
	{
		None,
		Incoming,
		Outgoing
	}

	// Time is the line's own time (EVE's UTC), good for ordering only. Detail is a short text only where a feature shows one: the
	// system name, the module name, the ISK amount; otherwise empty. It never holds a player's, corp's or ship's name, and the
	// record has no field for an inviter. Direction is None except on a neut and a nosferatu (Incoming, Outgoing) and on a scramble and
	// a disruption (Incoming: only attempts on you give an event).
	public readonly struct GameLogEvent
	{
		public GameLogEvent(GameLogEventKind kind, DateTime time, string detail)
			: this(kind, time, detail, GameLogEventDirection.None)
		{
		}

		public GameLogEvent(GameLogEventKind kind, DateTime time, string detail, GameLogEventDirection direction)
		{
			this.Kind = kind;
			this.Time = time;
			this.Detail = detail ?? string.Empty;
			this.Direction = direction;
		}

		public GameLogEventKind Kind { get; }

		public DateTime Time { get; }

		public string Detail { get; }

		public GameLogEventDirection Direction { get; }
	}
}
