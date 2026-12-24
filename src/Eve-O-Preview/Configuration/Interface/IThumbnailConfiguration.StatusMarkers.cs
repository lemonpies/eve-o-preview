using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.Configuration
{
	// The Status markers tab's settings (ThumbnailConfiguration.StatusMarkers.cs; StatusMarkerRows reads them by status)
	public partial interface IThumbnailConfiguration
	{
		bool GameLogWarpScrambleBleed { get; set; }
		bool GameLogWarpDisruptionBleed { get; set; }
		bool GameLogDidntWarpBleed { get; set; }
		bool GameLogNeutralizerBleed { get; set; }
		bool GameLogDisconnectedBleed { get; set; }
		bool GameLogAggressionBleed { get; set; }
		bool GameLogOutOfAmmoBleed { get; set; }
		bool GameLogAutopilotArrivedBleed { get; set; }
		bool GameLogInvitesBleed { get; set; }
		bool GameLogBountyTicksBleed { get; set; }
		bool GameLogIskCounterBleed { get; set; }
		bool GameLogRattingIdleBleed { get; set; }
		bool GameLogUnderFireSymbol { get; set; }
		bool GameLogStatusSymbolPulse { get; set; }
		double GameLogBleedReach { get; set; }
		double GameLogBleedStrength { get; set; }
		List<string> GameLogStatusOrder { get; set; }
		Color? GameLogWarpScrambleSymbolColor { get; set; }
		Color? GameLogWarpDisruptionSymbolColor { get; set; }
		Color? GameLogDidntWarpSymbolColor { get; set; }
		Color? GameLogUnderFireSymbolColor { get; set; }
		Color? GameLogDisconnectedSymbolColor { get; set; }
		Color? GameLogNeutralizerSymbolColor { get; set; }
		Color? GameLogDecloakSymbolColor { get; set; }
		Color? GameLogAggressionSymbolColor { get; set; }
		Color? GameLogOutOfAmmoSymbolColor { get; set; }
		Color? GameLogAutopilotArrivedSymbolColor { get; set; }
		Color? GameLogInvitesSymbolColor { get; set; }
		Color? GameLogBountyTicksSymbolColor { get; set; }
		Color? GameLogRattingIdleSymbolColor { get; set; }
		Color? GameLogWarpScrambleBleedColorChoice { get; set; }
		Color? GameLogWarpDisruptionBleedColorChoice { get; set; }
		Color? GameLogDidntWarpBleedColorChoice { get; set; }
		Color? GameLogUnderFireBleedColorChoice { get; set; }
		Color? GameLogDisconnectedBleedColorChoice { get; set; }
		Color? GameLogNeutralizerBleedColorChoice { get; set; }
		Color? GameLogDecloakBleedColorChoice { get; set; }
		Color? GameLogAggressionBleedColorChoice { get; set; }
		Color? GameLogOutOfAmmoBleedColorChoice { get; set; }
		Color? GameLogAutopilotArrivedBleedColorChoice { get; set; }
		Color? GameLogInvitesBleedColorChoice { get; set; }
		Color? GameLogBountyTicksBleedColorChoice { get; set; }
		Color? GameLogIskCounterBleedColorChoice { get; set; }
		Color? GameLogRattingIdleBleedColorChoice { get; set; }
		// The three statuses: the ECM jam, the fleet warp and the fleet regroup
		bool GameLogEcmJammed { get; set; }
		bool GameLogEcmJammedBleed { get; set; }
		Color? GameLogEcmJammedSymbolColor { get; set; }
		Color? GameLogEcmJammedBleedColorChoice { get; set; }
		bool GameLogFleetWarp { get; set; }
		bool GameLogFleetWarpBleed { get; set; }
		Color? GameLogFleetWarpSymbolColor { get; set; }
		Color? GameLogFleetWarpBleedColorChoice { get; set; }
		bool GameLogFleetRegroup { get; set; }
		bool GameLogFleetRegroupBleed { get; set; }
		Color? GameLogFleetRegroupSymbolColor { get; set; }
		Color? GameLogFleetRegroupBleedColorChoice { get; set; }
		// the Nosferatu, a status of its own beside the Neutralizer (its Symbol box is GameLogNosferatuOnYou)
		bool GameLogNosferatuBleed { get; set; }
		Color? GameLogNosferatuSymbolColor { get; set; }
		Color? GameLogNosferatuBleedColorChoice { get; set; }
		// The damage meter: incoming and outgoing DPS on the previews, and where its block stands (null: the top right)
		bool GameLogDamageMeterEnabled { get; set; }
		PartPlace? GameLogDamagePlace { get; set; }
		// Its incoming and outgoing lines' colours (null: the red and the cyan of ThumbnailLimits)
		Color? GameLogDamageIncomingColor { get; set; }
		Color? GameLogDamageOutgoingColor { get; set; }
		// The class of a wormhole system, shown only while System name is on: its switch, its font and where it stands (null: the bottom middle)
		bool GameLogWormholeClass { get; set; }
		PartPlace? WormholeClassPlace { get; set; }
		Font WormholeClassFont { get; set; }
	}
}
