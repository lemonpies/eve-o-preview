using System;
using EveOPreview.Configuration;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The game log settings as the settings window holds them (game-log design 4.1): the main switch on the Overlay page's card, and
	// the tick boxes, the icon row and the folder in the "Which events…" window. Features says which tick box is which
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
		// The block "Status effects" (status-effects design 3.3); the colour bleed is no feature of the hub
		public bool WarpScramble { get; set; }
		public bool WarpDisruption { get; set; }
		public bool DidntWarp { get; set; }
		public bool EnergyOnYou { get; set; }
		public bool EnergyByYou { get; set; }
		public bool StatusBleed { get; set; }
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
		// The status line of the card and the counts of the "Which events…" window
		void ShowGameLogReport(GameLogReport report);
		// (title, opted out): the "Other…" window's opt out of a character
		Action<string, bool> CharacterGameLogOptOutChanged { get; set; }
		// The wizard's Game log screen: the main switch, and the folder (empty: the default one)
		Action<bool> WizardGameLogChosen { get; set; }
		Action<string> WizardGameLogFolderChosen { get; set; }
	}
}
