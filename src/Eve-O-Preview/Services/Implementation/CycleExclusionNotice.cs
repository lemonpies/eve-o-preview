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

	// The same kind of rule for a hotkey another application holds: HotkeyHandler keeps it registered and retries it, but it does
	// nothing until that application lets go, and without a notice it looks dead. EVE-O tells the player once per key, in one tray
	// notice listing the keys found before it was shown, and again only after the key has registered meanwhile. The memory is
	// kept here, not in a handler: handlers are made anew at reloads, profile switches and a client's new title
	public sealed class HotkeyClashNotice
	{
		// The keys told of (or due), by the key as the configuration writes it
		private readonly HashSet<string> _told = new HashSet<string>(StringComparer.Ordinal);
		private readonly List<string> _due = new List<string>();

		// A key another application holds. true: it is the first key due, so the caller posts one Take for later
		public bool Clashed(string key)
		{
			if (string.IsNullOrEmpty(key) || !this._told.Add(key))
			{
				return false;
			}

			this._due.Add(key);
			return this._due.Count == 1;
		}

		// The key registered with Windows: forgotten, so it is told again when it is taken again
		public void Registered(string key)
		{
			if (key != null)
			{
				this._told.Remove(key);
				this._due.Remove(key);
			}
		}

		// The keys due for the notice, in the order found (none: nothing to show); they are told
		public IReadOnlyList<string> Take()
		{
			string[] due = this._due.ToArray();
			this._due.Clear();
			return due;
		}
	}
}
