using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// A client as the cycle keys see it (see CycleKeyTarget): its window, its title now, and whether its thumbnail's toggle
	// leaves it out of the cycle. Item: what the caller gets back when a key goes to it.
	public readonly struct CycleClient<T>
	{
		public CycleClient(IntPtr handle, string title, bool excluded, T item)
		{
			this.Handle = handle;
			this.Title = title;
			this.Excluded = excluded;
			this.Item = item;
		}

		public IntPtr Handle { get; }
		public string Title { get; }
		public bool Excluded { get; }
		public T Item { get; }
	}

	// Which client a cycle key goes to, from the clients EVE-O has and the client in front, without any windows or WinForms.
	// ThumbnailManager.FindNextClient hands over its clients and the group's settings; the cycle key and PredictNextClients
	// both go through it, so a prediction always matches the switch. CycleGroupResume walks the entries; this works out
	// the entries, the windows each stands for and the places:
	// - a group entry stands for the client with that title. The nameless entry "EVE", and a program's name that stands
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
			IReadOnlyList<CycleClient<T>> clients, Func<string, bool> isShared, bool keepPlace, (IntPtr Handle, string Title)? remembered)
		{
			if (cycleOrder == null)
			{
				return null;
			}

			Dictionary<string, int> order = cycleOrder;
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

			List<string> entries = CycleGroupResume.InKeyOrder(order, isForwards);
			List<List<CycleClient<T>>> windows = entries.Select(entry => CycleKeyTarget.EntryWindows(entry, isForwards, clients, isShared)).ToList();

			CyclePlace? front = CycleKeyTarget.PlaceInCycle(entries, windows, active, false, clients, isShared);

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
				CyclePlace? currentPlace = CycleKeyTarget.PlaceInCycle(entries, windows, currentClient, false, clients, isShared);
				(active, front) = CycleGroupResume.ResolveActivePlace(active, front, currentClient, currentPlace);
			}

			// KeepPlace: from the member last in front of this group when the client in front is not one of its members
			bool frontIsMember = true;
			CyclePlace? place = null;
			if (keepPlace)
			{
				// The title the window in front has now (_activeClient follows a log-in or rename on it, not a log-off, see
				// UpdateThumbnailsList). With the old title kept, a character that logged in on that window (or swapped in
				// place) would count as not a member, so the key would resume onto the window already in front: a key that
				// does nothing, press after press
				current = CycleKeyTarget.IndexOf(clients, active.Handle);
				if ((current >= 0) && (clients[current].Title != active.Title))
				{
					active = (active.Handle, clients[current].Title);
					front = CycleKeyTarget.PlaceInCycle(entries, windows, active, false, clients, isShared);
				}

				frontIsMember = CycleKeyTarget.IsMember(cycleOrder, active, handle => CycleKeyTarget.IndexOf(clients, handle) >= 0);
				if (!frontIsMember && remembered.HasValue)
				{
					place = CycleKeyTarget.PlaceInCycle(entries, windows, remembered.Value, true, clients, isShared);
				}
			}

			var next = CycleGroupResume.Next<CycleClient<T>>(windows, front, frontIsMember, place, keepPlace);
			return next.HasValue ? (next.Value.Window.Item, next.Value.FromStart) : ((T, bool)?)null;
		}

		// Is the window a member of the key's group: its title is one of the group's entries; an empty order stands for
		// every client EVE-O has (isClient, by window handle). No order: none.
		public static bool IsMember(Dictionary<string, int> order, (IntPtr Handle, string Title) client, Func<IntPtr, bool> isClient)
		{
			if (order == null)
			{
				return false;
			}

			return (order.Count == 0) ? isClient(client.Handle) : order.Keys.Any(entry => CycleKeyTarget.Matches(entry, client));
		}

		// Where a client is in a cycle key's entries (see CyclePlace): for a named entry, past its window; for a shared entry
		// ("EVE"), past this window among its windows (by window handle; a window of that title unknown to EVE-O: past all of
		// them). null = not among the entries, or a shared window left out of the cycle (the key then starts from the
		// start). mustBeThere (a remembered place): null too when the client's window isn't there any more.
		private static CyclePlace? PlaceInCycle<T>(List<string> entries, List<List<CycleClient<T>>> windows, (IntPtr Handle, string Title) client, bool mustBeThere,
			IReadOnlyList<CycleClient<T>> clients, Func<string, bool> isShared)
		{
			for (int index = 0; index < entries.Count; index++)
			{
				string entry = entries[index];
				if (!CycleKeyTarget.Matches(entry, client))
				{
					continue;
				}

				if (!isShared(entry))
				{
					// A remembered member left out of the cycle (its thumbnail's toggle) is still there: the key goes on after it,
					// as it would with that member in front
					bool there = (windows[index].Count > 0) || clients.Any(x => x.Title == entry);
					return (mustBeThere && !there) ? (CyclePlace?)null : new CyclePlace(index, windows[index].Count);
				}

				// cycle through login screens
				int window = windows[index].FindIndex(pc => pc.Handle.Equals(client.Handle));
				if (window >= 0)
				{
					return new CyclePlace(index, window + 1);
				}

				bool known = clients.Any(x => x.Title == entry && x.Handle == client.Handle);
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
