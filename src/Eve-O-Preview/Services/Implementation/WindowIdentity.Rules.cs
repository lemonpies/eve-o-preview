using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;

namespace EveOPreview.Services
{
	public sealed partial class WindowIdentity
	{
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

		// What an entry's window shows. The design rule: an entry whose preview is hidden (the Characters page, DisableThumbnail
		// under the entry's name) stays hidden whatever the window shows, never a placeholder. Otherwise the live picture while
		// its title matches, and the entry's "while another tab is in front" choice while it doesn't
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

		// Puts {0} and {1} into a text that came from the locale file. Not string.Format: a translation with a bad placeholder
		// can't throw here (security pass 4, SU-1)
		private static string FillPlaceholders(string format, string first, string second)
		{
			// One pass, so a {1} inside the first value stays as it is
			return System.Text.RegularExpressions.Regex.Replace(format ?? string.Empty, @"\{([01])\}",
				match => (match.Groups[1].Value == "0") ? (first ?? string.Empty) : (second ?? string.Empty));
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
					labels[entry.Name] = WindowIdentity.FillPlaceholders(entryFormat, entry.Name, program);
				}
			}

			foreach (OtherProgramConfiguration record in records)
			{
				string key = WindowIdentity.ProgramKey(record.Executable);
				if (listed.Contains(record.Executable ?? "") && !labels.ContainsKey(key))
				{
					labels[key] = WindowIdentity.FillPlaceholders(otherWindowsFormat, key, record.Executable);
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
