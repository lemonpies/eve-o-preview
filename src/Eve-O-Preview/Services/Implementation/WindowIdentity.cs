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
		None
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
		private WindowName(string key, WindowNameKind kind, string program, OtherProgramEntry entry, bool otherTabInFront)
		{
			this.Key = key;
			this.Kind = kind;
			this.Program = program;
			this.Entry = entry?.Name;
			this.OtherTabInFront = otherTabInFront;
			this.Background = entry?.Background ?? EntryBackground.Placeholder;
			this.RestorePosition = entry?.RestorePosition ?? false;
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
		// The entry's "while another tab is in front" and "restore this window's position"
		public EntryBackground Background { get; }
		public bool RestorePosition { get; }

		// No preview for this window
		public bool IsNone => this.Kind == WindowNameKind.None;
		// The name stands for several windows at once (the program's name), by window handle, as "EVE" does for login screens
		public bool IsShared => this.Kind == WindowNameKind.Program;

		public static WindowName OfTitle(string title, string program) => new WindowName(title ?? "", WindowNameKind.Title, program, null, false);
		public static WindowName OfEntry(OtherProgramEntry entry, string program, bool otherTabInFront) => new WindowName(entry.Name, WindowNameKind.Entry, program, entry, otherTabInFront);
		public static WindowName OfProgram(string program) => new WindowName(WindowIdentity.ProgramKey(program), WindowNameKind.Program, program, null, false);
		public static WindowName NoPreview(string program) => new WindowName(null, WindowNameKind.None, program, null, false);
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
	// - An EVE client goes by its title, exactly as before. The client-identity design (docs/client-identity 3.10, on its
	//   branch) adds its branch here: a window keeping its character through a log-off, and the launch line as one more
	//   input. Its bindings (one window per character) go in the same registry as the entries' (one window per entry).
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
