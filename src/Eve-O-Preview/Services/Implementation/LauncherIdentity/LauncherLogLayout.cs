using System;
using System.Buffers;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// EVERYTHING THE LAUNCHER-LOG PARSER ASSUMES ABOUT THE FILE'S LAYOUT IS IN THIS CLASS (client-identity design 2.5, 2.6).
	//
	// The design knew the shapes of the two events it reads, with their values replaced (the lab's look, r029), but not the raw
	// layout. A real sample of launcher 1.17.1 has arrived since (the lab's r074, every value made up, the layout exact; it is
	// the test fixture tests/unit/LauncherIdentity.Tests/Fixtures/launcher-1.17.1-sample.txt). Nothing else in the parser
	// depends on the layout; when a launcher changes it, change this class and the samples in the tests (LogSamples.cs), not
	// the parser.
	//
	// What the 1.17.1 sample shows (CONFIRMED):
	//   - A line starts "2025-07-15 10:20:30.456    app     info:    [client-manager] Starting game client    {": the date, a
	//     space, the time with milliseconds, no zone (the lines are UTC), then the program, the level and the tag. Lines of
	//     one event after the first are indented or start with a bracket and don't begin with a date (A1, A2, A3).
	//   - The launch event's object and its argument list run over many lines. /LauncherData=<base64> is on a line of its own
	//     inside single quotes, and the base64 doesn't wrap (A4). It decodes to eve-online:tranquility::12345678:90000001
	//     (product, tenant, an empty field, the account id, the character id).
	//   - The lines of an event end in LF and the event's last line in CRLF (the parser trims a CR at the end of a line, and a
	//     piece of the file may end between the CR and the LF).
	//   - The same event has /autoSelectCharacter:<character id>, which is not read (the LauncherData has the character).
	//   - Account ids are 8 digits and character ids 10 in the original, made-up values are 8 and 8: both are read as digits.
	//   - Launcher 1.17.1 writes both "[client-manager] Client exited with no errors { product: 'eve-online', tenant: 'tranquility', userId: 12345678 }"
	//     (with no character and no name: stage B doesn't need it, so it is recognised as EventKind.Exit and skipped without counting as a layout problem)
	//     and "[client-manager] <n> client(s) are no longer running [" (CONFIRMED in 1.17.1, A5/A6). The "no longer running" event carries characterId,
	//     name and tenantOrBranchId, and also a commandLine list containing client launch arguments and login tokens. The parser reads characterId,
	//     name and tenantOrBranchId while streaming past the commandLine list without collecting or keeping the tokens in memory.
	//
	// Still ASSUMED (not in the 1.17.1 sample), kept because they cost nothing:
	//   A1'. Other date forms (a "T", brackets, a zone, a comma before the fraction) are accepted too, see EventStart.
	//   A5. The "no longer running" event (CONFIRMED on 1.17.1): its list is the first "[" after the message, ends at its matching "]"
	//       and may run over any number of lines (see FindListStart).
	//   A6. That list is in JavaScript object notation (keys with or without quotes, strings in either quote style), and each
	//       entry has characterId, name, tenantOrBranchId, and a commandLine list. EVE-O learns characterId -> name mappings from
	//       this event and window titles, while streaming past commandLine so login tokens are never kept.
	//   A7. The two [esi] events (ASSUMED: the lab's r079 saw them on launcher 1.17.1 and gave their shapes; the real sample above has
	//       none, so the parser's reading of them is checked against made-up lines in the r079 shape, LogSamples.cs):
	//         "<date> <time>    app     info:    [esi] Fetching details for <n> character(s)    { characterIds: [ <id>, <id> ] }"
	//         "<date> <time>    app     info:    [esi] Fetched <n> character details    { userId: <account id> }"
	//       The ids are digits (10 for a character, 8 for an account), the list is sorted by id, the object may run over several lines
	//       as other events do, and a "[virtual-goods] Fetched ... status { userId ... }" line can sit between the two (it has another
	//       tag and is skipped). A "Fetched" pairs with the latest unpaired "Fetching" before it of the same count, within 10 s: the
	//       pair is the account's full list of character ids. Neither line has a name or a tenant: names come from elsewhere
	//       (titles, the "no longer running" lists, the ESI lookup if the player turned it on); the tenant is the one the account
	//       is already known under, else tranquility.
	// No WinForms and no Windows, so unit tests can cover it.
	public static class LauncherLogLayout
	{
		// CONFIRMED for 1.17.1 (A1): "2025-07-15 10:20:30.456" then the program, the level and the tag. ASSUMED as well, as they
		// cost nothing: YYYY-MM-DD, then "T" or a space, HH:MM:SS, optionally "." or "," and a fraction, optionally "Z" or an
		// offset, the whole optionally in square brackets; what follows on the line is the event's text. A time without a zone
		// is UTC (the launcher's lines are, design 2.5). A byte order mark in front is allowed (the file's first line); white
		// space in front is not: an indented line continues the event before it.
		private static readonly Regex EventStart = new Regex(
			@"^﻿?\[?(?<y>\d{4})-(?<mo>\d{2})-(?<d>\d{2})[T ](?<h>\d{2}):(?<mi>\d{2}):(?<s>\d{2})(?:[.,](?<f>\d{1,7}))?[ \t]*(?<z>Z|[+-]\d{2}:?\d{2})?[ \t]*\]?[ \t]*(?<rest>.*)$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled,
			TimeSpan.FromMilliseconds(250));

		// CONFIRMED for 1.17.1 (A3): the tag and the message of a launch ...
		private const string ClientManagerTag = "[client-manager]";
		private const string LaunchMessage = "Starting game client";
		// ... and the client-gone message 1.17.1 writes instead of the "no longer running" one (skipped, see EventKind.Exit)
		private const string ExitMessage = "Client exited";

		// ASSUMED (A7): the [esi] events' tag and messages
		private const string EsiTag = "[esi]";
		private const string FetchingMessage = "Fetching details for";
		public const string CharacterIdsKey = "characterIds";
		public static readonly TimeSpan EsiPairWindow = TimeSpan.FromSeconds(10);

		private static readonly Regex FetchingCount = new Regex(@"Fetching\s+details\s+for\s+(?<n>\d{1,6})\s+character", RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromMilliseconds(250));
		private static readonly Regex FetchedCount = new Regex(@"Fetched\s+(?<n>\d{1,6})\s+character\s+details", RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromMilliseconds(250));
		private static readonly Regex UserIdValue = new Regex(@"\buserId['""]?\s*:\s*['""]?(?<id>\d{1,18})", RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromMilliseconds(250));

		// ... and of the "no longer running" event of older launchers: "2 client(s) are no longer running", "1 client is no longer running"
		private static readonly Regex GoneMessage = new Regex(
			@"\bclient(?:\(s\)|s)?\s+(?:are|is)\s+no\s+longer\s+running",
			RegexOptions.CultureInvariant | RegexOptions.Compiled,
			TimeSpan.FromMilliseconds(250));

		// CONFIRMED for 1.17.1 (A4): the one launch argument that is read, and the characters its value is made of (base64, in the usual or
		// the URL-safe alphabet). No other argument is looked for.
		public const string LauncherDataPrefix = "/LauncherData=";

		public enum EventKind
		{
			// Any other event: skipped after its tag, not counted
			Other,
			Launch,
			Gone,
			// "Client exited with no errors { ... }" (launcher 1.17.1's client-gone event: no character, no name). A known event
			// with nothing to take from it: recognised, so a log with only such events is not taken for a changed layout
			Exit,
			// ASSUMED (A7): "[esi] Fetching details for <n> character(s) { characterIds: [ ... ] }"
			EsiFetching,
			// ASSUMED (A7): "[esi] Fetched <n> character details { userId: ... }"
			EsiFetched
		}

		// Reads the time at the start of a line. false: the line doesn't start an event (it continues the one before)
		public static bool TryReadEventStart(string line, out DateTime utcTime, out string rest)
		{
			utcTime = default;
			rest = null;
			if (string.IsNullOrEmpty(line))
			{
				return false;
			}

			Match match;
			try
			{
				match = LauncherLogLayout.EventStart.Match(line);
			}
			// Regex match timeout (ReDoS protection): abort line parse and return false
			catch (RegexMatchTimeoutException)
			{
				return false;
			}

			if (!match.Success)
			{
				return false;
			}

			try
			{
				// 7 digits are 100 ns ticks: pad on the right
				string fraction = match.Groups["f"].Value;
				long fractionTicks = fraction.Length > 0 ? long.Parse(fraction.PadRight(7, '0'), CultureInfo.InvariantCulture) : 0;

				DateTime time = new DateTime(
					int.Parse(match.Groups["y"].Value, CultureInfo.InvariantCulture),
					int.Parse(match.Groups["mo"].Value, CultureInfo.InvariantCulture),
					int.Parse(match.Groups["d"].Value, CultureInfo.InvariantCulture),
					int.Parse(match.Groups["h"].Value, CultureInfo.InvariantCulture),
					int.Parse(match.Groups["mi"].Value, CultureInfo.InvariantCulture),
					int.Parse(match.Groups["s"].Value, CultureInfo.InvariantCulture),
					DateTimeKind.Utc);
				time = time.AddTicks(fractionTicks);

				string zone = match.Groups["z"].Value;
				if (zone.Length > 1)
				{
					// "+02:00" or "+0200": the line's time is that offset ahead of UTC
					int sign = zone[0] == '-' ? -1 : 1;
					string digits = zone.Substring(1).Replace(":", "");
					TimeSpan offset = new TimeSpan(
						int.Parse(digits.Substring(0, 2), CultureInfo.InvariantCulture),
						int.Parse(digits.Substring(2, 2), CultureInfo.InvariantCulture),
						0);
					time = DateTime.SpecifyKind(time - (sign * offset), DateTimeKind.Utc);
				}

				utcTime = time;
				rest = match.Groups["rest"].Value;
				return true;
			}
			catch (ArgumentOutOfRangeException)
			{
				// A date or time that doesn't exist (month 13): not a time, so not an event start
				return false;
			}
			// Malformed date/time digits: not an event start line
			catch (FormatException)
			{
				return false;
			}
			// Numeric overflow in date/time or offset fields: not an event start line
			catch (OverflowException)
			{
				return false;
			}
		}

		// Which of the two events a first line (the text after the time) starts
		public static EventKind KindOf(string rest)
		{
			if (!string.IsNullOrEmpty(rest) && (rest.IndexOf(LauncherLogLayout.EsiTag, StringComparison.OrdinalIgnoreCase) >= 0))
			{
				if (rest.IndexOf(LauncherLogLayout.FetchingMessage, StringComparison.Ordinal) >= 0)
				{
					return EventKind.EsiFetching;
				}

				return LauncherLogLayout.TryReadCount(LauncherLogLayout.FetchedCount, rest, out _) ? EventKind.EsiFetched : EventKind.Other;
			}

			if (string.IsNullOrEmpty(rest) || (rest.IndexOf(LauncherLogLayout.ClientManagerTag, StringComparison.OrdinalIgnoreCase) < 0))
			{
				return EventKind.Other;
			}

			if (rest.IndexOf(LauncherLogLayout.LaunchMessage, StringComparison.Ordinal) >= 0)
			{
				return EventKind.Launch;
			}

			if (rest.IndexOf(LauncherLogLayout.ExitMessage, StringComparison.Ordinal) >= 0)
			{
				return EventKind.Exit;
			}

			return LauncherLogLayout.TryFindGoneMessage(rest, out _) ? EventKind.Gone : EventKind.Other;
		}

		// ASSUMED (A7): the <n> of "Fetching details for <n> character(s)" in the event's text
		public static bool TryReadFetchingCount(string eventText, out int count)
		{
			return LauncherLogLayout.TryReadCount(LauncherLogLayout.FetchingCount, eventText, out count);
		}

		// ASSUMED (A7): the <n> of "Fetched <n> character details"
		public static bool TryReadFetchedCount(string eventText, out int count)
		{
			return LauncherLogLayout.TryReadCount(LauncherLogLayout.FetchedCount, eventText, out count);
		}

		private static bool TryReadCount(Regex pattern, string text, out int count)
		{
			count = 0;
			try
			{
				Match match = pattern.Match(text ?? "");
				return match.Success && int.TryParse(match.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out count);
			}
			// Regex match timeout: abort pattern match and return false
			catch (RegexMatchTimeoutException)
			{
				return false;
			}
		}

		// ASSUMED (A7): the account id after "userId:" in the event's text (the object may be on later lines)
		public static bool TryReadUserId(string eventText, out long userId)
		{
			userId = 0;
			try
			{
				Match match = LauncherLogLayout.UserIdValue.Match(eventText ?? "");
				return match.Success && long.TryParse(match.Groups["id"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out userId);
			}
			// Regex match timeout: abort user ID match and return false
			catch (RegexMatchTimeoutException)
			{
				return false;
			}
		}

		// ASSUMED (A7): the "[" of the list after "characterIds:" in the event's text. -1: not (yet) in the text
		public static int FindCharacterIdsListStart(string eventText)
		{
			int key = string.IsNullOrEmpty(eventText) ? -1 : eventText.IndexOf(LauncherLogLayout.CharacterIdsKey, StringComparison.Ordinal);
			return (key < 0) ? -1 : eventText.IndexOf('[', key + LauncherLogLayout.CharacterIdsKey.Length);
		}

		// Where the message of a "no longer running" event ends in the event's text (the first line's text, and the lines after
		// it joined with a line feed)
		public static bool TryFindGoneMessage(string eventText, out int endIndex)
		{
			endIndex = -1;
			if (string.IsNullOrEmpty(eventText))
			{
				return false;
			}

			try
			{
				Match match = LauncherLogLayout.GoneMessage.Match(eventText);
				if (match.Success)
				{
					endIndex = match.Index + match.Length;
					return true;
				}
			}
			// Regex match timeout: abort message match and return false
			catch (RegexMatchTimeoutException)
			{
			}

			return false;
		}

		// ASSUMED (A5, older launchers): the list starts at the first "[" after the message. -1: not (yet) in the text. (The event's own tag,
		// "[client-manager]", is in front of the message, so it is never taken for the list.)
		public static int FindListStart(string eventText, int afterMessage)
		{
			return (afterMessage < 0) || (afterMessage >= eventText.Length) ? -1 : eventText.IndexOf('[', afterMessage);
		}

		private static readonly SearchValues<char> Base64Characters =
			SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/=-_");

		// ASSUMED (A4): the base64 after the one prefix, or null when the line has none. It ends at the first character that
		// isn't a base64 one; the end of the line counts, as the parser only looks at whole lines. Nothing else of the line is
		// read, and the arguments around it (the tokens) are never looked at.
		public static string FindLauncherData(string line)
		{
			int at = string.IsNullOrEmpty(line) ? -1 : line.IndexOf(LauncherLogLayout.LauncherDataPrefix, StringComparison.Ordinal);
			if (at < 0)
			{
				return null;
			}

			int start = at + LauncherLogLayout.LauncherDataPrefix.Length;
			ReadOnlySpan<char> span = line.AsSpan(start);
			int nonBase64 = span.IndexOfAnyExcept(LauncherLogLayout.Base64Characters);
			int length = (nonBase64 < 0) ? span.Length : nonBase64;
			return line.Substring(start, length);
		}

		private static bool IsBase64Character(char character)
		{
			return LauncherLogLayout.Base64Characters.Contains(character);
		}
	}
}
