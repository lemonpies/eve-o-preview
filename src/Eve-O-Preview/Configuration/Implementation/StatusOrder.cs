using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Configuration
{
	// The one priority order of the 19 statuses of the Status markers tab: it ranks their symbols and their bleeds alike, the most urgent
	// first. The profile holds it as the statuses' names (GameLogStatusOrder). This is the rule on the names alone, with no Forms and no
	// game log type, so EveoLogic.Tests compiles it as it is
	public static class StatusOrder
	{
		// The default order (StatusMarkerRows.All's names): the statuses that stop a warp, the damage, the lost connection, the decloak and the
		// refused gate or dock, then the ECM jam directly above the Neutralizer and the Nosferatu, the ammo, the fleet moves, the invites and the
		// autopilot, the cycle group indicator (a symbol only, the mark of a preview left out of its cycle group), and last the ratting's three
		public static readonly IReadOnlyList<string> DefaultNames = Array.AsReadOnly(new[]
		{
			"WarpScramble", "WarpDisruption", "DidntWarp", "UnderFire", "Disconnected", "Decloak", "Aggression", "EcmJammed", "Neutralizer", "Nosferatu",
			"OutOfAmmo", "FleetWarp", "FleetRegroup", "Invites", "AutopilotArrived", "CycleGroup", "BountyTicks", "RattingIdle", "IskCounter"
		});

		// The order a profile's list stands for, always all 19 names once: unset (null) is the default order; a name that is no status is
		// dropped, a repeat keeps its first place, and a status the list leaves out comes after the others, in the default order. Names compare
		// trimmed and in any case (a hand-edited file), and come back as DefaultNames spells them
		public static IReadOnlyList<string> Read(IEnumerable<string> names)
		{
			List<string> order = new List<string>(StatusOrder.DefaultNames.Count);
			if (names != null)
			{
				foreach (string name in names)
				{
					string known = StatusOrder.KnownName(name);
					if ((known != null) && !order.Contains(known))
					{
						order.Add(known);
					}
				}
			}

			foreach (string name in StatusOrder.DefaultNames)
			{
				if (!order.Contains(name))
				{
					order.Add(name);
				}
			}

			return order.AsReadOnly();
		}

		// What the profile keeps of an order: null when it reads as the default order, so the key is left out again; else all 19 names
		public static List<string> SettingOf(IEnumerable<string> names)
		{
			IReadOnlyList<string> order = StatusOrder.Read(names);
			return order.SequenceEqual(StatusOrder.DefaultNames) ? null : order.ToList();
		}

		// The order with one name moved to another place (a drag, or a step of -1 or +1 by ▲ / ▼ or Alt+Up / Alt+Down); the order as it is
		// for a name that is no status or a place outside the list
		public static IReadOnlyList<string> MovedTo(IEnumerable<string> names, string name, int place)
		{
			List<string> order = StatusOrder.Read(names).ToList();
			string known = StatusOrder.KnownName(name);
			int from = order.IndexOf(known);
			if ((from < 0) || (place < 0) || (place >= order.Count) || (place == from))
			{
				return order.AsReadOnly();
			}

			order.RemoveAt(from);
			order.Insert(place, known);
			return order.AsReadOnly();
		}

		// The name as DefaultNames spells it, or null for one that is no status
		private static string KnownName(string name)
		{
			if (name == null)
			{
				return null;
			}

			string trimmed = name.Trim();
			return StatusOrder.DefaultNames.FirstOrDefault(known => string.Equals(known, trimmed, StringComparison.OrdinalIgnoreCase));
		}
	}
}
