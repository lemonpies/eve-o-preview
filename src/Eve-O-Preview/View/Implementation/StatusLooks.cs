using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// What the Status markers tab's settings make of each marker on a live preview, as the Dummy preview draws it: whether the marker shows
	// its symbol and in which colour, its bleed's look (the two Strength sliders' reach and strength, in the status's bleed colour) or none,
	// and its place in the one priority order that ranks the symbols and the bleeds alike. A status's markers share its boxes and place
	// (GameLogStatusRows); the Decloaked status's symbol is the Decloak marker and its bleed the Decloak effect
	public sealed class StatusLooks : IEquatable<StatusLooks>
	{
		private readonly Dictionary<GameLogMarkerKind, (int Rank, bool Symbol, Color SymbolColour, BleedLook? Bleed)> _looks;

		private StatusLooks(Dictionary<GameLogMarkerKind, (int Rank, bool Symbol, Color SymbolColour, BleedLook? Bleed)> looks)
		{
			this._looks = looks;
		}

		// A fresh profile's: the default order and colours, each status's boxes as they start
		private static StatusLooks _default;

		public static StatusLooks Default => StatusLooks._default ??= StatusLooks.Of(new ThumbnailConfiguration());

		/// <summary>The looks a profile's settings give.</summary>
		public static StatusLooks Of(IThumbnailConfiguration configuration)
		{
			Dictionary<GameLogMarkerKind, (int, bool, Color, BleedLook?)> looks = new Dictionary<GameLogMarkerKind, (int, bool, Color, BleedLook?)>();
			int rank = 0;
			foreach (string name in StatusOrder.Read(configuration.GameLogStatusOrder))
			{
				StatusMarkerRow row = StatusMarkerRows.Named(name);
				bool bleed = row.BleedOf(configuration);
				Color colour = row.BleedColorShown(configuration);
				IReadOnlyList<GameLogMarkerKind> kinds = GameLogStatusRows.KindsOf(name);
				foreach (GameLogMarkerKind kind in kinds)
				{
					bool symbol = row.SymbolOf(configuration) && GameLogStatusRows.HasSymbol(kind);
					// the Decloaked status bleeds through its effect alone, so its one bleed is not counted twice
					bool bleeds = bleed && !((kind == GameLogMarkerKind.Decloak) && kinds.Contains(GameLogMarkerKind.DecloakEffect));
					BleedLook? look = bleeds ? new BleedLook(configuration.GameLogBleedReach, configuration.GameLogBleedStrength, colour.ToArgb()) : (BleedLook?)null;
					looks[kind] = (rank, symbol, row.SymbolColorOf(configuration), look);
				}

				rank++;
			}

			return new StatusLooks(looks);
		}

		/// <summary>The same looks with no bleed for the markers refused says (a character's own refused bleeds); itself when it refuses none.</summary>
		public StatusLooks WithoutBleeds(Func<GameLogMarkerKind, bool> refused)
		{
			List<GameLogMarkerKind> kinds = this._looks.Where(pair => pair.Value.Bleed.HasValue && refused(pair.Key)).Select(pair => pair.Key).ToList();
			if (kinds.Count == 0)
			{
				return this;
			}

			Dictionary<GameLogMarkerKind, (int Rank, bool Symbol, Color SymbolColour, BleedLook? Bleed)> looks = new Dictionary<GameLogMarkerKind, (int, bool, Color, BleedLook?)>(this._looks);
			foreach (GameLogMarkerKind kind in kinds)
			{
				var look = looks[kind];
				looks[kind] = (look.Rank, look.Symbol, look.SymbolColour, null);
			}

			return new StatusLooks(looks);
		}

		/// <summary>Adds the markers with a bleed that refused says no to, in the looks' own order (StatusLooksCache compares them).</summary>
		internal void AddRefusedBleeds(Func<GameLogMarkerKind, bool> refused, List<GameLogMarkerKind> into)
		{
			foreach (KeyValuePair<GameLogMarkerKind, (int Rank, bool Symbol, Color SymbolColour, BleedLook? Bleed)> pair in this._looks)
			{
				if (pair.Value.Bleed.HasValue && refused(pair.Key))
				{
					into.Add(pair.Key);
				}
			}
		}

		/// <summary>Whether a marker shows its symbol.</summary>
		public bool ShowsSymbol(GameLogMarkerKind kind) => this._looks.TryGetValue(kind, out var look) && look.Symbol;

		/// <summary>A marker's symbol colour.</summary>
		public Color SymbolColour(GameLogMarkerKind kind) => this._looks.TryGetValue(kind, out var look) ? look.SymbolColour : StatusMarkerRows.White;

		/// <summary>A marker's bleed, or null where its status's Bleed box is unticked.</summary>
		public BleedLook? BleedOf(GameLogMarkerKind kind) => this._looks.TryGetValue(kind, out var look) ? look.Bleed : null;

		/// <summary>A marker's place in the priority order: 0 is the most urgent.</summary>
		public int RankOf(GameLogMarkerKind kind) => this._looks.TryGetValue(kind, out var look) ? look.Rank : int.MaxValue;

		public bool Equals(StatusLooks other)
		{
			// The same object is the common case: a preview's looks are made again only when a setting changed (StatusLooksCache)
			if (ReferenceEquals(this, other))
			{
				return true;
			}

			return (other != null) && (this._looks.Count == other._looks.Count)
				&& this._looks.All(pair => other._looks.TryGetValue(pair.Key, out var look) && look.Equals(pair.Value));
		}

		public override bool Equals(object obj)
		{
			return this.Equals(obj as StatusLooks);
		}

		public override int GetHashCode()
		{
			return this._looks.Count;
		}
	}
}
