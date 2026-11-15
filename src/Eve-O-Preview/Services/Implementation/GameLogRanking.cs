using EveOPreview.NamedPipe.Messages;

namespace EveOPreview.Services.Implementation
{
	// What wins when several want to show (game-log design, section 4): the one order of the note, for the icon row and for the
	// border, 1 the most urgent. Pipe alerts have their places in it only for the border: the hub keeps no pipe alert, and nothing
	// here sets or clears one.
	//
	// The status effects (status-effects design, 2.1) sit after Disconnected and before Under fire: a scramble, a disruption and a
	// didn't-warp are equal; the neutralizer and the nosferatu, on you and by you, are equal after Aggression. The places are
	// 1 Disconnected, 2 the three that stop a warp, 3 Under fire, 4 Kill, 5 Decloak, 6 Aggression, 7 the four energy kinds, 8 Intel,
	// 9 Faction, 10 Out of ammo, 11 the invites, 12 Autopilot arrived, 13 Mining over, 14 Ratting idle, 15 Bounty ticks.
	public static class GameLogRanking
	{
		// A pipe alert type that names no kind (the colour slots 5 to 9): behind everything in the order
		public const int Unranked = int.MaxValue;

		public static int OfMarker(GameLogMarkerKind kind)
		{
			switch (kind)
			{
				case GameLogMarkerKind.Disconnected:
					return 1;
				case GameLogMarkerKind.WarpScramble:
				case GameLogMarkerKind.WarpDisruption:
				case GameLogMarkerKind.DidntWarp:
					return 2;
				case GameLogMarkerKind.UnderFire:
					return 3;
				case GameLogMarkerKind.Decloak:
					return 5;
				case GameLogMarkerKind.Aggression:
					return 6;
				case GameLogMarkerKind.NeutralizerOnYou:
				case GameLogMarkerKind.NeutralizerByYou:
				case GameLogMarkerKind.NosferatuOnYou:
				case GameLogMarkerKind.NosferatuByYou:
					return 7;
				case GameLogMarkerKind.OutOfAmmo:
					return 10;
				case GameLogMarkerKind.InviteFleet:
				case GameLogMarkerKind.InviteConversation:
					return 11;
				case GameLogMarkerKind.AutopilotArrived:
					return 12;
				case GameLogMarkerKind.RattingIdle:
					return 14;
				case GameLogMarkerKind.BountyTicks:
					return 15;
				default:
					return GameLogRanking.Unranked;
			}
		}

		public static int OfPipeAlert(int alertType)
		{
			switch (alertType)
			{
				case PipeAlertClient.AlertTypeKill:
					return 4;
				case PipeAlertClient.AlertTypeDecloak:
					return 5;
				case PipeAlertClient.AlertTypeIntel:
					return 8;
				case PipeAlertClient.AlertTypeFaction:
					return 9;
				case PipeAlertClient.AlertTypeMiningOver:
					return 13;
				default:
					return GameLogRanking.Unranked;
			}
		}

		// The border is one at a time: the more urgent wins. A marker and a pipe alert of the same place look the same, the marker stays.
		public static bool MarkerWinsBorder(GameLogMarkerKind marker, int pipeAlertType)
		{
			return GameLogRanking.MarkerRankWinsBorder(GameLogRanking.OfMarker(marker), GameLogRanking.OfPipeAlert(pipeAlertType));
		}

		// The same rule for what holds only the two places, as the overlay does
		public static bool MarkerRankWinsBorder(int markerRank, int pipeAlertRank)
		{
			return markerRank <= pipeAlertRank;
		}
	}
}
