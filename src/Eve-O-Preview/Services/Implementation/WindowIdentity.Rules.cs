using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Services.Implementation;

namespace EveOPreview.Services
{
	public sealed partial class WindowIdentity
	{
		// Does the window (of the entry's program) match the entry now: by its title, or for an entry by its program by its
		// AppUserModelID when the entry names one, and else always
		public static bool Matches(OtherProgramEntry entry, string title, string appId)
		{
			if (entry == null)
			{
				return false;
			}

			if (!entry.IsByProcess)
			{
				return WindowIdentity.TitleMatches(entry, title);
			}

			return entry.IsWholeProgram || (!string.IsNullOrEmpty(appId) && string.Equals(appId.Trim(), entry.AppWindow.Trim(), StringComparison.OrdinalIgnoreCase));
		}

		// A title entry's rule: the text the title contains, or a legacy title as a whole
		private static bool TitleMatches(OtherProgramEntry entry, string title)
		{
			return entry.IsLegacyTitle ? string.Equals(title, entry.Name, StringComparison.Ordinal) : WindowIdentity.TitleContains(title, entry.TitleContains);
		}

		// The entry stands for all the windows it matches, not for one
		public static bool IsForEveryWindow(OtherProgramEntry entry)
		{
			return entry.IsByProcess && (entry.Windows == EntryWindows.Every);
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

		// The name of an entry that goes by its program, when nobody chose one. A program named like an EVE title doesn't take it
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
		// key of the window's settings; an entry that goes by its program may have that program's name. self: the entry being
		// named (its own old name doesn't count); listedPrograms: the programs of ExecutablesToPreview, besides the ones with a record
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
			string own = (self?.IsByProcess == true) ? records.FirstOrDefault(record => record.Entries?.Contains(self) == true)?.Executable : null;
			if (WindowIdentity.IsEveProgram(name) || (!WindowIdentity.IsNameOf(own, name)
				&& records.Select(record => record.Executable).Concat(listedPrograms ?? Enumerable.Empty<string>()).Any(program => WindowIdentity.IsNameOf(program, name))))
			{
				return EntryNameProblem.ProgramName;
			}

			bool duplicate = records.SelectMany(record => record.Entries ?? new List<OtherProgramEntry>())
				.Any(entry => (entry != null) && !object.ReferenceEquals(entry, self) && string.Equals((entry.Name ?? "").Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
			return duplicate ? EntryNameProblem.Duplicate : EntryNameProblem.None;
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

		// The entries the resolver uses, with their program, in the profile's order. Left out: every entry of EVE's program; a name
		// that is empty, looks like an EVE title, or is a program's (but for an entry that goes by that program); of two entries
		// with one name (any case, any program), and of two for one whole program, the second. The settings window refuses such
		// names; this covers a hand-edited profile
		public static List<(string Program, OtherProgramEntry Entry)> UsableEntries(IEnumerable<OtherProgramConfiguration> programs)
		{
			List<OtherProgramConfiguration> records = (programs ?? Enumerable.Empty<OtherProgramConfiguration>()).Where(record => record != null).ToList();
			HashSet<string> programNames = new HashSet<string>(records.Select(record => (record.Executable ?? "").Trim()), StringComparer.OrdinalIgnoreCase);
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			HashSet<string> wholePrograms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			List<(string Program, OtherProgramEntry Entry)> usable = new List<(string Program, OtherProgramEntry Entry)>();
			foreach (OtherProgramConfiguration record in records.Where(record => !WindowIdentity.IsEveProgram(record.Executable)))
			{
				string program = (record.Executable ?? "").Trim();
				foreach (OtherProgramEntry entry in record.Entries ?? new List<OtherProgramEntry>())
				{
					if ((entry == null) || string.IsNullOrWhiteSpace(entry.Name) || WindowIdentity.LooksLikeEve(entry.Name) || WindowIdentity.IsEveProgram(entry.Name)
						|| (programNames.Contains(entry.Name.Trim()) && !(entry.IsByProcess && WindowIdentity.IsNameOf(program, entry.Name)))
						|| (entry.IsWholeProgram && wholePrograms.Contains(program)) || !seen.Add(entry.Name.Trim()))
					{
						continue;
					}

					if (entry.IsWholeProgram)
					{
						wholePrograms.Add(program);
					}

					usable.Add((record.Executable, entry));
				}
			}

			return usable;
		}

		// A program's usable entries in the order they take its windows: by title, by app window, the whole program
		public static List<OtherProgramEntry> EntriesOf(IEnumerable<OtherProgramConfiguration> programs, string program)
		{
			return WindowIdentity.UsableEntries(programs)
				.Where(usable => WindowIdentity.SameProgram(usable.Program, program))
				.Select(usable => usable.Entry)
				.OrderBy(entry => !entry.IsByProcess ? 0 : entry.IsWholeProgram ? 2 : 1)
				.ToList();
		}

		// The program's legacy titles (OtherProgramConfiguration.LegacyTitles) that one of its windows shows now, each as an entry. Left out: a
		// name a window can't go by, or that is an entry's or a program's now (any case), as in UsableEntries
		private static List<OtherProgramEntry> LegacyEntriesOf(IEnumerable<OtherProgramConfiguration> programs, string program, IEnumerable<ProgramWindow> windows)
		{
			List<OtherProgramConfiguration> records = (programs ?? Enumerable.Empty<OtherProgramConfiguration>()).Where(record => record != null).ToList();
			HashSet<string> shown = new HashSet<string>(windows.Select(window => window.Title ?? ""), StringComparer.Ordinal);
			List<string> titles = records.Where(record => WindowIdentity.SameProgram(record.Executable, program) && !WindowIdentity.IsEveProgram(record.Executable))
				.SelectMany(record => record.LegacyTitles ?? new List<string>())
				.Where(title => (title != null) && shown.Contains(title)).Distinct(StringComparer.Ordinal).ToList();
			if (titles.Count == 0)
			{
				return new List<OtherProgramEntry>();
			}

			HashSet<string> taken = WindowIdentity.NamesInUse(records, null);
			return titles.Where(title => WindowIdentity.CanBeLegacyTitle(title, taken))
				.Select(title => new OtherProgramEntry { Name = title, Match = EntryMatch.WindowTitle, IsLegacyTitle = true }).ToList();
		}

		// The names of the programs (the records' and the listed ones, and what their windows go by) and of the entries, in any case
		public static HashSet<string> NamesInUse(IEnumerable<OtherProgramConfiguration> records, IEnumerable<string> listedPrograms)
		{
			List<OtherProgramConfiguration> all = records.ToList();
			List<string> programs = all.Select(record => record.Executable).Concat(listedPrograms ?? Enumerable.Empty<string>()).Select(program => (program ?? "").Trim()).ToList();
			return new HashSet<string>(programs.Concat(programs.Select(WindowIdentity.ProgramKey))
				.Concat(all.SelectMany(record => record.Entries ?? new List<OtherProgramEntry>()).Select(entry => (entry?.Name ?? "").Trim())), StringComparer.OrdinalIgnoreCase);
		}

		// A page title settings can be under, and nothing else's name: not an EVE client's, nor one of taken (NamesInUse)
		public static bool CanBeLegacyTitle(string title, HashSet<string> taken)
		{
			return !string.IsNullOrWhiteSpace(title) && !WindowIdentity.LooksLikeEve(title) && !WindowIdentity.IsEveProgram(title) && !taken.Contains(title.Trim());
		}

		// EVE's own program (the test client's in a suite build): no entry goes by it, nor by its name
		public static bool IsEveProgram(string program)
		{
			return WindowIdentity.SameProgram(program, EveProcess.Name);
		}

		private static bool IsNameOf(string program, string name)
		{
			return (program != null) && WindowIdentity.SameProgram(program, name);
		}

		// Puts {0} and {1} into a text that came from the locale file. Not string.Format: a translation with a bad placeholder
		// can't throw here (security pass 4, SU-1)
		private static string FillPlaceholders(string format, string first, string second)
		{
			// One pass, so a {1} inside the first value stays as it is
			return System.Text.RegularExpressions.Regex.Replace(format ?? string.Empty, @"\{([01])\}",
				match => (match.Groups[1].Value == "0") ? (first ?? string.Empty) : (second ?? string.Empty));
		}

		// The settings window's text for a key other programs' windows can have: "Wanderer [chrome]" for an entry; for the one that
		// has its program's name that name alone, or "chrome (other windows)" beside other entries, whose windows it doesn't take.
		// Other keys (EVE clients) aren't listed: they show as they are. entryFormat and otherWindowsFormat take {0} name, {1} program
		public static Dictionary<string, string> Labels(IEnumerable<OtherProgramConfiguration> programs, IEnumerable<string> executablesToPreview,
			string entryFormat, string otherWindowsFormat)
		{
			HashSet<string> listed = new HashSet<string>(executablesToPreview ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
			List<(string Program, OtherProgramEntry Entry)> usable = WindowIdentity.UsableEntries(programs).Where(entry => listed.Contains(entry.Program ?? "")).ToList();
			Dictionary<string, string> labels = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach ((string program, OtherProgramEntry entry) in usable)
			{
				bool programsName = entry.IsWholeProgram && string.Equals(entry.Name.Trim(), WindowIdentity.ProgramKey((program ?? "").Trim()), StringComparison.OrdinalIgnoreCase);
				bool alone = usable.Count(other => WindowIdentity.SameProgram(other.Program, program)) == 1;
				labels[entry.Name] = (programsName && alone) ? entry.Name : WindowIdentity.FillPlaceholders(programsName ? otherWindowsFormat : entryFormat, entry.Name, program);
			}

			return labels;
		}

		private static bool SameProgram(string a, string b)
		{
			return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
		}
	}
}
