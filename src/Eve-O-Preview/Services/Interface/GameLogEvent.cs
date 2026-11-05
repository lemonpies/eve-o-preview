using System;

namespace EveOPreview.Services
{
	// What the game log parser makes of one line (game-log design, section 2). The set of kinds is open: a later feature (the
	// status effects, section 9) adds kinds and patterns in GameLogLayout, and a new consumer of the events.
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
		ModuleLoading
	}

	// Time is the line's own time (EVE's UTC), good for ordering only. Detail is a short text only where a feature shows one: the
	// system name, the module name, the ISK amount; otherwise empty. It never holds a player's, corp's or ship's name, and the
	// record has no field for an inviter.
	public readonly struct GameLogEvent
	{
		public GameLogEvent(GameLogEventKind kind, DateTime time, string detail)
		{
			this.Kind = kind;
			this.Time = time;
			this.Detail = detail ?? string.Empty;
		}

		public GameLogEventKind Kind { get; }

		public DateTime Time { get; }

		public string Detail { get; }
	}
}
