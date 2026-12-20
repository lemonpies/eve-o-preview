using System;
using System.Collections.Generic;
using EveOPreview.Configuration;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// A preview's status looks (StatusLooks), made again only when a setting they come from changed: the priority order, the two Strength sliders, each status's Symbol and
	// Bleed boxes and colours, and the character's own refused bleeds. Each hand-over of the game log's markers and each refresh with markers shown
	// (ThumbnailView.KeepMarkerStyle) asks for the looks; it gets the same object while nothing changed, so the overlay's style compare is a reference compare. Nothing
	// tells a preview of a change of those settings, so each ask reads them all again and compares them with what the looks were made: an edit shows at the next ask, as
	// before
	internal sealed class StatusLooksCache
	{
		private readonly List<string> _order = new List<string>();
		private bool _orderNull;
		private List<long> _values = new List<long>();
		private List<long> _next = new List<long>();
		private List<GameLogMarkerKind> _refused = new List<GameLogMarkerKind>();
		private List<GameLogMarkerKind> _nextRefused = new List<GameLogMarkerKind>();
		private StatusLooks _profileLooks;
		private StatusLooks _looks;

		// The looks of the profile's settings, less the bleeds refused says the character refuses
		public StatusLooks For(IThumbnailConfiguration configuration, Func<GameLogMarkerKind, bool> refused)
		{
			if (!this.SameSettings(configuration) || (this._profileLooks == null))
			{
				this._profileLooks = StatusLooks.Of(configuration);
				this._looks = null;
			}

			this._nextRefused.Clear();
			this._profileLooks.AddRefusedBleeds(refused, this._nextRefused);
			if ((this._looks == null) || !StatusLooksCache.SameKinds(this._refused, this._nextRefused))
			{
				(this._refused, this._nextRefused) = (this._nextRefused, this._refused);
				this._looks = this._profileLooks.WithoutBleeds(refused);
			}

			return this._looks;
		}

		// Reads every setting StatusLooks.Of reads; true when none changed since the last ask. What it read is kept for the next
		private bool SameSettings(IThumbnailConfiguration configuration)
		{
			this._next.Clear();
			this._next.Add(BitConverter.DoubleToInt64Bits(configuration.GameLogBleedReach));
			this._next.Add(BitConverter.DoubleToInt64Bits(configuration.GameLogBleedStrength));
			foreach (StatusMarkerRow row in StatusMarkerRows.All)
			{
				this._next.Add((row.SymbolOf(configuration) ? 1 : 0) | (row.BleedOf(configuration) ? 2 : 0));
				this._next.Add(row.SymbolColorOf(configuration).ToArgb());
				this._next.Add(row.BleedColorShown(configuration).ToArgb());
			}

			bool same = StatusLooksCache.SameValues(this._values, this._next) && this.SameOrder(configuration.GameLogStatusOrder);
			if (!same)
			{
				(this._values, this._next) = (this._next, this._values);
				this._orderNull = configuration.GameLogStatusOrder == null;
				this._order.Clear();
				if (!this._orderNull)
				{
					this._order.AddRange(configuration.GameLogStatusOrder);
				}
			}

			return same;
		}

		// The order is a list the profile may change in place, so it is compared name by name with a copy
		private bool SameOrder(List<string> order)
		{
			if ((order == null) || this._orderNull)
			{
				return (order == null) && this._orderNull;
			}

			if (order.Count != this._order.Count)
			{
				return false;
			}

			for (int i = 0; i < order.Count; i++)
			{
				if (!string.Equals(order[i], this._order[i], StringComparison.Ordinal))
				{
					return false;
				}
			}

			return true;
		}

		private static bool SameValues(List<long> known, List<long> next)
		{
			if (known.Count != next.Count)
			{
				return false;
			}

			for (int i = 0; i < known.Count; i++)
			{
				if (known[i] != next[i])
				{
					return false;
				}
			}

			return true;
		}

		private static bool SameKinds(List<GameLogMarkerKind> known, List<GameLogMarkerKind> next)
		{
			if (known.Count != next.Count)
			{
				return false;
			}

			for (int i = 0; i < known.Count; i++)
			{
				if (known[i] != next[i])
				{
					return false;
				}
			}

			return true;
		}
	}
}
