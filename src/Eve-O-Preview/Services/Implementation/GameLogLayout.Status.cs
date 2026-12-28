using EveOPreview.Configuration.Implementation;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// THE LINE SHAPES AND THE VALUES OF THE STATUS EFFECTS (status-effects design, sections 1 to 3), the same rules as the rest of
	// GameLogLayout: English (the other languages are in GameLogLayout.Localized.cs), every pattern anchored at both ends with a match timeout, names matched and never read out, and
	// built when EVE-O is built. The colours, the bleed numbers' defaults (ThumbnailLimits) and the lives the hub's: set here once.
	public static partial class GameLogLayout
	{
		// Any non-empty overview label (player or NPC; brackets, dashes, plus signs and multiple spaces before the separator follow
		// the player's overview settings). Matched, never kept.
		private const string WarpSource = @"(?!you\b)\S(?:(?! to you!)[^\r\n]){0,300}";
		private const string StatusLabel = @"\S[^\r\n]{0,300}";

		// (combat) "Warp scramble attempt from <label> to you!": any source not starting "you", NPC or player alike. Only "to you!"
		// counts: an outgoing line ("from you") or a third party's ("to <other>") gives no event (design 1.1). Trailing spaces tolerated.
		public static readonly Regex WarpScramble = GameLogLayout.WarpScramblePattern();

		[GeneratedRegex(@"^Warp scramble attempt from " + WarpSource + @" to you! *$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex WarpScramblePattern();

		public static readonly Regex WarpDisruption = GameLogLayout.WarpDisruptionPattern();

		[GeneratedRegex(@"^Warp disruption attempt from " + WarpSource + @" to you! *$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex WarpDisruptionPattern();

		// (combat) "<n> GJ energy neutralized <label> - <module>": the line reads the same both ways, the direction is the first
		// colour of the raw text (NeutIncomingColour, NeutOutgoingColour). The label and module name are not kept (design 1.2). The
		// wide label would take "from <A> to <B>", a neut between two other pilots, as one label, and its first colour would make it a
		// neut on you: a label that starts "from " and holds " to " and a second label before " - " gives no event.
		public static readonly Regex EnergyNeutralized = GameLogLayout.EnergyNeutralizedPattern();

		[GeneratedRegex(@"^\d{1,6} GJ energy neutralized (?!from \S[^\r\n]{0,300}? to \S[^\r\n]{0,300}? - )" + StatusLabel + @" - \S[^\r\n]{0,99}$",
			RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex EnergyNeutralizedPattern();

		// (combat) nosferatu: the sign tells the direction, so no colour is read (design 1.3)
		public static readonly Regex EnergyDrainedIncoming = GameLogLayout.EnergyDrainedIncomingPattern();

		[GeneratedRegex(@"^-\d{1,6} GJ energy drained to " + StatusLabel + @" - \S[^\r\n]{0,99}$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex EnergyDrainedIncomingPattern();

		public static readonly Regex EnergyDrainedOutgoing = GameLogLayout.EnergyDrainedOutgoingPattern();

		[GeneratedRegex(@"^\+\d{1,6} GJ energy drained from " + StatusLabel + @" - \S[^\r\n]{0,99}$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex EnergyDrainedOutgoingPattern();

		// (combat) an ECM jam on the client, NPC or player alike: "You're jammed by <label> - <module>", and an ECM burst's "Your target
		// locks broken by <label> - <module>". Only these two count: the client's own jam ("You jammed <label> - <module>") gives no
		// event. The label and the module are matched, never kept
		public static readonly Regex EcmJammed = GameLogLayout.EcmJammedPattern();

		[GeneratedRegex(@"^(?:You're jammed|Your target locks broken) by " + StatusLabel + @"$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex EcmJammedPattern();

		// The name of the pilot a fleet warp follows: up to six words and 64 characters, more than an invite's three (PilotName) as a name may
		// have more. No word of it starts "in warp", so a line that says the phrase twice is no name
		private const string FleetWarpPilot = @"(?=[^\r\n]{1,64} in warp$)[\p{L}\p{N}'\-\.]{1,24}(?: (?!in warp\b)[\p{L}\p{N}'\-\.]{1,24}){0,5}";

		// (any tag) a fleet warp that this character took part in (design 1.5): "Following <pilot> in warp". The name is matched, never kept.
		public static readonly Regex FleetWarpFollow = GameLogLayout.FleetWarpFollowPattern();

		[GeneratedRegex(@"^Following " + FleetWarpPilot + @" in warp$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex FleetWarpFollowPattern();

		// (any tag) "Regrouping to <pilot>", which the 2026-10-25 analysis counted beside the follow line and which is a fleet warp too, held
		// for a bubble line as the follow line is; by design a marker of its own (Fleet regroup). The name is held to a short text without
		// brackets, markup or a colon. The pilot who gives the order gets a bare "Regrouping", which gives no event: a fleet warp writes that
		// pilot no line either
		public static readonly Regex FleetRegroup = GameLogLayout.FleetRegroupPattern();

		[GeneratedRegex(@"^Regrouping to [^\[\]<>:\s][^\[\]<>:\r\n]{0,63}$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex FleetRegroupPattern();

		// (any tag) "You are within a warp disruption zone...". Only the phrase is verified (the 2026-10-25 analysis matched on nothing else);
		// the tail of the design note's sample ("Get <n> meters from <object> to warp.") is made up, so the tail is any short text without
		// brackets or markup, as the regroup line's is. It gives Didn't warp alone too (a warp by hand that failed); with a fleet-warp line
		// within a second the two are one failed warp, and no fleet move shows (GameLogWarpPairing).
		public static readonly Regex WarpBubbleBlocked = GameLogLayout.WarpBubbleBlockedPattern();

		[GeneratedRegex(@"^You are within a warp disruption zone\b[^\[\]<>\r\n]{0,150}$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex WarpBubbleBlockedPattern();

		// (notify) three more reasons a warp by hand or a fleet warp didn't go, each the same event as the bubble line, alone too: "<object> is
		// intersecting your warp path" (a drag or stop bubble on the way; that wording is not checked against a real line), "You cannot warp
		// while you are cloaked." and "External factors are preventing your warp and/or jump drive from responding to this command." EVE says the
		// latter of a module too ("... your Warp ... from responding ..."), with a capital: that is no warp
		public static readonly Regex WarpBlockedNotice = GameLogLayout.WarpBlockedNoticePattern();

		[GeneratedRegex(@"^(?:[^\[\]<>:\r\n]{1,150} is intersecting your warp path|You cannot warp while you are cloaked|External factors are preventing your warp)\b[^\[\]<>:\r\n]{0,150}$",
			RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex WarpBlockedNoticePattern();

		// The first colour of a neut line's raw text, read before the markup is removed (design 1.2)
		public static readonly Regex FirstColour = GameLogLayout.FirstColourPattern();

		[GeneratedRegex(@"<color=(?<argb>0x[0-9A-Fa-f]{8})>", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex FirstColourPattern();

		// The first colour of an incoming neut (you are neutralized) and of an outgoing one (you neutralize). Any other colour, or
		// none, gives no event: a game update that changes them breaks only the neut markers, and safely.
		public const string NeutIncomingColour = "0xffe57f7f";
		public const string NeutOutgoingColour = "0xff7fffff";

		// How long a marker lives after the line that renewed it (design 2): constants, not settings (the go, 2026-11-15). Then its symbol and
		// its bleed fade away at once, with no linger (ThumbnailOverlay.HasCombatEnding)
		public const int WarpScrambleLifeSeconds = 5;
		public const int WarpDisruptionLifeSeconds = 5;
		public const int DidntWarpLifeSeconds = 8;
		public const int EnergyLifeSeconds = 12;
		// the ECM jam an urgent status's 20 s. The two fleet moves are short news: 4 s, and with their own short linger and fade
		// (ThumbnailOverlay.FleetMoveLingerDuration, FleetMoveFadeDuration) their symbol is gone after 7 s
		public const int EcmJammedLifeSeconds = 20;
		public const int FleetWarpLifeSeconds = 4;
		public const int FleetRegroupLifeSeconds = 4;

		// The colour bleed's colours as 0xRRGGBB (design 3.2); provisional until the mockup of step 6. Red is Taking damage's alone.
		public const int WarpScrambleRgb = 0x2447B8;
		public const int WarpDisruptionRgb = 0x3F7FE0;
		public const int DidntWarpRgb = WarpDisruptionRgb;
		public const int EnergyNeutralizedRgb = 0xE6C229;
		public const int NosferatuRgb = 0xE8A82E;

		// The bleed's look at the reference preview of 230 x 129 (design 3.2): every width is a fraction of the shorter side, so the
		// look is the same at every size. The strength is an opacity and does not scale.
		public const int BleedReferenceWidth = 230;
		public const int BleedReferenceHeight = 129;
		// A tenth of the shorter side (down from a fifth): 13 px at 230 x 129 and 22 px at 384 x 216, so the bleed is a glow at the edge and no
		// longer a frame reaching 40 px into the client. It is the reach the mock-up's look stands at, where the whole preview's wash is the shape's
		// own (OverlayLayout.GlowWashAlpha). A number of its own, not the setting's default: a new default moves no look a profile already has
		public const double BleedFadeFraction = 0.10;
		// The strength was the share of painted pixels in the 8 x 8 dither of the colour-keyed overlay (tuned to 0.20, about 13 of 64
		// cells). The dither went; the strength keeps its 64 steps, and this is the one the mock-up's look stands at, which the glow maps onto its
		// alpha at the edge (OverlayLayout.GlowEdgeAlpha). A number of its own too, not the setting's default
		public const double BleedEdgeStrength = 0.20;
		public const int BleedFadeFloorPixels = 3;
		// Half of the old quarter, in step with the fade; 0.125 is exact in binary, so a floor-sized fade fits from 24 px up
		public const double BleedFadeCeilingFraction = ThumbnailLimits.BleedReachMax;
		// The reach and the strength are settings (the two Strength sliders; their defaults: ThumbnailLimits). The reach is held
		// from the floor at the reference preview (3 of its 129 px) up to the ceiling, so no setting asks for a glow that is a frame over the
		// client; the strength is held to whole 64ths (the dither's cells previously), from 1 to all 64
		public const double BleedReachMinFraction = (double)BleedFadeFloorPixels / BleedReferenceHeight;
		public const int BleedDitherCells = ThumbnailLimits.BleedStrengthCells;

		// the bleed is a smooth glow in a window of its own (BleedGlowWindow), in the two shapes picked from the mockups of 2026-11-27,
		// at the reach and strength above. E, the pulse (on by default): a glow in from every edge, its depth a share of the shorter
		// side, its alpha at the edge rising and falling between the two numbers once a period: from all of it down to 30 % and back
		// every 1.4 s, the Dummy preview's pulse. B, with the pulse off: still, a light wash over the whole preview under an edge glow that
		// reaches further. Each falls to nothing at its depth
		public const double GlowPulseDepthFraction = 0.16;
		public const double GlowPulseEdgeAlphaHigh = 0.80;
		public const double GlowPulseEdgeAlphaLow = GlowPulseEdgeAlphaHigh * 0.30;
		public const int GlowPulsePeriodMilliseconds = 1400;
		public const double GlowStillDepthFraction = 0.22;
		public const double GlowStillEdgeAlpha = 0.55;
		public const double GlowStillWashAlpha = 0.18;
	}
}
