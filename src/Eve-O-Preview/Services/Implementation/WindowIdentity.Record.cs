using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;

namespace EveOPreview.Services
{
	public sealed partial class WindowIdentity
	{
		// An EVE client window: when it was first seen, its process, the last character title it showed (the binding) and
		// whether its title is a character's now
		private sealed class EveWindow
		{
			public long Seen;
			public int ProcessId;
			public string Character;
			public bool Live;
			// The process's start time (UTC ticks) when the launch-line route asked for it, else 0
			public long StartTicks;
			// The character key the window's matched launch line names (the launch-line route; null: none), and whether it
			// names the account (its preset or only character) rather than the character
			public string LaunchKey;
			public bool LaunchByAccount;
			// The window had a character before its current title
			public bool TitleHadCharacter;
		}

		private readonly Dictionary<long, EveWindow> _eve = new Dictionary<long, EveWindow>();
		private long _seen;
		// What the restart record offers the windows found at EVE-O's start (handle -> entry), until EndRecordOffer
		private Dictionary<long, ClientRecordEntry> _offer;
		private bool _recordChanged;


		// The login screen's title, or none yet (a window may have none for a moment at its start): no character
		public static bool IsNameless(string liveTitle)
		{
			return string.IsNullOrEmpty(liveTitle) || (liveTitle == WindowIdentity.LoginTitle);
		}

		// The name an EVE client window goes by now (client-identity design 3.3). Called at the window's discovery and at
		// each change of its title.
		// - keepCharacter off (R9): its title, exactly as before, and nothing is kept.
		// - on: a character title is the window's name, and its binding (R1, R2): the character is free of any window that
		//   only remembered it (R4: a live title always wins; those windows are in released, to be named again). The login
		//   screen's title after a character (a log-off) keeps the window's name (R3: nothing changes, nothing is
		//   guessed): the window is Remembered. A window that never had a character goes by "EVE". A window's binding is
		//   made only from a live title, or the restart record (OfferRecord), never from a guess.
		// - R6: a window found in the same pass as another of the same process (EVE replaced its main window) takes over its
		//   place in the order and its character.
		// - R10, the launch line (SetLaunch): a window that has no character of its own, live or remembered, goes by the
		//   character its launch line names, unless another window holds that character (a live title, a remembered
		//   character or, for an account's stand-in, a character launch come first; of two launches, the older window
		//   keeps it). The label of such a window says so (WindowName.Launched).
		// processId: the window's process (0: not known). startTicks: its start time (UTC ticks), when known (0: not).
		public WindowName ResolveEve(long handle, int processId, string liveTitle, bool keepCharacter, out IReadOnlyList<long> released, long startTicks = 0)
		{
			List<long> freed = new List<long>();
			released = freed;
			string title = liveTitle ?? "";
			if (!keepCharacter)
			{
				return WindowName.OfTitle(title, null);
			}

			bool known = this._eve.TryGetValue(handle, out EveWindow window);
			if (known && (processId != 0) && (window.ProcessId != 0) && (window.ProcessId != processId))
			{
				// Windows gave the handle of a window that closed to a window of another process: a new window, which keeps
				// nothing of the old one (its place in the order, its character)
				if (window.Character != null)
				{
					this._recordChanged = true;
				}

				this._eve.Remove(handle);
				known = false;
			}

			if (!known)
			{
				window = new EveWindow { Seen = ++this._seen, ProcessId = processId, StartTicks = startTicks };
				this._eve[handle] = window;
				if (processId != 0)
				{
					KeyValuePair<long, EveWindow> replaced = this._eve.FirstOrDefault(pair => (pair.Key != handle) && (pair.Value.ProcessId == processId));
					if (replaced.Value != null)
					{
						window.Seen = replaced.Value.Seen;
						window.LaunchKey = replaced.Value.LaunchKey;
						window.LaunchByAccount = replaced.Value.LaunchByAccount;
						replaced.Value.LaunchKey = null;
						window.Character = replaced.Value.Character;
						if (window.Character != null)
						{
							replaced.Value.Character = null;
							this._recordChanged = true;
						}
					}
				}

				this.TakeOffer(handle, processId, window, WindowIdentity.IsNameless(title));
			}
			else if (processId != 0)
			{
				window.ProcessId = processId;
			}

			if (startTicks != 0)
			{
				window.StartTicks = startTicks;
			}

			if (!WindowIdentity.IsNameless(title))
			{
				foreach (KeyValuePair<long, EveWindow> other in this._eve)
				{
					if ((other.Key != handle) && !other.Value.Live && (other.Value.Character == title))
					{
						other.Value.Character = null;
						freed.Add(other.Key);
						this._recordChanged = true;
					}
					else if ((other.Key != handle) && !other.Value.Live && (other.Value.Character == null) && (other.Value.LaunchKey == title))
					{
						// Its launch line named this character, which is another window's now: it is named again
						freed.Add(other.Key);
					}
				}

				// Did the window have a character before this title (a live one, a remembered one, the restart record's, or the
				// window it replaced)? The launch-line route learns an id from a window's first character title only
				bool titleHadCharacter = window.Character != null;
				window.TitleHadCharacter = titleHadCharacter;
				window.Live = true;
				if (window.Character != title)
				{
					string left = window.Character;
					if (left != null)
					{
						// The character this window gave up is free: a window whose launch names it may hold it now
						foreach (KeyValuePair<long, EveWindow> other in this._eve)
						{
							if ((other.Key != handle) && (other.Value.Character == null) && (other.Value.LaunchKey == left))
							{
								freed.Add(other.Key);
							}
						}
					}

					window.Character = title;
					this._recordChanged = true;
				}

				return WindowName.OfTitle(title, null, titleHadCharacter);
			}

			window.Live = false;
			if ((window.Character != null) && this._eve.Any(pair => (pair.Key != handle) && pair.Value.Live && (pair.Value.Character == window.Character)))
			{
				// Another window shows that character now: a live title wins
				window.Character = null;
				this._recordChanged = true;
			}

			if (window.Character != null)
			{
				return WindowName.OfRemembered(window.Character);
			}

			return this.IsLaunchUsable(handle, window) ? WindowName.OfLaunched(window.LaunchKey, window.LaunchByAccount) : WindowName.OfTitle(WindowIdentity.LoginTitle, null);
		}

		// The window had a character before its current title (set by ResolveEve)
		public bool TitleHadCharacter(long handle)
		{
			return this._eve.TryGetValue(handle, out EveWindow window) && window.TitleHadCharacter;
		}

		// The window's process start time became known (the launch-line route asked for it after the window was found). A
		// window that has a character is written to the restart record again, now with the start time
		public void SetStartTicks(long handle, long startTicks)
		{
			if ((startTicks != 0) && this._eve.TryGetValue(handle, out EveWindow window) && (window.StartTicks != startTicks))
			{
				window.StartTicks = startTicks;
				if (window.Character != null)
				{
					this._recordChanged = true;
				}
			}
		}

		// The window's launch line (the launch-line route, R10) names the character key. byAccount: the line is of a launch
		// to the login screen, and the key is its account's preset or only character. The window goes by it at its next
		// ResolveEve, if it has no character of its own and no other window holds it.
		// Returns the other windows whose launch names the same key as the window's old or new one, and that have no
		// character: whether each may hold it depends on this window now, so they are to be resolved again (two launches of
		// one character: a character launch before an account's stand-in, and of two of a kind the older window)
		public IReadOnlyList<long> SetLaunch(long handle, string characterKey, bool byAccount)
		{
			List<long> affected = new List<long>();
			if (this._eve.TryGetValue(handle, out EveWindow window))
			{
				string before = window.LaunchKey;
				window.LaunchKey = WindowIdentity.IsNameless(characterKey) ? null : characterKey;
				window.LaunchByAccount = byAccount;
				foreach (string key in new[] { before, window.LaunchKey }.Where(key => key != null).Distinct())
				{
					affected.AddRange(this.LaunchWindowsOf(key).Where(other => other != handle).Except(affected));
				}
			}

			return affected;
		}

		// The windows without a character whose launch names the key
		public IReadOnlyList<long> LaunchWindowsOf(string key)
		{
			return this._eve.Where(pair => (pair.Value.LaunchKey == key) && (pair.Value.Character == null)).Select(pair => pair.Key).ToList();
		}

		// The route went off: every launch goes. Returns the windows that had one
		public IReadOnlyList<long> ClearAllLaunches()
		{
			List<long> had = new List<long>();
			foreach (KeyValuePair<long, EveWindow> pair in this._eve)
			{
				// The start times were asked for only for the route: the record carries none while it is off
				if ((pair.Value.StartTicks != 0) && (pair.Value.Character != null))
				{
					this._recordChanged = true;
				}

				pair.Value.StartTicks = 0;
				if (pair.Value.LaunchKey != null)
				{
					pair.Value.LaunchKey = null;
					pair.Value.LaunchByAccount = false;
					had.Add(pair.Key);
				}
			}

			return had;
		}

		// The key the window's launch names, or null
		public string LaunchKeyOf(long handle)
		{
			return this._eve.TryGetValue(handle, out EveWindow window) ? window.LaunchKey : null;
		}

		// Does the window's launch name it now: it has one, and no other window holds that character. Another window holds it
		// when it has it as its character (live or remembered), or, for a window whose launch names the account, when a
		// window launched for that character itself has it; of two windows with the same kind of launch the one first seen
		// keeps it
		private bool IsLaunchUsable(long handle, EveWindow window)
		{
			if (window.LaunchKey == null)
			{
				return false;
			}

			foreach (KeyValuePair<long, EveWindow> other in this._eve)
			{
				if (other.Key == handle)
				{
					continue;
				}

				if (other.Value.Character == window.LaunchKey)
				{
					return false;
				}

				if ((other.Value.Character == null) && (other.Value.LaunchKey == window.LaunchKey))
				{
					if (window.LaunchByAccount && !other.Value.LaunchByAccount)
					{
						return false;
					}

					if ((window.LaunchByAccount == other.Value.LaunchByAccount) && (other.Value.Seen < window.Seen))
					{
						return false;
					}
				}
			}

			return true;
		}

		// A window found at EVE-O's start takes its character from the record, when its handle and process both are the
		// ones the record has (R8) and no other window holds that character. A live title comes first: the entry is used up
		private void TakeOffer(long handle, int processId, EveWindow window, bool nameless)
		{
			if ((this._offer == null) || !this._offer.TryGetValue(handle, out ClientRecordEntry entry))
			{
				return;
			}

			this._offer.Remove(handle);
			// The start time, when both the record and the window have it, must be the same too: a process id Windows gave to a
			// new client while EVE-O was down is told apart
			bool sameStart = (entry.StartTicks == 0) || (window.StartTicks == 0) || (entry.StartTicks == window.StartTicks);
			if (nameless && (window.Character == null) && (processId != 0) && (entry.ProcessId == processId) && sameStart
				&& !this._eve.Any(pair => (pair.Key != handle) && (pair.Value.Character == entry.Character)))
			{
				window.Character = entry.Character;
			}

			// Used or not (a live title, another process, a character held elsewhere), the entry is used up: the file is
			// written again without it, so a stale entry is not kept for a later start
			this._recordChanged = true;
		}

		// The restart record read at EVE-O's start (R8), offered to the windows found in the pass that follows
		public void OfferRecord(IEnumerable<ClientRecordEntry> record)
		{
			this._offer = new Dictionary<long, ClientRecordEntry>();
			foreach (ClientRecordEntry entry in record ?? Enumerable.Empty<ClientRecordEntry>())
			{
				this._offer[entry.Handle] = entry;
			}
		}

		// The pass that found the windows EVE-O started with is over: what the record still holds is of windows that are
		// gone (a later window with the same handle and process would be a stranger), so it is dropped from the file
		public void EndRecordOffer()
		{
			if ((this._offer != null) && (this._offer.Count > 0))
			{
				this._recordChanged = true;
			}

			this._offer = null;
		}

		// An EVE client window is gone: its binding goes and the character is free (R6). Returns the windows whose launch names
		// the character (or launch) the window held: they may hold it now, so they are to be resolved again
		public IReadOnlyList<long> ForgetEve(long handle)
		{
			if (this._eve.TryGetValue(handle, out EveWindow window))
			{
				this._eve.Remove(handle);
				this._recordChanged |= (window.Character != null);
				string key = window.Character ?? window.LaunchKey;
				if (key != null)
				{
					return this.LaunchWindowsOf(key);
				}
			}

			return new List<long>();
		}

		// "Clients keep their character" went off: every binding goes
		public void ForgetAllEve()
		{
			this._recordChanged |= this._eve.Values.Any(window => window.Character != null);
			this._eve.Clear();
		}

		// When the window was first seen, 1, 2, 3 ... (0: not known): the launch order, as far as EVE-O saw it
		public long SeenOf(long handle)
		{
			return this._eve.TryGetValue(handle, out EveWindow window) ? window.Seen : 0;
		}

		// The character a window is bound to, or null
		public string CharacterOf(long handle)
		{
			return this._eve.TryGetValue(handle, out EveWindow window) ? window.Character : null;
		}

		// A binding changed since the record was last taken (a new character, a window gone): it is to be written. A
		// log-off changes no binding
		public bool TakeRecordChanged()
		{
			bool changed = this._recordChanged;
			this._recordChanged = false;
			return changed;
		}

		// The record taken could not be written: it is still to be written
		public void KeepRecordChanged()
		{
			this._recordChanged = true;
		}

		// What the restart record holds: one entry per window that has a character, in the order they were seen
		public List<ClientRecordEntry> Record()
		{
			return this._eve.Where(pair => pair.Value.Character != null)
				.OrderBy(pair => pair.Value.Seen)
				.Select(pair => new ClientRecordEntry(pair.Key, pair.Value.ProcessId, pair.Value.Character, pair.Value.StartTicks))
				.ToList();
		}

		// The longest window title a preview shows as its name (the same limit as a name in the logs, CsvLog.MaxNameLength)
		internal const int MaxPreviewTitleLength = 100;

		internal static string CutTitle(string title)
		{
			if ((title == null) || (title.Length <= MaxPreviewTitleLength))
			{
				return title;
			}

			// Not in the middle of a surrogate pair: a lone half is drawn as a box
			int length = char.IsHighSurrogate(title[MaxPreviewTitleLength - 1]) ? MaxPreviewTitleLength - 1 : MaxPreviewTitleLength;
			return title.Substring(0, length);
		}

		// The name a preview shows: the key (a character's title), or the window's own title for a program's windows that
		// share an entry; nothing when the character's Show name is off
		public static string PreviewName(string key, string windowTitle, bool labelsWindowTitle, bool showName)
		{
			if (!showName)
			{
				return string.Empty;
			}

			// Another program's window title is cut: a web page chooses it, and it is painted on every refresh (security pass 4, SP-1)
			// (also the key of a program's window in the default main-window-only mode, which is the window's title)
			string name = WindowIdentity.CutTitle((labelsWindowTitle && !string.IsNullOrEmpty(windowTitle)) ? windowTitle : (key ?? ""));
			return name.Replace("EVE - ", "").Replace("EVE Frontier - ", "*");
		}

		// The name of a preview whose window is logged off but goes by its character: "EVE (Pilot)"; plain "EVE" when the
		// character's Show name is off
		public static string LoggedOffLabel(string key, bool showName)
		{
			return showName ? "EVE (" + (key ?? "").Replace("EVE - ", "").Replace("EVE Frontier - ", "*") + ")" : "EVE";
		}

		// The name of a login screen that stands for its account's preset or only character (the launch-line route): "EVE
		// (a pilot's account)"; "EVE (account)" when the character's Show name is off
		public static string AccountLabel(string key, bool showName)
		{
			return showName ? "EVE (" + (key ?? "").Replace("EVE - ", "").Replace("EVE Frontier - ", "*") + "'s account)" : "EVE (account)";
		}

	}
}
