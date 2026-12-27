using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.View;
using OpenWindowRead = (string Program, string Title, string AppId, System.IntPtr Handle);

namespace EveOPreview.Presenters
{
	// The Add application dialog of the Characters page and the setup wizard's Step 2: a picker of the windows that are open now, one row per
	// window (By window title: a tick makes an entry for its title) or one per program (By process name: a tick makes the entry for the
	// program, the window used last). The read composes the two reads the Add program
	// dialog uses (IProcessMonitor.GetProgramsWithWindows, then GetProgramWindows of each program), so it takes nothing that isn't taken
	// already (a title and an app ID) and never lists EVE's own program: its clients are the characters of the other two tabs. A tick
	// makes the window an entry through the path Application… of "+ Add…" took before it was removed (AddEntryFromChoice,
	// SaveOtherPrograms), an untick takes the entry away through the path "Remove this entry…" takes (RemoveApplicationEntry), and a
	// window dropped on New group is made an entry first (CreateCycleGroupFromPicker). The tab keeps no list of what EVE-O keeps: what
	// it shows as ticked is read from the entries the profile has
	public partial class MainFormPresenter
	{
		// The last read, as the monitor gave it, and the rows made from it with the profile's entries
		private List<OpenWindowRead> _openWindowsRead = new List<OpenWindowRead>();
		private IReadOnlyList<OpenWindowRow> _openWindows = Array.Empty<OpenWindowRow>();
		// What the dialog lists, by the entries its ticks make: the windows, or the programs
		private EntryMatch _openWindowsMatch = EntryMatch.WindowTitle;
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
			this.View.OpenWindowsRefreshRequested = this.UserEdit<EntryMatch>(this.RefreshOpenWindows);
			this.View.OpenWindowTicked = this.UserEdit<string, string, bool>(this.TickOpenWindow);
			this.View.OpenWindowsClosed = this.ForgetOpenWindowIcons;
		}

		// The windows of the programs that have one, EVE's and EVE-O's own left out by the monitor (and EVE's program once more here, by the
		// test the monitor uses). Windows with no title are no picker's row. By program, the top window first, as the monitor gives them.
		// Each window's handle is kept for its icon (MainFormPresenter.CharactersOpenWindowIcons.cs)
		private List<OpenWindowRead> ReadOpenWindows()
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

				foreach ((IntPtr handle, string title, string appId) in this._processMonitor.GetProgramWindows(program))
				{
					if (!string.IsNullOrWhiteSpace(title))
					{
						read.Add((program, title, appId, handle));
					}
				}
			}

			return MainFormPresenter.DistinctOpenWindows(read)
				.OrderBy(window => window.Program, StringComparer.OrdinalIgnoreCase).ToList();
		}

		// The windows of the last read the dialog lists: each, by program and title, or by process the top one of each program
		private List<OpenWindowRead> ListedOpenWindows()
		{
			return (this._openWindowsMatch == EntryMatch.Process)
				? this._openWindowsRead.GroupBy(window => (window.Program ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase).Select(program => program.First()).ToList()
				: this._openWindowsRead.OrderBy(window => window.Program, StringComparer.OrdinalIgnoreCase).ThenBy(window => window.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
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
		// view's timer asks again every few seconds while the tab is in front, so a program started after the page opened appears. The rows
		// are shown before any icon is read, with the App glyph where no icon is known yet, so a hung program never holds the list back; the
		// icons follow (ReadOpenWindowIcons), only while the dialog that asked is still open. The dialog opened by the menu's other row shows
		// the last read its own way at once, so no row of the way before is ticked in it
		private async void RefreshOpenWindows(EntryMatch match)
		{
			if (match != this._openWindowsMatch)
			{
				this._openWindowsMatch = match;
				this.PublishOpenWindows();
			}

			if (this._openWindowsReading)
			{
				return;
			}

			this._openWindowsReading = true;
			int loads = this._profileLoads;
			CancellationToken opening = this.OpenWindowsOpening();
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

			if (!opening.IsCancellationRequested)
			{
				this.ReadOpenWindowIcons(opening);
			}
		}

		// Shows a read. Internal so the tests can show one without the worker
		private void ApplyOpenWindows(List<OpenWindowRead> read)
		{
			this._openWindowsRead = MainFormPresenter.DistinctOpenWindows(read);
			this.PublishOpenWindows();
		}

		// The last read shown again with the entries the profile has now (an entry made or removed, a profile loaded)
		private void PublishOpenWindows()
		{
			using IDisposable push = this.PushingToView();
			EntryMatch match = this._openWindowsMatch;
			List<OpenWindowRow> rows = this.ListedOpenWindows()
				.Select(window => new OpenWindowRow(window.Program, window.Title,
					(match == EntryMatch.Process) ? this.EntryNameOfProgram(window.Program) : this.EntryNameOfOpenWindow(window.Program, window.Title, window.AppId, true),
					this.IconOfOpenWindow(window.Handle, window.Program)) { Match = match })
				.ToList();
			this._openWindows = rows;
			this.View.OpenWindows = rows;
		}

		// The name of the entry made for this window: the first the resolver would give it (WindowIdentity.Matches, among the usable entries
		// of the window's program, which has to be on the list); null when there is none. The entry for the whole program isn't one: it takes
		// any window, and a tick here is for one. byTitleOnly: nor is one for an app window (the dialog's rows by window title)
		private string EntryNameOfOpenWindow(string program, string title, string appId, bool byTitleOnly = false)
		{
			return this.EntriesOfListedProgram(program)
				.FirstOrDefault(entry => !(byTitleOnly ? entry.IsByProcess : entry.IsWholeProgram) && WindowIdentity.Matches(entry, title, appId))?.Name;
		}

		// The name of the entry for the whole program, or null
		private string EntryNameOfProgram(string program)
		{
			return this.EntriesOfListedProgram(program).FirstOrDefault(entry => entry.IsWholeProgram)?.Name;
		}

		private IEnumerable<OtherProgramEntry> EntriesOfListedProgram(string program)
		{
			return this._configuration.GetExecutablesToPreview().Any(listed => MainFormPresenter.IsSameProgram(listed, program))
				? WindowIdentity.EntriesOf(this._configuration.OtherPrograms, program)
				: Enumerable.Empty<OtherProgramEntry>();
		}

		// A row was ticked (its window, or by process its program, becomes an entry) or unticked (its entry goes). The list is shown again as
		// the profile has it after either, so a question answered No, a refused name or a profile loaded meanwhile puts the tick back
		private async void TickOpenWindow(string program, string title, bool ticked)
		{
			// By process the program is the row: its window's title may have changed since the tick's row was drawn
			OpenWindowRow row = this._openWindows.FirstOrDefault(window => string.Equals(window.Program, program, StringComparison.OrdinalIgnoreCase)
				&& ((window.Match == EntryMatch.Process) || string.Equals(window.Title, title, StringComparison.Ordinal)));
			if ((row == null) || (ticked == row.Ticked))
			{
				this.PublishOpenWindows();
				return;
			}

			if (ticked)
			{
				bool moved = false;
				string name = (row.Match == EntryMatch.Process) ? this.AddEntryForProgram(row.Program) : this.AddEntryForOpenWindow(row, this._profileLoads, out moved);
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

		// The program of a tick or a drop as the profile lists it, or null while it is new to the list. False: it can have no entry (EVE's
		// program, or one new to the list whose name an entry has)
		private bool CanHaveEntry(string program, out string listed)
		{
			listed = null;
			if (MainFormPresenter.IsEveProgram(program))
			{
				return false;
			}

			listed = this._configuration.GetExecutablesToPreview().FirstOrDefault(name => MainFormPresenter.IsSameProgram(name, program));
			return (listed != null) || !this.ProgramNameIsEntryName(program);
		}

		// The entry a tick by process makes: the program's own, for its window used last, named as the program (another name only where that
		// one can't be an entry's). The program is added when it is new to the list. Null: nothing was made. The caller saves
		private string AddEntryForProgram(string program)
		{
			if (!this.CanHaveEntry(program, out string listed))
			{
				return null;
			}

			if (listed == null)
			{
				this._configuration.AddExecutableToPreview(program);
			}

			OtherProgramEntry entry = new OtherProgramEntry { Match = EntryMatch.Process, Windows = EntryWindows.LastUsed };
			this.OtherProgramRecord(listed ?? program).Entries.Add(entry);
			// Named once it is the program's: only its own entry may have a program's name
			string name = WindowIdentity.ProgramKey(program.Trim());
			entry.Name = (this.EntryNameProblemText(name, entry) == null) ? name : this.FreeEntryName(name);
			return entry.Name;
		}

		// The entry a tick or a drop makes for an open window, through the checks and the edit of the Other programs page's code: the program
		// is added when it is new to the list, the name is a free one made from the title (as "New
		// entry from window…" suggests it), and the settings saved under the window's title go to the entry only when the entry takes that
		// window (as "Create a permanent entry for this window" decides). Null: nothing was made (a name a program has, a profile loaded meanwhile). The caller saves
		// (SaveOtherPrograms); moved: settings went to the entry
		private string AddEntryForOpenWindow(OpenWindowRow row, int loads, out bool moved)
		{
			moved = false;
			string program = row.Program;
			if (!this.CanHaveEntry(program, out string listed))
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

		// A drop of windows on New group: the windows with no entry (OpenWindowRow.DragKeyOfUntickedPrefix) are made entries first, and the question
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
