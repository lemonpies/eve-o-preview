using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// EVERYTHING THE LAUNCHER-LOG PARSER ASSUMES ABOUT THE FILE'S LAYOUT IS IN THIS CLASS (client-identity design 2.5, 2.6).
	// The design knows the shapes of the two events it reads, with their values replaced (the lab's look, r029), but not the
	// raw layout: hasn't supplied a sample yet. So the parser is built on these assumptions, each marked "ASSUMED" below,
	// and nothing else in the parser depends on the layout. When a real sample arrives, change this class and the samples in
	// the tests (tests/unit/LauncherIdentity.Tests, LogSamples.cs), not the parser: A1. An event starts with a line that
	// begins with a date and time (UTC) in ISO form, see EventStart. A2. Every line that doesn't begin so continues the
	// event before it (one event over several lines). A3. The first line's text after the time names the event:
	// "[client-manager]" and "Starting game client", or "[client-manager]" and "<N> client(s) are no longer running", see
	// KindOf. A4. The launch's /LauncherData argument is on one line: its base64 doesn't wrap, and any character that isn't
	// a base64 one (a quote, a comma, a space, the end of the line) ends it. See LauncherDataPrefix. A5. The "no longer
	// running" list is the first "[" after the message, and ends at its matching "]" (see FindListStart). It may run over
	// any number of lines. A6. The list is in JavaScript object notation (keys with or without quotes, strings in either
	// quote style). No WinForms and no Windows, so unit tests can cover it.
	public static class LauncherLogLayout
	{
		// ASSUMED (A1): YYYY-MM-DD, then "T" or a space, HH:MM:SS, optionally "." or "," and a fraction, optionally "Z" or an
		// offset, the whole optionally in square brackets; what follows on the line is the event's text. A time without a zone
		// is UTC (the launcher's lines are, design 2.5). A byte order mark in front is allowed (the file's first line); white
		// space in front is not: an indented line continues the event before it.
		private static readonly Regex EventStart = new Regex(
			@"^﻿?\[?(?<y>\d{4})-(?<mo>\d{2})-(?<d>\d{2})[T ](?<h>\d{2}):(?<mi>\d{2}):(?<s>\d{2})(?:[.,](?<f>\d{1,7}))?[ \t]*(?<z>Z|[+-]\d{2}:?\d{2})?[ \t]*\]?[ \t]*(?<rest>.*)$",
			RegexOptions.CultureInvariant | RegexOptions.Compiled,
			TimeSpan.FromMilliseconds(250));

		// ASSUMED (A3): the tag and the message of a launch ...
		private const string ClientManagerTag = "[client-manager]";
		private const string LaunchMessage = "Starting game client";

		// ... and of the "no longer running" event: "2 client(s) are no longer running", "1 client is no longer running"
		private static readonly Regex GoneMessage = new Regex(
			@"\bclient(?:\(s\)|s)?\s+(?:are|is)\s+no\s+longer\s+running",
			RegexOptions.CultureInvariant | RegexOptions.Compiled,
			TimeSpan.FromMilliseconds(250));

		// ASSUMED (A4): the one launch argument that is read, and the characters its value is made of (base64, in the usual or
		// the URL-safe alphabet). No other argument is looked for.
		public const string LauncherDataPrefix = "/LauncherData=";

		public enum EventKind
		{
			// Any other event: skipped after its tag, not counted
			Other,
			Launch,
			Gone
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
			catch (FormatException)
			{
				return false;
			}
			catch (OverflowException)
			{
				return false;
			}
		}

		// Which of the two events a first line (the text after the time) starts
		public static EventKind KindOf(string rest)
		{
			if (string.IsNullOrEmpty(rest) || (rest.IndexOf(LauncherLogLayout.ClientManagerTag, StringComparison.OrdinalIgnoreCase) < 0))
			{
				return EventKind.Other;
			}

			if (rest.IndexOf(LauncherLogLayout.LaunchMessage, StringComparison.Ordinal) >= 0)
			{
				return EventKind.Launch;
			}

			return LauncherLogLayout.TryFindGoneMessage(rest, out _) ? EventKind.Gone : EventKind.Other;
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
			catch (RegexMatchTimeoutException)
			{
			}

			return false;
		}

		// ASSUMED (A5): the list starts at the first "[" after the message. -1: not (yet) in the text. (The event's own tag,
		// "[client-manager]", is in front of the message, so it is never taken for the list.)
		public static int FindListStart(string eventText, int afterMessage)
		{
			return (afterMessage < 0) || (afterMessage >= eventText.Length) ? -1 : eventText.IndexOf('[', afterMessage);
		}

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
			int end = start;
			while ((end < line.Length) && LauncherLogLayout.IsBase64Character(line[end]))
			{
				end++;
			}

			return line.Substring(start, end - start);
		}

		private static bool IsBase64Character(char character)
		{
			return ((character >= 'A') && (character <= 'Z')) || ((character >= 'a') && (character <= 'z'))
				|| ((character >= '0') && (character <= '9')) || (character == '+') || (character == '/') || (character == '=')
				|| (character == '-') || (character == '_');
		}
	}
}
