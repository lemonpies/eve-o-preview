using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// One line of text to one event (game-log design, sections 2 and 3). A pure function: no file, no clock, no window, no process,
	// no state. A line that is no known event gives false and nothing else: no error, no log, no guess. The names of players,
	// corps and ships in a line are matched and never kept, and the text of a Local line other than EVE System's is never read.
	// The line shapes are in GameLogLayout. language is what the log's header told (GameLogHeader): the English patterns come first in every
	// log; behind them a line of an English log is done, and one in another language is compared with that language's texts
	// (GameLogParser.Localized.cs).
	public static partial class GameLogParser
	{
		public static bool TryParse(string line, out GameLogEvent result, GameLogLanguage language = GameLogLanguage.Unknown)
		{
			result = default;
			if (string.IsNullOrEmpty(line) || line.Length > GameLogLayout.MaxLineLength)
			{
				return false;
			}

			try
			{
				Match head = GameLogLayout.GameLogLine.Match(line);
				if (head.Success)
				{
					return TryParseGameLog(head, language, out result);
				}

				return TryParseLocal(line, language, out result);
			}
			catch (RegexMatchTimeoutException)
			{
				// A line that makes a pattern run past its timeout is dropped like any other line that is no event.
				result = default;
				return false;
			}
		}

		// The reader's gate for a Local file (design 1.6): only a line that passes reaches TryParse, and of any other line only the
		// speaker was read
		public static bool IsLocalSystemLine(string line, GameLogLanguage language = GameLogLanguage.Unknown)
		{
			if (string.IsNullOrEmpty(line) || line.Length > GameLogLayout.MaxLineLength)
			{
				return false;
			}

			try
			{
				return IsSystemSpeaker(GameLogLayout.LocalLine.Match(line), language);
			}
			catch (RegexMatchTimeoutException)
			{
				// A line that makes the pattern run past its timeout is not known to be EVE System's, so it is dropped
				return false;
			}
		}

		// Whether a line has a time of its own, in either file's shape: one with none is a blank line or goes on with the message of the line
		// before it (or is a line of the file's header)
		public static bool HasOwnTime(string line)
		{
			try
			{
				return GameLogLayout.GameLogLine.IsMatch(line) || GameLogLayout.LocalLine.IsMatch(line);
			}
			catch (RegexMatchTimeoutException)
			{
				// A line that makes a pattern run past its timeout is not known to go on with another, so it counts as one of its own
				return true;
			}
		}

		// Only the Local files themselves are opened: a player channel named "Local_something" has a name of another shape. A span, so the
		// reader's listing matches the directory entry's name without a string
		public static bool IsLocalFileName(ReadOnlySpan<char> fileName)
		{
			try
			{
				return GameLogLayout.LocalFileName.IsMatch(fileName);
			}
			catch (RegexMatchTimeoutException)
			{
				// A name that makes the pattern run past its timeout is not known to be a Local file, so it is not opened
				return false;
			}
		}

		// The second in a Gamelog's name, and whether the name has a character's id (GameLogLayout.GamelogFileName)
		public static bool TryParseGamelogFileName(string fileName, out string second, out bool hasCharacter)
		{
			second = null;
			hasCharacter = false;
			try
			{
				Match name = GameLogLayout.GamelogFileName.Match(fileName);
				if (name.Success)
				{
					second = name.Groups["second"].Value;
					hasCharacter = name.Groups["character"].Success;
				}

				return name.Success;
			}
			catch (RegexMatchTimeoutException)
			{
				// A name that makes the pattern run past its timeout is not known to be of either shape: its file goes by its header alone
				return false;
			}
		}

		private static bool IsSystemSpeaker(Match head, GameLogLanguage language)
		{
			if (!head.Success)
			{
				return false;
			}

			ReadOnlySpan<char> speaker = head.Groups["speaker"].ValueSpan.Trim();
			return speaker.SequenceEqual(GameLogLayout.LocalSpeaker) || IsLocalizedSystemSpeaker(speaker, language);
		}

		private static bool TryParseGameLog(Match head, GameLogLanguage language, out GameLogEvent result)
		{
			result = default;
			if (!TryParseTime(head.Groups["time"].Value, out DateTime time))
			{
				return false;
			}

			string text = RemoveMarkup(head.Groups["text"].Value);

			// Whatever its tag: the test gave the phrase and not the tag, and a Loading line missed brings a reload's marker back
			Match loading = GameLogLayout.ModuleLoading.Match(text);
			if (loading.Success)
			{
				result = new GameLogEvent(GameLogEventKind.ModuleLoading, time, loading.Groups["what"].Value.Trim());
				return true;
			}

			// The fleet-warp phrases come last, under any tag: a line that is already another kind keeps that kind
			return TryByTag(head, text, time, out result) || TryFleetWarp(text, time, out result) || TryLocalized(head, time, language, out result);
		}

		private static bool TryByTag(Match head, string text, DateTime time, out GameLogEvent result)
		{
			result = default;
			switch (head.Groups["tag"].Value)
			{
				case GameLogLayout.TagNone:
					return TryNone(text, time, out result);
				case GameLogLayout.TagInfo:
					return Make(GameLogLayout.Disconnect, text, GameLogEventKind.Disconnected, time, out result);
				case GameLogLayout.TagNotify:
					return TryNotify(text, time, out result);
				case GameLogLayout.TagQuestion:
					return Make(GameLogLayout.FleetInvite, text, GameLogEventKind.InviteFleet, time, out result);
				case GameLogLayout.TagCombat:
					return TryHit(head.Groups["text"].Value, text, time, out result)
						|| TryCombatStatus(head.Groups["text"].Value, text, time, out result);
				case GameLogLayout.TagBounty:
					Match bounty = GameLogLayout.Bounty.Match(text);
					if (!bounty.Success)
					{
						return false;
					}

					result = new GameLogEvent(GameLogEventKind.BountyTick, time, bounty.Groups["isk"].Value);
					return true;
				default:
					return false;
			}
		}

		private static bool TryNone(string text, DateTime time, out GameLogEvent result)
		{
			Match jump = GameLogLayout.Jump.Match(text);
			if (jump.Success)
			{
				result = new GameLogEvent(GameLogEventKind.SystemChanged, time, jump.Groups["to"].Value.Trim());
				return true;
			}

			return Make(GameLogLayout.ConversationInvite, text, GameLogEventKind.InviteConversation, time, out result);
		}

		private static bool TryNotify(string text, DateTime time, out GameLogEvent result)
		{
			if (Make(GameLogLayout.Decloak, text, GameLogEventKind.Decloaked, time, out result)
				|| Make(GameLogLayout.Autopilot, text, GameLogEventKind.AutopilotArrived, time, out result)
				|| Make(GameLogLayout.AggressionDenied, text, GameLogEventKind.Aggression, time, out result)
				|| Make(GameLogLayout.WarpBlockedNotice, text, GameLogEventKind.WarpBubbleBlocked, time, out result))
			{
				return true;
			}

			Match conduit = GameLogLayout.ConduitJump.Match(text);
			if (conduit.Success)
			{
				result = new GameLogEvent(GameLogEventKind.SystemChanged, time, conduit.Groups["system"].Value);
				return true;
			}

			Match ammo = GameLogLayout.OutOfCharges.Match(text);
			if (ammo.Success)
			{
				result = new GameLogEvent(GameLogEventKind.OutOfAmmo, time, ammo.Groups["module"].Value.Trim());
				return true;
			}

			return false;
		}

		// Local: the speaker is read first, and the text of any speaker but EVE System is not looked at (design 1.6)
		private static bool TryParseLocal(string line, GameLogLanguage language, out GameLogEvent result)
		{
			result = default;
			Match head = GameLogLayout.LocalLine.Match(line);
			if (!IsSystemSpeaker(head, language))
			{
				return false;
			}

			if (!TryParseTime(head.Groups["time"].Value, out DateTime time))
			{
				return false;
			}

			Match channel = GameLogLayout.LocalChannel.Match(RemoveMarkup(line.Substring(head.Length)).Trim());
			if (!channel.Success)
			{
				return TryLocalizedChannel(head.Groups["speaker"].ValueSpan.Trim(), line.AsSpan(head.Length), time, language, out result);
			}

			result = new GameLogEvent(GameLogEventKind.SystemChanged, time, channel.Groups["system"].Value.Trim());
			return true;
		}

		private static bool TryHit(string rawText, string text, DateTime time, out GameLogEvent result)
		{
			result = default;
			Match hit = GameLogLayout.DamageHit.Match(text);
			if (!hit.Success)
			{
				return false;
			}

			bool incoming = hit.Groups["direction"].ValueSpan.SequenceEqual("from");
			if (!IsFirstColour(rawText, incoming ? GameLogLayout.IncomingHitColour : GameLogLayout.OutgoingHitColour))
			{
				return false;
			}

			// The pattern's \d takes any script's digits, the number only ASCII ones
			if (!int.TryParse(hit.Groups["amount"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int amount))
			{
				return false;
			}

			result = new GameLogEvent(incoming ? GameLogEventKind.UnderFire : GameLogEventKind.DamageDealt, time, string.Empty, GameLogEventDirection.None, amount);
			return true;
		}

		private static bool IsFirstColour(string rawText, string argb)
		{
			Match colour = GameLogLayout.FirstColour.Match(rawText);
			return colour.Success && string.Equals(colour.Groups["argb"].Value, argb, StringComparison.OrdinalIgnoreCase);
		}

		private static bool Make(Regex pattern, string text, GameLogEventKind kind, DateTime time, out GameLogEvent result)
		{
			if (pattern.IsMatch(text))
			{
				result = new GameLogEvent(kind, time, string.Empty);
				return true;
			}

			result = default;
			return false;
		}

		private static string RemoveMarkup(string text)
		{
			if (text.IndexOf('<') >= 0)
			{
				text = GameLogLayout.Markup.Replace(text, string.Empty);
			}

			return text.Trim();
		}

		internal static bool TryParseTime(string text, out DateTime time)
		{
			return DateTime.TryParseExact(
				text,
				GameLogLayout.TimeFormat,
				CultureInfo.InvariantCulture,
				DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
				out time);
		}
	}
}
