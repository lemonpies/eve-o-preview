namespace EveOPreview.Services.Implementation
{
	// What wins when several want to show (game-log design, section 4): the one order of the note, for the icon row and for the border, 1
	// the most urgent. The status effects (status-effects design, 2.1) sit after Disconnected and before Taking damage: a scramble, a
	// disruption and a didn't-warp are equal; the neutralizer and the nosferatu on you are equal after Aggression. The places are 1
	// Disconnected, 2 the three that stop a warp, 3 Taking damage, 4 the ECM jam, 5 Decloak and the Decloak effect, 6 Aggression, 7 the
	// neutralizer and the nosferatu, 10 Out of ammo, 11 the invites, 12 Autopilot arrived, 13 the fleet warp and the fleet regroup, 14
	// Ratting idle, 15 Bounty ticks. Taking damage and the Decloak effect are a bleed with no icon: their places rank the bleed only. Places
	// 4, 8, 9 and 13 were the named pipe's alerts' (Kill, Intel, Faction, Mining over); 8 and 9 stay empty, and the ECM jam and the fleet
	// moves took 4 and 13, so no marker's place moved.
	public static class GameLogRanking
	{
		// A kind that has no place: behind everything in the order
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
				case GameLogMarkerKind.EcmJammed:
					return 4;
				case GameLogMarkerKind.Decloak:
				case GameLogMarkerKind.DecloakEffect:
					return 5;
				case GameLogMarkerKind.Aggression:
					return 6;
				case GameLogMarkerKind.NeutralizerOnYou:
				case GameLogMarkerKind.NosferatuOnYou:
					return 7;
				case GameLogMarkerKind.OutOfAmmo:
					return 10;
				case GameLogMarkerKind.InviteFleet:
				case GameLogMarkerKind.InviteConversation:
					return 11;
				case GameLogMarkerKind.AutopilotArrived:
					return 12;
				case GameLogMarkerKind.FleetWarp:
				case GameLogMarkerKind.FleetRegroup:
					return 13;
				case GameLogMarkerKind.RattingIdle:
					return 14;
				case GameLogMarkerKind.BountyTicks:
					return 15;
				default:
					return GameLogRanking.Unranked;
			}
		}
	}
}
