using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Configuration
{
	// Moves what a profile keeps under one client name to another name: the settings saved under a window's title go to
	// the entry that names that window from now on ("New entry from window…", and renaming an entry, in the Other
	// programs tab). Nothing is overwritten: where the new name has a value of its own, both stay as they are, so no
	// setting is lost (a hidden preview excepted, see MoveHidden). A name an EVE client has ("EVE", "EVE - …") is never
	// moved from or to, whoever asks: those settings are a character's. No WinForms, so unit tests can cover it
	// (tests/unit/WindowIdentity.Tests); the profile's own dictionaries are handed in by
	// ThumbnailConfiguration.MoveClientSettings.
	public static class ClientKeyMove
	{
		// One setting per client (hotkey, hidden preview, preview place, colours, alias, ...). true if moved
		public static bool Move<T>(IDictionary<string, T> map, string from, string to)
		{
			if ((map == null) || !ClientKeyMove.IsMove(from, to) || !map.TryGetValue(from, out T value) || map.ContainsKey(to))
			{
				return false;
			}

			map.Remove(from);
			map[to] = value;
			return true;
		}

		// The hidden previews (DisableThumbnail): as Move, except that hidden wins over a leftover "not hidden" (an untick
		// leaves false behind) under the new name, so a hidden window never comes back through a move
		public static bool MoveHidden(IDictionary<string, bool> map, string from, string to)
		{
			if ((map == null) || !ClientKeyMove.IsMove(from, to) || !map.TryGetValue(from, out bool hidden))
			{
				return false;
			}

			if (map.TryGetValue(to, out bool existing) && (existing || !hidden))
			{
				return false;
			}

			map.Remove(from);
			map[to] = hidden;
			return true;
		}

		// The preview places per client in front (PerClientLayout): the layout saved while that client was in front (the
		// outer key), and its place in every client's layout (the inner keys). A layout of its own under the new name
		// keeps its places; the old one's other places are added to it
		public static bool MoveNested<T>(IDictionary<string, Dictionary<string, T>> map, string from, string to)
		{
			if ((map == null) || !ClientKeyMove.IsMove(from, to))
			{
				return false;
			}

			bool moved = false;
			if (map.TryGetValue(from, out Dictionary<string, T> fromLayout) && (fromLayout != null))
			{
				if (!map.TryGetValue(to, out Dictionary<string, T> toLayout) || (toLayout == null))
				{
					map.Remove(from);
					map[to] = fromLayout;
					moved = true;
				}
				else
				{
					foreach (string inner in fromLayout.Keys.ToList())
					{
						if (!toLayout.ContainsKey(inner))
						{
							toLayout[inner] = fromLayout[inner];
							fromLayout.Remove(inner);
							moved = true;
						}
					}

					if (fromLayout.Count == 0)
					{
						map.Remove(from);
					}
				}
			}

			foreach (Dictionary<string, T> layout in map.Values)
			{
				moved |= ClientKeyMove.Move(layout, from, to);
			}

			return moved;
		}

		// A cycle group's member: the new name takes the old one's place in the group's order (the same number)
		public static bool MoveMember(IDictionary<string, int> clientsOrder, string from, string to)
		{
			return ClientKeyMove.Move(clientsOrder, from, to);
		}

		// A list of clients (PriorityClients, PriorityBoostAlwaysCpu): the new name takes the old one's place
		public static bool MoveListItem(IList<string> list, string from, string to)
		{
			if ((list == null) || !ClientKeyMove.IsMove(from, to))
			{
				return false;
			}

			int index = list.IndexOf(from);
			if ((index < 0) || list.Contains(to))
			{
				return false;
			}

			list[index] = to;
			return true;
		}

		private static bool IsMove(string from, string to)
		{
			return !string.IsNullOrEmpty(from) && !string.IsNullOrEmpty(to) && !string.Equals(from, to, StringComparison.Ordinal)
				&& !EveOPreview.Services.WindowIdentity.LooksLikeEve(from) && !EveOPreview.Services.WindowIdentity.LooksLikeEve(to);
		}
	}
}
