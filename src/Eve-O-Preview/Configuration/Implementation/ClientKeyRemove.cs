using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Configuration
{
	// Takes one client name out of what a profile keeps per client: Forget on the Characters page (settings GUI plan 4.1).
	// Each helper says how many places of its setting hold the name and, with apply, takes it out; without apply it only
	// counts, for the confirmation that says what goes. Names are compared exactly, as the profile's dictionaries compare
	// them, except a login-screen name (RemoveName). No WinForms, so unit tests can cover it (tests/unit/WindowIdentity.Tests);
	// the profile's own dictionaries and lists are handed in by ThumbnailConfiguration.GetAllClientSettings.
	public static class ClientKeyRemove
	{
		// One setting per client (hotkey, hidden preview, preview place, colours, label, cycle exclusion, ...): 1 if it has one
		public static int Remove<T>(IDictionary<string, T> map, string client, bool apply)
		{
			if ((map == null) || string.IsNullOrEmpty(client) || !map.ContainsKey(client))
			{
				return 0;
			}

			if (apply)
			{
				map.Remove(client);
			}

			return 1;
		}

		// The preview places per client in front (PerClientLayout): the layout saved while the client was in front (the outer
		// key, 1), and its place in every other client's layout (the inner keys, 1 each). Another client's layout that the
		// removal leaves empty goes too: an empty layout is no setting (a preview's place falls back to the flat layout, as
		// with none, ThumbnailConfiguration.GetThumbnailLocation, and SetThumbnailLocation makes one again when needed), and
		// left behind it would count as that client's setting
		public static int RemoveNested<T>(IDictionary<string, Dictionary<string, T>> map, string client, bool apply)
		{
			return ClientKeyRemove.RemovePlaces(map, client, apply) + ClientKeyRemove.Remove(map, client, apply);
		}

		// The inner half of RemoveNested: the client's places in the other layouts go, its own layout stays
		public static int RemovePlaces<T>(IDictionary<string, Dictionary<string, T>> map, string client, bool apply)
		{
			if ((map == null) || string.IsNullOrEmpty(client))
			{
				return 0;
			}

			int count = 0;
			List<string> emptied = new List<string>();
			foreach (KeyValuePair<string, Dictionary<string, T>> layout in map)
			{
				if (!string.Equals(layout.Key, client, StringComparison.Ordinal))
				{
					int removed = ClientKeyRemove.Remove(layout.Value, client, apply);
					count += removed;
					if (apply && (removed > 0) && (layout.Value.Count == 0))
					{
						emptied.Add(layout.Key);
					}
				}
			}

			foreach (string key in emptied)
			{
				map.Remove(key);
			}

			return count;
		}

		// An import's preview places of one client: its place in each of the other's layouts is written, and its own layout
		// replaces the one there only when the other has one
		public static void TakeNested<T>(IDictionary<string, Dictionary<string, T>> from, IDictionary<string, Dictionary<string, T>> to, string client)
		{
			if ((from == null) || (to == null) || string.IsNullOrEmpty(client))
			{
				return;
			}

			foreach (KeyValuePair<string, Dictionary<string, T>> layout in from)
			{
				if ((layout.Value != null) && layout.Value.TryGetValue(client, out T place))
				{
					if (!to.TryGetValue(layout.Key, out Dictionary<string, T> places) || (places == null))
					{
						places = new Dictionary<string, T>();
						to[layout.Key] = places;
					}

					places[client] = place;
				}
			}

			if (from.TryGetValue(client, out Dictionary<string, T> own) && (own != null) && (own.Count > 0))
			{
				to[client] = new Dictionary<string, T>(own);
			}
		}

		// A list of clients (PriorityClients): every time it is listed
		public static int RemoveListItem(IList<string> list, string client, bool apply)
		{
			if ((list == null) || string.IsNullOrEmpty(client))
			{
				return 0;
			}

			int count = 0;
			for (int i = list.Count - 1; i >= 0; i--)
			{
				if (string.Equals(list[i], client, StringComparison.Ordinal))
				{
					count++;
					if (apply)
					{
						list.RemoveAt(i);
					}
				}
			}

			return count;
		}

		// A cycle group's member: the other members keep their positions as typed, gaps and all (CycleGroupPositions; they were
		// numbered 1 to n again before). The dictionary is changed in place: the cycle keys hold it
		public static int RemoveMember(IDictionary<string, int> clientsOrder, string client, bool apply)
		{
			if (ClientKeyRemove.Remove(clientsOrder, client, false) == 0)
			{
				return 0;
			}

			if (apply)
			{
				clientsOrder.Remove(client);
			}

			return 1;
		}

		// The login-screen preset (LoginScreenCharacters): character names, compared in any case, as
		// MainFormPresenter.ListedFor compares them, and trimmed, so a hand-edited name with spaces around it is found too.
		// Every listed spelling
		public static int RemoveName(IList<string> names, string name, bool apply)
		{
			if ((names == null) || string.IsNullOrWhiteSpace(name))
			{
				return 0;
			}

			int count = 0;
			for (int i = names.Count - 1; i >= 0; i--)
			{
				if (string.Equals(names[i]?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
				{
					count++;
					if (apply)
					{
						names.RemoveAt(i);
					}
				}
			}

			return count;
		}
	}

	// What Forget took out of a profile, or would take (ThumbnailConfiguration.CountClientSettings): per setting, how many
	// places held the client. The confirmation's counts ("Hotkey, label, 2 cycle groups, a saved preview place")
	public sealed class ClientRemoval
	{
		public ClientRemoval(string client, bool refused, IReadOnlyList<KeyValuePair<string, int>> removed)
		{
			this.Client = client;
			this.Refused = refused;
			this.Removed = removed ?? new List<KeyValuePair<string, int>>();
		}

		public string Client { get; }

		// Nothing was taken out: the client is open, and its settings would be written again as it is used (a dragged preview
		// saves its place, a layout-tracking client its window place)
		public bool Refused { get; }

		// The settings that held the client, by the table's name and in its order, with the number of places: 1 for a value of
		// its own or a listing, the groups for CycleGroups, the layout and the places for PerClientLayout, the listed
		// spellings for LoginScreenCharacters
		public IReadOnlyList<KeyValuePair<string, int>> Removed { get; }

		public bool Any => this.Removed.Count > 0;
	}
}
