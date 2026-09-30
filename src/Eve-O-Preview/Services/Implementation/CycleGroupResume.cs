using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// A place in a cycle group's order, as a cycle key walks it: an entry (index in the key's direction, see
	// CycleGroupResume.InKeyOrder) and how many of the windows that entry stands for it is past. The key's next client is
	// the first window from there on.
	public readonly struct CyclePlace
	{
		public CyclePlace(int entry, int past)
		{
			this.Entry = entry;
			this.Past = past;
		}

		public int Entry { get; }
		public int Past { get; }
	}

	// Which client a cycle group's key switches to, without any windows or WinForms (see ThumbnailManager.FindNextClient,
	// which works out the entries and places from the clients EVE-O has, and uses this for the cycle key and for
	// PredictNextClients alike):
	// - normally the next member after the client in front, in the key's direction; when there is none after it, or the
	//   client in front is not a member, the first member from the start. Members not there are skipped.
	// - with the group's KeepPlace on and the client in front not one of its members: the next member after the member
	//   that was last in front of this group (its remembered place). A remembered member no longer there: the first
	//   member, as normally.
	// KeepPlace off, or the client in front a member: exactly the normal rule.
	public static class CycleGroupResume
	{
		// A group's entries in a key's direction: by their order, lowest first for forwards and highest first for
		// backwards (entries with the same order keep the order they have in the group)
		public static List<string> InKeyOrder(IEnumerable<KeyValuePair<string, int>> order, bool isForwards)
		{
			return (isForwards ? order.OrderBy(x => x.Value) : order.OrderByDescending(x => x.Value))
				.Select(x => x.Key)
				.ToList();
		}

		// Where the key walks on from: the client in front, or with keepPlace on and the client in front not a member, the
		// remembered place when it is still there. null = from the start.
		public static CyclePlace? From(CyclePlace? front, bool frontIsMember, CyclePlace? place, bool keepPlace)
		{
			if (keepPlace && !frontIsMember && place.HasValue)
			{
				return place;
			}

			return front;
		}

		// When the window in front has changed title (for example, a character logged off to "EVE"): if the group has a place
		// for the current title (currentPlace.HasValue), cycle from that current place; otherwise stay with the previous place
		// (previousPlace, continuing from after the logged-off character).
		public static (TClient Active, CyclePlace? Place) ResolveActivePlace<TClient>(TClient previousClient, CyclePlace? previousPlace, TClient currentClient, CyclePlace? currentPlace)
		{
			if (currentPlace.HasValue)
			{
				return (currentClient, currentPlace);
			}

			return (previousClient, previousPlace);
		}

		// The next window from a place. entries: the group's entries in the key's direction (see InKeyOrder), each with the
		// windows it stands for right now, in cycle order (none = not there). No place, or no window after it: the first
		// window from the start (FromStart). null = no window at all.
		public static (T Window, bool FromStart)? Next<T>(IReadOnlyList<IReadOnlyList<T>> entries, CyclePlace? from)
		{
			if (from.HasValue)
			{
				for (int entry = from.Value.Entry; entry < entries.Count; entry++)
				{
					IReadOnlyList<T> windows = entries[entry];
					int window = (entry == from.Value.Entry) ? from.Value.Past : 0;
					if (window < windows.Count)
					{
						return (windows[window], false);
					}
				}
			}

			foreach (IReadOnlyList<T> windows in entries)
			{
				if (windows.Count > 0)
				{
					return (windows[0], true);
				}
			}

			return null;
		}

		// The rule in one: the next window for a key, from the client in front (front: its place, null when it is not
		// among the entries; frontIsMember: whether it is a member at all) and the group's remembered place (null when
		// there is none or it is no longer there)
		public static (T Window, bool FromStart)? Next<T>(IReadOnlyList<IReadOnlyList<T>> entries, CyclePlace? front, bool frontIsMember, CyclePlace? place, bool keepPlace)
		{
			return CycleGroupResume.Next(entries, CycleGroupResume.From(front, frontIsMember, place, keepPlace));
		}
	}
}
