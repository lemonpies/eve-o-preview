using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View
{
	// The order of the status effects' bleeds: one bleed shows at a time, and of the effects on a client the one highest in this order is
	// it. The player sorts it on the Overlay page; the profile holds it as the effects' kind names (GameLogStatusEffectOrder), first the
	// most important. This half is the rule on the names alone, with no Forms and no game log type, so EveoLogic.Tests compiles it as it
	// is; BleedOrder.Kinds.cs gives it as the kinds the overlay and the page work with
	public static partial class BleedOrder
	{
		// The order: Warp scram > Warp disrupt > Failed warp > Under fire > Neuts > Nosferatu, and the Decloak effect, which their list does
		// not name, last. The seven names are those of the kinds with a bleed (BleedLooks.Kinds)
		public static readonly IReadOnlyList<string> DefaultNames = Array.AsReadOnly(new[]
		{
			"WarpScramble", "WarpDisruption", "DidntWarp", "UnderFire", "NeutralizerOnYou", "NosferatuOnYou", "DecloakEffect"
		});

		// The order a profile's list stands for, always all seven names once: unset (null) is the default order; a name that is no bleed
		// kind is dropped, a repeat keeps its first place, and a kind the list leaves out comes after the others, in the default order.
		// Names compare trimmed and in any case (a hand-edited file), and come back as DefaultNames spells them
		public static IReadOnlyList<string> Read(IEnumerable<string> names)
		{
			List<string> order = new List<string>(BleedOrder.DefaultNames.Count);
			if (names != null)
			{
				foreach (string name in names)
				{
					string known = BleedOrder.KnownName(name);
					if ((known != null) && !order.Contains(known))
					{
						order.Add(known);
					}
				}
			}

			foreach (string name in BleedOrder.DefaultNames)
			{
				if (!order.Contains(name))
				{
					order.Add(name);
				}
			}

			return order.AsReadOnly();
		}

		// What the profile keeps of an order: null when it reads as the default order, so the key is left out again; else all seven names
		public static List<string> SettingOf(IEnumerable<string> names)
		{
			IReadOnlyList<string> order = BleedOrder.Read(names);
			return order.SequenceEqual(BleedOrder.DefaultNames) ? null : order.ToList();
		}

		// The order with one name swapped with its neighbour above (step -1) or below (step +1); the order as it is when there is none there
		public static IReadOnlyList<string> Moved(IEnumerable<string> names, string name, int step)
		{
			List<string> order = BleedOrder.Read(names).ToList();
			string known = BleedOrder.KnownName(name);
			int from = order.IndexOf(known);
			int to = from + Math.Sign(step);
			if ((from < 0) || (step == 0) || (to < 0) || (to >= order.Count))
			{
				return order.AsReadOnly();
			}

			order[from] = order[to];
			order[to] = known;
			return order.AsReadOnly();
		}

		// The name as DefaultNames spells it, or null for one that is no bleed kind
		private static string KnownName(string name)
		{
			if (name == null)
			{
				return null;
			}

			string trimmed = name.Trim();
			return BleedOrder.DefaultNames.FirstOrDefault(known => string.Equals(known, trimmed, StringComparison.OrdinalIgnoreCase));
		}
	}
}
