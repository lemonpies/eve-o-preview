using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;

namespace EveOPreview.Services
{
	// The Status markers tab's 19 statuses (StatusMarkerRows, by name) as the game log's features and markers: the hub reads a status's features
	// while its Symbol or its Bleed box is ticked, and the overlay draws a marker's symbol and its bleed by its status's boxes. The neutralizer and
	// the nosferatu are two statuses of their own; the two invites one status; the Decloaked status's symbol is the Decloak marker and its bleed
	// the Decloak effect, which the same line starts. The cycle group indicator asks the hub for nothing: the
		// preview hands its marker itself
	public static class GameLogStatusRows
	{
		private static readonly Dictionary<string, (GameLogFeature[] Features, GameLogMarkerKind[] Kinds)> Rows = new Dictionary<string, (GameLogFeature[], GameLogMarkerKind[])>(StringComparer.Ordinal)
		{
			["WarpScramble"] = (new[] { GameLogFeature.WarpScramble }, new[] { GameLogMarkerKind.WarpScramble }),
			["WarpDisruption"] = (new[] { GameLogFeature.WarpDisruption }, new[] { GameLogMarkerKind.WarpDisruption }),
			["DidntWarp"] = (new[] { GameLogFeature.DidntWarp }, new[] { GameLogMarkerKind.DidntWarp }),
			["UnderFire"] = (new[] { GameLogFeature.UnderFire }, new[] { GameLogMarkerKind.UnderFire }),
			["Disconnected"] = (new[] { GameLogFeature.Disconnected }, new[] { GameLogMarkerKind.Disconnected }),
			["EcmJammed"] = (new[] { GameLogFeature.EcmJammed }, new[] { GameLogMarkerKind.EcmJammed }),
			["Neutralizer"] = (new[] { GameLogFeature.NeutralizerOnYou }, new[] { GameLogMarkerKind.NeutralizerOnYou }),
			["Nosferatu"] = (new[] { GameLogFeature.NosferatuOnYou }, new[] { GameLogMarkerKind.NosferatuOnYou }),
			["Decloak"] = (new[] { GameLogFeature.Decloak, GameLogFeature.DecloakEffect }, new[] { GameLogMarkerKind.Decloak, GameLogMarkerKind.DecloakEffect }),
			["Aggression"] = (new[] { GameLogFeature.Aggression }, new[] { GameLogMarkerKind.Aggression }),
			["OutOfAmmo"] = (new[] { GameLogFeature.OutOfAmmo }, new[] { GameLogMarkerKind.OutOfAmmo }),
			["AutopilotArrived"] = (new[] { GameLogFeature.AutopilotArrived }, new[] { GameLogMarkerKind.AutopilotArrived }),
			["Invites"] = (new[] { GameLogFeature.Invites }, new[] { GameLogMarkerKind.InviteFleet, GameLogMarkerKind.InviteConversation }),
			["FleetWarp"] = (new[] { GameLogFeature.FleetWarp }, new[] { GameLogMarkerKind.FleetWarp }),
			["FleetRegroup"] = (new[] { GameLogFeature.FleetRegroup }, new[] { GameLogMarkerKind.FleetRegroup }),
			["BountyTicks"] = (new[] { GameLogFeature.BountyTicks }, new[] { GameLogMarkerKind.BountyTicks }),
			["IskCounter"] = (new[] { GameLogFeature.IskCounter }, new GameLogMarkerKind[0]),
			["RattingIdle"] = (new[] { GameLogFeature.RattingIdle }, new[] { GameLogMarkerKind.RattingIdle }),
			["CycleGroup"] = (new GameLogFeature[0], new[] { GameLogMarkerKind.CycleGroup }),
		};

		/// <summary>The hub's features a status asks for.</summary>
		public static IReadOnlyList<GameLogFeature> FeaturesOf(string status) => GameLogStatusRows.Rows[status].Features;

		/// <summary>The markers a status shows.</summary>
		public static IReadOnlyList<GameLogMarkerKind> KindsOf(string status) => GameLogStatusRows.Rows[status].Kinds;

		/// <summary>Whether a marker draws a symbol of its own: the Decloak effect is the Decloaked status's bleed, never a symbol.</summary>
		public static bool HasSymbol(GameLogMarkerKind kind) => kind != GameLogMarkerKind.DecloakEffect;
	}
}
