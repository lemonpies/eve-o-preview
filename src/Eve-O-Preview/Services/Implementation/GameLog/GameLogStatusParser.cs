using System;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// The status effect lines (status-effects design, section 1): warp scramble, warp disruption, energy neutralized, nosferatu, and
	// the two lines of a fleet warp. A pure function like GameLogParser: no file, no clock, no state, and a line that is none of them
	// gives false and nothing else. The names of pilots, corps and ships are matched and never kept: the event's Detail is empty. The
	// shapes are in GameLogStatusLayout. GameLogParser.TryParseGameLog calls TryParse with the head of a game log line it has matched
	// and the time it has read; a pattern that runs past its timeout throws there, and that catch drops the line.
	public static class GameLogStatusParser
	{
		// rawText is the text behind the tag as the log has it, with its markup: a neut's direction is the first colour of it.
		public static bool TryParse(string tag, string rawText, DateTime time, out GameLogEvent result)
		{
			result = default;
			string text = GameLogStatusParser.RemoveMarkup(rawText);

			if ((tag == GameLogLayout.TagCombat) && GameLogStatusParser.TryCombat(rawText, text, time, out result))
			{
				return true;
			}

			// Under any tag, as GameLogParser does for a Loading line: the findings give these two phrases and not their tags
			if (GameLogStatusLayout.FleetWarpFollow.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.FleetWarpFollow, time, string.Empty);
				return true;
			}

			if (GameLogStatusLayout.WarpBubbleBlocked.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.WarpBubbleBlocked, time, string.Empty);
				return true;
			}

			return false;
		}

		private static bool TryCombat(string rawText, string text, DateTime time, out GameLogEvent result)
		{
			if (GameLogStatusLayout.WarpScramble.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.WarpScramble, time, string.Empty, GameLogEventDirection.Incoming);
				return true;
			}

			if (GameLogStatusLayout.WarpDisruption.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.WarpDisruption, time, string.Empty, GameLogEventDirection.Incoming);
				return true;
			}

			if (GameLogStatusLayout.EnergyDrainedIncoming.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.EnergyDrained, time, string.Empty, GameLogEventDirection.Incoming);
				return true;
			}

			if (GameLogStatusLayout.EnergyDrainedOutgoing.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.EnergyDrained, time, string.Empty, GameLogEventDirection.Outgoing);
				return true;
			}

			// The neut's text reads the same both ways: without a known first colour there is no event, a direction is never guessed
			if (GameLogStatusLayout.EnergyNeutralized.IsMatch(text)
				&& GameLogStatusParser.TryNeutDirection(rawText, out GameLogEventDirection direction))
			{
				result = new GameLogEvent(GameLogEventKind.EnergyNeutralized, time, string.Empty, direction);
				return true;
			}

			result = default;
			return false;
		}

		private static bool TryNeutDirection(string rawText, out GameLogEventDirection direction)
		{
			direction = GameLogEventDirection.None;
			Match colour = GameLogStatusLayout.FirstColour.Match(rawText);
			if (!colour.Success)
			{
				return false;
			}

			string argb = colour.Groups["argb"].Value;
			if (string.Equals(argb, GameLogStatusLayout.NeutIncomingColour, StringComparison.OrdinalIgnoreCase))
			{
				direction = GameLogEventDirection.Incoming;
				return true;
			}

			if (string.Equals(argb, GameLogStatusLayout.NeutOutgoingColour, StringComparison.OrdinalIgnoreCase))
			{
				direction = GameLogEventDirection.Outgoing;
				return true;
			}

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
	}
}
