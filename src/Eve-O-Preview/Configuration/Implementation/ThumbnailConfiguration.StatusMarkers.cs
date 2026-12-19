using System.Collections.Generic;
using System.Drawing;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
	// The Status markers tab's settings beside the boxes the profile had before (ThumbnailConfiguration.cs): each of the 14 statuses has a
	// Symbol box and a Bleed box, a symbol colour where it draws a symbol and a bleed colour; one priority order ranks them all, and the two
	// Strength sliders and the two Pulse switches hold for every bleed and symbol. A status's Symbol box is the box it had where it drew a
	// symbol (GameLogDisconnected and the others; the Neutralizer / Nosferatu row is GameLogEnergyOnYou or GameLogNosferatuOnYou, read
	// either, written both), its Bleed box the one it had where it was a bleed only (GameLogUnderFire, GameLogDecloakEffect); every other
	// box is new here, ticked where the status bled before. A box, colour or order at its default is not written
	sealed partial class ThumbnailConfiguration
	{
		// The Bleed boxes that are new: the warp effects and the neutralizer bled before, so they start ticked; the others start unticked
		[JsonProperty(Order = 2051, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogWarpScrambleBleed { get; set; } = true;
		[JsonProperty(Order = 2055, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogWarpDisruptionBleed { get; set; } = true;
		[JsonProperty(Order = 2059, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogDidntWarpBleed { get; set; } = true;
		[JsonProperty(Order = 2072, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogNeutralizerBleed { get; set; } = true;
		[JsonProperty(Order = 2067, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogDisconnectedBleed { get; set; }
		[JsonProperty(Order = 2080, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogAggressionBleed { get; set; }
		[JsonProperty(Order = 2084, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogOutOfAmmoBleed { get; set; }
		[JsonProperty(Order = 2088, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogAutopilotArrivedBleed { get; set; }
		[JsonProperty(Order = 2092, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogInvitesBleed { get; set; }
		[JsonProperty(Order = 2096, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogBountyTicksBleed { get; set; }
		[JsonProperty(Order = 2099, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogIskCounterBleed { get; set; }
		[JsonProperty(Order = 2103, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogRattingIdleBleed { get; set; }

		// Under fire drew no symbol before: its Symbol box is new, unticked
		[JsonProperty(Order = 2061, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogUnderFireSymbol { get; set; }

		// The symbol pulses in the Dummy preview (live previews never pulse a symbol); written only when off
		[JsonProperty(Order = 2108, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogStatusSymbolPulse { get; set; } = true;

		// The two Strength sliders, for every bleed: X the reach (how far in from the edge the glow goes, a fraction of the shorter side), Y
		// the strength at the edge (in 64ths). Each starts at the look every bleed had before
		[JsonProperty(Order = 2106, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(ThumbnailLimits.BleedReachDefault)]
		public double GameLogBleedReach { get; set; } = ThumbnailLimits.BleedReachDefault;
		[JsonProperty(Order = 2107, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(ThumbnailLimits.BleedStrengthDefault)]
		public double GameLogBleedStrength { get; set; } = ThumbnailLimits.BleedStrengthDefault;

		// The 14 statuses in their priority order, first the most urgent (StatusOrder's names); null is the drawn order, and a file's list is
		// read by StatusOrder's rule
		[JsonProperty(Order = 2105, NullValueHandling = NullValueHandling.Ignore)]
		public List<string> GameLogStatusOrder { get; set; }

		// The symbol colours of the 13 statuses that draw a symbol (the ISK counter draws text); null is the drawn colour
		[JsonProperty(Order = 2050, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogWarpScrambleSymbolColor { get; set; }
		[JsonProperty(Order = 2054, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogWarpDisruptionSymbolColor { get; set; }
		[JsonProperty(Order = 2058, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogDidntWarpSymbolColor { get; set; }
		[JsonProperty(Order = 2062, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogUnderFireSymbolColor { get; set; }
		[JsonProperty(Order = 2066, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogDisconnectedSymbolColor { get; set; }
		[JsonProperty(Order = 2071, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogNeutralizerSymbolColor { get; set; }
		[JsonProperty(Order = 2075, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogDecloakSymbolColor { get; set; }
		[JsonProperty(Order = 2079, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogAggressionSymbolColor { get; set; }
		[JsonProperty(Order = 2083, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogOutOfAmmoSymbolColor { get; set; }
		[JsonProperty(Order = 2087, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogAutopilotArrivedSymbolColor { get; set; }
		[JsonProperty(Order = 2091, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogInvitesSymbolColor { get; set; }
		[JsonProperty(Order = 2095, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogBountyTicksSymbolColor { get; set; }
		[JsonProperty(Order = 2102, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogRattingIdleSymbolColor { get; set; }

		// The bleed colours of the 14; null is the status's own colour (StatusMarkerRows.OwnBleedOf). The keys held a choice before (its own,
		// red or yellow, written as 0, 1 or 2 or by name), which StatusBleedColorConverter reads as that colour. A colour an earlier profile
		// picked for an effect (GameLog<effect>BleedColor) is no longer read: it shows as the status's own
		[JsonProperty(Order = 2052, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogWarpScrambleBleedColorChoice { get; set; }
		[JsonProperty(Order = 2056, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogWarpDisruptionBleedColorChoice { get; set; }
		[JsonProperty(Order = 2060, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogDidntWarpBleedColorChoice { get; set; }
		[JsonProperty(Order = 2064, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogUnderFireBleedColorChoice { get; set; }
		[JsonProperty(Order = 2068, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogDisconnectedBleedColorChoice { get; set; }
		[JsonProperty(Order = 2073, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogNeutralizerBleedColorChoice { get; set; }
		[JsonProperty(Order = 2077, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogDecloakBleedColorChoice { get; set; }
		[JsonProperty(Order = 2081, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogAggressionBleedColorChoice { get; set; }
		[JsonProperty(Order = 2085, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogOutOfAmmoBleedColorChoice { get; set; }
		[JsonProperty(Order = 2089, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogAutopilotArrivedBleedColorChoice { get; set; }
		[JsonProperty(Order = 2093, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogInvitesBleedColorChoice { get; set; }
		[JsonProperty(Order = 2097, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogBountyTicksBleedColorChoice { get; set; }
		[JsonProperty(Order = 2100, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogIskCounterBleedColorChoice { get; set; }
		[JsonProperty(Order = 2104, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogRattingIdleBleedColorChoice { get; set; }

		// The bleed's own switch a profile from before held (GameLogStatusBleed): read, never written. Off, every Bleed box loads unticked
		// (ApplyRestrictions), and the profile is written without it
		[JsonProperty("GameLogStatusBleed")]
		private bool? LegacyStatusBleed { get; set; }

		public bool ShouldSerializeLegacyStatusBleed() => false;

		// A profile from before with the bleed switched off: every Bleed box unticked, once
		private void ApplyLegacyStatusBleed()
		{
			if (this.LegacyStatusBleed == false)
			{
				foreach (StatusMarkerRow row in StatusMarkerRows.All)
				{
					row.SetBleed(this, false);
				}
			}

			this.LegacyStatusBleed = null;
		}
	}
}
