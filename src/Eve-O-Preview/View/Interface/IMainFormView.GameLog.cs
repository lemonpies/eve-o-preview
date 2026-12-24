using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// One status of the Status markers tab as the window holds it: its name (StatusMarkerRows, StatusOrder), its Symbol and Bleed boxes,
	// its symbol colour and its bleed colour (null: the status's own, StatusMarkerRows.OwnBleedOf)
	public sealed class StatusChoice
	{
		public string Name { get; set; }
		public bool Symbol { get; set; }
		public bool Bleed { get; set; }
		public Color SymbolColor { get; set; }
		public Color? BleedColor { get; set; }

		public StatusChoice Copy()
		{
			return (StatusChoice)this.MemberwiseClone();
		}
	}

	// The game log settings as the settings window holds them (game-log design 4.1), on the Previews page's two tabs and its Custom log
	// folder dialog: Status markers' switch, size and place, System name's switch, the Wormhole class's switch, place and font and the DPS
	// meter's switch, place and In and Out colours (Tab 1), the 19 statuses in their priority order with the two Bleed sliders, the two
	// Static | Pulse choices and the cap on simultaneous symbols (Tab 2), the folder; the cycle group mark is the last of the statuses, a
	// symbol only
	public sealed class GameLogChoices
	{
		public bool Enabled { get; set; }
		public bool SystemName { get; set; }
		// Where the status markers' row stands on a preview (GameLogIconPlace, else GameLogIconAnchor's)
		public PartPlace IconPlace { get; set; }
		public int IconSizePercent { get; set; }
		// The DPS meter's switch and where its block stands on a preview (GameLogDamagePlace, else the top right)
		public bool DamageMeter { get; set; }
		public PartPlace DamagePlace { get; set; } = PartPlace.FromAnchor(EveOPreview.Configuration.Implementation.ThumbnailLimits.GameLogDamageAnchorDefault);
		// Its incoming and outgoing lines' colours (GameLogDamageIncomingColor and GameLogDamageOutgoingColor, else the red and the cyan)
		public Color DamageIncomingColor { get; set; } = EveOPreview.Configuration.Implementation.ThumbnailLimits.GameLogDamageIncomingColorDefault;
		public Color DamageOutgoingColor { get; set; } = EveOPreview.Configuration.Implementation.ThumbnailLimits.GameLogDamageOutgoingColorDefault;
		// The wormhole class's switch, its font and where it stands on a preview (WormholeClassPlace, else the bottom middle)
		public bool WormholeClass { get; set; }
		public PartPlace WormholeClassPlace { get; set; } = PartPlace.FromAnchor(EveOPreview.Configuration.Implementation.ThumbnailLimits.WormholeClassAnchorDefault);
		public Font WormholeClassFont { get; set; }
		// Whether the row shows only the most urgent MaxSymbols of its symbols (GameLogLimitSimultaneousSymbols, unticked: all of them) and how many
		// (GameLogMaxSimultaneousSymbols)
		public bool LimitSymbols { get; set; }
		public int MaxSymbols { get; set; } = EveOPreview.Configuration.Implementation.ThumbnailLimits.GameLogMaxSymbolsDefault;
		// Empty: EVE\logs under Documents
		public string Folder { get; set; } = string.Empty;
		// The 19 statuses, first the most urgent
		public List<StatusChoice> Statuses { get; set; } = new List<StatusChoice>();
		// The bleeds' reach (the whole preview's wash, slider X) and strength (the border's, slider Y), for every bleed
		public double BleedReach { get; set; }
		public double BleedStrength { get; set; }
		// The bleeds' glow pulses; the status symbols pulse
		public bool StatusBleedPulse { get; set; }
		public bool StatusSymbolPulse { get; set; }

		public GameLogChoices Copy()
		{
			GameLogChoices copy = (GameLogChoices)this.MemberwiseClone();
			copy.Statuses = (this.Statuses ?? new List<StatusChoice>()).Select(status => status.Copy()).ToList();
			return copy;
		}

		/// <summary>A status by its name, or null.</summary>
		public StatusChoice Status(string name)
		{
			return (this.Statuses ?? new List<StatusChoice>()).FirstOrDefault(status => status.Name == name);
		}
	}

	public partial interface IMainFormView
	{
		// The window keeps these: the page and the window that show them are made when they are first needed, so they are pushed at every
		// profile load, whether or not either is there
		GameLogChoices GameLogChoices { get; set; }
		// One of them was edited: the whole set, as it is now
		Action<GameLogChoices> GameLogChoicesChanged { get; set; }
		// The status line of the Custom log folder dialog: whether the log folder was found and how many clients are bound
		void ShowGameLogReport(GameLogReport report);
	}
}
