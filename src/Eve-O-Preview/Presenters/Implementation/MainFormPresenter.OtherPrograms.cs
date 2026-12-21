using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Presenters
{
	// Other programs: the programs of ExecutablesToPreview, each one's Preview setting and entries (OtherPrograms), and moving settings
	// saved under a window title to an entry. Since GUI G7 their windows are rows of the Characters page: a tick or a drop on the Other
	// programs tab's list (MainFormPresenter.CharactersOpenWindows.cs) adds a program and its entry, and an application row's "Other…" window
	// removes an entry (MainFormPresenter.CharactersDetails.ApplicationProgram.cs).
	// The checks and edits here are the Other programs page's own, which step 3 took out: they are shared by those paths. Every edit is
	// saved at once and the windows are named again (OtherProgramsChanged, see ThumbnailManager.RefreshOtherPrograms).
	public partial class MainFormPresenter
	{
		private static string OtherProgramsText(string name, string english, params object[] args)
		{
			string text = LocalizationExtensions.GetString("MainForm.ContentTabControl." + MainForm.OtherProgramsLocaleSection + "." + name, english);
			return (args.Length > 0) ? LocalizationExtensions.Format(text, english, args) : text;
		}

		// How the settings window shows the names other programs' windows can have (see WindowIdentity.Labels): an entry as
		// "Entry name [process]" (GUI G7 step 1)
		private Dictionary<string, string> ClientLabels()
		{
			return WindowIdentity.Labels(this._configuration.OtherPrograms, this._configuration.GetExecutablesToPreview(),
				MainFormPresenter.OtherProgramsText("EntryLabel", "{0} [{1}]"),
				MainFormPresenter.OtherProgramsText("OtherWindowsLabel", "{0} (other windows)"));
		}

		private string ClientLabelOf(string key)
		{
			return ((key != null) && this.ClientLabels().TryGetValue(key, out string label)) ? label : key;
		}

		private static bool IsEveProgram(string program)
		{
			return Services.Implementation.ProcessMonitor.IsEveProcessName((program ?? "").Trim());
		}

		// A program new to the list whose windows without an entry would go by its name, which an entry has: refused, silently (the
		// Characters page draws no message for it)
		private bool ProgramNameIsEntryName(string name)
		{
			return WindowIdentity.UsableEntries(this._configuration.OtherPrograms).Any(usable => string.Equals(usable.Entry.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
		}

		// A program added to the list shows only its windows that have an entry (the default for a program added here)
		private void AddProgramShowingEntriesOnly(string program)
		{
			this._configuration.AddExecutableToPreview(program);
			this.OtherProgramRecord(program).Preview = OtherProgramPreview.WithEntry;
		}

		// At a program's first entry, on "main window only (as before)": ask whether to show only its windows that have an
		// entry (the design rule; see WindowIdentity.OffersEntryMode). Asked once: its next entries aren't its first
		private bool AskOnlyWindowsWithEntry(string program)
		{
			OtherProgramConfiguration record = this._configuration.GetOtherProgram(program);
			int entries = record?.Entries?.Count(entry => entry != null) ?? 0;
			return WindowIdentity.OffersEntryMode(record, entries) && this.View.PromptOnlyWindowsWithEntry(program);
		}

		// The entry an open window's tick or drop or a "Create a permanent entry for this window" answer makes, once its name passed the
		// checks. At a listed program's first entry the player is asked whether to show only its windows with an entry
		// (AskOnlyWindowsWithEntry); a program new to the list (newProgram) is added showing only those. The entry has a new entry's
		// defaults (keep until closed, the placeholder, its position not restored). False: the profile was loaded meanwhile, and
		// nothing was changed. moved: the settings saved under the window's title went to it
		private bool AddEntryFromChoice(string program, bool newProgram, NewEntryChoice choice, int loads, out bool moved)
		{
			moved = false;
			// Judged before the new entry exists, against the names things go by now
			bool move = choice.MoveSettings && this.IsPlainWindowTitle(choice.WindowTitle);
			bool onlyWithEntry = !newProgram && this.AskOnlyWindowsWithEntry(program);
			if (loads != this._profileLoads)
			{
				return false;
			}

			if (newProgram)
			{
				this.AddProgramShowingEntriesOnly(program);
			}

			OtherProgramConfiguration record = this.OtherProgramRecord(program);
			record.Entries.Add(new OtherProgramEntry
			{
				Name = choice.Name,
				TitleContains = choice.TitleContains ?? "",
				AppWindow = string.IsNullOrWhiteSpace(choice.AppWindow) ? null : choice.AppWindow.Trim()
			});
			if (onlyWithEntry)
			{
				record.Preview = OtherProgramPreview.WithEntry;
			}

			moved = move && this._configuration.MoveClientSettings(choice.WindowTitle, choice.Name);
			return true;
		}

		// The program's record, made if it has none. A program listed before the Other programs page existed keeps "main window only
		// (as before)" until its Preview setting is changed
		private OtherProgramConfiguration OtherProgramRecord(string program)
		{
			OtherProgramConfiguration record = this._configuration.GetOtherProgram(program);
			if (record == null)
			{
				record = new OtherProgramConfiguration { Executable = program, Preview = OtherProgramPreview.MainWindowOnly };
				if (this._configuration.OtherPrograms == null)
				{
					this._configuration.OtherPrograms = new List<OtherProgramConfiguration>();
				}

				this._configuration.OtherPrograms.Add(record);
			}

			if (record.Entries == null)
			{
				record.Entries = new List<OtherProgramEntry>();
			}

			return record;
		}

		private bool IsPlainWindowTitle(string title)
		{
			return WindowIdentity.IsPlainTitle(title, this._configuration.OtherPrograms, this._configuration.GetExecutablesToPreview());
		}

		// "Entry", "Entry 2", …: a name no entry, program or EVE client has. newProgram: a program about to be added to the
		// list (an open window's tick or drop), whose name counts as a program's already
		private string FreeEntryName(string wanted, string newProgram = null)
		{
			string name = string.IsNullOrWhiteSpace(wanted) ? MainFormPresenter.OtherProgramsText("NewEntryName", "Entry") : wanted.Trim();
			if (name.Length > 40)
			{
				name = name.Substring(0, 40).Trim();
			}

			if (WindowIdentity.LooksLikeEve(name))
			{
				name = MainFormPresenter.OtherProgramsText("NewEntryName", "Entry");
			}

			string candidate = name;
			for (int number = 2; this.EntryNameProblemText(candidate, null, newProgram) != null; number++)
			{
				candidate = name + " " + number;
			}

			return candidate;
		}

		// Why a name can't be an entry's, in the window's language, or null. newProgram: a program about to be added to the list
		// (an open window's tick or drop), whose name an entry can't have either
		private string EntryNameProblemText(string name, OtherProgramEntry self, string newProgram = null)
		{
			IEnumerable<string> listed = this._configuration.GetExecutablesToPreview();
			if (newProgram != null)
			{
				listed = listed.Append(newProgram);
			}

			switch (WindowIdentity.ProblemWithEntryName(name, this._configuration.OtherPrograms, self, listed))
			{
				case EntryNameProblem.Empty:
					return MainFormPresenter.OtherProgramsText("NameEmpty", "An entry needs a name.");
				case EntryNameProblem.LooksLikeEve:
					return MainFormPresenter.OtherProgramsText("NameLooksLikeEve", "\"{0}\" is a name EVE clients have (\"EVE\", \"EVE - …\"). Pick another name.", name);
				case EntryNameProblem.ProgramName:
					return MainFormPresenter.OtherProgramsText("NameIsProgram", "\"{0}\" is a program's name. Pick another name.", name);
				case EntryNameProblem.Duplicate:
					return MainFormPresenter.OtherProgramsText("NameTaken", "Another entry is called \"{0}\". Pick another name.", name);
				default:
					return null;
			}
		}

		// Saves the other programs' settings and brings the window and the previews up to date. A record that says
		// nothing (main window only, no entries) is dropped: the profile writes OtherPrograms only when used.
		// settingsMoved: client settings went from one name to another (a hotkey, a cycle group member, a hidden preview)
		// entriesChanged: the set of entry names changed (added, removed, renamed, or a program with entries removed)
		private async System.Threading.Tasks.Task SaveOtherPrograms(bool settingsMoved, bool entriesChanged = false)
		{
			this._configuration.OtherPrograms?.RemoveAll(record => (record == null)
				|| ((record.Preview == OtherProgramPreview.MainWindowOnly) && ((record.Entries == null) || (record.Entries.Count == 0))));

			this._configurationStorage.Save();
			await this._mediator.Publish(new OtherProgramsChanged());

			// The Characters rows show the entries' labels and the settings a move took along; the groups' columns follow a
			// moved member (PushCycleGroupsToView pushes the rows too)
			if (settingsMoved || entriesChanged)
			{
				this.PushCycleGroupsToView();
			}
			else
			{
				this.PushCharactersToView();
			}

			if (settingsMoved)
			{
				await this.RefreshAllHotkeys();
			}
		}
	}
}
