using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The "Other…" window of an application row, part 2 (GUI G7 step 3): what was left only on the Other programs page before it
	// went, through the page's own edits (MainFormPresenter.OtherPrograms.cs).
	// - The program's Preview setting (only windows with an entry, every window, main window only), the program's and not the row's:
	//   on every row whose program is known (SetOtherProgramPreview, the page's check, and its save, SaveOtherPrograms). On a row of the
	//   program's windows without an entry a change names those windows anew (no preview, the program's name, or each main window's
	//   title), so the row no longer stands for them: the player is asked first, and the window closes on Yes. An entry's row stays.
	//   "Only windows with an entry" needs an entry first: a program on it without one would never have a row.
	// - "Remove this entry…" (an entry's row) and "Remove the program…" (any row whose program is known): the page's questions, asked
	//   here with the profile-load guard, and the page's clean-up (the entry or the program and its record go; the settings saved under
	//   their names stay in the profile). The window closes: what it showed is gone. The last entry of a program on "only windows with
	//   an entry" takes the program with it, for the same reason.
	// - A row that goes by its window title ("main window only") doesn't tell its program: when its window opens for an open row, the
	//   program is found once from the open window (WindowsOfProgramWithTitle) and kept while the window is open (_windowPrograms)
	public partial class MainFormPresenter
	{
		// The program found for an open window that goes by its title, by that title; a title leaves when its window closes
		// (RemoveThumbnails). Guarded by _openClients' lock, as the titles that are open
		private readonly Dictionary<string, string> _windowPrograms = new Dictionary<string, string>(StringComparer.Ordinal);

		private void InitApplicationProgram()
		{
			this.View.ApplicationPreviewChanged = this.UserEdit<string, OtherProgramPreview>(this.SaveApplicationPreview);
			this.View.ApplicationEntryRemoveRequested = this.UserEdit<string>(this.RemoveApplicationEntry);
			this.View.ApplicationProgramRemoveRequested = this.UserEdit<string>(this.RemoveApplicationProgram);
			this.View.ApplicationProgramRequested = this.UserEdit<string>(this.FindApplicationProgram);
		}

		// The program found for an open window by this title (FindApplicationProgram), as the profile lists it; null when none was
		// found, the window closed, or the program isn't listed any more
		private string WindowProgramOf(string title)
		{
			string program;
			lock (this._openClients)
			{
				if (!this._windowPrograms.TryGetValue(title, out program) || !this._openClients.Contains(title))
				{
					return null;
				}
			}

			return this.ListedOtherPrograms().FirstOrDefault(listed => string.Equals(listed.Trim(), program, StringComparison.OrdinalIgnoreCase));
		}

		// The windows that closed: the programs found for them go too
		private void ForgetWindowPrograms(IEnumerable<string> titles)
		{
			lock (this._openClients)
			{
				foreach (string title in titles)
				{
					this._windowPrograms.Remove(title);
				}
			}
		}

		// The "Other…" window of an open row that goes by its window title was made: its program is found from its open window (one look
		// at the listed programs' windows, "main window only" ones first) and the rows are pushed, so the window shows the program's
		// settings. Nothing for any other row, or when no listed program has a window of that title
		private void FindApplicationProgram(string title)
		{
			ApplicationDetails application = this.ApplicationDetailsOf(title);
			if ((application == null) || (application.Entry != null) || (application.Program != null) || !this.OpenClientTitles().Contains(title, StringComparer.Ordinal))
			{
				return;
			}

			this.WindowsOfProgramWithTitle(title, out string program);
			if (program == null)
			{
				return;
			}

			lock (this._openClients)
			{
				this._windowPrograms[title] = program.Trim();
			}

			this.PushCharactersToView();
		}

		// The program's Preview setting from an application row's window. On a row of the program's windows without an entry the change
		// names those windows anew, so the row no longer stands for them: the player is asked first (ConfirmApplicationRowGoes), and on
		// Yes its window closes
		private async void SaveApplicationPreview(string title, OtherProgramPreview preview)
		{
			ApplicationDetails application = this.ApplicationDetailsOf(title);
			string program = application?.Program;
			if ((program == null) || (this._configuration.GetOtherProgramPreview(program) == preview))
			{
				// Not a row of a known program (any more), or no change: the window shows the rows as they are
				this.PushCharactersToView();
				return;
			}

			bool rowGoes = application.Entry == null;
			if ((rowGoes && !this.ConfirmApplicationRowGoes(title, program, preview)) || !this.SetOtherProgramPreview(program, preview))
			{
				// Refused, or No: the window shows the setting as it is
				this.PushCharactersToView();
				return;
			}

			if (rowGoes)
			{
				this.View.CloseCharacterOther(title);
			}

			await this.SaveOtherPrograms(false);
		}

		// Before a Preview pick takes the row of the program's windows without an entry away (a pick, or a turn of the mouse wheel over
		// the list, took it at once). "Only windows with an entry" for a program with no entry is refused with the reason: none of its
		// windows would get a preview, and the program would have no row left whose window shows its settings (finding 2). Any other such
		// pick asks (No is the default), saying what happens and where the setting is found again. False: nothing is to change (refused,
		// No, a profile loaded while the question was open, or the row's program no longer known, as when a window by its title closed
		// meanwhile)
		private bool ConfirmApplicationRowGoes(string title, string program, OtherProgramPreview preview)
		{
			bool noPreview = preview == OtherProgramPreview.WithEntry;
			if (noPreview && !this.ProgramHasEntryRows(program, null))
			{
				this.View.ShowMessage(MainFormPresenter.CharactersText("ApplicationPreviewNeedsEntry",
					"{0} has no entry, so with \"Only windows with an entry\" none of its windows would get a preview and it would have no row here. Make an entry for one of its windows first (Create a permanent entry for this window), or remove the program (Remove the program…).", program));
				return false;
			}

			int loads = this._profileLoads;
			if (!this.View.PromptApplicationRowGoes(program, noPreview) || (loads != this._profileLoads))
			{
				return false;
			}

			return string.Equals(this.ApplicationDetailsOf(title)?.Program, program, StringComparison.Ordinal);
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

		// "Remove the program…" of a row whose program is known, after the page's question (No is its default): the program leaves the
		// list with its record and entries, as on the page. The window closes
		private async void RemoveApplicationProgram(string title)
		{
			string program = this.ApplicationDetailsOf(title)?.Program;
			if (program == null)
			{
				this.PushCharactersToView();
				return;
			}

			if (!this.RemoveOtherProgram(program, out bool hadEntries))
			{
				return;
			}

			this.View.CloseCharacterOther(title);
			await this.SaveOtherPrograms(false, hadEntries);
		}

		private static string CharactersText(string name, string english, params object[] args)
		{
			string text = LocalizationExtensions.GetString("MainForm.ContentTabControl.CharactersTabPage." + name, english);
			return (args.Length > 0) ? LocalizationExtensions.Format(text, english, args) : text;
		}
	}
}
