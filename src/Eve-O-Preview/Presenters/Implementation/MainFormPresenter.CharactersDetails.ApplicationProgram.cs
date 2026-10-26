using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The "Other…" window of an application row, part 2 (GUI G7 step 3): what was left only on the Other programs page before it
	// went, through the page's own edits (MainFormPresenter.OtherPrograms.cs).
	// - The program's Preview setting (only windows with an entry, every window, main window only), the program's and not the row's:
	//   on every row whose program is known (SetOtherProgramPreview, the page's check, and its save, SaveOtherPrograms). On a row of the
	//   program's windows without an entry a change names those windows anew (no preview, the program's name, or each main window's
	//   title), so the row no longer stands for them: its window closes and says why. An entry's row stays.
	// - "Remove this entry…" (an entry's row) and "Remove the program…" (any row whose program is known): the page's questions, asked
	//   here with the profile-load guard, and the page's clean-up (the entry or the program and its record go; the settings saved under
	//   their names stay in the profile). The window closes: what it showed is gone.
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
		// names those windows anew, so the row no longer stands for them: its window closes, then says why
		private async void SaveApplicationPreview(string title, OtherProgramPreview preview)
		{
			ApplicationDetails application = this.ApplicationDetailsOf(title);
			string program = application?.Program;
			if (!this.SetOtherProgramPreview(program, preview))
			{
				// Not a row of a known program (any more), or no change: the window shows the rows as they are
				this.PushCharactersToView();
				return;
			}

			bool rowGoes = application.Entry == null;
			if (rowGoes)
			{
				this.View.CloseCharacterOther(title);
			}

			await this.SaveOtherPrograms(false);
			if (rowGoes)
			{
				this.View.ShowMessage((preview == OtherProgramPreview.WithEntry)
					? MainFormPresenter.CharactersText("ApplicationRowGoneNoPreview",
						"The windows of {0} without an entry get no preview now, so this row no longer stands for them. Settings saved under its name stay in the profile.", program)
					: MainFormPresenter.CharactersText("ApplicationRowGoneRenamed",
						"The windows of {0} without an entry go by another name now, so this row no longer stands for them. Settings saved under its name stay in the profile.", program));
			}
		}

		// "Remove this entry…" of an entry's row, after the page's question: the entry leaves its program; the settings saved under its
		// name stay in the profile (a row of its own while one does). The window closes
		private async void RemoveApplicationEntry(string title)
		{
			OtherProgramEntry entry = this.ApplicationEntryOf(title).Entry;
			if (entry == null)
			{
				// The entry went meanwhile (renamed or removed, another profile loaded)
				this.PushCharactersToView();
				return;
			}

			int loads = this._profileLoads;
			if (!this.View.PromptRemoveOtherProgramEntry(entry.Name) || (loads != this._profileLoads))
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
