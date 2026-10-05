using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// A client as the cycle keys see it (see CycleKeyTarget): its window, its title now, and whether its thumbnail's toggle
	// leaves it out of the cycle. Item: what the caller gets back when a key goes to it.
	public readonly struct CycleClient<T>
	{
		// nameless, seen: only for the rules that follow the window's identity (see CycleIdentity); title is then the key
		// the window goes by
		public CycleClient(IntPtr handle, string title, bool excluded, T item, bool nameless = false, long seen = 0)
		{
			this.Handle = handle;
			this.Title = title;
			this.Excluded = excluded;
			this.Item = item;
			this.Nameless = nameless;
			this.Seen = seen;
		}

		// An EVE client that shows the login screen now, whatever character it goes by (a log-off)
		public bool Nameless { get; }
		// When EVE-O first saw the window (1, 2, 3 ...): the launch order
		public long Seen { get; }

		public IntPtr Handle { get; }
		public string Title { get; }
		public bool Excluded { get; }
		public T Item { get; }
	}

	// The cycle rules for "Clients keep their character after logging off" (client-identity design 3.5), on: a window is
	// found by the key it goes by (its character, also while it shows the login screen), and the "EVE" entry stands for
	// every window that shows the login screen now and isn't claimed by a named entry of the group. null (setting off):
	// the rules as they were, by title.
	public sealed class CycleIdentity
	{
		// The cycle groups' client orders, the one whose keys were used last first; the groups never used after them, in
		// the profile's order. They give the login order (see CycleKeyTarget.LoginOrder)
		public CycleIdentity(IReadOnlyList<Dictionary<string, int>> referenceOrders)
		{
			this.ReferenceOrders = referenceOrders ?? new List<Dictionary<string, int>>();
		}

		public IReadOnlyList<Dictionary<string, int>> ReferenceOrders { get; }
	}

	// Which client a cycle key goes to, from the clients EVE-O has and the client in front, without any windows or WinForms.
	// ThumbnailManager.FindNextClient hands over its clients and the group's settings; the cycle key and PredictNextClients
	// both go through it, so a prediction always matches the switch. CycleGroupResume walks the entries; this works out
	// the entries, the windows each stands for and the places:
	// - a group entry stands for the client with that title (with CycleIdentity: the client whose key it is; see there for
	//   "EVE" and for an empty order). The nameless entry "EVE", and a program's name that stands
	//   for its windows without an entry (isShared), stand for every window with that title, by window handle. Clients
	//   left out of the cycle (their thumbnail's toggle) are skipped.
	// - an empty order stands for every client, in the order EVE-O found them (one entry per title).
	// - a client that logged off while in front keeps its character's title in EVE-O's memory (active), while its window
	//   is titled "EVE" now: the key goes on from the window's "EVE" entry when the group has one, else after the character.
	// - with the group's KeepPlace on (keepPlace) and the client in front not a member: on after the member last in front
	//   of the group (remembered), while that one is still there (see CycleGroupResume).
	public static class CycleKeyTarget
	{
		// Where the key with this order and direction goes from the client in front (active: the window and the title EVE-O
		// remembers for it). clients: every client EVE-O has, in the order it found them. null = nothing to switch to.
		public static (T Client, bool FromStart)? Find<T>(Dictionary<string, int> cycleOrder, bool isForwards, (IntPtr Handle, string Title) active,
			IReadOnlyList<CycleClient<T>> clients, Func<string, bool> isShared, bool keepPlace, (IntPtr Handle, string Title)? remembered,
			CycleIdentity identity = null)
		{
			if (cycleOrder == null)
			{
				return null;
			}

			bool byIdentity = identity != null;
			Func<string, (IntPtr Handle, string Title), bool> matches = CycleKeyTarget.Matches;
			Func<string, bool> exists = entry => clients.Any(x => x.Title == entry);
			Dictionary<string, int> order = cycleOrder;
			List<string> entries;
			List<List<CycleClient<T>>> windows;
			if (byIdentity && (order.Count == 0))
			{
				// Every client, each at its own place, in the order EVE-O first saw them
				order = new Dictionary<string, int>();
				int slot = 0;
				foreach (CycleClient<T> x in clients.OrderBy(x => x.Seen))
				{
					order.Add(CycleKeyTarget.Token(x.Handle), slot++);
				}

				entries = CycleGroupResume.InKeyOrder(order, isForwards);
				windows = entries.Select(entry => clients.Where(x => (CycleKeyTarget.Token(x.Handle) == entry) && !x.Excluded).ToList()).ToList();
				matches = (entry, client) => entry == CycleKeyTarget.Token(client.Handle);
				exists = entry => clients.Any(x => CycleKeyTarget.Token(x.Handle) == entry);
				isShared = entry => false;
			}
			else
			{
				if (order.Count == 0)
				{
					order = new Dictionary<string, int>();
					int index = 0;
					foreach (CycleClient<T> x in clients)
					{
						if (!order.ContainsKey(x.Title))
						{
							order.Add(x.Title, index++);
						}
					}
				}

				entries = CycleGroupResume.InKeyOrder(order, isForwards);
				if (byIdentity)
				{
					windows = entries.Select(entry => CycleKeyTarget.EntryWindowsByIdentity(entry, isForwards, order, clients, isShared, identity)).ToList();
					matches = (entry, client) => CycleKeyTarget.MatchesByIdentity(entry, client, order, clients);
				}
				else
				{
					windows = entries.Select(entry => CycleKeyTarget.EntryWindows(entry, isForwards, clients, isShared)).ToList();
				}
			}

			CyclePlace? front = CycleKeyTarget.PlaceInCycle(entries, windows, active, false, clients, isShared, matches, exists, byIdentity);

			// When a client logs off while in front, ThumbnailManager.UpdateThumbnailsList preserves its character title in
			// _activeClient so priority and layout stay put. If this group contains an entry for the window's current title
			// (e.g. "EVE"), calculate its place in this group. Without this, the group would calculate from the old character
			// entry and could pick the login screen right after it, which is the window already in front, doing nothing press
			// after press. If the group has no place for the current title, leave active and front as they are so cycling
			// continues after the logged-off character.
			int current = CycleKeyTarget.IndexOf(clients, active.Handle);
			if ((current >= 0) && (clients[current].Title != active.Title))
			{
				var currentClient = (active.Handle, clients[current].Title);
				CyclePlace? currentPlace = CycleKeyTarget.PlaceInCycle(entries, windows, currentClient, false, clients, isShared, matches, exists, byIdentity);
				(active, front) = CycleGroupResume.ResolveActivePlace(active, front, currentClient, currentPlace);
			}

			// KeepPlace: from the member last in front of this group when the client in front is not one of its members.
			// Judged by the client the key goes on from above, so a member that logged off while in front is still the member
			// in front, as with KeepPlace off. (A log-in or rename on the window in front needs nothing here: _activeClient
			// follows those, see UpdateThumbnailsList.) Taking the window's title now instead ("EVE") made such a member count
			// as not a member, in a group without the "EVE" entry: the key resumed from the remembered member, which is that
			// same character, gone by that title, so it started again from the first member.
			bool frontIsMember = true;
			CyclePlace? place = null;
			if (keepPlace)
			{
				frontIsMember = CycleKeyTarget.IsMember(cycleOrder, active, handle => CycleKeyTarget.IndexOf(clients, handle) >= 0,
					byIdentity ? (Func<IntPtr, bool>)(handle => CycleKeyTarget.IsNameless(clients, handle, active.Title)) : null);
				if (!frontIsMember && remembered.HasValue)
				{
					place = CycleKeyTarget.PlaceInCycle(entries, windows, remembered.Value, true, clients, isShared, matches, exists, byIdentity);
				}
			}

			var next = CycleGroupResume.Next<CycleClient<T>>(windows, front, frontIsMember, place, keepPlace);
			return next.HasValue ? (next.Value.Window.Item, next.Value.FromStart) : ((T, bool)?)null;
		}

		// Is the window a member of the key's group: its title is one of the group's entries; an empty order stands for
		// every client EVE-O has (isClient, by window handle). No order: none. isNameless (CycleIdentity on): whether the
		// window shows the login screen now; the "EVE" entry then stands for it unless a named entry claims its key
		public static bool IsMember(Dictionary<string, int> order, (IntPtr Handle, string Title) client, Func<IntPtr, bool> isClient, Func<IntPtr, bool> isNameless = null)
		{
			if (order == null)
			{
				return false;
			}

			if (order.Count == 0)
			{
				return isClient(client.Handle);
			}

			if (isNameless == null)
			{
				return order.Keys.Any(entry => CycleKeyTarget.Matches(entry, client));
			}

			return order.Keys.Any(entry => (entry != CycleKeyTarget.LoginEntry)
				? (entry == client.Title)
				: (isNameless(client.Handle) && !CycleKeyTarget.IsClaimed(order, client.Title)));
		}

		// The nameless entry: the login screen's title (WindowIdentity.LoginTitle; not named there, so this file stands alone)
		public const string LoginEntry = "EVE";

		// A named entry of the group has this key: its window isn't the "EVE" entry's, even while it shows the login screen
		private static bool IsClaimed(Dictionary<string, int> order, string key)
		{
			return (key != CycleKeyTarget.LoginEntry) && order.ContainsKey(key);
		}

		// The entry that stands for one window when a group has no order (every client)
		private static string Token(IntPtr handle)
		{
			return "#" + handle.ToInt64();
		}

		// Does the window show the login screen now (the client with that handle; one EVE-O doesn't know: by its key)
		private static bool IsNameless<T>(IReadOnlyList<CycleClient<T>> clients, IntPtr handle, string key)
		{
			int index = CycleKeyTarget.IndexOf(clients, handle);
			return (index >= 0) ? clients[index].Nameless : (key == CycleKeyTarget.LoginEntry);
		}

		// The windows a cycle-group entry stands for with CycleIdentity on, in cycle order:
		// - a named entry: the window whose key it is (of two, the first seen), unless left out of the cycle
		// - "EVE": every window that shows the login screen now and no named entry of the group claims, in the login order
		// - another shared entry (a program's name): as without CycleIdentity
		private static List<CycleClient<T>> EntryWindowsByIdentity<T>(string entry, bool isForwards, Dictionary<string, int> order, IReadOnlyList<CycleClient<T>> clients,
			Func<string, bool> isShared, CycleIdentity identity)
		{
			if (entry == CycleKeyTarget.LoginEntry)
			{
				List<CycleClient<T>> login = CycleKeyTarget.LoginOrder(
					clients.Where(x => x.Nameless && !x.Excluded && !CycleKeyTarget.IsClaimed(order, x.Title)).ToList(), identity);
				if (!isForwards)
				{
					login.Reverse();
				}

				return login;
			}

			if (isShared(entry))
			{
				return CycleKeyTarget.EntryWindows(entry, isForwards, clients, isShared);
			}

			CycleClient<T>? first = null;
			foreach (CycleClient<T> client in clients)
			{
				if ((client.Title == entry) && !client.Excluded && (!first.HasValue || (client.Seen < first.Value.Seen)))
				{
					first = client;
				}
			}

			return first.HasValue ? new List<CycleClient<T>> { first.Value } : new List<CycleClient<T>>();
		}

		// Does a cycle-group entry stand for this window with CycleIdentity on (see EntryWindowsByIdentity)
		private static bool MatchesByIdentity<T>(string entry, (IntPtr Handle, string Title) client, Dictionary<string, int> order, IReadOnlyList<CycleClient<T>> clients)
		{
			if (entry != CycleKeyTarget.LoginEntry)
			{
				return entry == client.Title;
			}

			return CycleKeyTarget.IsNameless(clients, client.Handle, client.Title) && !CycleKeyTarget.IsClaimed(order, client.Title);
		}

		// The login order, the order of the "EVE" entry's windows going forward (the design rule, design 3.5): first the
		// windows that go by a character, by that character's place in the cycle groups (the group whose keys were used last
		// first; the character's place in the first group that lists it), then the other windows that go by a character (in
		// no group), then the windows that never had one, by when they were first seen. Ties by when they were seen.
		public static List<CycleClient<T>> LoginOrder<T>(List<CycleClient<T>> windows, CycleIdentity identity)
		{
			return windows
				.Select(window => (Window: window, Place: CycleKeyTarget.ReferencePlace(window.Title, identity.ReferenceOrders)))
				.Select(x => (x.Window, Class: (x.Window.Title == CycleKeyTarget.LoginEntry) ? 2 : (x.Place.HasValue ? 0 : 1), Place: x.Place ?? (int.MaxValue, int.MaxValue)))
				.OrderBy(x => x.Class)
				.ThenBy(x => x.Place.Group)
				.ThenBy(x => x.Place.Position)
				.ThenBy(x => x.Window.Seen)
				.Select(x => x.Window)
				.ToList();
		}

		// The place of a character in the cycle groups: the first group (in the given order) that lists it, and its position
		// there. null: in none
		public static (int Group, int Position)? ReferencePlace(string key, IReadOnlyList<Dictionary<string, int>> orders)
		{
			if (key == CycleKeyTarget.LoginEntry)
			{
				return null;
			}

			for (int group = 0; group < orders.Count; group++)
			{
				if ((orders[group] != null) && orders[group].TryGetValue(key, out int position))
				{
					return (group, position);
				}
			}

			return null;
		}

		// Where a client is in a cycle key's entries (see CyclePlace): for a named entry, past its window; for a shared entry
		// ("EVE"), past this window among its windows (by window handle; a window of that title unknown to EVE-O: past all of
		// them). null = not among the entries, or a shared window left out of the cycle (the key then starts from the
		// start). mustBeThere (a remembered place): null too when the client's window isn't there any more.
		private static CyclePlace? PlaceInCycle<T>(List<string> entries, List<List<CycleClient<T>>> windows, (IntPtr Handle, string Title) client, bool mustBeThere,
			IReadOnlyList<CycleClient<T>> clients, Func<string, bool> isShared, Func<string, (IntPtr Handle, string Title), bool> matches, Func<string, bool> exists, bool byIdentity)
		{
			for (int index = 0; index < entries.Count; index++)
			{
				string entry = entries[index];
				if (!matches(entry, client))
				{
					continue;
				}
				if (!isShared(entry))
				{
					// A remembered member left out of the cycle (its thumbnail's toggle) is still there: the key goes on after it,
					// as it would with that member in front
					bool there = (windows[index].Count > 0) || exists(entry);
					return (mustBeThere && !there) ? (CyclePlace?)null : new CyclePlace(index, windows[index].Count);
				}

				// cycle through login screens
				int window = windows[index].FindIndex(pc => pc.Handle.Equals(client.Handle));
				if (window >= 0)
				{
					return new CyclePlace(index, window + 1);
				}

				bool known = byIdentity ? (CycleKeyTarget.IndexOf(clients, client.Handle) >= 0) : clients.Any(x => x.Title == entry && x.Handle == client.Handle);
				return (mustBeThere || known) ? (CyclePlace?)null : new CyclePlace(index, windows[index].Count);
			}

			return null;
		}

		// The windows a cycle-group entry stands for, in cycle order: the client with that title; for a shared entry (the
		// nameless "EVE": a login screen, or a character that logged off; a program's name that stands for its windows
		// without an entry) every window with that title, by window handle. Clients excluded from the cycle are left out.
		// Together with Matches the one place that ties group entries to windows, so a remembered identity per window (last
		// character, or its account) can be added here later.
		private static List<CycleClient<T>> EntryWindows<T>(string entry, bool isForwards, IReadOnlyList<CycleClient<T>> clients, Func<string, bool> isShared)
		{
			if (isShared(entry))
			{
				return (isForwards ? clients.OrderBy(x => x.Handle.ToInt64()) : clients.OrderByDescending(x => x.Handle.ToInt64()))
					.Where(x => x.Title == entry && !x.Excluded)
					.ToList();
			}

			foreach (CycleClient<T> client in clients)
			{
				if ((client.Title == entry) && !client.Excluded)
				{
					return new List<CycleClient<T>> { client };
				}
			}

			return new List<CycleClient<T>>();
		}

		// Does a cycle-group entry stand for this window (by title today; see EntryWindows)
		private static bool Matches(string entry, (IntPtr Handle, string Title) client)
		{
			return entry == client.Title;
		}

		// The client with this window, -1 = none
		private static int IndexOf<T>(IReadOnlyList<CycleClient<T>> clients, IntPtr handle)
		{
			for (int index = 0; index < clients.Count; index++)
			{
				if (clients[index].Handle == handle)
				{
					return index;
				}
			}

			return -1;
		}
	}
}
