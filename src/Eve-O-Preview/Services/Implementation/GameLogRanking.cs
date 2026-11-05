using EveOPreview.NamedPipe.Messages;

namespace EveOPreview.Services.Implementation
{
	// What wins when several want to show (game-log design, section 4): the one order of the note, for the icon row and for the
	// border, 1 the most urgent. Pipe alerts have their places in it only for the border: the hub keeps no pipe alert, and nothing
	// here sets or clears one.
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
				case GameLogMarkerKind.UnderFire:
					return 2;
				case GameLogMarkerKind.Decloak:
					return 4;
				case GameLogMarkerKind.Aggression:
					return 5;
				case GameLogMarkerKind.OutOfAmmo:
					return 8;
				case GameLogMarkerKind.InviteFleet:
				case GameLogMarkerKind.InviteConversation:
					return 9;
				case GameLogMarkerKind.AutopilotArrived:
					return 10;
				case GameLogMarkerKind.RattingIdle:
					return 12;
				case GameLogMarkerKind.BountyTicks:
					return 13;
				default:
					return GameLogRanking.Unranked;
			}
		}

		public static int OfPipeAlert(int alertType)
		{
			switch (alertType)
			{
				case PipeAlertClient.AlertTypeKill:
					return 3;
				case PipeAlertClient.AlertTypeDecloak:
					return 4;
				case PipeAlertClient.AlertTypeIntel:
					return 6;
				case PipeAlertClient.AlertTypeFaction:
					return 7;
				case PipeAlertClient.AlertTypeMiningOver:
					return 11;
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
