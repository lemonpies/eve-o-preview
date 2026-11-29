using System;
using System.Collections.Generic;
using EveOPreview.Configuration;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The game log settings as the settings window holds them (game-log design 4.1), all on the Overlay page: the main switch in the
	// Status events row, the tick boxes of the two lists, the icon row and the folder. Features says which tick box is which
	public sealed class GameLogChoices
	{
		public bool Enabled { get; set; }
		public bool SystemName { get; set; }
		public bool Disconnected { get; set; }
		public bool Decloak { get; set; }
		public bool AutopilotArrived { get; set; }
		public bool OutOfAmmo { get; set; }
		public bool Invites { get; set; }
		public bool Aggression { get; set; }
		public bool UnderFire { get; set; }
		public bool BountyTicks { get; set; }
		public bool IskCounter { get; set; }
		public bool RattingIdle { get; set; }
		// The block "Status effects" (status-effects design 3.3); the colour bleed is no feature of the hub. The Decloak effect is 's
		public bool WarpScramble { get; set; }
		public bool WarpDisruption { get; set; }
		public bool DidntWarp { get; set; }
		public bool NeutralizerOnYou { get; set; }
		public bool NosferatuOnYou { get; set; }
		public bool DecloakEffect { get; set; }
		public bool StatusBleed { get; set; }
		// The bleed's glow pulses
		public bool StatusBleedPulse { get; set; }
		public ZoomAnchor IconAnchor { get; set; }
		public int IconSizePercent { get; set; }
		// Empty: EVE\logs under Documents
		public string Folder { get; set; } = string.Empty;

		public GameLogChoices Copy()
		{
			return (GameLogChoices)this.MemberwiseClone();
		}
	}

	public partial interface IMainFormView
	{
		// The window keeps these: the page and the window that show them are made when they are first needed, so they are pushed at every
		// profile load, whether or not either is there
		GameLogChoices GameLogChoices { get; set; }
		// One of them was edited: the whole set, as it is now
		Action<GameLogChoices> GameLogChoicesChanged { get; set; }
		// The status line under the logs location on the Overlay page: whether the log folder was found and how many clients are bound
		void ShowGameLogReport(GameLogReport report);
		// (title, opted out): the "Other…" window's opt out of a character
		Action<string, bool> CharacterGameLogOptOutChanged { get; set; }
		// The order of the status effects' bleeds, the seven kinds, first the one whose bleed shows over the others': the Overlay page's rows
		// stand in it. Pushed at every profile load
		IReadOnlyList<GameLogMarkerKind> StatusEffectOrder { get; set; }
		// The player moved a row, or reset the order: the whole order, as it is now
		Action<IReadOnlyList<GameLogMarkerKind>> StatusEffectOrderChanged { get; set; }
	}
}
