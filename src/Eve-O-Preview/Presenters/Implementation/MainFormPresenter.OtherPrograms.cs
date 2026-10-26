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
	// The Other programs tab: the programs of ExecutablesToPreview, each one's Preview setting and entries
	// (OtherPrograms), and moving settings saved under a window title to an entry. Every edit is saved at once, as in the
	// other tabs, and the windows are named again (OtherProgramsChanged, see ThumbnailManager.RefreshOtherPrograms).
	public partial class MainFormPresenter
	{
		// The program whose detail the tab shows
		private string _selectedOtherProgram;

		private static string EveProgram => Services.Implementation.ProcessMonitor.EVE_PROCESS_NAME;

		private void WireOtherProgramsTab()
		{
			this.View.OtherProgramSelected = this.UserEdit<string>(this.SelectOtherProgram);
			this.View.OtherProgramAddRequested = this.UserEdit(this.AddOtherProgram);
			this.View.OtherProgramRemoveRequested = this.UserEdit<string>(this.RemoveOtherProgram);
			this.View.OtherProgramPreviewChanged = this.UserEdit<string, OtherProgramPreview>(this.SaveOtherProgramPreview);
			this.View.OtherProgramEntryAddRequested = this.UserEdit<string>(this.AddOtherProgramEntry);
			this.View.OtherProgramEntryRemoveRequested = this.UserEdit<string, int>(this.RemoveOtherProgramEntry);
			this.View.OtherProgramEntryChanged = this.UserEdit<string, int, OtherProgramEntry>(this.SaveOtherProgramEntry);
			this.View.OtherProgramNewEntryFromWindowRequested = this.UserEdit<string>(this.NewOtherProgramEntryFromWindow);
		}

		private static string OtherProgramsText(string name, string english, params object[] args)
		{
			string text = LocalizationExtensions.GetString("MainForm.ContentTabControl.OtherProgramsTabPage." + name, english);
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

		// The program list, the selected program's detail and the client labels
		private void PushOtherProgramsToView()
		{
			using IDisposable push = this.PushingToView();

			IReadOnlyList<string> programs = this._configuration.GetExecutablesToPreview();
			if ((this._selectedOtherProgram == null) || !programs.Any(program => string.Equals(program, this._selectedOtherProgram, StringComparison.OrdinalIgnoreCase)))
			{
				// The first program that isn't EVE's, if any
				this._selectedOtherProgram = programs.FirstOrDefault(program => !MainFormPresenter.IsEveProgram(program)) ?? (programs.Count > 0 ? programs[0] : null);
			}

			this.View.SetClientLabels(this.ClientLabels());
			this.View.SetOtherPrograms(programs, programs.FirstOrDefault(MainFormPresenter.IsEveProgram) ?? MainFormPresenter.EveProgram, this._selectedOtherProgram);
			this.PushOtherProgramDetail();
		}

		private void PushOtherProgramDetail()
		{
			using IDisposable push = this.PushingToView();

			if (this._selectedOtherProgram == null)
			{
				this.View.SetOtherProgramDetail(null, false, OtherProgramPreview.MainWindowOnly, new List<OtherProgramEntry>());
				return;
			}

			// EVE's program has no settings here (a record a hand edit gave it is never read)
			bool isEve = MainFormPresenter.IsEveProgram(this._selectedOtherProgram);
			OtherProgramConfiguration record = isEve ? null : this._configuration.GetOtherProgram(this._selectedOtherProgram);
			this.View.SetOtherProgramDetail(this._selectedOtherProgram, isEve,
				OtherProgramPreviews.Effective(record?.Preview ?? OtherProgramPreview.MainWindowOnly),
				(record?.Entries ?? new List<OtherProgramEntry>()).Where(entry => entry != null).Select(entry => entry.Clone()).ToList());
		}

		private static bool IsEveProgram(string program)
		{
			return Services.Implementation.ProcessMonitor.IsEveProcessName((program ?? "").Trim());
		}

		private void SelectOtherProgram(string program)
		{
			this._selectedOtherProgram = program;
			this.PushOtherProgramDetail();
		}

		// A running program, or one typed in, becomes a previewed program. Its windows get a preview only with an entry
		// (the default for a program added here), until its Preview setting says otherwise
		private async void AddOtherProgram()
		{
			int loads = this._profileLoads;
			IReadOnlyList<string> listed = this._configuration.GetExecutablesToPreview();
			List<string> running = this._processMonitor.GetProgramsWithWindows()
				.Where(program => !listed.Any(name => string.Equals(name, program, StringComparison.OrdinalIgnoreCase)))
				.ToList();

			string typed = this.View.PromptAddProgram(running);
			if (string.IsNullOrWhiteSpace(typed) || (loads != this._profileLoads))
			{
				return;
			}

			string name = this.ProgramNameOrNull(typed, running);
			if (name == null)
			{
				return;
			}

			string existing = listed.FirstOrDefault(program => string.Equals(program, name, StringComparison.OrdinalIgnoreCase));
			if (existing != null)
			{
				this._selectedOtherProgram = existing;
				this.PushOtherProgramsToView();
				return;
			}

			if (this.ProgramNameIsEntryName(name))
			{
				return;
			}

			if (!MainFormPresenter.IsEveProgram(name) && !this.NoticeIfNotRunning(name, running, loads))
			{
				return;
			}

			if (MainFormPresenter.IsEveProgram(name))
			{
				// EVE's program was taken out by a hand edit: back in, as it was (no record, clients by title)
				this._configuration.AddExecutableToPreview(name);
			}
			else
			{
				this.AddProgramShowingEntriesOnly(name);
			}

			this._selectedOtherProgram = name;
			await this.SaveOtherPrograms(false);
		}

		// A program name as "Add program…" and Application… of "+ Add…" take it, picked or typed: trimmed, without ".exe", and
		// spelled as the running program of that name in any case is (running: the names the dialog offered, process names as
		// Windows gives them). The resolver keys the program's windows by that spelling and every setting keys a name exactly,
		// so a typed "discord" for Discord.exe is added as "Discord". Null, with the reason shown, when it can't be a process
		// name (empty, or a character a file name can't have)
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

		// A program new to the list that isn't running now is added as typed, and the add says so: nothing here can tell how
		// Windows spells a program that isn't running, and its windows go by that spelling. A program on "every window" spelled
		// otherwise (a typed "discord" for Discord.exe) gets a row in the profile's spelling while it is closed, whose hotkey,
		// Hide preview and group place its windows never read, and a second row once it runs (the limit is said, not removed;
		// keying the windows by the profile's spelling would be the resolver's, WindowIdentity.Resolve). False when a profile
		// was loaded while the notice showed: the add stops
		private bool NoticeIfNotRunning(string program, IEnumerable<string> running, int loads)
		{
			if ((running ?? Enumerable.Empty<string>()).Any(name => string.Equals(name, program, StringComparison.OrdinalIgnoreCase)))
			{
				return true;
			}

			const string english = "\"{0}\" isn't running, so it is added as typed. If Windows spells it otherwise (Task Manager, Details tab, without .exe; " +
				"capitals count), remove it and add it again while it runs: in Every window mode, the settings of its \"(other windows)\" row wouldn't reach its windows.";
			this.View.ShowMessage(MainFormPresenter.OtherProgramsText("ProgramNotRunning", english, program));
			return loads == this._profileLoads;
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

		// EVE's program stays: it can't be removed here
		private async void RemoveOtherProgram(string program)
		{
			if (string.IsNullOrEmpty(program) || MainFormPresenter.IsEveProgram(program))
			{
				return;
			}

			int loads = this._profileLoads;
			int entries = this._configuration.GetOtherProgram(program)?.Entries?.Count ?? 0;
			if (!this.View.PromptRemoveOtherProgram(program, entries) || (loads != this._profileLoads))
			{
				return;
			}

			this._configuration.RemoveExecutableToPreview(program);
			this._selectedOtherProgram = null;
			await this.SaveOtherPrograms(false, entries > 0);
		}

		private async void SaveOtherProgramPreview(string program, OtherProgramPreview preview)
		{
			if (string.IsNullOrEmpty(program) || MainFormPresenter.IsEveProgram(program) || (this._configuration.GetOtherProgramPreview(program) == preview))
			{
				return;
			}

			this.OtherProgramRecord(program).Preview = preview;
			await this.SaveOtherPrograms(false);
		}

		// A new entry, with a free name and nothing to match yet (an empty "title contains" matches no window)
		private async void AddOtherProgramEntry(string program)
		{
			if (string.IsNullOrEmpty(program) || MainFormPresenter.IsEveProgram(program))
			{
				return;
			}

			int loads = this._profileLoads;
			bool onlyWithEntry = this.AskOnlyWindowsWithEntry(program);
			if (loads != this._profileLoads)
			{
				return;
			}

			OtherProgramConfiguration record = this.OtherProgramRecord(program);
			record.Entries.Add(new OtherProgramEntry { Name = this.FreeEntryName(MainFormPresenter.OtherProgramsText("NewEntryName", "Entry")) });
			if (onlyWithEntry)
			{
				record.Preview = OtherProgramPreview.WithEntry;
			}
			await this.SaveOtherPrograms(false, true);
		}

		// At a program's first entry, on "main window only (as before)": ask whether to show only its windows that have an
		// entry (the design rule; see WindowIdentity.OffersEntryMode). Asked once: its next entries aren't its first
		private bool AskOnlyWindowsWithEntry(string program)
		{
			OtherProgramConfiguration record = this._configuration.GetOtherProgram(program);
			int entries = record?.Entries?.Count(entry => entry != null) ?? 0;
			return WindowIdentity.OffersEntryMode(record, entries) && this.View.PromptOnlyWindowsWithEntry(program);
		}

		// The settings saved under the entry's name stay in the profile, as a removed cycle group member's do
		private async void RemoveOtherProgramEntry(string program, int index)
		{
			OtherProgramConfiguration record = this._configuration.GetOtherProgram(program);
			if ((record?.Entries == null) || (index < 0) || (index >= record.Entries.Count))
			{
				return;
			}

			record.Entries.RemoveAt(index);
			await this.SaveOtherPrograms(false, true);
		}

		// An edit of an entry's row. A new name must be free (see WindowIdentity.ProblemWithEntryName); the entry's settings
		// go with it, since the name is their key
		private async void SaveOtherProgramEntry(string program, int index, OtherProgramEntry edited)
		{
			OtherProgramConfiguration record = MainFormPresenter.IsEveProgram(program) ? null : this._configuration.GetOtherProgram(program);
			if ((record?.Entries == null) || (index < 0) || (index >= record.Entries.Count) || (edited == null))
			{
				this.PushOtherProgramDetail();
				return;
			}

			OtherProgramEntry entry = record.Entries[index];
			string oldName = entry.Name;
			bool renamed = !string.Equals(edited.Name, oldName, StringComparison.Ordinal);
			// The settings go along only from a name that was this entry's own: not one the resolver left out (an EVE
			// client's, a program's, another entry's, as a hand edit can give), whose settings belong to that one
			bool oldNameUsable = WindowIdentity.ProblemWithEntryName(oldName, this._configuration.OtherPrograms, entry, this._configuration.GetExecutablesToPreview()) == EntryNameProblem.None;
			if (renamed)
			{
				string problem = this.EntryNameProblemText(edited.Name, entry);
				if (problem != null)
				{
					this.View.ShowMessage(problem);
					this.PushOtherProgramDetail();
					return;
				}
			}

			entry.Name = edited.Name;
			entry.TitleContains = edited.TitleContains ?? "";
			entry.AppWindow = string.IsNullOrWhiteSpace(edited.AppWindow) ? null : edited.AppWindow.Trim();
			entry.KeepUntilClosed = edited.KeepUntilClosed;
			entry.Background = edited.Background;
			entry.RestorePosition = edited.RestorePosition;

			bool moved = renamed && oldNameUsable && this._configuration.MoveClientSettings(oldName, entry.Name);
			await this.SaveOtherPrograms(moved, renamed);
		}

		// "New entry from window…": an entry for one of the program's open windows, and, if the player says so, the settings
		// saved under that window's title moved to it (the "Wanderer - Google Chrome" in group 2 becomes "Wanderer")
		private async void NewOtherProgramEntryFromWindow(string program)
		{
			if (string.IsNullOrEmpty(program) || MainFormPresenter.IsEveProgram(program))
			{
				return;
			}

			List<OtherProgramWindow> windows = this.ProgramWindowsForEntry(program);
			if (windows.Count == 0)
			{
				this.View.ShowMessage(MainFormPresenter.OtherProgramsText("NoWindows", "{0} has no open window.", program));
				return;
			}

			int loads = this._profileLoads;
			NewEntryChoice choice = this.View.PromptNewEntryFromWindow(program, windows,
				title => this.FreeEntryName(WindowIdentity.SuggestMatch(title)),
				name => this.EntryNameProblemText(name, null));
			if ((choice == null) || (loads != this._profileLoads) || (this.EntryNameProblemText(choice.Name, null) != null))
			{
				return;
			}

			if (this.AddEntryFromChoice(program, false, choice, loads, out bool moved))
			{
				await this.SaveOtherPrograms(moved, true);
			}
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

		// The entry a "New entry from window…" or Application… of "+ Add…" answer makes, once its name passed the checks. At a
		// listed program's first entry the player is asked whether to show only its windows with an entry
		// (AskOnlyWindowsWithEntry); a program new to the list (newProgram) is added showing only those, as "Add program…" adds
		// it. The entry has a new entry's defaults (keep until closed, the placeholder, its position not restored). False: the
		// profile was loaded meanwhile, and nothing was changed. moved: the settings saved under the window's title went to it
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

		// The program's record, made if it has none. A program listed before this tab existed keeps "main window only (as
		// before)" until its Preview setting is changed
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

			this.PushOtherProgramsToView();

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
