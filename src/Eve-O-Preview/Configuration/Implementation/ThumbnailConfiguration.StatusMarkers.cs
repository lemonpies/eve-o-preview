using System.Collections.Generic;
using System.Drawing;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
	// The Status markers tab's settings beside the boxes the profile had before (ThumbnailConfiguration.cs): each of the 19 statuses has a
	// Symbol box and a Bleed box, a symbol colour where it draws a symbol and a bleed colour; one priority order ranks them all, the Bleed
	// effects card's Static | Pulse choice and its two sliders (the whole preview's wash and the border's strength) hold for every bleed,
	// and the Status symbols card's Static | Pulse choice and the cap on simultaneous symbols for every symbol. A status's Symbol box is
	// the box it had where it drew a symbol (GameLogDisconnected and the others; the Neutralizer's is GameLogEnergyOnYou and the
	// Nosferatu's GameLogNosferatuOnYou, two statuses by design), its Bleed box the one it had where it was a bleed only (GameLogUnderFire,
	// GameLogDecloakEffect); every other box is new here, ticked where the status bled before. A box, colour or order at its default is not
	// written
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

		// Taking damage drew no symbol before: its Symbol box is new, unticked
		[JsonProperty(Order = 2061, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogUnderFireSymbol { get; set; }

		// An active status symbol pulses, on the live previews and in the Dummy preview; written only when off
		[JsonProperty(Order = 2108, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogStatusSymbolPulse { get; set; } = true;

		// The two Strength sliders, for every bleed: X the reach (how far in from the edge the glow goes, a fraction of the shorter side), Y
		// the strength at the edge (in 64ths). Each starts at the look every bleed had before
		[JsonProperty(Order = 2106, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(ThumbnailLimits.BleedReachDefault)]
		public double GameLogBleedReach { get; set; } = ThumbnailLimits.BleedReachDefault;
		[JsonProperty(Order = 2107, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(ThumbnailLimits.BleedStrengthDefault)]
		public double GameLogBleedStrength { get; set; } = ThumbnailLimits.BleedStrengthDefault;

		// The 19 statuses in their priority order, first the most urgent (StatusOrder's names); null is the drawn order, and a file's list is
		// read by StatusOrder's rule
		[JsonProperty(Order = 2105, NullValueHandling = NullValueHandling.Ignore)]
		public List<string> GameLogStatusOrder { get; set; }

		// The symbol colours of the statuses that draw a symbol (the ISK counter draws text); null is the drawn colour. The three are below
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

		// The bleed colours of the statuses; null is the status's own colour (StatusMarkerRows.OwnBleedOf). The keys held a choice before (its own,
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

		// The three statuses, each with its four keys, numbered after the tab's others so no key moved: the ECM jam (an urgent status, its
		// Symbol and Bleed boxes ticked), the fleet warp and the fleet regroup (information statuses, their Symbol box ticked and their Bleed
		// box not). Each key is written only off its default, so a profile that never touched them keeps the keys it had
		[JsonProperty(Order = 2116, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogEcmJammed { get; set; } = true;
		[JsonProperty(Order = 2117, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogEcmJammedBleed { get; set; } = true;
		[JsonProperty(Order = 2118, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogEcmJammedSymbolColor { get; set; }
		[JsonProperty(Order = 2119, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogEcmJammedBleedColorChoice { get; set; }
		[JsonProperty(Order = 2120, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogFleetWarp { get; set; } = true;
		[JsonProperty(Order = 2121, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogFleetWarpBleed { get; set; }
		[JsonProperty(Order = 2122, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogFleetWarpSymbolColor { get; set; }
		[JsonProperty(Order = 2123, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogFleetWarpBleedColorChoice { get; set; }
		[JsonProperty(Order = 2124, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogFleetRegroup { get; set; } = true;
		[JsonProperty(Order = 2125, DefaultValueHandling = DefaultValueHandling.Ignore)]
		public bool GameLogFleetRegroupBleed { get; set; }
		[JsonProperty(Order = 2126, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogFleetRegroupSymbolColor { get; set; }
		[JsonProperty(Order = 2127, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogFleetRegroupBleedColorChoice { get; set; }

		// The Nosferatu's own Bleed box, symbol colour and bleed colour: the Neutralizer and the Nosferatu are two statuses, each with its
		// own boxes, colours and place in the order. The Bleed box starts ticked, as the shared Neutralizer / Nosferatu one did
		[JsonProperty(Order = 2129, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogNosferatuBleed { get; set; } = true;
		[JsonProperty(Order = 2130, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogNosferatuSymbolColor { get; set; }
		[JsonProperty(Order = 2131, NullValueHandling = NullValueHandling.Ignore), JsonConverter(typeof(StatusBleedColorConverter))]
		public Color? GameLogNosferatuBleedColorChoice { get; set; }

		// "Only show N symbols simultaneously per preview" (the Status symbols card): unticked, every active symbol shows; ticked, the
		// most urgent GameLogMaxSimultaneousSymbols of them do, on the live previews and the Dummy preview alike. Ticked by default, written only
		// when unticked
		[JsonProperty(Order = 2132, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogLimitSimultaneousSymbols { get; set; }

		// The damage meter (Tab 1's DPS meter box, under Status markers), off until the player turns it on, and where its block stands on a
		// preview (null: the top right, ThumbnailLimits.GameLogDamageAnchorDefault). Each key is written only off its default
		[JsonProperty(Order = 2133, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogDamageMeterEnabled { get; set; }
		[JsonProperty(Order = 2134, NullValueHandling = NullValueHandling.Ignore)]
		public PartPlace? GameLogDamagePlace { get; set; }
		// The damage meter's In and Out colours (Tab 1's swatches beside its box): null, the red and the cyan the meter has always drawn in
		// (ThumbnailLimits.GameLogDamageIncomingColorDefault, GameLogDamageOutgoingColorDefault). Written only once picked; a profile without
		// them loads both defaults
		[JsonProperty(Order = 2135, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogDamageIncomingColor { get; set; }
		[JsonProperty(Order = 2136, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogDamageOutgoingColor { get; set; }

		// The class of a wormhole system (Tab 1's Wormhole class box, under System name), off until the player turns it on and shown only while
		// System name is on, its font and where it stands on a preview (null, as a place that is no number loads: ThumbnailLimits.WormholeClassPlaceDefault).
		// It has no colour setting: each class is drawn in its fixed one (WormholeClasses). Each key is written only off its default
		[JsonProperty(Order = 2137, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogWormholeClass { get; set; }
		[JsonProperty(Order = 2138, NullValueHandling = NullValueHandling.Ignore)]
		public PartPlace? WormholeClassPlace { get; set; }
		public bool ShouldSerializeWormholeClassPlace() => this.WormholeClassPlace != ThumbnailLimits.WormholeClassPlaceDefault;

		[JsonProperty("WormholeClassFont", Order = 2139, NullValueHandling = NullValueHandling.Ignore)]
		internal Font WormholeClassFontSaved { get; set; }

		// What the font answers while none is set: made once, as the settings read it at every refresh
		private Font _defaultWormholeClassFont;

		[JsonIgnore]
		public Font WormholeClassFont
		{
			get => this.WormholeClassFontSaved ?? (this._defaultWormholeClassFont ??= ThumbnailLimits.CreateDefaultFont());
			set => this.WormholeClassFontSaved = value;
		}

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
