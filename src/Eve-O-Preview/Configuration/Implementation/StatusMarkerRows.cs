using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.Configuration
{
	// One of the 19 statuses of the Status markers tab, as the profile holds it: its name (the priority order's), its Symbol and Bleed
	// boxes, its symbol colour (none for the ISK counter, which draws text) and its bleed colour, and the colour it is drawn in
	public sealed class StatusMarkerRow
	{
		private readonly Func<IThumbnailConfiguration, bool> _symbol;
		private readonly Action<IThumbnailConfiguration, bool> _setSymbol;
		private readonly Func<IThumbnailConfiguration, bool> _bleed;
		private readonly Action<IThumbnailConfiguration, bool> _setBleed;
		private readonly Func<IThumbnailConfiguration, Color?> _symbolColor;
		private readonly Action<IThumbnailConfiguration, Color?> _setSymbolColor;
		private readonly Func<IThumbnailConfiguration, Color?> _bleedColor;
		private readonly Action<IThumbnailConfiguration, Color?> _setBleedColor;

		internal StatusMarkerRow(string name, Color drawn, Func<IThumbnailConfiguration, bool> symbol, Action<IThumbnailConfiguration, bool> setSymbol,
			Func<IThumbnailConfiguration, bool> bleed, Action<IThumbnailConfiguration, bool> setBleed, Func<IThumbnailConfiguration, Color?> symbolColor,
			Action<IThumbnailConfiguration, Color?> setSymbolColor, Func<IThumbnailConfiguration, Color?> bleedColor, Action<IThumbnailConfiguration, Color?> setBleedColor)
		{
			this.Name = name;
			this.Drawn = drawn;
			this._symbol = symbol;
			this._setSymbol = setSymbol;
			this._bleed = bleed;
			this._setBleed = setBleed;
			this._symbolColor = symbolColor;
			this._setSymbolColor = setSymbolColor;
			this._bleedColor = bleedColor;
			this._setBleedColor = setBleedColor;
		}

		/// <summary>The status's name in the priority order (StatusOrder) and in its settings' keys (GameLog&lt;name&gt;...).</summary>
		public string Name { get; }

		/// <summary>The colour the status's symbol is drawn in: its symbol colour's default.</summary>
		public Color Drawn { get; }

		/// <summary>Whether the status draws a symbol (the ISK counter draws its text instead).</summary>
		public bool HasSymbol => this._symbolColor != null;

		public bool SymbolOf(IThumbnailConfiguration configuration) => this._symbol(configuration);

		public void SetSymbol(IThumbnailConfiguration configuration, bool value) => this._setSymbol(configuration, value);

		public bool BleedOf(IThumbnailConfiguration configuration) => this._bleed(configuration);

		public void SetBleed(IThumbnailConfiguration configuration, bool value) => this._setBleed(configuration, value);

		/// <summary>The bleed colour the profile holds, or null: the status's own (StatusMarkerRows.OwnBleedOf).</summary>
		public Color? BleedColorOf(IThumbnailConfiguration configuration) => this._bleedColor(configuration);

		/// <summary>Sets the bleed colour: null, or the status's own colour, is kept as none (not written).</summary>
		public void SetBleedColor(IThumbnailConfiguration configuration, Color? value)
		{
			this._setBleedColor(configuration, (value?.ToArgb() == StatusMarkerRows.OwnBleedOf(this.Name).ToArgb()) ? null : value);
		}

		/// <summary>The symbol colour the profile holds, or the drawn colour where it holds none; the drawn colour for a status with no symbol.</summary>
		public Color SymbolColorOf(IThumbnailConfiguration configuration) => this._symbolColor?.Invoke(configuration) ?? this.Drawn;

		/// <summary>Sets the symbol colour: the drawn colour is kept as none (not written). Nothing for a status with no symbol.</summary>
		public void SetSymbolColor(IThumbnailConfiguration configuration, Color value)
		{
			this._setSymbolColor?.Invoke(configuration, (value.ToArgb() == this.Drawn.ToArgb()) ? (Color?)null : value);
		}

		/// <summary>The colour the bleed shows: the profile's, or the row's own drawn colour tile (StatusMarkerRows.OwnBleedOf).</summary>
		public Color BleedColorShown(IThumbnailConfiguration configuration) => this.BleedColorOf(configuration) ?? StatusMarkerRows.OwnBleedOf(this.Name);
	}

	// The 19 statuses in their drawn order (the default priority), each with its boxes' keys. Red and yellow are the drawn colours of the
	// urgent and the warning statuses' symbols; of the information statuses', green is the autopilot's, the invites' and the fleet moves', and
	// white the bounty ticks', the ISK counter's and the ratting's
	public static class StatusMarkerRows
	{
		public static readonly Color Red = Color.FromArgb(0xEF, 0x44, 0x44);
		public static readonly Color Yellow = Color.FromArgb(0xFA, 0xCC, 0x15);
		public static readonly Color White = Color.FromArgb(0xF0, 0xF0, 0xF0);
		public static readonly Color Green = Color.FromArgb(0x22, 0xC5, 0x5E);

		public static readonly IReadOnlyList<StatusMarkerRow> All = Array.AsReadOnly(new[]
		{
			new StatusMarkerRow("WarpScramble", StatusMarkerRows.Red, c => c.GameLogWarpScramble, (c, v) => c.GameLogWarpScramble = v, c => c.GameLogWarpScrambleBleed, (c, v) => c.GameLogWarpScrambleBleed = v,
				c => c.GameLogWarpScrambleSymbolColor, (c, v) => c.GameLogWarpScrambleSymbolColor = v, c => c.GameLogWarpScrambleBleedColorChoice, (c, v) => c.GameLogWarpScrambleBleedColorChoice = v),
			new StatusMarkerRow("WarpDisruption", StatusMarkerRows.Red, c => c.GameLogWarpDisruption, (c, v) => c.GameLogWarpDisruption = v, c => c.GameLogWarpDisruptionBleed, (c, v) => c.GameLogWarpDisruptionBleed = v,
				c => c.GameLogWarpDisruptionSymbolColor, (c, v) => c.GameLogWarpDisruptionSymbolColor = v, c => c.GameLogWarpDisruptionBleedColorChoice, (c, v) => c.GameLogWarpDisruptionBleedColorChoice = v),
			new StatusMarkerRow("DidntWarp", StatusMarkerRows.Red, c => c.GameLogDidntWarp, (c, v) => c.GameLogDidntWarp = v, c => c.GameLogDidntWarpBleed, (c, v) => c.GameLogDidntWarpBleed = v,
				c => c.GameLogDidntWarpSymbolColor, (c, v) => c.GameLogDidntWarpSymbolColor = v, c => c.GameLogDidntWarpBleedColorChoice, (c, v) => c.GameLogDidntWarpBleedColorChoice = v),
			new StatusMarkerRow("UnderFire", StatusMarkerRows.Red, c => c.GameLogUnderFireSymbol, (c, v) => c.GameLogUnderFireSymbol = v, c => c.GameLogUnderFire, (c, v) => c.GameLogUnderFire = v,
				c => c.GameLogUnderFireSymbolColor, (c, v) => c.GameLogUnderFireSymbolColor = v, c => c.GameLogUnderFireBleedColorChoice, (c, v) => c.GameLogUnderFireBleedColorChoice = v),
			new StatusMarkerRow("Disconnected", StatusMarkerRows.Red, c => c.GameLogDisconnected, (c, v) => c.GameLogDisconnected = v, c => c.GameLogDisconnectedBleed, (c, v) => c.GameLogDisconnectedBleed = v,
				c => c.GameLogDisconnectedSymbolColor, (c, v) => c.GameLogDisconnectedSymbolColor = v, c => c.GameLogDisconnectedBleedColorChoice, (c, v) => c.GameLogDisconnectedBleedColorChoice = v),
			new StatusMarkerRow("EcmJammed", StatusMarkerRows.Red, c => c.GameLogEcmJammed, (c, v) => c.GameLogEcmJammed = v, c => c.GameLogEcmJammedBleed, (c, v) => c.GameLogEcmJammedBleed = v,
				c => c.GameLogEcmJammedSymbolColor, (c, v) => c.GameLogEcmJammedSymbolColor = v, c => c.GameLogEcmJammedBleedColorChoice, (c, v) => c.GameLogEcmJammedBleedColorChoice = v),
			new StatusMarkerRow("Neutralizer", StatusMarkerRows.Yellow, c => c.GameLogEnergyOnYou, (c, v) => c.GameLogEnergyOnYou = v, c => c.GameLogNeutralizerBleed, (c, v) => c.GameLogNeutralizerBleed = v,
				c => c.GameLogNeutralizerSymbolColor, (c, v) => c.GameLogNeutralizerSymbolColor = v, c => c.GameLogNeutralizerBleedColorChoice, (c, v) => c.GameLogNeutralizerBleedColorChoice = v),
			new StatusMarkerRow("Nosferatu", StatusMarkerRows.Yellow, c => c.GameLogNosferatuOnYou, (c, v) => c.GameLogNosferatuOnYou = v, c => c.GameLogNosferatuBleed, (c, v) => c.GameLogNosferatuBleed = v,
				c => c.GameLogNosferatuSymbolColor, (c, v) => c.GameLogNosferatuSymbolColor = v, c => c.GameLogNosferatuBleedColorChoice, (c, v) => c.GameLogNosferatuBleedColorChoice = v),
			new StatusMarkerRow("Decloak", StatusMarkerRows.Yellow, c => c.GameLogDecloak, (c, v) => c.GameLogDecloak = v, c => c.GameLogDecloakEffect, (c, v) => c.GameLogDecloakEffect = v,
				c => c.GameLogDecloakSymbolColor, (c, v) => c.GameLogDecloakSymbolColor = v, c => c.GameLogDecloakBleedColorChoice, (c, v) => c.GameLogDecloakBleedColorChoice = v),
			new StatusMarkerRow("Aggression", StatusMarkerRows.Yellow, c => c.GameLogAggression, (c, v) => c.GameLogAggression = v, c => c.GameLogAggressionBleed, (c, v) => c.GameLogAggressionBleed = v,
				c => c.GameLogAggressionSymbolColor, (c, v) => c.GameLogAggressionSymbolColor = v, c => c.GameLogAggressionBleedColorChoice, (c, v) => c.GameLogAggressionBleedColorChoice = v),
			new StatusMarkerRow("OutOfAmmo", StatusMarkerRows.Yellow, c => c.GameLogOutOfAmmo, (c, v) => c.GameLogOutOfAmmo = v, c => c.GameLogOutOfAmmoBleed, (c, v) => c.GameLogOutOfAmmoBleed = v,
				c => c.GameLogOutOfAmmoSymbolColor, (c, v) => c.GameLogOutOfAmmoSymbolColor = v, c => c.GameLogOutOfAmmoBleedColorChoice, (c, v) => c.GameLogOutOfAmmoBleedColorChoice = v),
			new StatusMarkerRow("AutopilotArrived", StatusMarkerRows.Green, c => c.GameLogAutopilotArrived, (c, v) => c.GameLogAutopilotArrived = v, c => c.GameLogAutopilotArrivedBleed, (c, v) => c.GameLogAutopilotArrivedBleed = v,
				c => c.GameLogAutopilotArrivedSymbolColor, (c, v) => c.GameLogAutopilotArrivedSymbolColor = v, c => c.GameLogAutopilotArrivedBleedColorChoice, (c, v) => c.GameLogAutopilotArrivedBleedColorChoice = v),
			new StatusMarkerRow("Invites", StatusMarkerRows.Green, c => c.GameLogInvites, (c, v) => c.GameLogInvites = v, c => c.GameLogInvitesBleed, (c, v) => c.GameLogInvitesBleed = v,
				c => c.GameLogInvitesSymbolColor, (c, v) => c.GameLogInvitesSymbolColor = v, c => c.GameLogInvitesBleedColorChoice, (c, v) => c.GameLogInvitesBleedColorChoice = v),
			new StatusMarkerRow("BountyTicks", StatusMarkerRows.White, c => c.GameLogBountyTicks, (c, v) => c.GameLogBountyTicks = v, c => c.GameLogBountyTicksBleed, (c, v) => c.GameLogBountyTicksBleed = v,
				c => c.GameLogBountyTicksSymbolColor, (c, v) => c.GameLogBountyTicksSymbolColor = v, c => c.GameLogBountyTicksBleedColorChoice, (c, v) => c.GameLogBountyTicksBleedColorChoice = v),
			new StatusMarkerRow("IskCounter", StatusMarkerRows.White, c => c.GameLogIskCounter, (c, v) => c.GameLogIskCounter = v, c => c.GameLogIskCounterBleed, (c, v) => c.GameLogIskCounterBleed = v,
				null, null, c => c.GameLogIskCounterBleedColorChoice, (c, v) => c.GameLogIskCounterBleedColorChoice = v),
			new StatusMarkerRow("RattingIdle", StatusMarkerRows.White, c => c.GameLogRattingIdle, (c, v) => c.GameLogRattingIdle = v, c => c.GameLogRattingIdleBleed, (c, v) => c.GameLogRattingIdleBleed = v,
				c => c.GameLogRattingIdleSymbolColor, (c, v) => c.GameLogRattingIdleSymbolColor = v, c => c.GameLogRattingIdleBleedColorChoice, (c, v) => c.GameLogRattingIdleBleedColorChoice = v),
			new StatusMarkerRow("FleetWarp", StatusMarkerRows.Green, c => c.GameLogFleetWarp, (c, v) => c.GameLogFleetWarp = v, c => c.GameLogFleetWarpBleed, (c, v) => c.GameLogFleetWarpBleed = v,
				c => c.GameLogFleetWarpSymbolColor, (c, v) => c.GameLogFleetWarpSymbolColor = v, c => c.GameLogFleetWarpBleedColorChoice, (c, v) => c.GameLogFleetWarpBleedColorChoice = v),
			new StatusMarkerRow("FleetRegroup", StatusMarkerRows.Green, c => c.GameLogFleetRegroup, (c, v) => c.GameLogFleetRegroup = v, c => c.GameLogFleetRegroupBleed, (c, v) => c.GameLogFleetRegroupBleed = v,
				c => c.GameLogFleetRegroupSymbolColor, (c, v) => c.GameLogFleetRegroupSymbolColor = v, c => c.GameLogFleetRegroupBleedColorChoice, (c, v) => c.GameLogFleetRegroupBleedColorChoice = v),
			// The cycle group indicator: a symbol only (its X), so no Bleed box or colour
			new StatusMarkerRow("CycleGroup", StatusMarkerRows.Red, c => c.CycleGroupIndicatorEnabled, (c, v) => c.CycleGroupIndicatorEnabled = v, c => false, (c, v) => { },
				c => c.CycleGroupIndicatorSymbolColor, (c, v) => c.CycleGroupIndicatorSymbolColor = v, c => null, (c, v) => { }),
		});

		// Each row's own bleed colour, the tile its Bleed color column draws, by the status's name. The statuses no drawing drew a row of at
		// first take a colour no other row has: the ECM jam a fuchsia, the fleet warp a teal and the fleet regroup an indigo, and the
		// Nosferatu an amber beside the Neutralizer's gold
		private static readonly IReadOnlyDictionary<string, Color> OwnBleeds = new Dictionary<string, Color>(StringComparer.Ordinal)
		{
			["WarpScramble"] = Color.FromArgb(32, 64, 192),
			["WarpDisruption"] = Color.FromArgb(64, 128, 224),
			["DidntWarp"] = Color.FromArgb(72, 138, 224),
			["UnderFire"] = Color.FromArgb(255, 0, 0),
			["Disconnected"] = Color.FromArgb(156, 163, 175),
			["EcmJammed"] = Color.FromArgb(217, 70, 239),
			["Neutralizer"] = Color.FromArgb(224, 184, 40),
			["Nosferatu"] = Color.FromArgb(232, 168, 46),
			["Decloak"] = Color.FromArgb(0, 191, 255),
			["Aggression"] = Color.FromArgb(239, 68, 68),
			["OutOfAmmo"] = Color.FromArgb(245, 158, 11),
			["AutopilotArrived"] = Color.FromArgb(56, 189, 248),
			["Invites"] = Color.FromArgb(168, 85, 247),
			["BountyTicks"] = Color.FromArgb(34, 197, 94),
			["IskCounter"] = Color.FromArgb(234, 179, 8),
			["RattingIdle"] = Color.FromArgb(148, 163, 184),
			["FleetWarp"] = Color.FromArgb(20, 184, 166),
			["FleetRegroup"] = Color.FromArgb(99, 102, 241),
			["CycleGroup"] = Color.FromArgb(239, 68, 68),
		};

		/// <summary>A status's own bleed colour (its bleed colour's default), by its name.</summary>
		public static Color OwnBleedOf(string name) => StatusMarkerRows.OwnBleeds[name];

		/// <summary>A status by its name, or null.</summary>
		public static StatusMarkerRow Named(string name) => StatusMarkerRows.All.FirstOrDefault(row => string.Equals(row.Name, name, StringComparison.Ordinal));
	}
}
