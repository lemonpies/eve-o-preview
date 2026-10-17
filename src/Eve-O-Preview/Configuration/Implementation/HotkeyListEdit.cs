using System;
using System.Collections.Generic;

namespace EveOPreview.Configuration.Implementation
{
	public enum HotkeyListEditReason
	{
		None = 0,
		Empty,
		Duplicate,
		InvalidIndex
	}

	// A hotkey list (a cycle group's forward or backward keys, "Minimize all clients", ...) edited through a box that shows
	// its first key only. Setting or clearing the box changes that first entry and keeps the others, which have no control
	// in the window (the default cycle groups carry a second key, Control+F14, beside F14). No WinForms here, so its
	// tests run on Linux (tests/unit/EveoLogic.Tests).
	internal static class HotkeyListEdit
	{
		// The list with its first entry replaced by hotkey (the text the hotkey boxes write), or removed when hotkey is
		// null or blank; the other entries stay, in order. An entry equal to the new key (isSameKey) is dropped, so the
		// key isn't in the list twice: a key can be registered once only. The list given isn't changed.
		public static List<string> ReplaceFirst(List<string> list, string hotkey, Func<string, bool> isSameKey)
		{
			bool set = !string.IsNullOrWhiteSpace(hotkey);
			List<string> result = new List<string>();
			if (set)
			{
				result.Add(hotkey);
			}

			for (int i = 1; (list != null) && (i < list.Count); i++)
			{
				if (set && (isSameKey != null) && isSameKey(list[i]))
				{
					continue;
				}

				result.Add(list[i]);
			}

			return result;
		}

		// Appends hotkey to list if not empty and not already present.
		// If refused (blank/empty hotkey or duplicate key according to isSameKey), returns false with reason, and result holds an unchanged copy of list.
		// The list given isn't changed.
		public static bool Add(List<string> list, string hotkey, Func<string, bool> isSameKey, out List<string> result, out HotkeyListEditReason reason)
		{
			if (string.IsNullOrWhiteSpace(hotkey))
			{
				result = (list != null) ? new List<string>(list) : new List<string>();
				reason = HotkeyListEditReason.Empty;
				return false;
			}

			if (list != null)
			{
				foreach (string entry in list)
				{
					bool duplicate = (isSameKey != null) ? isSameKey(entry) : string.Equals(entry, hotkey, StringComparison.OrdinalIgnoreCase);
					if (duplicate)
					{
						result = new List<string>(list);
						reason = HotkeyListEditReason.Duplicate;
						return false;
					}
				}
			}

			result = (list != null) ? new List<string>(list) : new List<string>();
			result.Add(hotkey);
			reason = HotkeyListEditReason.None;
			return true;
		}

		// Removes an entry matching hotkey (using isSameKey or ordinal ignore case).
		// If hotkey is null/blank or not found, an unchanged copy of list is returned.
		// The list given isn't changed.
		public static List<string> Remove(List<string> list, string hotkey, Func<string, bool> isSameKey)
		{
			List<string> result = new List<string>();
			if (list == null)
			{
				return result;
			}

			if (string.IsNullOrWhiteSpace(hotkey))
			{
				result.AddRange(list);
				return result;
			}

			for (int i = 0; i < list.Count; i++)
			{
				bool match = (isSameKey != null) ? isSameKey(list[i]) : string.Equals(list[i], hotkey, StringComparison.OrdinalIgnoreCase);
				if (match)
				{
					continue;
				}

				result.Add(list[i]);
			}

			return result;
		}

		// Removes the entry at the given index. If index is out of bounds, returns an unchanged copy of list.
		// The list given isn't changed.
		public static List<string> Remove(List<string> list, int index)
		{
			List<string> result = new List<string>();
			if (list == null)
			{
				return result;
			}

			for (int i = 0; i < list.Count; i++)
			{
				if (i == index)
				{
					continue;
				}

				result.Add(list[i]);
			}

			return result;
		}

		// Replaces an entry at the specified index with newHotkey.
		// Refuses if newHotkey is empty or already in the list at another position.
		// The list given isn't changed.
		public static bool Replace(List<string> list, int index, string newHotkey, Func<string, bool> isSameKey, out List<string> result, out HotkeyListEditReason reason)
		{
			if ((list == null) || (index < 0) || (index >= list.Count))
			{
				result = (list != null) ? new List<string>(list) : new List<string>();
				reason = HotkeyListEditReason.InvalidIndex;
				return false;
			}

			if (string.IsNullOrWhiteSpace(newHotkey))
			{
				result = new List<string>(list);
				reason = HotkeyListEditReason.Empty;
				return false;
			}

			for (int i = 0; i < list.Count; i++)
			{
				if (i == index)
				{
					continue;
				}

				bool duplicate = (isSameKey != null) ? isSameKey(list[i]) : string.Equals(list[i], newHotkey, StringComparison.OrdinalIgnoreCase);
				if (duplicate)
				{
					result = new List<string>(list);
					reason = HotkeyListEditReason.Duplicate;
					return false;
				}
			}

			result = new List<string>(list);
			result[index] = newHotkey;
			reason = HotkeyListEditReason.None;
			return true;
		}
	}
}
