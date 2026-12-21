using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The "Other…" window of an application row, part 2 (GUI G7 step 3): "Remove this entry…" of an entry's row, the Other programs page's
	// question, asked here with the profile-load guard, and the page's clean-up (the entry goes; the settings saved under its name stay in
	// the profile). The window closes: what it showed is gone. The last entry of a program on "only windows with an entry" takes the
	// program with it: a program on it without an entry would never have a row
	public partial class MainFormPresenter
	{
		private void InitApplicationProgram()
		{
			this.View.ApplicationEntryRemoveRequested = this.UserEdit<string>(this.RemoveApplicationEntry);
		}

		// Whether the program has an entry with a row (a usable entry, as KnownCharacters lists them) other than except
		private bool ProgramHasEntryRows(string program, OtherProgramEntry except)
		{
			// The entries as they would be without except: of two entries with one name the first counts, so the other may count then
			IEnumerable<OtherProgramConfiguration> records = (this._configuration.OtherPrograms ?? new List<OtherProgramConfiguration>())
				.Where(record => record != null)
				.Select(record => new OtherProgramConfiguration
				{
					Executable = record.Executable,
					Preview = record.Preview,
					Entries = record.Entries?.Where(entry => !ReferenceEquals(entry, except)).ToList()
				});
			return WindowIdentity.UsableEntries(records)
				.Any(usable => string.Equals((usable.Program ?? "").Trim(), program.Trim(), StringComparison.OrdinalIgnoreCase));
		}

		// "Remove this entry…" of an entry's row, after the page's question: the entry leaves its program; the settings saved under its
		// name stay in the profile (a row of its own while one does). The window closes. The last entry of a program on "only windows
		// with an entry" takes the program off the list with it, and its question says so (No is its default): without an entry none of
		// the program's windows gets a preview, and the program would have no row left whose window shows its settings
		private void RemoveApplicationEntry(string title)
		{
			this.RemoveApplicationEntry(title, null);
		}

		// heldByGroups: the cycle groups that hold the entry, when the Other programs tab's untick asks: the question then says what they
		// keep (PromptUntickOpenWindow) in place of the question above
		private async void RemoveApplicationEntry(string title, IReadOnlyList<string> heldByGroups)
		{
			(string program, OtherProgramEntry entry) = this.ApplicationEntryOf(title);
			if (entry == null)
			{
				// The entry went meanwhile (renamed or removed, another profile loaded)
				this.PushCharactersToView();
				return;
			}

			bool programGoes = (this._configuration.GetOtherProgramPreview(program) == OtherProgramPreview.WithEntry) && !this.ProgramHasEntryRows(program, entry);
			int loads = this._profileLoads;
			bool yes = ((heldByGroups != null) && (heldByGroups.Count > 0)) ? this.View.PromptUntickOpenWindow(entry.Name, heldByGroups, programGoes ? program : null)
				: programGoes ? this.View.PromptRemoveLastOtherProgramEntry(entry.Name, program) : this.View.PromptRemoveOtherProgramEntry(entry.Name);
			if (!yes || (loads != this._profileLoads))
			{
				// No, or a profile was loaded while the question was open: the answer was for the entry of the profile that was left
				return;
			}

			OtherProgramConfiguration record = (this._configuration.OtherPrograms ?? new List<OtherProgramConfiguration>())
				.FirstOrDefault(candidate => (candidate?.Entries != null) && candidate.Entries.Any(listed => ReferenceEquals(listed, entry)));
			if (record == null)
			{
				this.PushCharactersToView();
				return;
			}

			record.Entries.RemoveAll(listed => ReferenceEquals(listed, entry));
			if (programGoes)
			{
				// As "Remove the program…" removes it: off the list, with its record
				this._configuration.RemoveExecutableToPreview(program);
			}

			this.View.CloseCharacterOther(title);
			await this.SaveOtherPrograms(false, true);
		}

		private static string CharactersText(string name, string english, params object[] args)
		{
			string text = LocalizationExtensions.GetString("MainForm.ContentTabControl.CharactersTabPage." + name, english);
			return (args.Length > 0) ? LocalizationExtensions.Format(text, english, args) : text;
		}
	}
}
