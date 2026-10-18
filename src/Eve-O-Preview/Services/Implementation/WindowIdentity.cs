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
	public sealed partial class WindowIdentity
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
		// settings change. Binds a window of another program to the first free entry of its program it matches, and lets it
		// go as the entry says. isEve: the window's process is EVE's (IsEveClient). isHidden: an entry's preview is hidden
		// (on the Characters page): its window keeps it even with "keep until closed" off, so it never comes back as a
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

	}
}
