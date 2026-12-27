using System;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// The status effect lines (status-effects design, section 1): warp scramble, warp disruption, energy neutralized, nosferatu and the ECM
	// jam, all under the combat tag. Same rules as the rest of GameLogParser: no file, no clock, no state, and a line that is none of them gives
	// false and nothing else. The names of pilots, corps and ships are matched and never kept: the event's Detail is empty. The shapes
	// are in GameLogLayout.Status.cs. TryParseGameLog calls this after the existing combat pattern, so a line already matched as an
	// existing kind keeps that kind; a pattern that runs past its timeout throws to TryParse, whose catch drops the line.
	public static partial class GameLogParser
	{
		// rawText is the text behind the tag as the log has it, with its markup: a neut's direction is the first colour of it.
		private static bool TryCombatStatus(string rawText, string text, DateTime time, out GameLogEvent result)
		{
			if (GameLogLayout.WarpScramble.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.WarpScramble, time, string.Empty, GameLogEventDirection.Incoming);
				return true;
			}

			if (GameLogLayout.WarpDisruption.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.WarpDisruption, time, string.Empty, GameLogEventDirection.Incoming);
				return true;
			}

			if (GameLogLayout.EnergyDrainedIncoming.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.EnergyDrained, time, string.Empty, GameLogEventDirection.Incoming);
				return true;
			}

			if (GameLogLayout.EnergyDrainedOutgoing.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.EnergyDrained, time, string.Empty, GameLogEventDirection.Outgoing);
				return true;
			}

			// The neut's text reads the same both ways: without a known first colour there is no event, a direction is never guessed
			if (GameLogLayout.EnergyNeutralized.IsMatch(text)
				&& TryNeutDirection(rawText, out GameLogEventDirection direction))
			{
				result = new GameLogEvent(GameLogEventKind.EnergyNeutralized, time, string.Empty, direction);
				return true;
			}

			// An ECM jam or burst on the client; the client's own jam has another shape and gives none
			if (GameLogLayout.EcmJammed.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.EcmJammed, time, string.Empty, GameLogEventDirection.Incoming);
				return true;
			}

			result = default;
			return false;
		}

		// The lines of a fleet warp that held a character (status-effects design, 1.5), matched by their phrase under any tag: the follow
		// line, the regroup line and the bubble line (TryNotify gives the bubble line's kind for two more lines, under notify alone). None
		// gives a marker as it is read: GameLogWarpPairing makes a DidntWarp of every bubble line, pairs it with a follow or regroup line, and
		// lets only a follow or regroup line with no partner go on. No name is kept: the Detail is empty.
		private static bool TryFleetWarp(string text, DateTime time, out GameLogEvent result)
		{
			if (GameLogLayout.FleetWarpFollow.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.FleetWarpFollow, time, string.Empty);
				return true;
			}

			if (GameLogLayout.FleetRegroup.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.FleetRegroup, time, string.Empty);
				return true;
			}

			if (GameLogLayout.WarpBubbleBlocked.IsMatch(text))
			{
				result = new GameLogEvent(GameLogEventKind.WarpBubbleBlocked, time, string.Empty);
				return true;
			}

			result = default;
			return false;
		}

		private static bool TryNeutDirection(string rawText, out GameLogEventDirection direction)
		{
			direction = GameLogEventDirection.None;
			Match colour = GameLogLayout.FirstColour.Match(rawText);
			if (!colour.Success)
			{
				return false;
			}

			string argb = colour.Groups["argb"].Value;
			if (string.Equals(argb, GameLogLayout.NeutIncomingColour, StringComparison.OrdinalIgnoreCase))
			{
				direction = GameLogEventDirection.Incoming;
				return true;
			}

			if (string.Equals(argb, GameLogLayout.NeutOutgoingColour, StringComparison.OrdinalIgnoreCase))
			{
				direction = GameLogEventDirection.Outgoing;
				return true;
			}

			return false;
		}
	}
}
