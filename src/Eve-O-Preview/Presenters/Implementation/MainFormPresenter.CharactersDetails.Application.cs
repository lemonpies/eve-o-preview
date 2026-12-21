using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The "Other…" window of an application row, another program's window (GUI G7 step 2; design note 2.3): what the row is (an entry's,
	// or a program's windows without an entry) for the window to show. Removing an entry from its row:
	// MainFormPresenter.CharactersDetails.ApplicationProgram.cs. The window's other edits (the entry's fields, a new entry for its window,
	// the program's Preview, removing the program) went: the drawn More settings window raises none of them
	public partial class MainFormPresenter
	{
		// The listed programs other than EVE's (its windows are EVE clients), as the profile spells them
		private List<string> ListedOtherPrograms()
		{
			return this._configuration.GetExecutablesToPreview()
				.Where(program => !string.IsNullOrWhiteSpace(program) && !MainFormPresenter.IsEveProgram(program))
				.ToList();
		}

		// The entry whose row the title is: a usable entry of a listed program (as KnownCharacters lists the rows and the resolver
		// names the windows), by its name exactly; (null, null) when the title is no entry's
		private (string Program, OtherProgramEntry Entry) ApplicationEntryOf(string title)
		{
			List<string> listed = this.ListedOtherPrograms();
			return WindowIdentity.UsableEntries(this._configuration.OtherPrograms)
				.FirstOrDefault(usable => string.Equals(usable.Entry.Name, title, StringComparison.Ordinal)
					&& listed.Any(program => string.Equals(program.Trim(), (usable.Program ?? "").Trim(), StringComparison.OrdinalIgnoreCase)));
		}

		// What a row is for its "Other…" window: null for an EVE client's title; an entry's copy for an entry's row; for any other
		// title, a program's windows without an entry: the program when the title is its name (its windows on "every window", in
		// any case: the resolver spells it as Windows does), else a window by its title, whose program the row doesn't tell (null).
		// Preview is the program's Preview setting, when the program is known
		private ApplicationDetails ApplicationDetailsOf(string title)
		{
			if (string.IsNullOrEmpty(title) || (KnownCharacters.KindOf(title) != KnownCharacterKind.OtherProgram))
			{
				return null;
			}

			(string program, OtherProgramEntry entry) = this.ApplicationEntryOf(title);
			if (entry != null)
			{
				return new ApplicationDetails { Program = program, Entry = entry.Clone(), Preview = this._configuration.GetOtherProgramPreview(program) };
			}

			string owner = this.ListedOtherPrograms().FirstOrDefault(listed => string.Equals(WindowIdentity.ProgramKey(listed.Trim()), title, StringComparison.OrdinalIgnoreCase));
			bool programWindows = owner != null;
			return new ApplicationDetails
			{
				Program = owner,
				IsProgramWindows = programWindows,
				Preview = (owner != null) ? this._configuration.GetOtherProgramPreview(owner) : OtherProgramPreview.MainWindowOnly
			};
		}

		// Whether the new entry takes the window it was made from (its app window, or else its title contains, as the resolver
		// matches), so that window goes by the entry's name from now on
		private static bool NewEntryTakesItsWindow(NewEntryChoice choice, IEnumerable<OtherProgramWindow> windows)
		{
			OtherProgramWindow window = windows.FirstOrDefault(candidate => string.Equals(candidate.Title, choice.WindowTitle, StringComparison.Ordinal));
			OtherProgramEntry entry = new OtherProgramEntry
			{
				TitleContains = choice.TitleContains ?? "",
				AppWindow = string.IsNullOrWhiteSpace(choice.AppWindow) ? null : choice.AppWindow.Trim()
			};
			return (window != null) && WindowIdentity.Matches(entry, window.Title, window.AppId);
		}
	}
}
