using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.View;
using OpenWindowRead = (string Program, string Title, string AppId);

namespace EveOPreview.Presenters
{
	// The Characters page's Other programs tab: a picker of the windows that are open now. The read composes the two reads the Add program
	// dialog uses (IProcessMonitor.GetProgramsWithWindows, then GetProgramWindows of each program), so it takes nothing that isn't taken
	// already (a title and an app ID) and never lists EVE's own program: its clients are the characters of the other two tabs. A tick
	// makes the window an entry through the path Application… of "+ Add…" took before it was removed (AddEntryFromChoice,
	// SaveOtherPrograms), an untick takes the entry away through the path "Remove this entry…" takes (RemoveApplicationEntry), and a
	// window dragged onto a group is made an entry first (AddCycleGroupMembersFromPicker). The tab keeps no list of what EVE-O keeps: what
	// it shows as ticked is read from the entries the profile has
	public partial class MainFormPresenter
	{
		// The last read, as the monitor gave it, and the rows made from it with the profile's entries
		private List<OpenWindowRead> _openWindowsRead = new List<OpenWindowRead>();
		private IReadOnlyList<OpenWindowRow> _openWindows = Array.Empty<OpenWindowRow>();
		// A read is on its way: the view's timer asks again after the answer is shown, not while one is out
		private bool _openWindowsReading;

		// Test seam (as CharacterImportScanRunner): runs the read; tests run it at once and have the answer in the same turn
		internal Func<Func<List<OpenWindowRead>>, Task<List<OpenWindowRead>>> OpenWindowsRunner { get; set; } = work => Task.Run(work);

		// Two names of a program are one when they differ in case or padding only, as the profile's lists compare them
		private static bool IsSameProgram(string a, string b)
		{
			return string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);
		}

		private void InitOpenWindows()
		{
			this.View.OpenWindowsRefreshRequested = this.UserEdit(this.RefreshOpenWindows);
			this.View.OpenWindowTicked = this.UserEdit<string, string, bool>(this.TickOpenWindow);
		}

		// The windows of the programs that have one, EVE's and EVE-O's own left out by the monitor (and EVE's program once more here, by the
		// test the monitor uses). Windows with no title are no picker's row. Top first within a program is not kept: by program, then title
		internal List<OpenWindowRead> ReadOpenWindows()
		{
			List<OpenWindowRead> read = new List<OpenWindowRead>();
			if (this._processMonitor == null)
			{
				return read;
			}

			foreach (string program in this._processMonitor.GetProgramsWithWindows())
			{
				if (MainFormPresenter.IsEveProgram(program))
				{
					continue;
				}

				foreach ((IntPtr _, string title, string appId) in this._processMonitor.GetProgramWindows(program))
				{
					if (!string.IsNullOrWhiteSpace(title))
					{
						read.Add((program, title, appId));
					}
				}
			}

			return MainFormPresenter.DistinctOpenWindows(read)
				.OrderBy(window => window.Program, StringComparer.OrdinalIgnoreCase).ThenBy(window => window.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
		}

		// Two open windows of one program with one title (two "Untitled - Notepad") are one row, the first read kept: a tick finds its row by
		// program and title (TickOpenWindow), and the dialog keys its rows by them
		internal static List<OpenWindowRead> DistinctOpenWindows(IEnumerable<OpenWindowRead> read)
		{
			HashSet<(string, string)> seen = new HashSet<(string, string)>();
			List<OpenWindowRead> distinct = new List<OpenWindowRead>();
			foreach (OpenWindowRead window in read ?? Enumerable.Empty<OpenWindowRead>())
			{
				if (seen.Add(((window.Program ?? string.Empty).ToUpperInvariant(), window.Title ?? string.Empty)))
				{
					distinct.Add(window);
				}
			}

			return distinct;
		}

		// The tab is in front: one read, off the UI thread (it takes Windows' list of processes and every window's title, for each program,
		// which is not for the window's thread to wait for), and the rows shown when it is back. The reads use the monitor's two lists
		// and the static window walk only, and nothing of the monitor's own state: the same calls the dialogs make on the UI thread. The
		// view's timer asks again every few seconds while the tab is in front, so a program started after the page opened appears
		private async void RefreshOpenWindows()
		{
			if (this._openWindowsReading)
			{
				return;
			}

			this._openWindowsReading = true;
			int loads = this._profileLoads;
			try
			{
				List<OpenWindowRead> read = await this.OpenWindowsRunner(this.ReadOpenWindows);
				if (loads == this._profileLoads)
				{
					this.ApplyOpenWindows(read);
				}
			}
			finally
			{
				this._openWindowsReading = false;
			}
		}

		// Shows a read. Internal so the tests can show one without the worker
		internal void ApplyOpenWindows(List<OpenWindowRead> read)
		{
			this._openWindowsRead = MainFormPresenter.DistinctOpenWindows(read);
			this.PublishOpenWindows();
		}

		// The last read shown again with the entries the profile has now (an entry made or removed, a profile loaded)
		private void PublishOpenWindows()
		{
			using IDisposable push = this.PushingToView();
			List<OpenWindowRow> rows = this._openWindowsRead
				.Select(window => new OpenWindowRow(window.Program, window.Title, this.EntryNameOfOpenWindow(window.Program, window.Title, window.AppId)))
				.ToList();
			this._openWindows = rows;
			this.View.OpenWindows = rows;
		}

		// The name of the entry that takes this window now, as the resolver matches one (WindowIdentity.Matches, among the usable entries of
		// the window's program, which has to be on the list); null when none does
		private string EntryNameOfOpenWindow(string program, string title, string appId)
		{
			if (!this._configuration.GetExecutablesToPreview().Any(listed => MainFormPresenter.IsSameProgram(listed, program)))
			{
				return null;
			}

			return WindowIdentity.UsableEntries(this._configuration.OtherPrograms)
				.Where(usable => MainFormPresenter.IsSameProgram(usable.Program, program))
				.FirstOrDefault(usable => WindowIdentity.Matches(usable.Entry, title, appId)).Entry?.Name;
		}

		// A window was ticked (it becomes an entry) or unticked (its entry goes). The list is shown again as the profile has it after
		// either, so a question answered No, a refused name or a profile loaded meanwhile puts the tick back
		private async void TickOpenWindow(string program, string title, bool ticked)
		{
			OpenWindowRow row = this._openWindows.FirstOrDefault(window => string.Equals(window.Program, program, StringComparison.OrdinalIgnoreCase)
				&& string.Equals(window.Title, title, StringComparison.Ordinal));
			if ((row == null) || (ticked == row.Ticked))
			{
				this.PublishOpenWindows();
				return;
			}

			if (ticked)
			{
				int loads = this._profileLoads;
				string name = this.AddEntryForOpenWindow(row, loads, out bool moved);
				if (name != null)
				{
					// The row shows its tick at once, not when the save is done: an untick in between is a real one, not a no-op against
					// a row that still says unticked
					this.PublishOpenWindows();
					await this.SaveOtherPrograms(moved, true);
				}
			}
			else
			{
				List<string> groups = this.CycleGroups.Where(group => MainFormPresenter.CyclePositionOf(group, row.EntryName) > 0).Select(group => group.Name).ToList();
				this.RemoveApplicationEntry(row.EntryName, groups);
			}

			this.PublishOpenWindows();
		}

		// The entry a tick or a drop makes for an open window, through the checks and the edit of the Other programs page's code: the program
		// is added showing only its windows with an entry when it is new to the list, the name is a free one made from the title (as "New
		// entry from window…" suggests it), and the settings saved under the window's title go to the entry only when the entry takes that
		// window (as "Create a permanent entry for this window" decides). The first entry of a listed program asks its one question
		// (AskOnlyWindowsWithEntry). Null: nothing was made (a name a program has, a profile loaded meanwhile). The caller saves
		// (SaveOtherPrograms); moved: settings went to the entry
		private string AddEntryForOpenWindow(OpenWindowRow row, int loads, out bool moved)
		{
			moved = false;
			string program = row.Program;
			if (MainFormPresenter.IsEveProgram(program))
			{
				return null;
			}

			string listed = this._configuration.GetExecutablesToPreview().FirstOrDefault(name => MainFormPresenter.IsSameProgram(name, program));
			if ((listed == null) && this.ProgramNameIsEntryName(program))
			{
				return null;
			}

			string newProgram = (listed == null) ? program : null;
			string match = WindowIdentity.SuggestMatch(row.Title);
			NewEntryChoice choice = new NewEntryChoice { WindowTitle = row.Title, Name = this.FreeEntryName(match, newProgram), TitleContains = match };
			string appId = this._openWindowsRead.FirstOrDefault(window => string.Equals(window.Program, row.Program, StringComparison.OrdinalIgnoreCase)
				&& string.Equals(window.Title, row.Title, StringComparison.Ordinal)).AppId;
			choice.MoveSettings = this.IsPlainWindowTitle(row.Title) && this._configuration.HasClientSettings(row.Title)
				&& MainFormPresenter.NewEntryTakesItsWindow(choice, new[] { new OtherProgramWindow(row.Title, appId, true) });
			if (this.EntryNameProblemText(choice.Name, null, newProgram) != null)
			{
				return null;
			}

			return this.AddEntryFromChoice(listed ?? program, newProgram != null, choice, loads, out moved) ? choice.Name : null;
		}

		// A drop of characters on a group of the first column, or of "Add member…": the titles that stand for a window of the Other programs
		// tab with no entry (OpenWindowRow.DragKeyOfUntickedPrefix) are made entries first, and the group takes the entries' names; any other
		// title is a row already and goes in as it is (AddCycleGroupMembers). A window that closed since the drag began is left out. The
		// entries are made after the drop's handler has returned, as the first entry of a program asks a question that doesn't open
		// inside a drag
		private async void AddCycleGroupMembersFromPicker(int groupIndex, List<string> keys)
		{
			if ((keys == null) || !keys.Any(MainFormPresenter.IsOpenWindowKey))
			{
				this.AddCycleGroupMembers(groupIndex, keys);
				return;
			}

			int loads = this._profileLoads;
			await Task.Yield();
			if (loads != this._profileLoads)
			{
				return;
			}

			List<string> titles = await this.EntriesOfPickerKeys(keys, loads);
			if (loads == this._profileLoads)
			{
				this.AddCycleGroupMembers(groupIndex, titles);
				this.PublishOpenWindows();
			}
		}

		// A drop of windows on New group: the windows with no entry are made entries first, as a drop on a group makes them, and the question
		// for the group's name and keys is asked with the entries' names as its first members. Cancelling the question leaves the entries
		// made: the tick keeps a window, and the group is a second step. Any other drop is the first column's as it was (CreateCycleGroupAsking).
		// No wait for the drop's handler to return as a drop on a group has: the view asks for New group after it (MainForm.DropOnNewGroup,
		// RunAfterClick), so the first entry's question doesn't open inside the drag
		private async void CreateCycleGroupFromPicker(List<string> keys)
		{
			if ((keys == null) || !keys.Any(MainFormPresenter.IsOpenWindowKey))
			{
				this.CreateCycleGroupAsking(keys);
				return;
			}

			int loads = this._profileLoads;
			List<string> titles = await this.EntriesOfPickerKeys(keys, loads);
			if (loads == this._profileLoads)
			{
				this.PublishOpenWindows();
				this.CreateCycleGroupAsking(titles);
			}
		}

		private static bool IsOpenWindowKey(string key)
		{
			return (key != null) && key.StartsWith(OpenWindowRow.DragKeyOfUntickedPrefix, StringComparison.Ordinal);
		}

		// The titles a drop's keys stand for: a row's title as it is, a window with no entry made an entry (saved once, after the last), and a
		// window that closed since the drag began left out
		private async Task<List<string>> EntriesOfPickerKeys(List<string> keys, int loads)
		{
			List<string> titles = new List<string>();
			bool created = false;
			bool movedAny = false;
			foreach (string key in keys)
			{
				if (!MainFormPresenter.IsOpenWindowKey(key))
				{
					titles.Add(key);
					continue;
				}

				string windowTitle = key.Substring(OpenWindowRow.DragKeyOfUntickedPrefix.Length);
				OpenWindowRow row = this._openWindows.FirstOrDefault(window => string.Equals(window.Title, windowTitle, StringComparison.Ordinal));
				if (row == null)
				{
					continue;
				}

				// An entry an earlier window of this drop made may take this one too
				string name = this.EntryNameOfOpenWindow(row.Program, row.Title, this._openWindowsRead.FirstOrDefault(window => string.Equals(window.Title, row.Title, StringComparison.Ordinal)).AppId);
				if (name == null)
				{
					name = this.AddEntryForOpenWindow(row, loads, out bool moved);
					created |= name != null;
					movedAny |= moved;
				}

				if (name != null)
				{
					titles.Add(name);
				}
			}

			if (created)
			{
				this.PublishOpenWindows();
				await this.SaveOtherPrograms(movedAny, true);
			}

			return titles;
		}
	}
}
