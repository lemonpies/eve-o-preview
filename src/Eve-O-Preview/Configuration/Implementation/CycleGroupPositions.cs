using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Configuration
{
	// A cycle group's positions as typed (GUI opportunities G3). ClientsOrder maps a member's title to its position, and a
	// profile stores the numbers as they are: a member at 26 with nobody at 1 to 25 stays at 26 after a save and a load. The
	// cycle keys go by the positions' order (CycleGroupResume.InKeyOrder sorts by them), so a gap is skipped there with
	// nothing else to do, and a group without gaps cycles as it always did.
	// - A typed position another member holds goes to the new one; that member leaves the group (the design rule).
	// - Removing a member (0, an untick, "Remove from group", forgetting a character) leaves the others' positions as they are.
	// - The group editor's up and down buttons give the members the group's positions in the new order, so the gaps stay.
	// - A group with a position below 1 (a hand edit, or a profile from another program) shows each member's place among the
	//   others, as every group did before; the first edit of a position in it numbers it that way (Normalize).
	public static class CycleGroupPositions
	{
		// The highest position a cell takes: a larger number is refused, as a negative one is
		public const int MaxPosition = 999;

		// The number the Characters page shows for a member: its position. In a group with a position below 1, its place
		// among the others instead (1 for the lowest; equal positions the same place). 0: not a member
		public static int Shown(IDictionary<string, int> order, string title)
		{
			if ((order == null) || (title == null) || !order.TryGetValue(title, out int position))
			{
				return 0;
			}

			return CycleGroupPositions.HasPositionBelowOne(order) ? CycleGroupPositions.PlaceOf(order, position) : position;
		}

		// A group with a position below 1 gets the places Shown gives, in place (the cycle keys hold the dictionary). The order
		// of the members is the same afterwards: equal positions stay equal, and changing a value keeps the dictionary's order
		public static bool Normalize(IDictionary<string, int> order)
		{
			if ((order == null) || !CycleGroupPositions.HasPositionBelowOne(order))
			{
				return false;
			}

			Dictionary<string, int> places = order.ToDictionary(pair => pair.Key, pair => CycleGroupPositions.PlaceOf(order, pair.Value));
			foreach (KeyValuePair<string, int> place in places)
			{
				order[place.Key] = place.Value;
			}

			return true;
		}

		// The position for a new member that was not typed: the highest + 1, as a new member always went last. From the
		// highest at MaxPosition or more on, the lowest free position from 1 (never above MaxPosition). 0: 1 to MaxPosition
		// are all taken, so there is no place for another member
		public static int NextFree(IDictionary<string, int> order)
		{
			if ((order == null) || (order.Count == 0))
			{
				return 1;
			}

			int highest = order.Values.Max();
			if (highest < CycleGroupPositions.MaxPosition)
			{
				return highest + 1;
			}

			HashSet<int> taken = new HashSet<int>(order.Values);
			for (int position = 1; position <= CycleGroupPositions.MaxPosition; position++)
			{
				if (!taken.Contains(position))
				{
					return position;
				}
			}

			return 0;
		}

		// A typed position (1 to MaxPosition) for the member or a new one. A member that holds it now leaves the group. false:
		// nothing changed (the member is there already, or the position is out of range)
		public static bool Place(IDictionary<string, int> order, string title, int position)
		{
			if ((order == null) || string.IsNullOrEmpty(title) || (position < 1) || (position > CycleGroupPositions.MaxPosition))
			{
				return false;
			}

			bool changed = CycleGroupPositions.Normalize(order);
			if (order.TryGetValue(title, out int current) && (current == position)
				&& !order.Any(pair => (pair.Value == position) && (pair.Key != title)))
			{
				return changed;
			}

			foreach (string holder in order.Where(pair => (pair.Value == position) && (pair.Key != title)).Select(pair => pair.Key).ToList())
			{
				order.Remove(holder);
			}

			order[title] = position;
			return true;
		}

		// The group editor's new order of the members (all of them, first to last): they take the group's positions in that
		// order, lowest first, so the gaps stay. With a position used twice, the members are numbered 1 to n in the list's
		// order, as the editor always did. Titles not in the group are left out. false: nothing changed
		public static bool Reorder(IDictionary<string, int> order, IReadOnlyList<string> members)
		{
			if ((order == null) || (members == null))
			{
				return false;
			}

			bool changed = CycleGroupPositions.Normalize(order);
			List<int> positions = members.Where(order.ContainsKey).Select(member => order[member]).OrderBy(position => position).ToList();
			bool distinct = positions.Distinct().Count() == positions.Count;
			int next = 0;
			for (int i = 0; i < members.Count; i++)
			{
				string member = members[i];
				if (!order.ContainsKey(member))
				{
					continue;
				}

				int position = distinct ? positions[next++] : i + 1;
				if (order[member] != position)
				{
					order[member] = position;
					changed = true;
				}
			}

			return changed;
		}

		private static bool HasPositionBelowOne(IDictionary<string, int> order)
		{
			return order.Values.Any(value => value < 1);
		}

		private static int PlaceOf(IDictionary<string, int> order, int position)
		{
			return order.Values.Count(value => value < position) + 1;
		}
	}
}
