using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Services;

namespace EveOPreview.Configuration.Implementation
{
	// Brings the other programs of a profile from before the entries had a mode of their own (OtherProgramEntry.Match) up to date, once: what
	// it has made is left alone at the next load. The names of the entries stay, and so does everything saved under them.
	// - An entry goes by its title, or with an app window by its program, narrowed to that app
	// - "Preview" becomes an entry for the whole program, named as the program: for every window ("every window"), or for the window used last
	//   ("main window only", which a program without a record is too). "Only windows with an entry" adds none
	internal static class OtherProgramMigration
	{
		// listed: ExecutablesToPreview; records: OtherPrograms, changed in place; settingTitles: the names the profile has settings under
		public static void BringUpToDate(IEnumerable<string> listed, List<OtherProgramConfiguration> records, IEnumerable<string> settingTitles)
		{
			// Looked up, not searched: an imported file may list any number of programs
			ILookup<string, string> spellings = settingTitles.ToLookup(title => title, StringComparer.OrdinalIgnoreCase);
			HashSet<string> recorded = new HashSet<string>(records.Select(record => (record.Executable ?? "").Trim()), StringComparer.OrdinalIgnoreCase);
			foreach (OtherProgramConfiguration record in records.Where(record => !WindowIdentity.IsEveProgram(record.Executable)))
			{
				OtherProgramMigration.BringUpToDate(record, spellings);
			}

			// A listed program without a record. One with an empty record (a program on "only windows with an entry" that had none yet)
			// was brought up to date before
			foreach (string program in listed.Where(program => !string.IsNullOrWhiteSpace(program) && !WindowIdentity.IsEveProgram(program)))
			{
				if (recorded.Add(program.Trim()))
				{
					OtherProgramConfiguration record = new OtherProgramConfiguration { Executable = program.Trim() };
					record.Entries.Add(OtherProgramMigration.EntryOfProgram(program, EntryWindows.LastUsed, spellings));
					records.Add(record);
				}
			}
		}

		private static void BringUpToDate(OtherProgramConfiguration record, ILookup<string, string> spellings)
		{
			record.Entries ??= new List<OtherProgramEntry>();
			record.Entries.RemoveAll(entry => entry == null);
			// Entries without a mode beside ones that have it were added by hand to a record that is up to date
			bool old = record.Preview.HasValue || ((record.Entries.Count > 0) && record.Entries.All(entry => entry.Match == null));
			OtherProgramPreview preview = record.Preview ?? OtherProgramPreview.MainWindowOnly;
			record.Preview = null;
			foreach (OtherProgramEntry entry in record.Entries.Where(entry => entry.Match == null))
			{
				entry.Match = entry.IsByProcess ? EntryMatch.Process : EntryMatch.WindowTitle;
			}

			if (old && (preview != OtherProgramPreview.WithEntry) && !record.Entries.Any(entry => entry.IsWholeProgram) && !string.IsNullOrWhiteSpace(record.Executable))
			{
				EntryWindows windows = (preview == OtherProgramPreview.EveryWindow) ? EntryWindows.Every : EntryWindows.LastUsed;
				record.Entries.Add(OtherProgramMigration.EntryOfProgram(record.Executable, windows, spellings));
			}
		}

		// Named as the program, in the spelling that has settings: they were saved under Windows' own ("Discord"), which the list may
		// have in another case ("discord")
		private static OtherProgramEntry EntryOfProgram(string program, EntryWindows windows, ILookup<string, string> spellings)
		{
			string name = WindowIdentity.ProgramKey(program.Trim());
			return new OtherProgramEntry
			{
				Name = spellings[name].FirstOrDefault() ?? name,
				Match = EntryMatch.Process,
				Windows = windows
			};
		}
	}
}
