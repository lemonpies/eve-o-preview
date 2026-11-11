using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// When a cycle key has nowhere to go because the group's open clients are left out of the cycle, all of them or all but the
	// one in front (Shift+click on their previews, kept in the profile), EVE-O tells the user once, in a tray notice. Without it the keys look dead, and they stay
	// so after a restart. The rule, without any windows: the notice is due when a key found no client and at least one of the
	// group's open members is left out; it is not repeated for a group until the set of its open members that are left out
	// changes, and a key that does find a client lets the group's notice come again once it must (a group with no other client
	// open and none left out gets no notice at all)
	public sealed class CycleExclusionNotice
	{
		// For each group (by its name): the open members left out when the notice was last shown
		private readonly Dictionary<string, string> _shown = new Dictionary<string, string>();

		// A key of the group was pressed. found: the key has a client to go to. leftOut: the titles of the group's open members
		// that are left out of the cycle (the one in front too). true = show the notice now
		public bool Evaluate(string group, bool found, IEnumerable<string> leftOut)
		{
			group = group ?? "";
			if (found)
			{
				this._shown.Remove(group);
				return false;
			}

			string state = string.Join("\n", (leftOut ?? new string[0]).OrderBy(title => title, StringComparer.Ordinal));
			if (state.Length == 0)
			{
				return false;
			}

			if (this._shown.TryGetValue(group, out string before) && (before == state))
			{
				return false;
			}

			this._shown[group] = state;
			return true;
		}
	}
}
