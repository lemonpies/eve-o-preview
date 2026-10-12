using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;

namespace EveOPreview.Services
{
	// How a window is named (see WindowName.Kind)
	public enum WindowNameKind
	{
		// By its title: every EVE client, and another program's window in "main window only (as before)" mode that matches
		// no entry
		Title,
		// By the entry it is bound to
		Entry,
		// By its program's name, shared by all such windows of the program, by window handle (every window mode)
		Program,
		// No preview ("only windows with an entry", no entry matched)
		None,
		// An EVE client that shows the login screen ("EVE") now, by the character it had last (it logged off; see
		// WindowIdentity.ResolveEve)
		Remembered,
		// An EVE client that shows the login screen now and never had a character, by the character its launch line names
		// (the launch-line route, see WindowIdentity.SetLaunch): the character it was started for, or the character
		// the active profile lists for the account it was started for, or that account's only known character (WindowName.ByAccount)
		Launched
	}

	// What an entry's preview shows now (see WindowIdentity.PreviewOf)
	public enum EntryPreview
	{
		Live,
		Placeholder,
		Hidden
	}

	// A window's name: the key every per-client setting, cycle group entry and settings-window row uses (the thumbnail
	// view's Title), and how it came about
	public readonly struct WindowName
	{
		private WindowName(string key, WindowNameKind kind, string program, OtherProgramEntry entry, bool otherTabInFront, bool byAccount = false, bool titleHadCharacter = false)
		{
			this.ByAccount = byAccount;
			this.Key = key;
			this.Kind = kind;
			this.Program = program;
			this.Entry = entry?.Name;
			this.OtherTabInFront = otherTabInFront;
			this.Background = entry?.Background ?? EntryBackground.Placeholder;
			this.RestorePosition = entry?.RestorePosition ?? false;
			this.TitleHadCharacter = titleHadCharacter;
		}

		// null for WindowNameKind.None
		public string Key { get; }
		public WindowNameKind Kind { get; }
		// The process name of another program's window; null for an EVE client
		public string Program { get; }
		// The entry the window is bound to (WindowNameKind.Entry)
		public string Entry { get; }
		// Bound (keep until closed), but the window's title doesn't match its entry now: another tab in front
		public bool OtherTabInFront { get; }
		// WindowNameKind.Launched: the launch names the account, not the character, so the key is the account's preset or only
		// character (the label reads "EVE (Name's account)")
		public bool ByAccount { get; }
		// The entry's "while another tab is in front" and "restore this window's position"
		public EntryBackground Background { get; }
		public bool RestorePosition { get; }
		// The window had a character before its current title (set by ResolveEve)
		public bool TitleHadCharacter { get; }

		// No preview for this window
		public bool IsNone => this.Kind == WindowNameKind.None;
		// The name stands for several windows at once (the program's name), by window handle, as "EVE" does for login screens
		public bool IsShared => this.Kind == WindowNameKind.Program;

		public static WindowName OfTitle(string title, string program, bool titleHadCharacter = false) => new WindowName(title ?? "", WindowNameKind.Title, program, null, false, false, titleHadCharacter);
		public static WindowName OfEntry(OtherProgramEntry entry, string program, bool otherTabInFront) => new WindowName(entry.Name, WindowNameKind.Entry, program, entry, otherTabInFront);
		public static WindowName OfProgram(string program) => new WindowName(WindowIdentity.ProgramKey(program), WindowNameKind.Program, program, null, false);
		public static WindowName NoPreview(string program) => new WindowName(null, WindowNameKind.None, program, null, false);
		public static WindowName OfRemembered(string character) => new WindowName(character, WindowNameKind.Remembered, null, null, false);
		public static WindowName OfLaunched(string character, bool byAccount) => new WindowName(character, WindowNameKind.Launched, null, null, false, byAccount);
	}

	// Why an entry name can't be used (see WindowIdentity.EntryNameProblem)
	public enum EntryNameProblem
	{
		None,
		Empty,
		// "EVE", "EVE - …" or "EVE Frontier - …": an EVE client's title, whose settings it would share
		LooksLikeEve,
		// A program's name: the name of that program's windows without an entry
		ProgramName,
		// Another entry has it (any program; names are compared without case)
		Duplicate
	}

	// The window-identity layer: which name a window goes by. Pure (no windows, no WinForms, no files), so unit tests can
	// cover it (tests/unit/WindowIdentity.Tests). One instance, in ThumbnailManager, also keeps the bindings: which window
	// holds which entry, one window per entry, runtime only.
	//
	// - An EVE client goes by its title, exactly as before, unless "Clients keep their character after logging off" is on
	//   (the default): then by the last character its window showed, until the window closes (ResolveEve; the
	//   client-identity design, docs/client-identity 3.3, on its branch). Those bindings (one window per character) are
	//   in the registry beside the entries' (one window per entry). The launch line as one more input is not built.
	// - Another program's window (a browser) goes by the entry it is bound to, or by its program's name (every window),
	//   or gets no preview (only windows with an entry), or goes by its title ("main window only (as before)", which is
	//   also what a program without an OtherPrograms record gets).
	//
	// Stage 2 (a tab per entry, not built): a window would hold several bindings, one per tab, and its key would be the
	// active tab's entry. The registry below is then keyed by (window, tab); "one window per entry" becomes "one tab per
	// entry" in IsTaken.
	public sealed class WindowIdentity
	{
		// The login screen's title, the nameless entry: never given to another program's window (see Resolve)
		public const string LoginTitle = "EVE";

		// A window's entry: by its name, and the entry itself, so a rename in the settings window keeps the window (the
		// name alone finds it again after a profile switch or a reload, which bring new objects)
		private readonly struct Binding
		{
			public Binding(string program, OtherProgramEntry entry)
			{
				this.Program = program;
				this.Entry = entry.Name;
				this.Same = entry;
			}

			public string Program { get; }
			public string Entry { get; }
			public OtherProgramEntry Same { get; }
		}

		private readonly Dictionary<long, Binding> _bindings = new Dictionary<long, Binding>();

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

		// The name a window goes by now; at its discovery and at each change of its title, and when the other programs'
		// settings change. Binds a window of another program to the first free entry of its program it matches, and lets
		// it go as the entry says. isEve: the window's process is EVE's (IsEveClient). isHidden: an entry's preview is
		// hidden (Active Clients): its window keeps it even with "keep until closed" off, so it never comes back as a
		// visible preview under another name when its page changes (a hidden entry stays hidden)
		public WindowName Resolve(long handle, bool isEve, string program, string liveTitle, string appId, IEnumerable<OtherProgramConfiguration> programs,
			Func<string, bool> isHidden = null)
		{
			string title = liveTitle ?? "";
			if (isEve)
			{
				// The registry is for ResolveEve: this is an EVE client by its title, as before
				return WindowName.OfTitle(title, null);
			}

			List<OtherProgramConfiguration> records = (programs ?? Enumerable.Empty<OtherProgramConfiguration>()).Where(record => record != null).ToList();
			OtherProgramConfiguration record = WindowIdentity.FindProgram(records, program);
			List<OtherProgramEntry> entries = WindowIdentity.UsableEntries(records)
				.Where(usable => WindowIdentity.SameProgram(usable.Program, program))
				.Select(usable => usable.Entry)
				.ToList();

			if (this._bindings.TryGetValue(handle, out Binding binding))
			{
				OtherProgramEntry entry = WindowIdentity.SameProgram(binding.Program, program)
					? (entries.FirstOrDefault(candidate => object.ReferenceEquals(candidate, binding.Same))
						?? entries.FirstOrDefault(candidate => string.Equals(candidate.Name, binding.Entry, StringComparison.Ordinal)))
					: null;
				if ((entry != null) && !this.IsTaken(program, entry, handle))
				{
					this._bindings[handle] = new Binding(program, entry);
					if (WindowIdentity.Matches(entry, title, appId))
					{
						return WindowName.OfEntry(entry, program, false);
					}

					if (entry.KeepUntilClosed || (isHidden?.Invoke(entry.Name) ?? false))
					{
						return WindowName.OfEntry(entry, program, true);
					}
				}

				// The entry is gone or renamed, or its window no longer matches it and doesn't keep it
				this._bindings.Remove(handle);
			}

			foreach (OtherProgramEntry entry in entries)
			{
				if (!this.IsTaken(program, entry, handle) && WindowIdentity.Matches(entry, title, appId))
				{
					this._bindings[handle] = new Binding(program, entry);
					return WindowName.OfEntry(entry, program, false);
				}
			}

			switch (OtherProgramPreviews.Effective(record?.Preview ?? OtherProgramPreview.MainWindowOnly))
			{
				case OtherProgramPreview.WithEntry:
					return WindowName.NoPreview(program);
				case OtherProgramPreview.EveryWindow:
					return WindowName.OfProgram(program);
				default:
					// As before: by its title. Not by the login screen's name, though: a page titled "EVE" isn't a login
					// screen (it would get the login place and cycle with the login screens), nor by an empty title
					return ((title == WindowIdentity.LoginTitle) || (title.Length == 0)) ? WindowName.OfProgram(program) : WindowName.OfTitle(title, program);
			}
		}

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

		// The route is off, or the window is gone from it: the launch no longer names the window. Returns whether it did
		public bool ClearLaunch(long handle)
		{
			if (this._eve.TryGetValue(handle, out EveWindow window) && (window.LaunchKey != null))
			{
				window.LaunchKey = null;
				window.LaunchByAccount = false;
				return true;
			}

			return false;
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

		// The label of a preview whose window is logged off but goes by its character: "EVE (Pilot)", with the character's
		// alias in place of the name when one is set
		public static string LoggedOffLabel(string key, string alias)
		{
			string name = !string.IsNullOrEmpty(alias) ? alias : (key ?? "");
			return "EVE (" + name.Replace("EVE - ", "").Replace("EVE Frontier - ", "*") + ")";
		}

		// The label of a login screen that stands for its account's preset or only character (the launch-line route): "EVE
		// (a pilot's account)", with the character's alias in place of the name when one is set
		public static string AccountLabel(string key, string alias)
		{
			string name = !string.IsNullOrEmpty(alias) ? alias : (key ?? "");
			return "EVE (" + name.Replace("EVE - ", "").Replace("EVE Frontier - ", "*") + "'s account)";
		}

		// The window is gone: its entry, if it had one, is free for the next matching window. Returns the program whose
		// entry was freed, or null
		public string Forget(long handle)
		{
			if (!this._bindings.TryGetValue(handle, out Binding binding))
			{
				return null;
			}

			this._bindings.Remove(handle);
			return binding.Program;
		}

		// The entry a window is bound to, or null
		public string EntryOf(long handle)
		{
			return this._bindings.TryGetValue(handle, out Binding binding) ? binding.Entry : null;
		}

		// Is the entry held by another window (by its name)
		public bool IsTaken(string program, string entry, long exceptHandle)
		{
			return this._bindings.Any(pair => (pair.Key != exceptHandle) && WindowIdentity.SameProgram(pair.Value.Program, program)
				&& string.Equals(pair.Value.Entry, entry, StringComparison.Ordinal));
		}

		// Is the entry held by another window: the entry itself (renamed since that window's name was worked out), or its name
		private bool IsTaken(string program, OtherProgramEntry entry, long exceptHandle)
		{
			return this._bindings.Any(pair => (pair.Key != exceptHandle) && WindowIdentity.SameProgram(pair.Value.Program, program)
				&& (object.ReferenceEquals(pair.Value.Same, entry) || string.Equals(pair.Value.Entry, entry.Name, StringComparison.Ordinal)));
		}

		// Does the window match the entry now: by its AppUserModelID when the entry names one, otherwise by its title
		public static bool Matches(OtherProgramEntry entry, string title, string appId)
		{
			if (entry == null)
			{
				return false;
			}

			if (!string.IsNullOrWhiteSpace(entry.AppWindow))
			{
				return !string.IsNullOrEmpty(appId) && string.Equals(appId.Trim(), entry.AppWindow.Trim(), StringComparison.OrdinalIgnoreCase);
			}

			return WindowIdentity.TitleContains(title, entry.TitleContains);
		}

		// "Title contains", without case; a * stands for any text in between ("Wander*Chrome"). An empty pattern matches
		// nothing, a * alone everything
		public static bool TitleContains(string title, string pattern)
		{
			if (string.IsNullOrWhiteSpace(pattern))
			{
				return false;
			}

			title = title ?? "";
			int from = 0;
			foreach (string part in pattern.Trim().Split('*'))
			{
				if (part.Length == 0)
				{
					continue;
				}

				int at = title.IndexOf(part, from, StringComparison.OrdinalIgnoreCase);
				if (at < 0)
				{
					return false;
				}

				from = at + part.Length;
			}

			return true;
		}

		// What "New entry from window…" suggests as the entry's "title contains" (and name) for a window's title: the title
		// without its last " - " part, which browsers and most programs use for their own name ("Wanderer - Google Chrome":
		// "Wanderer"). A title without one stays as it is
		public static string SuggestMatch(string title)
		{
			string text = (title ?? "").Trim();
			int last = text.LastIndexOf(" - ", StringComparison.Ordinal);
			return (last > 0) ? text.Substring(0, last).Trim() : text;
		}

		// The name of a program's windows that match no entry. A program named like an EVE title doesn't take it
		public static string ProgramKey(string program)
		{
			program = program ?? "";
			return WindowIdentity.LooksLikeEve(program) ? program + " (program)" : program;
		}

		// An EVE client's title, or the login screen's: "EVE", "EVE - …", "EVE Frontier - …" (any case)
		public static bool LooksLikeEve(string name)
		{
			if (name == null)
			{
				return false;
			}

			string trimmed = name.Trim();
			return string.Equals(trimmed, WindowIdentity.LoginTitle, StringComparison.OrdinalIgnoreCase)
				|| trimmed.StartsWith("EVE - ", StringComparison.OrdinalIgnoreCase)
				|| trimmed.StartsWith("EVE Frontier - ", StringComparison.OrdinalIgnoreCase);
		}

		// Why this name can't be an entry's: it must be a name no EVE client, program or other entry has, since it is the
		// key of the window's settings. self: the entry being named (its own old name doesn't count); listedPrograms: the
		// programs of ExecutablesToPreview, besides the ones with a record
		public static EntryNameProblem ProblemWithEntryName(string name, IEnumerable<OtherProgramConfiguration> programs, OtherProgramEntry self, IEnumerable<string> listedPrograms = null)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return EntryNameProblem.Empty;
			}

			if (WindowIdentity.LooksLikeEve(name))
			{
				return EntryNameProblem.LooksLikeEve;
			}

			List<OtherProgramConfiguration> records = (programs ?? Enumerable.Empty<OtherProgramConfiguration>()).Where(record => record != null).ToList();
			if (records.Select(record => record.Executable).Concat(listedPrograms ?? Enumerable.Empty<string>())
				.Any(program => string.Equals((program ?? "").Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)))
			{
				return EntryNameProblem.ProgramName;
			}

			bool duplicate = records.SelectMany(record => record.Entries ?? new List<OtherProgramEntry>())
				.Any(entry => (entry != null) && !object.ReferenceEquals(entry, self) && string.Equals((entry.Name ?? "").Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
			return duplicate ? EntryNameProblem.Duplicate : EntryNameProblem.None;
		}

		// Whether the settings window asks, as a program gets its first entry, to show only its windows that have an entry
		// (the design rule): only at the first one (entryCountBefore 0), and only while the program's windows are found as
		// before (main window only: no record, or a number the setting doesn't have, reads so). A program on "only windows
		// with an entry" is there already, and one on "every window" chose it
		public static bool OffersEntryMode(OtherProgramConfiguration record, int entryCountBefore)
		{
			return (entryCountBefore == 0)
				&& (OtherProgramPreviews.Effective(record?.Preview ?? OtherProgramPreview.MainWindowOnly) == OtherProgramPreview.MainWindowOnly);
		}

		// A window title settings may be moved from to a new entry ("New entry from window…"): a plain page title, not a
		// name something else goes by (an EVE client's, a program's, an entry's), whose settings aren't the window's to take
		public static bool IsPlainTitle(string title, IEnumerable<OtherProgramConfiguration> programs, IEnumerable<string> listedPrograms)
		{
			List<string> listed = (listedPrograms ?? Enumerable.Empty<string>()).ToList();
			List<OtherProgramConfiguration> records = (programs ?? Enumerable.Empty<OtherProgramConfiguration>()).Where(record => record != null).ToList();
			bool programKey = listed.Concat(records.Select(record => record.Executable))
				.Any(program => string.Equals(WindowIdentity.ProgramKey(program), (title ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
			return !programKey && (WindowIdentity.ProblemWithEntryName(title, records, null, listed) == EntryNameProblem.None);
		}

		// The entries the resolver uses, with their program, in the profile's order: a name that is empty, looks like an
		// EVE title or is a program's name is left out, and of two entries with one name (any case, any program) the
		// first counts. The settings window refuses such names; this covers a hand-edited profile
		public static List<(string Program, OtherProgramEntry Entry)> UsableEntries(IEnumerable<OtherProgramConfiguration> programs)
		{
			List<OtherProgramConfiguration> records = (programs ?? Enumerable.Empty<OtherProgramConfiguration>()).Where(record => record != null).ToList();
			HashSet<string> programNames = new HashSet<string>(records.Select(record => (record.Executable ?? "").Trim()), StringComparer.OrdinalIgnoreCase);
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			List<(string Program, OtherProgramEntry Entry)> usable = new List<(string Program, OtherProgramEntry Entry)>();
			foreach (OtherProgramConfiguration record in records)
			{
				foreach (OtherProgramEntry entry in record.Entries ?? new List<OtherProgramEntry>())
				{
					if ((entry == null) || string.IsNullOrWhiteSpace(entry.Name) || WindowIdentity.LooksLikeEve(entry.Name)
						|| programNames.Contains(entry.Name.Trim()) || !seen.Add(entry.Name.Trim()))
					{
						continue;
					}

					usable.Add((record.Executable, entry));
				}
			}

			return usable;
		}

		// A program's record, by its process name (any case), or null
		public static OtherProgramConfiguration FindProgram(IEnumerable<OtherProgramConfiguration> programs, string program)
		{
			return (programs ?? Enumerable.Empty<OtherProgramConfiguration>()).FirstOrDefault(record => (record != null) && WindowIdentity.SameProgram(record.Executable, program));
		}

		// What an entry's window shows. The design rule: an entry whose preview is hidden (Active Clients, DisableThumbnail
		// under the entry's name) stays hidden whatever the window shows, never a placeholder. Otherwise the live picture
		// while its title matches, and the entry's "while another tab is in front" choice while it doesn't
		public static EntryPreview PreviewOf(bool hidden, bool otherTabInFront, EntryBackground background)
		{
			if (hidden)
			{
				return EntryPreview.Hidden;
			}

			if (!otherTabInFront)
			{
				return EntryPreview.Live;
			}

			switch (background)
			{
				case EntryBackground.Show:
					return EntryPreview.Live;
				case EntryBackground.Hide:
					return EntryPreview.Hidden;
				default:
					return EntryPreview.Placeholder;
			}
		}

		// The settings window's text for a key other programs' windows can have: "Wanderer (chrome)" for an entry,
		// "chrome (other windows)" for a program's windows without an entry (every window mode). Other keys (EVE clients,
		// titles) aren't listed: they show as they are. entryFormat and otherWindowsFormat take {0} name, {1} program
		public static Dictionary<string, string> Labels(IEnumerable<OtherProgramConfiguration> programs, IEnumerable<string> executablesToPreview,
			string entryFormat, string otherWindowsFormat)
		{
			List<OtherProgramConfiguration> records = (programs ?? Enumerable.Empty<OtherProgramConfiguration>()).Where(record => record != null).ToList();
			HashSet<string> listed = new HashSet<string>(executablesToPreview ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
			Dictionary<string, string> labels = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach ((string program, OtherProgramEntry entry) in WindowIdentity.UsableEntries(records))
			{
				if (listed.Contains(program ?? ""))
				{
					labels[entry.Name] = string.Format(entryFormat, entry.Name, program);
				}
			}

			foreach (OtherProgramConfiguration record in records)
			{
				string key = WindowIdentity.ProgramKey(record.Executable);
				if (listed.Contains(record.Executable ?? "") && !labels.ContainsKey(key))
				{
					labels[key] = string.Format(otherWindowsFormat, key, record.Executable);
				}
			}

			return labels;
		}

		private static bool SameProgram(string a, string b)
		{
			return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
		}
	}
}
