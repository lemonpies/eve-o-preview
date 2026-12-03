using System;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// EVERYTHING THE GAME LOG PARSER ASSUMES ABOUT THE TEXT OF EVE'S LOG LINES IS IN THIS CLASS (game-log design, sections 2 and 3).
	//
	// The patterns are English only. In a client of another language they don't match, and the safe outcome is no event. A
	// pattern set for another language is added here, without a change to the parser or the reader.
	//
	// Line shape: "[ yyyy.MM.dd HH:mm:ss ] (tag) text", the text with markup tags (<b>, <color=...>, <localized ...>) that the
	// parser removes before it matches. The Local chat log has "[ yyyy.MM.dd HH:mm:ss ] Speaker > text" and only the speaker
	// "EVE System" is read (design 1.6).
	// Not verified: that the tags (None, info, notify, question, combat, bounty) don't follow the client's language. Combat lines
	// count NPCs and players alike (the design rule, 2026-12-03): only the fixed words, direction and colour are matched, never
	// the overview label between them. The tests use made-up names. No WinForms and no Windows, so unit tests can cover it.
	public static partial class GameLogLayout
	{
		// The reader discards the rest of a line past this length (design 1.5); the parser gives no event for such a line.
		public const int MaxLineLength = 1000;

		public static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(250);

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
		public static readonly Regex LocalFileName = new Regex(
			@"^Local_\d{8}_\d{6}(?:_\d{1,20})?\.txt$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		// The header of a log file (design 1.3): a rule of dashes, the lines below, a rule of dashes. Chat logs pad the value and
		// write "Session started", Gamelogs "Session Started".
		public static readonly Regex HeaderRule = new Regex(
			@"^\s*-{10,}\s*$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		public static readonly Regex HeaderListener = new Regex(
			@"^\s*Listener:(?<name>[^\r\n]{0,100})$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		public static readonly Regex HeaderSession = new Regex(
			@"^\s*Session Started:\s*(?<time>\d{4}\.\d{2}\.\d{2} \d{2}:\d{2}:\d{2})\s*$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled | RegexOptions.IgnoreCase, MatchTimeout);

		// A byte order mark in front is allowed (the first line of a file); white space in front is not.
		public static readonly Regex Markup = new Regex(@"<[^<>]*>", RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		public static readonly Regex GameLogLine = new Regex(
			@"^﻿?\[ (?<time>\d{4}\.\d{2}\.\d{2} \d{2}:\d{2}:\d{2}) \] \((?<tag>[A-Za-z]{1,16})\) (?<text>.*)$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled | RegexOptions.Singleline,
			MatchTimeout);

		// The head of a Local line; the text behind the speaker is not looked at unless the speaker is EVE System.
		public static readonly Regex LocalLine = new Regex(
			@"^﻿?\[ (?<time>\d{4}\.\d{2}\.\d{2} \d{2}:\d{2}:\d{2}) \] (?<speaker>[^>\r\n]{1,64}) > ",
			RegexOptions.CultureInvariant | RegexOptions.Compiled,
			MatchTimeout);

		// Names: letters, digits, space, apostrophe, hyphen, dot. No colon, bracket or angle bracket, so a player's chat text with
		// the phrase in it cannot be taken for a log line.
		private const string Name = @"[\p{L}\p{N}'\-\. ]{1,64}";

		// The inviter's name: at most three words, each without a space. A line with more words in front of the phrase
		// ("Hostile Pilot said Hostile Pilot wants you to join their fleet") gives no invite. A prefix of three words or
		// fewer still matches, because a real name can have spaces: that is the one case the pattern cannot tell apart.
		private const string PilotName = @"[\p{L}\p{N}'\-\.]{1,24}(?: [\p{L}\p{N}'\-\.]{1,24}){0,2}";

		// (None) "Jumping from A to B": the event's detail is B
		public static readonly Regex Jump = new Regex(
			@"^Jumping from (?<from>" + Name + @"?) to (?<to>" + Name + @")$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		// Local, EVE System: "Channel changed to Local : X"
		public static readonly Regex LocalChannel = new Regex(
			@"^Channel changed to Local : (?<system>" + Name + @")$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		public static readonly Regex Disconnect = new Regex(
			@"^Network communication between your computer and the EVE server has been interrupted\.?$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		public static readonly Regex Decloak = new Regex(
			@"^Your cloak deactivates due to proximity to a nearby [^\r\n]{1,200}$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		// A plain "Autopilot disabled" is another event (the player turned it off) and gives no marker.
		public static readonly Regex Autopilot = new Regex(
			@"^Autopilot disabled - Waypoint reached\.?$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		public static readonly Regex OutOfCharges = new Regex(
			@"^(?<module>" + Name + @") has run out of charges\.?$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		// "Loading the <charge> into the <module>...": the test of 2026-11-05 saw it beside a normal reload (design question 11). Only
		// the opening words are relied on: GameLogReloadFilter looks for the module's name anywhere in the rest.
		public static readonly Regex ModuleLoading = new Regex(
			@"^Loading the (?<what>[^\r\n]{1,200})$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		// The invite patterns are anchored at both ends. The name is matched but never read out (design 2 and question 4).
		public static readonly Regex FleetInvite = new Regex(
			@"^" + PilotName + @" wants you to join their fleet(?:, [^\r\n]{0,200})?$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		public static readonly Regex ConversationInvite = new Regex(
			@"^" + PilotName + @" is inviting you to a conversation\.?$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		// The first colour of an incoming damage line's raw text, read before markup is removed: any other colour (such as remote
		// repair) or none gives no UnderFire event even when an overview label contains " - ".
		public const string IncomingHitColour = "0xffcc0000";

		// An incoming hit: "<n> from <attacker> - <weapon> - <quality>" (or "<n> from <npc> - <quality>"), player and NPC alike.
		// Paired with IncomingHitColour on the raw text so remote help and other non-hit combat lines do not match. A miss line
		// ("<attacker> misses you completely - weapon") and an outgoing "<n> to ..." line don't have this shape. Names are matched
		// and never read out.
		public static readonly Regex IncomingHit = new Regex(
			@"^\d{1,9} from \S[^\r\n]{0,400} - [A-Za-z][A-Za-z ]{0,23}$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		public static readonly Regex Bounty = new Regex(
			@"^(?<isk>\d[\d,\.]{0,19}) ISK added to next bounty payout(?:[^\r\n]{0,200})$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled, MatchTimeout);

		public static readonly Regex StargateDenied = new Regex(
			@"^The stargate denies you permission to [^\r\n]{1,200} your recent acts of aggression\.?$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled | RegexOptions.IgnoreCase, MatchTimeout);
	}
}
