using System;
using System.Collections.Generic;

namespace EveOPreview.Configuration.Implementation
{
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
	}
}
