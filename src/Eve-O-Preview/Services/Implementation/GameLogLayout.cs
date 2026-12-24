using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// EVERYTHING THE GAME LOG PARSER ASSUMES ABOUT THE TEXT OF EVE'S LOG LINES IS IN THIS CLASS (game-log design, sections 2 and 3).
	// The patterns are English. The texts of a client in another language are in GameLogLayout.Localized.cs and are tried behind
	// them. A line that is neither is no event, the safe outcome.
	//
	// Line shape: "[ yyyy.MM.dd HH:mm:ss ] (tag) text", the text with markup tags (<b>, <color=...>, <localized ...>) that the
	// parser removes before it matches. The Local chat log has "[ yyyy.MM.dd HH:mm:ss ] Speaker > text" and only the speaker
	// "EVE System" is read (design 1.6).
	// Not verified: that the tags (None, info, notify, question, combat, bounty) don't follow the client's language. Combat lines
	// count NPCs and players alike (the design rule, 2026-12-03): only the fixed words, direction and colour are matched, never
	// the overview label between them. The tests use made-up names. No WinForms and no Windows, so unit tests can cover it.
	//
	// Every pattern is built when EVE-O is built ([GeneratedRegex]), not compiled at run time: the first start of the reader emits
	// no code, and each field holds the one instance its generated method gives.
	public static partial class GameLogLayout
	{
		// The reader discards the rest of a line past this length (design 1.5); the parser gives no event for such a line.
		public const int MaxLineLength = 1000;

		// The match timeout of every pattern, in the form the generator takes
		public const int MatchTimeoutMilliseconds = 250;

		public const string TimeFormat = "yyyy.MM.dd HH:mm:ss";

		public const string TagNone = "None";
		public const string TagInfo = "info";
		public const string TagNotify = "notify";
		public const string TagQuestion = "question";
		public const string TagCombat = "combat";
		public const string TagBounty = "bounty";

		public const string LocalSpeaker = "EVE System";

		public const string GamelogFilePattern = "*.txt";
		public const string LocalFilePattern = "Local_*.txt";

		// Local_<date>_<time>[_<id>].txt. LocalFilePattern alone would also take a player channel named "Local_something", and no
		// other channel's log is opened.
		public static readonly Regex LocalFileName = GameLogLayout.LocalFileNamePattern();

		[GeneratedRegex(@"^Local_\d{8}_\d{6}(?:_\d{1,20})?\.txt$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex LocalFileNamePattern();

		// <date>_<time>_<character id>.txt is a character's game log. <date>_<time>.txt is one EVE writes for a client with no character: at the
		// login screen, and once its connection is lost (GameLogReader.Unnamed.cs). The time is when the session began, in EVE's time (UTC), to
		// the second
		public static readonly Regex GamelogFileName = GameLogLayout.GamelogFileNamePattern();

		[GeneratedRegex(@"^(?<second>\d{8}_\d{6})(?<character>_\d{1,20})?\.txt$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex GamelogFileNamePattern();

		// The <date>_<time> of those names
		public const string FileSecondFormat = "yyyyMMdd_HHmmss";

		// The header of a log file (design 1.3): a rule of dashes, the lines below, a rule of dashes. Chat logs pad the value and
		// write "Session started", Gamelogs "Session Started".
		public static readonly Regex HeaderRule = GameLogLayout.HeaderRulePattern();

		[GeneratedRegex(@"^\s*-{10,}\s*$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex HeaderRulePattern();

		// The most characters of a Listener, as in the pattern below
		public const int MaxListenerLength = 100;

		public static readonly Regex HeaderListener = GameLogLayout.HeaderListenerPattern();

		[GeneratedRegex(@"^\s*Listener:(?<name>[^\r\n]{0,100})$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex HeaderListenerPattern();

		public static readonly Regex HeaderSession = GameLogLayout.HeaderSessionPattern();

		[GeneratedRegex(@"^\s*Session Started:\s*(?<time>\d{4}\.\d{2}\.\d{2} \d{2}:\d{2}:\d{2})\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
			MatchTimeoutMilliseconds)]
		private static partial Regex HeaderSessionPattern();

		// A byte order mark in front is allowed (the first line of a file); white space in front is not.
		public static readonly Regex Markup = GameLogLayout.MarkupPattern();

		[GeneratedRegex(@"<[^<>]*>", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex MarkupPattern();

		public static readonly Regex GameLogLine = GameLogLayout.GameLogLinePattern();

		[GeneratedRegex(@"^﻿?\[ (?<time>\d{4}\.\d{2}\.\d{2} \d{2}:\d{2}:\d{2}) \] \((?<tag>[A-Za-z]{1,16})\) (?<text>.*)$",
			RegexOptions.CultureInvariant | RegexOptions.Singleline, MatchTimeoutMilliseconds)]
		private static partial Regex GameLogLinePattern();

		// The head of a Local line; the text behind the speaker is not looked at unless the speaker is EVE System.
		public static readonly Regex LocalLine = GameLogLayout.LocalLinePattern();

		[GeneratedRegex(@"^﻿?\[ (?<time>\d{4}\.\d{2}\.\d{2} \d{2}:\d{2}:\d{2}) \] (?<speaker>[^>\r\n]{1,64}) > ", RegexOptions.CultureInvariant,
			MatchTimeoutMilliseconds)]
		private static partial Regex LocalLinePattern();

		// Names: letters, digits, space, apostrophe (straight, or the typographic pair U+2018 and U+2019 some module names have), hyphen, dot.
		// No colon, bracket or angle bracket, so a player's chat text with the phrase in it cannot be taken for a log line.
		private const string Name = @"[\p{L}\p{N}'\u2018\u2019\-\. ]{1,64}";

		// The inviter's name: at most three words, each without a space. A line with more words in front of the phrase
		// ("Hostile Pilot said Hostile Pilot wants you to join their fleet") gives no invite. A prefix of three words or
		// fewer still matches, because a real name can have spaces: that is the one case the pattern cannot tell apart.
		private const string PilotName = @"[\p{L}\p{N}'\-\.]{1,24}(?: [\p{L}\p{N}'\-\.]{1,24}){0,2}";

		// A solar system's name: letters, digits, spaces, hyphens and apostrophes, with a letter or a digit at both ends, so the full stop or the
		// comma behind it in a sentence is no part of it
		private const string SystemName = @"[\p{L}\p{N}](?:[\p{L}\p{N}'\- ]{0,62}[\p{L}\p{N}])?";

		// (None) "Jumping from A to B": the event's detail is B
		public static readonly Regex Jump = GameLogLayout.JumpPattern();

		[GeneratedRegex(@"^Jumping from (?<from>" + Name + @"?) to (?<to>" + Name + @")$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex JumpPattern();

		// Local, EVE System: "Channel changed to Local : X"
		public static readonly Regex LocalChannel = GameLogLayout.LocalChannelPattern();

		[GeneratedRegex(@"^Channel changed to Local : (?<system>" + Name + @")$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex LocalChannelPattern();

		// (notify) a Conduit Jump, which writes no "Jumping from": "A Conduit Field activated by <pilot> jumps you to X." for a passenger and
		// "Activating a Conduit Field jumps you to X" for the pilot who activates it (that wording is not checked against a real line). The
		// event's detail is X alone, without what may follow it; the pilot's name is matched and never read out
		public static readonly Regex ConduitJump = GameLogLayout.ConduitJumpPattern();

		[GeneratedRegex(@"^(?:Activating a Conduit Field|A Conduit Field activated by " + Name + @") jumps you to (?<system>" + SystemName
			+ @")(?: ?[\.,;!\(][^\[\]<>:\r\n]{0,150})?$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex ConduitJumpPattern();

		// A lost connection gives the network line, the transport line, or both in either order and up to minutes apart. The network line
		// ("... and the EVE Online server has been interrupted. <br> ", its markup and white space gone before the match; "the EVE server" in an
		// older client) goes on over lines with no time of their own (GameLogRead.ContinuationLines)
		public static readonly Regex Disconnect = GameLogLayout.DisconnectPattern();

		[GeneratedRegex(@"^(?:Network communication between your computer and the EVE (?:Online )?server has been interrupted"
			+ @"|The transport has not yet been connected, or authentication was not successful)\.?$", RegexOptions.CultureInvariant,
			MatchTimeoutMilliseconds)]
		private static partial Regex DisconnectPattern();

		// (notify) Any line that says a cloak deactivates, whatever the cause it names or none: proximity to an object ("... due to proximity to
		// a nearby Purifier."), a Mobile Observatory's pulse, or another. Only a short text without a colon, brackets or markup may stand in
		// front of the phrase, so a quoted line ("<name> says: ...") gives no event
		public static readonly Regex Decloak = GameLogLayout.DecloakPattern();

		[GeneratedRegex(@"^(?:[^\[\]<>:\r\n]{0,100} )?cloak deactivates\b[^\r\n]{0,240}$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex DecloakPattern();

		// A plain "Autopilot disabled" is another event (the player turned it off) and gives no marker.
		public static readonly Regex Autopilot = GameLogLayout.AutopilotPattern();

		[GeneratedRegex(@"^Autopilot disabled - Waypoint reached\.?$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex AutopilotPattern();

		public static readonly Regex OutOfCharges = GameLogLayout.OutOfChargesPattern();

		[GeneratedRegex(@"^(?<module>" + Name + @") has run out of charges\.?$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex OutOfChargesPattern();

		// "Loading the <charge> into the <launcher group>; this will take ...", beside a normal reload (design question 11). Only the opening
		// words are relied on: the rest names the module's group ("Projectile Weapon"), never the module (GameLogReloadFilter)
		public static readonly Regex ModuleLoading = GameLogLayout.ModuleLoadingPattern();

		[GeneratedRegex(@"^Loading the (?<what>[^\r\n]{1,200})$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex ModuleLoadingPattern();

		// The invite patterns are anchored at both ends. The name is matched but never read out (design 2 and question 4).
		public static readonly Regex FleetInvite = GameLogLayout.FleetInvitePattern();

		[GeneratedRegex(@"^" + PilotName + @" wants you to join their fleet(?:, [^\r\n]{0,200})?$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex FleetInvitePattern();

		public static readonly Regex ConversationInvite = GameLogLayout.ConversationInvitePattern();

		[GeneratedRegex(@"^" + PilotName + @" is inviting you to a conversation\.?$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex ConversationInvitePattern();

		// The first colour of a damage line's raw text, read before markup is removed, one per direction: any other colour (such as
		// remote repair), none, or the other direction's gives no event even when an overview label contains " - ".
		public const string IncomingHitColour = "0xffcc0000";
		public const string OutgoingHitColour = "0xff00ffff";

		// A hit: "<n> from <attacker> - <weapon> - <quality>" (or "<n> from <npc> - <quality>") on the client, "<n> to <target> - ..."
		// by it, player and NPC alike. Paired with the direction's colour on the raw text so remote help and other non-hit combat
		// lines do not match. A miss line ("<attacker> misses you completely - weapon") doesn't have this shape. Names are matched and
		// never read out: only the amount and the direction word are taken.
		public static readonly Regex DamageHit = GameLogLayout.DamageHitPattern();

		[GeneratedRegex(@"^(?<amount>\d{1,9}) (?<direction>to|from) \S[^\r\n]{0,400} - [A-Za-z][A-Za-z ]{0,23}$", RegexOptions.CultureInvariant,
			MatchTimeoutMilliseconds)]
		private static partial Regex DamageHitPattern();

		public static readonly Regex Bounty = GameLogLayout.BountyPattern();

		[GeneratedRegex(@"^(?<isk>\d[\d,\.]{0,19}) ISK added to next bounty payout(?:[^\r\n]{0,200})$", RegexOptions.CultureInvariant, MatchTimeoutMilliseconds)]
		private static partial Regex BountyPattern();

		// (notify) "The stargate denies you permission to jump ..." and "The station denies you permission to dock ...", both for the pilot's own
		// recent aggression
		public static readonly Regex AggressionDenied = GameLogLayout.AggressionDeniedPattern();

		[GeneratedRegex(@"^The (?:stargate|station) denies you permission to [^\r\n]{1,200} your recent acts of aggression\.?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
			MatchTimeoutMilliseconds)]
		private static partial Regex AggressionDeniedPattern();
	}
}
