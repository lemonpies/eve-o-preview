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
		StatusBleedColor GameLogWarpScrambleBleedColorChoice { get; set; }
		StatusBleedColor GameLogWarpDisruptionBleedColorChoice { get; set; }
		StatusBleedColor GameLogDidntWarpBleedColorChoice { get; set; }
		StatusBleedColor GameLogUnderFireBleedColorChoice { get; set; }
		StatusBleedColor GameLogDisconnectedBleedColorChoice { get; set; }
		StatusBleedColor GameLogNeutralizerBleedColorChoice { get; set; }
		StatusBleedColor GameLogDecloakBleedColorChoice { get; set; }
		StatusBleedColor GameLogAggressionBleedColorChoice { get; set; }
		StatusBleedColor GameLogOutOfAmmoBleedColorChoice { get; set; }
		StatusBleedColor GameLogAutopilotArrivedBleedColorChoice { get; set; }
		StatusBleedColor GameLogInvitesBleedColorChoice { get; set; }
		StatusBleedColor GameLogBountyTicksBleedColorChoice { get; set; }
		StatusBleedColor GameLogIskCounterBleedColorChoice { get; set; }
		StatusBleedColor GameLogRattingIdleBleedColorChoice { get; set; }
	}
}
