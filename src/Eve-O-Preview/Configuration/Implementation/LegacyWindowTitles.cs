using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Services;

namespace EveOPreview.Configuration.Implementation
{
	// The titles an older profile has settings under (OtherProgramConfiguration.LegacyTitles). Before the entries had a mode of their own, a window
	// of a program on "main window only", which a program without a record was too, went by its title, and its cycle groups, hotkey,
	// hidden preview, places, size and colours are saved under it. Which program a title belongs to isn't saved, so each such program of the
	// profile has them all: only a window that shows the very title goes by it
	internal static class LegacyWindowTitles
	{
		// The most titles the records get together, the first record's aside: an imported file may list any number of programs, and any number
		// of titles
		private const int MaxTitles = 100000;

		// records: the ones just brought up to date from "main window only"; all, listed: every record and every listed program, whose names
		// are no page titles; settingTitles: the names the profile has settings under
		public static void Give(IReadOnlyList<OtherProgramConfiguration> records, IEnumerable<OtherProgramConfiguration> all, IEnumerable<string> listed, IEnumerable<string> settingTitles)
		{
			if (records.Count == 0)
			{
				return;
			}

			HashSet<string> taken = WindowIdentity.NamesInUse(all, listed);
			List<string> titles = settingTitles.Where(title => WindowIdentity.CanBeLegacyTitle(title, taken)).Distinct(StringComparer.Ordinal).ToList();
			if (titles.Count == 0)
			{
				return;
			}

			foreach (OtherProgramConfiguration record in records.Take(Math.Max(1, LegacyWindowTitles.MaxTitles / titles.Count)))
			{
				LegacyWindowTitles.Add(record, titles);
			}
		}

		// Cycle groups came in alone from another configuration (from: its records): their members that are legacy titles there are so here
		// too, for the same programs
		public static void TakeMembers(IEnumerable<OtherProgramConfiguration> records, IEnumerable<OtherProgramConfiguration> from, IEnumerable<string> members)
		{
			HashSet<string> wanted = new HashSet<string>(members, StringComparer.Ordinal);
			ILookup<string, OtherProgramConfiguration> sources = LegacyWindowTitles.Records(from).ToLookup(record => (record.Executable ?? "").Trim(), StringComparer.OrdinalIgnoreCase);
			foreach (OtherProgramConfiguration record in LegacyWindowTitles.Records(records))
			{
				LegacyWindowTitles.Add(record, sources[(record.Executable ?? "").Trim()].SelectMany(source => source.LegacyTitles ?? new List<string>()).Where(wanted.Contains));
			}
		}

		// Beside the ones the record has
		public static void Add(OtherProgramConfiguration record, IEnumerable<string> titles)
		{
			List<string> together = (record.LegacyTitles ?? new List<string>()).Union(titles ?? Enumerable.Empty<string>(), StringComparer.Ordinal).ToList();
			record.LegacyTitles = (together.Count > 0) ? together : null;
		}

		// The player made an entry for the title's window, or forgot what is saved under it: no window goes by the title alone any more
		public static void LetGo(IEnumerable<OtherProgramConfiguration> records, string title)
		{
			foreach (OtherProgramConfiguration record in LegacyWindowTitles.Records(records).Where(record => record.LegacyTitles != null))
			{
				record.LegacyTitles.RemoveAll(legacy => string.Equals(legacy, title, StringComparison.Ordinal));
				if (record.LegacyTitles.Count == 0)
				{
					record.LegacyTitles = null;
				}
			}
		}

		// The player removed the program's own entry, which its titles came with: none of its windows goes by a title alone any more, and
		// the entry made again is as strict as a new one. What is saved under the titles stays
		public static void LetGoOfProgram(IEnumerable<OtherProgramConfiguration> records, string program)
		{
			foreach (OtherProgramConfiguration record in LegacyWindowTitles.Records(records)
				.Where(record => string.Equals((record.Executable ?? "").Trim(), (program ?? "").Trim(), StringComparison.OrdinalIgnoreCase)))
			{
				record.LegacyTitles = null;
			}
		}

		private static IEnumerable<OtherProgramConfiguration> Records(IEnumerable<OtherProgramConfiguration> records)
		{
			return (records ?? Enumerable.Empty<OtherProgramConfiguration>()).Where(record => record != null);
		}
	}
}
