using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The "Other…" window of an application row, another program's window (GUI G7 step 2; design note 2.3).
	// - An entry's row: the window shows the entry, and its edits go through the former Other programs page's edit of an entry
	//   (ApplyOtherProgramEntryEdit: a new name must be free, the settings go with it) and its save (SaveOtherPrograms: the profile
	//   saved, OtherProgramsChanged published, so ThumbnailManager.RefreshOtherPrograms names the windows again, and the rows
	//   pushed). A renamed entry's window follows its row (RetitleCharacterOther). Since step 3 (the page is gone) the window also
	//   sets the program's Preview and removes the entry or the program: MainFormPresenter.CharactersDetails.ApplicationProgram.cs.
	// - The row of a program's windows without an entry, where they bind ('s rows: an "every window" program's name, a "main window
	// only" window's title, or a setting under such a name): "Create a permanent entry for this window" goes through the same
	// guarded path as Application… of "+ Add…" took previously (ProgramWindowsForEntry, PromptNewEntryFromWindow or
	// PromptApplicationEntry, EntryNameProblemText, the profile-load guard after the dialog, AddEntryFromChoice). The program of a
	// window that goes by its title is found from the open window; never guessed or typed, so its settings can't go to an entry of
	// another program. The settings saved under the row's name move to the new entry only without loss: from a window title the
	// player kept ticked in the dialog, and only when the new entry takes that window (its match finds the window's title or app
	// ID), so the window goes by the entry's name from then on; never from an "every window" program's name, which its other
	// windows without an entry keep going by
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
		// any case: the resolver spells it as Windows does), else a window by its title, whose program is known only once its open
		// window was looked at (WindowProgramOf). Preview is the program's Preview setting, when the program is known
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
			owner ??= this.WindowProgramOf(title);
			return new ApplicationDetails
			{
				Program = owner,
				IsProgramWindows = programWindows,
				Preview = (owner != null) ? this._configuration.GetOtherProgramPreview(owner) : OtherProgramPreview.MainWindowOnly
			};
		}

		// An edit of an application row's entry in its "Other…" window, saved as the former Other programs page saved an edit of the entry's
		// row. A rename the page refused is refused with its message, and the rows are pushed so the window shows the entry as it is
		private async void SaveApplicationEntry(string title, OtherProgramEntry edited)
		{
			OtherProgramEntry entry = this.ApplicationEntryOf(title).Entry;
			if ((entry == null) || (edited == null))
			{
				// The entry went meanwhile (renamed or removed, another profile loaded)
				this.PushCharactersToView();
				return;
			}

			string oldName = entry.Name;
			if (!this.ApplyOtherProgramEntryEdit(entry, edited, out bool renamed, out bool moved))
			{
				this.PushCharactersToView();
				return;
			}

			if (renamed)
			{
				// The row goes by the new name: it stays selected, and its window follows it
				this.View.SelectCharacterOnNextPush(entry.Name);
				this.View.RetitleCharacterOther(oldName, entry.Name);
			}

			await this.SaveOtherPrograms(moved, renamed);
		}

		// "Create a permanent entry for this window" of a row of a program's windows without an entry
		private async void CreateApplicationEntry(string title)
		{
			ApplicationDetails application = this.ApplicationDetailsOf(title);
			if ((application == null) || (application.Entry != null))
			{
				// Not such a row (any more): the window shows the rows as they are
				this.PushCharactersToView();
				return;
			}

			int loads = this._profileLoads;
			string program = application.Program;
			List<OtherProgramWindow> windows = (program != null) ? this.ProgramWindowsForEntry(program) : this.WindowsOfProgramWithTitle(title, out program);
			if (program == null)
			{
				// A window by its title that isn't open (any more): nothing tells its program
				const string english = "Open this window first: its program is known only while it is open.";
				this.View.ShowMessage(LocalizationExtensions.GetString("MainForm.ContentTabControl.CharactersTabPage.ApplicationCreateEntryHint", english));
				return;
			}

			// The row's own window first: the dialog starts on the first window
			windows = windows.OrderBy(window => string.Equals(window.Title, title, StringComparison.Ordinal) ? 0 : 1).ToList();
			NewEntryChoice choice = (windows.Count > 0)
				? this.View.PromptNewEntryFromWindow(program, windows,
					windowTitle => this.FreeEntryName(WindowIdentity.SuggestMatch(windowTitle)),
					name => this.EntryNameProblemText(name, null))
				: this.View.PromptApplicationEntry(program, this.FreeEntryName(null), name => this.EntryNameProblemText(name, null));
			if ((choice == null) || (loads != this._profileLoads) || (this.EntryNameProblemText(choice.Name, null) != null))
			{
				return;
			}

			if (choice.MoveSettings && !MainFormPresenter.NewEntryTakesItsWindow(choice, windows))
			{
				// The window would go on by its title: its settings stay there, where it reads them
				choice.MoveSettings = false;
			}

			if (!this.AddEntryFromChoice(program, false, choice, loads, out bool moved))
			{
				return;
			}

			// The new entry's row takes the place of this one: selected, and the window shows it
			this.View.SelectCharacterOnNextPush(choice.Name);
			this.View.RetitleCharacterOther(title, choice.Name);
			await this.SaveOtherPrograms(moved, true);
		}

		// The listed program with an open window of this title, and its windows (one look at each program's windows until one has
		// it); programs on "main window only" first, whose windows without an entry go by their titles. Empty, and null, when none has
		private List<OtherProgramWindow> WindowsOfProgramWithTitle(string title, out string program)
		{
			IEnumerable<string> byTitleFirst = this.ListedOtherPrograms()
				.OrderBy(listed => (this._configuration.GetOtherProgramPreview(listed) == OtherProgramPreview.MainWindowOnly) ? 0 : 1);
			foreach (string listed in byTitleFirst)
			{
				List<OtherProgramWindow> windows = this.ProgramWindowsForEntry(listed);
				if (windows.Any(window => string.Equals(window.Title, title, StringComparison.Ordinal)))
				{
					program = listed;
					return windows;
				}
			}

			program = null;
			return new List<OtherProgramWindow>();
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
