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
	// saved under a window title to an entry. Since GUI G7 their windows are rows of the Characters page: Application… of "+ Add…"
	// (MainFormPresenter.Characters.cs) adds a program and its entry, and an application row's "Other…" window edits the entry, makes
	// one for its window, sets the program's Preview and removes an entry or the program (MainFormPresenter.CharactersDetails.Application*.cs).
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

		// A program name as Application… of "+ Add…" takes it, picked or typed: trimmed, without ".exe", and spelled as the running
		// program of that name in any case is (running: the names the dialog offered, process names as Windows gives them). The
		// resolver keys the program's windows by that spelling and every setting keys a name exactly, so a typed "discord" for
		// Discord.exe is added as "Discord". Null, with the reason shown, when it can't be a process name (empty, or a character a
		// file name can't have)
		private string ProgramNameOrNull(string typed, IEnumerable<string> running)
		{
			string name = (typed ?? "").Trim();
			if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			{
				name = name.Substring(0, name.Length - 4).Trim();
			}

			if ((name.Length == 0) || (name.IndexOfAny(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) >= 0))
			{
				this.View.ShowMessage(MainFormPresenter.OtherProgramsText("ProgramNameInvalid", "\"{0}\" isn't a program name.", name));
				return null;
			}

			return (running ?? Enumerable.Empty<string>()).FirstOrDefault(program => string.Equals(program, name, StringComparison.OrdinalIgnoreCase)) ?? name;
		}

		// A program new to the list whose windows without an entry would go by its name, which an entry has: refused, with the
		// reason shown
		private bool ProgramNameIsEntryName(string name)
		{
			if (!WindowIdentity.UsableEntries(this._configuration.OtherPrograms).Any(usable => string.Equals(usable.Entry.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
			{
				return false;
			}

			this.View.ShowMessage(MainFormPresenter.OtherProgramsText("ProgramIsEntryName", "An entry is called \"{0}\". Rename that entry first.", name));
			return true;
		}

		// A program added to the list shows only its windows that have an entry (the default for a program added here)
		private void AddProgramShowingEntriesOnly(string program)
		{
			this._configuration.AddExecutableToPreview(program);
			this.OtherProgramRecord(program).Preview = OtherProgramPreview.WithEntry;
		}

		// "Remove program", after the question (No is its default): the program leaves the list with its record and entries; the
		// settings saved under their names stay in the profile. EVE's program can't be removed. False: nothing was removed (the answer
		// was No, or a profile was loaded while the question was open). The caller saves (SaveOtherPrograms), entriesChanged when
		// hadEntries
		private bool RemoveOtherProgram(string program, out bool hadEntries)
		{
			hadEntries = false;
			if (string.IsNullOrEmpty(program) || MainFormPresenter.IsEveProgram(program))
			{
				return false;
			}

			int loads = this._profileLoads;
			int entries = this._configuration.GetOtherProgram(program)?.Entries?.Count ?? 0;
			if (!this.View.PromptRemoveOtherProgram(program, entries) || (loads != this._profileLoads))
			{
				return false;
			}

			hadEntries = entries > 0;
			return this._configuration.RemoveExecutableToPreview(program);
		}

		// A program's Preview setting, as the Other programs page set it: not for EVE's program, and nothing when it is the same. False:
		// nothing changed. The caller saves (SaveOtherPrograms)
		private bool SetOtherProgramPreview(string program, OtherProgramPreview preview)
		{
			if (string.IsNullOrEmpty(program) || MainFormPresenter.IsEveProgram(program) || (this._configuration.GetOtherProgramPreview(program) == preview))
			{
				return false;
			}

			this.OtherProgramRecord(program).Preview = preview;
			return true;
		}

		// At a program's first entry, on "main window only (as before)": ask whether to show only its windows that have an
		// entry (the design rule; see WindowIdentity.OffersEntryMode). Asked once: its next entries aren't its first
		private bool AskOnlyWindowsWithEntry(string program)
		{
			OtherProgramConfiguration record = this._configuration.GetOtherProgram(program);
			int entries = record?.Entries?.Count(entry => entry != null) ?? 0;
			return WindowIdentity.OffersEntryMode(record, entries) && this.View.PromptOnlyWindowsWithEntry(program);
		}

		// An entry's edit as an application row's "Other…" window makes it (GUI G7 step 2; the Other programs page's edit of an entry's
		// row until step 3): the name, title contains, app window, keep until closed, background and restore position, taken into the
		// entry. A new name must be free (see WindowIdentity.ProblemWithEntryName): false, with the reason shown, and nothing changed.
		// The entry's settings go with a new name, since the name is their key (moved). The caller saves (SaveOtherPrograms)
		private bool ApplyOtherProgramEntryEdit(OtherProgramEntry entry, OtherProgramEntry edited, out bool renamed, out bool moved)
		{
			string oldName = entry.Name;
			renamed = !string.Equals(edited.Name, oldName, StringComparison.Ordinal);
			moved = false;
			// The settings go along only from a name that was this entry's own: not one the resolver left out (an EVE
			// client's, a program's, another entry's, as a hand edit can give), whose settings belong to that one
			bool oldNameUsable = WindowIdentity.ProblemWithEntryName(oldName, this._configuration.OtherPrograms, entry, this._configuration.GetExecutablesToPreview()) == EntryNameProblem.None;
			if (renamed)
			{
				string problem = this.EntryNameProblemText(edited.Name, entry);
				if (problem != null)
				{
					this.View.ShowMessage(problem);
					return false;
				}
			}

			entry.Name = edited.Name;
			entry.TitleContains = edited.TitleContains ?? "";
			entry.AppWindow = string.IsNullOrWhiteSpace(edited.AppWindow) ? null : edited.AppWindow.Trim();
			entry.KeepUntilClosed = edited.KeepUntilClosed;
			entry.Background = edited.Background;
			entry.RestorePosition = edited.RestorePosition;

			moved = renamed && oldNameUsable && this._configuration.MoveClientSettings(oldName, entry.Name);
			return true;
		}

		// A program's open windows for a new entry, in one look (GetProgramWindows). Settings are moved only from a plain page
		// title: not a name something else goes by (an EVE client's, a program's, another entry's, such as a web app window
		// titled exactly like an entry), whose settings aren't this window's
		private List<OtherProgramWindow> ProgramWindowsForEntry(string program)
		{
			return this._processMonitor.GetProgramWindows(program)
				.Select(window => new OtherProgramWindow(window.Title, window.AppId, this.IsPlainWindowTitle(window.Title) && this._configuration.HasClientSettings(window.Title)))
				.ToList();
		}

		// The entry an Application… of "+ Add…" or "Create a permanent entry for this window" answer makes, once its name passed the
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
		// list (Application… of "+ Add…"), whose name counts as a program's already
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
		// (Application… of "+ Add…"), whose name an entry can't have either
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
