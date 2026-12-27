using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// A key the player could press next, with what ranks it (see KeyRanking). Item: what the caller gets back for it.
	public readonly struct KeyCandidate<T>
	{
		public KeyCandidate(T item, bool inGroupOfFront, long lastUse, bool isClientHotkey, bool isForwards, int index)
		{
			this.Item = item;
			this.InGroupOfFront = inGroupOfFront;
			this.LastUse = lastUse;
			this.IsClientHotkey = isClientHotkey;
			this.IsForwards = isForwards;
			this.Index = index;
		}

		public T Item { get; }

		// A cycle key of a group the client in front is in
		public bool InGroupOfFront { get; }

		// When the key was last used: a count of key uses, so higher is more recent. 0 = never
		public long LastUse { get; }

		// A client's own hotkey (picking the client by its thumbnail counts as a use of it), not a cycle key
		public bool IsClientHotkey { get; }

		public bool IsForwards { get; }

		// Profile order: the cycle keys in the order they were registered, then the clients' own hotkeys
		public int Index { get; }
	}

	// Which key the player is most likely to press next, without any windows or WinForms. ThumbnailManager.PredictNextClients
	// hands over the keys in use and the client each would switch to; the stack order, the prewarm and the priority boost
	// prepare those clients in this order, the most likely first (the stack order puts the client to go back to before them
	// while the player goes back and forth between two clients, see ThumbnailManager.PutReturnFirst):
	// 1. the cycle keys of the groups the client in front is in: the most recently used first, then forward before
	//    backward, then profile order
	// 2. every other key, the most recently used first: the other groups' cycle keys and the clients' own hotkeys (such as
	//    each fleet's FC) once used. Cycle keys never used: forward before backward, then profile order
	// At the same last use a cycle key goes before a client's own hotkey.
	public static class KeyRanking
	{
		// The keys, the most likely first
		public static List<T> Rank<T>(IEnumerable<KeyCandidate<T>> candidates)
		{
			return candidates
				.OrderBy(x => x.InGroupOfFront ? 0 : 1)
				.ThenByDescending(x => x.LastUse)
				.ThenBy(x => x.IsClientHotkey ? 1 : 0)
				.ThenBy(x => x.IsForwards ? 0 : 1)
				.ThenBy(x => x.Index)
				.Select(x => x.Item)
				.ToList();
		}

		// The clients' own hotkeys that take part, from the ones used so far: the most recently used first (the same last
		// use: profile order), no more than max (as many as a stack can prepare), so a player with a key on every client
		// doesn't get unused ones prepared, or every client checked
		public static List<(T Item, long LastUse, int Index)> RecentPicks<T>(IEnumerable<(T Item, long LastUse, int Index)> picks, int max)
		{
			return picks
				.OrderByDescending(x => x.LastUse)
				.ThenBy(x => x.Index)
				.Take(max)
				.ToList();
		}
	}
}
