using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;

namespace EveOPreview.Services
{
	// How a window is named (see WindowName.Kind)
	public enum WindowNameKind
	{
		// By its title: an EVE client
		Title,
		// By the entry it is the one window of
		Entry,
		// By an entry that stands for every window of its program (EntryWindows.Every), by window handle
		Program,
		// Another program's window no entry takes: no preview
		None,
		// An EVE client that shows the login screen ("EVE") now, by the character it had last (it logged off; see
		// WindowIdentity.ResolveEve)
		Remembered,
		// An EVE client that shows the login screen now and never had a character, by the character its launch line names
		// (the launch-line route, see WindowIdentity.SetLaunch): the character it was started for, or the character
		// the active profile lists for the account it was started for, or that account's only known character (WindowName.ByAccount)
		Launched
	}

	// A window of another program as it is found: its title and its AppUserModelID (null while not read), and whether it is
	// styled always-on-top or cloaked (on another virtual desktop, or kept suspended by Windows)
	public readonly record struct ProgramWindow(long Handle, string Title, string AppId, bool IsTopMost, bool IsCloaked = false);

	// A window's name: the key every per-client setting, cycle group entry and settings-window row uses (the thumbnail
	// view's Title), and how it came about
	public readonly struct WindowName
	{
		private WindowName(string key, WindowNameKind kind, string program, OtherProgramEntry entry, bool byAccount = false, bool titleHadCharacter = false)
		{
			this.ByAccount = byAccount;
			this.Key = key;
			this.Kind = kind;
			this.Program = program;
			this.RestorePosition = entry?.RestorePosition ?? false;
			this.TitleHadCharacter = titleHadCharacter;
		}

		// null for WindowNameKind.None
		public string Key { get; }
		public WindowNameKind Kind { get; }
		// The process name of another program's window; null for an EVE client
		public string Program { get; }
		// WindowNameKind.Launched: the launch names the account, not the character, so the key is the account's preset or only
		// character (the label reads "EVE (Name's account)")
		public bool ByAccount { get; }
		// The entry's "restore this window's position"
		public bool RestorePosition { get; }
		// The window had a character before its current title (set by ResolveEve)
		public bool TitleHadCharacter { get; }

		// No preview for this window
		public bool IsNone => this.Kind == WindowNameKind.None;
		// The name stands for several windows at once (an entry for every window), by window handle, as "EVE" does for login screens
		public bool IsShared => this.Kind == WindowNameKind.Program;

		public static WindowName OfTitle(string title, string program, bool titleHadCharacter = false) => new WindowName(title ?? "", WindowNameKind.Title, program, null, false, titleHadCharacter);
		public static WindowName OfEntry(OtherProgramEntry entry, string program) => new WindowName(entry.Name, WindowIdentity.IsForEveryWindow(entry) ? WindowNameKind.Program : WindowNameKind.Entry, program, entry);
		public static WindowName NoPreview(string program) => new WindowName(null, WindowNameKind.None, program, null);
		public static WindowName OfRemembered(string character) => new WindowName(character, WindowNameKind.Remembered, null, null);
		public static WindowName OfLaunched(string character, bool byAccount) => new WindowName(character, WindowNameKind.Launched, null, null, byAccount);
	}

	// Why an entry name can't be used (see WindowIdentity.EntryNameProblem)
	public enum EntryNameProblem
	{
		None,
		Empty,
		// "EVE", "EVE - …" or "EVE Frontier - …": an EVE client's title, whose settings it would share
		LooksLikeEve,
		// A program's name, which only an entry that goes by that program may have
		ProgramName,
		// Another entry has it (any program; names are compared without case)
		Duplicate
	}

	// The window-identity layer: which name a window goes by. Pure (no windows, no WinForms, no files), so unit tests can
	// cover it (tests/unit/WindowIdentity.Tests). One instance, in ThumbnailManager, also keeps the bindings: which window
	// holds which title entry, one window per entry, runtime only.
	//
	// - An EVE client goes by its title, exactly as before, unless "Clients keep their character after logging off" is on
	//   (the default): then by the last character its window showed, until the window closes (ResolveEve; the
	//   client-identity design, docs/client-identity 3.3, on its branch). Those bindings (one window per character) are
	//   in the registry beside the entries' (one window per entry). The launch line as one more input is not built.
	// - Another program's window (a browser) goes by the entry that takes it now, or gets no preview (ResolveProgram).
	public sealed partial class WindowIdentity
	{
		// The login screen's title, the nameless entry: never given to another program's window (see LooksLikeEve)
		public const string LoginTitle = "EVE";

		// The title entry a window goes by: the entry itself, so a rename in the settings window keeps the window (its
		// name finds it again after a profile switch or a reload, which bring new objects)
		private readonly struct Binding
		{
			public Binding(string program, OtherProgramEntry entry)
			{
				this.Program = program;
				this.Name = entry.Name;
				this.Entry = entry;
			}

			public string Program { get; }
			public string Name { get; }
			public OtherProgramEntry Entry { get; }
		}

		private readonly Dictionary<long, Binding> _bindings = new Dictionary<long, Binding>();

		// The names a program's windows go by now, all of them at once (windows: top of the z-order first). Each entry in turn takes
		// from the windows the ones before it left:
		// 1. the title entries: a window that goes by one keeps it while its title still matches, and only then; a free one takes
		//    the top window that matches
		// 2. the entries for an app window: the window used last, or every one
		// 3. the titles an older profile has settings under (OtherProgramConfiguration.LegacyTitles): the window that shows the whole
		//    title, the one that had it before the others that show it
		// 4. the entry for the whole program: the window used last, or every one
		// A window no entry takes gets no preview. An EVE client is never named here: its program has no entries (UsableEntries)
		public IReadOnlyDictionary<long, WindowName> ResolveProgram(string program, IReadOnlyList<ProgramWindow> windows, IEnumerable<OtherProgramConfiguration> programs)
		{
			List<OtherProgramEntry> entries = WindowIdentity.EntriesOf(programs, program);
			HashSet<string> shown = new HashSet<string>(windows.Select(window => window.Title ?? ""), StringComparer.Ordinal);
			entries.InsertRange(entries.Count(entry => !entry.IsWholeProgram), WindowIdentity.LegacyEntriesOf(programs, program, shown.Contains));
			HashSet<long> hadLegacyTitle = new HashSet<long>();
			Dictionary<long, WindowName> names = new Dictionary<long, WindowName>();
			HashSet<OtherProgramEntry> held = new HashSet<OtherProgramEntry>();
			foreach (ProgramWindow window in windows)
			{
				names[window.Handle] = WindowName.NoPreview(program);
				if (!this._bindings.TryGetValue(window.Handle, out Binding binding))
				{
					continue;
				}

				OtherProgramEntry entry = WindowIdentity.SameProgram(binding.Program, program) ? WindowIdentity.EntryOf(binding, entries) : null;
				this._bindings.Remove(window.Handle);
				if (entry?.IsLegacyTitle == true)
				{
					// Not kept here: a title entry that matches the window, one made since, comes first
					hadLegacyTitle.Add(window.Handle);
				}
				else if ((entry != null) && WindowIdentity.Matches(entry, window.Title, window.AppId) && held.Add(entry))
				{
					Bind(window, entry);
				}
			}

			foreach (OtherProgramEntry entry in entries)
			{
				// The cloaked ones (on another virtual desktop) last: a free entry takes one only when no other window matches
				List<ProgramWindow> matching = windows.Where(window => names[window.Handle].IsNone && WindowIdentity.Matches(entry, window.Title, window.AppId))
					.OrderBy(window => window.IsCloaked).ToList();
				if ((matching.Count == 0) || held.Contains(entry))
				{
					continue;
				}

				if (entry.IsLegacyTitle)
				{
					// Several programs may have the title on their lists: one window at a time goes by it
					if (!this._bindings.Values.Any(binding => binding.Entry.IsLegacyTitle && (binding.Name == entry.Name) && !WindowIdentity.SameProgram(binding.Program, program)))
					{
						Bind(matching.OrderBy(window => !hadLegacyTitle.Contains(window.Handle)).First(), entry);
					}
				}
				else if (!entry.IsByProcess)
				{
					Bind(matching[0], entry);
				}
				else if (WindowIdentity.IsForEveryWindow(entry))
				{
					matching.ForEach(window => names[window.Handle] = WindowName.OfEntry(entry, program));
				}
				else
				{
					// An always-on-top window (a mini player) is above the others without being used, but comes before a cloaked one
					ProgramWindow last = matching.OrderBy(window => window.IsCloaked).ThenBy(window => window.IsTopMost).First();
					names[last.Handle] = WindowName.OfEntry(entry, program);
				}
			}

			return names;

			void Bind(ProgramWindow window, OtherProgramEntry entry)
			{
				this._bindings[window.Handle] = new Binding(program, entry);
				names[window.Handle] = WindowName.OfEntry(entry, program);
			}
		}

		// The entry of a binding among the title entries there are now, or null when it is gone
		private static OtherProgramEntry EntryOf(Binding binding, List<OtherProgramEntry> entries)
		{
			OtherProgramEntry entry = entries.FirstOrDefault(candidate => object.ReferenceEquals(candidate, binding.Entry))
				?? entries.FirstOrDefault(candidate => string.Equals(candidate.Name, binding.Name, StringComparison.Ordinal));
			return ((entry == null) || entry.IsByProcess) ? null : entry;
		}

		// The windows that go by a title entry
		public IReadOnlyCollection<long> TitleWindows => this._bindings.Keys;

		// Whether a window may still go by the name it has, with the title it shows now (read only for a title entry's window): false
		// when a title entry's window stopped matching since its name was worked out
		public bool IsTitleCurrent(long handle, Func<string> liveTitle)
		{
			return !this._bindings.TryGetValue(handle, out Binding binding) || WindowIdentity.TitleMatches(binding.Entry, liveTitle());
		}

		// The window is gone: its title entry, if it had one, is free
		public void Forget(long handle)
		{
			this._bindings.Remove(handle);
		}
	}
}
