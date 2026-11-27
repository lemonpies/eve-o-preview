using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, the third tab of the middle column (the design of 2026-11-24): Other programs lists the windows of other
	// programs that are open now, by their title, each with a tick. It is a picker of what is open, not a list of what EVE-O keeps: a
	// tick makes the window an entry (the presenter's path of Application… of "+ Add…"), which then shows in Available characters and,
	// for a group that holds it, in Cycle groups; an untick takes the entry away. A window may be dragged onto a group of the first
	// column as a character of Available characters may (MainForm.CharactersDrag.cs): the drop makes the entry and puts it in the group.
	// EVE's own clients are characters and are not listed (the presenter's read leaves EVE's program out). The list is read again every
	// few seconds while the tab is in front, so a program started after the page opened appears; the read is the presenter's
	// (MainFormPresenter.CharactersOpenWindows.cs). While the tab is in front it takes the grid's place: the grid, the buttons above it
	// and the placeholder are hidden, the strip stays on the tab, and a line under the list says what a tick and a drag do
	public partial class MainForm
	{
		// How often the tab asks for a read while it is in front, in milliseconds
		private const int OpenWindowsRefreshMilliseconds = 3000;
		// The width of the Program column, in logical pixels
		private const int OpenWindowsProgramColumnWidth = 96;

		private TabPage _otherProgramsTabPage;
		private ListView _openWindowsList;
		// The grey line under the list, shown with it
		private Label _openWindowsHint;
		private System.Windows.Forms.Timer _openWindowsTimer;
		private IReadOnlyList<OpenWindowRow> _openWindowRows = Array.Empty<OpenWindowRow>();
		// The Other programs tab is the one in front (the grid is hidden then)
		private bool _otherProgramsTabShown;
		// The list is being filled: the ticks set then are the presenter's, not the player's
		private bool _openWindowsFilling;
		// Above zero while the list's ItemChecked is handed to the presenter
		private int _openWindowsEventDepth;
		// The thread the form was made on, the only one that fills the list
		private readonly int _windowThreadId = Environment.CurrentManagedThreadId;

		public Action OpenWindowsRefreshRequested { get; set; }
		public Action<string, string, bool> OpenWindowTicked { get; set; }

		public TabPage OtherProgramsTabPage
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._otherProgramsTabPage;
			}
		}

		public ListView OpenWindowsList
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._openWindowsList;
			}
		}

		public Label OpenWindowsHintLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._openWindowsHint;
			}
		}

		internal System.Windows.Forms.Timer OpenWindowsTimer
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._openWindowsTimer;
			}
		}

		// The windows open now, pushed by the presenter after each read and whenever the entries changed under them: the list shows them
		// as they are, in the order given
		public IReadOnlyList<OpenWindowRow> OpenWindows
		{
			get => this._openWindowRows;
			set
			{
				this._openWindowRows = value ?? Array.Empty<OpenWindowRow>();
				if (Environment.CurrentManagedThreadId != this._windowThreadId)
				{
					// A push from a continuation that resumed off the window thread (a presenter with no synchronization context, as in
					// a test): the list is touched on its own thread only, so it is filled there, or when the tab is next shown
					if (this.IsHandleCreated && !this.IsDisposed)
					{
						this.BeginInvoke(new Action(this.FillOpenWindowsList));
					}
				}
				else if ((this._openWindowsEventDepth > 0) && this.IsHandleCreated)
				{
					// The push came from inside the list's own event (an untick answered No puts the tick back): the items are replaced once
					// the event is done with them
					this.BeginInvoke(new Action(this.FillOpenWindowsList));
				}
				else
				{
					this.FillOpenWindowsList();
				}
			}
		}

		internal bool OtherProgramsTabInFront => this._otherProgramsTabShown;

		private TabPage BuildOtherProgramsTabPage()
		{
			this._otherProgramsTabPage = new TabPage { Name = "OtherProgramsTabPage", UseVisualStyleBackColor = false, BackColor = Ui.CurrentPalette.CardBack };
			return this._otherProgramsTabPage;
		}

		// The list takes the grid's place under the strip; hidden until its tab is in front
		private ListView BuildOpenWindowsList()
		{
			this._openWindowsList = new ListView
			{
				Name = "OpenWindowsList",
				Dock = DockStyle.Fill,
				View = System.Windows.Forms.View.Details,
				CheckBoxes = true,
				FullRowSelect = true,
				MultiSelect = true,
				HideSelection = false,
				HeaderStyle = ColumnHeaderStyle.Nonclickable,
				ShowItemToolTips = true,
				BackColor = SystemColors.Window,
				ForeColor = SystemColors.WindowText,
				Visible = false
			};
			this._openWindowsList.Columns.Add(new ColumnHeader { Name = "OpenWindowTitleColumn" });
			this._openWindowsList.Columns.Add(new ColumnHeader { Name = "OpenWindowProgramColumn", Width = this.LogicalToDeviceUnits(MainForm.OpenWindowsProgramColumnWidth) });
			this._openWindowsList.ItemChecked += this.OpenWindowsList_ItemChecked;
			this._openWindowsList.ItemDrag += this.OpenWindowsList_ItemDrag;
			this._openWindowsList.Resize += (sender, e) => this.FitOpenWindowsColumns();

			// The tab asks for a read only while it is in front, the page is the one shown and the window is up: a tick with nothing to
			// read does no work (the presenter reads off the UI thread, and not twice at once)
			this._openWindowsTimer = new System.Windows.Forms.Timer { Interval = MainForm.OpenWindowsRefreshMilliseconds };
			this._openWindowsTimer.Tick += (sender, e) =>
			{
				if (this._otherProgramsTabShown && this.Visible && (this._charactersPage != null) && (this.CurrentPage == this._charactersPage))
				{
					this.OpenWindowsRefreshRequested?.Invoke();
				}
			};
			this.Disposed += (sender, e) => this._openWindowsTimer.Dispose();
			this.FillOpenWindowsList();
			return this._openWindowsList;
		}

		// One grey line under the list, while its tab is in front: a tick keeps a window, a drag puts it in a group. It wraps onto a second
		// line where the column is too narrow for it (English needs 309 px of a 295 px column at the window's first width)
		private Label BuildOpenWindowsHint()
		{
			this._openWindowsHint = new Label
			{
				Name = "OpenWindowsHintLabel",
				Dock = DockStyle.Bottom,
				AutoSize = false,
				Height = this.LogicalToDeviceUnits(20),
				TextAlign = ContentAlignment.MiddleLeft,
				Padding = new Padding(0, 2, 0, 0),
				ForeColor = SystemColors.GrayText,
				Visible = false
			};
			// The page's styling sets the font after the line is built
			this._openWindowsHint.FontChanged += (sender, e) => this.FitOpenWindowsHintHeight();
			return this._openWindowsHint;
		}

		// The line takes the height its text needs at the width its box docks it to, one line at least. Called from the box's Layout
		// event, before the box docks the line and the list, so the list takes the room the line leaves
		private void FitOpenWindowsHintHeight()
		{
			Label hint = this._openWindowsHint;
			if ((hint == null) || (hint.Parent == null))
			{
				return;
			}

			int width = hint.Parent.DisplayRectangle.Width - hint.Padding.Horizontal;
			if (width <= 0)
			{
				return;
			}

			Size needed = TextRenderer.MeasureText(hint.Text, hint.Font, new Size(width, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
			int height = Math.Max(this.LogicalToDeviceUnits(20), needed.Height + hint.Padding.Vertical + this.LogicalToDeviceUnits(2));
			if (hint.Height != height)
			{
				hint.Height = height;
			}
		}

		// The title column takes what the program column leaves
		private void FitOpenWindowsColumns()
		{
			if ((this._openWindowsList == null) || (this._openWindowsList.Columns.Count < 2))
			{
				return;
			}

			int program = this.LogicalToDeviceUnits(MainForm.OpenWindowsProgramColumnWidth);
			this._openWindowsList.Columns[1].Width = program;
			this._openWindowsList.Columns[0].Width = Math.Max(this.LogicalToDeviceUnits(60), this._openWindowsList.ClientSize.Width - program);
		}

		// Shows the rows pushed, keeping the selected windows selected; nothing is done while the list shows them as they are
		private void FillOpenWindowsList()
		{
			ListView list = this._openWindowsList;
			if ((list == null) || list.IsDisposed || list.Disposing || this.IsDisposed || this.Disposing)
			{
				return;
			}

			if (this._openWindowsFilling)
			{
				// A fill is under way (the list raised an event that came back here): it looks at the rows again when it is done
				return;
			}

			IReadOnlyList<OpenWindowRow> rows = this._openWindowRows;
			bool same = list.Items.Count == rows.Count;
			for (int i = 0; same && (i < rows.Count); i++)
			{
				ListViewItem item = list.Items[i];
				OpenWindowRow shown = item.Tag as OpenWindowRow;
				OpenWindowRow wanted = rows[i];
				bool listed = (shown != null) && (shown.Program == wanted.Program) && (shown.Title == wanted.Title) && (shown.EntryName == wanted.EntryName);
				bool checkedNow = item.Checked;
				same = listed && (checkedNow == wanted.Ticked);
			}

			if (same)
			{
				return;
			}

			HashSet<(string, string)> selected = new HashSet<(string, string)>(list.SelectedItems.Cast<ListViewItem>().Select(item => ((OpenWindowRow)item.Tag)).Select(row => (row.Program, row.Title)));
			this._openWindowsFilling = true;
			list.BeginUpdate();
			try
			{
				list.Items.Clear();
				foreach (OpenWindowRow row in rows)
				{
					ListViewItem item = new ListViewItem(row.Title) { Tag = row, Checked = row.Ticked, ToolTipText = row.Title };
					item.SubItems.Add(row.Program);
					item.Selected = selected.Contains((row.Program, row.Title));
					list.Items.Add(item);
				}
			}
			finally
			{
				list.EndUpdate();
				this._openWindowsFilling = false;
			}

			this.FitOpenWindowsColumns();
			if (!ReferenceEquals(rows, this._openWindowRows))
			{
				this.FillOpenWindowsList();
			}
		}

		// The player ticked or unticked a window: the presenter makes or removes the entry, then pushes the rows again, so a refused tick
		// or a question answered No puts the tick back. After the click has returned, as the grid's menus do (RunAfterClick): the push
		// replaces the items this event came from
		private void OpenWindowsList_ItemChecked(object sender, ItemCheckedEventArgs e)
		{
			if (this._openWindowsFilling || !(e.Item.Tag is OpenWindowRow row) || (e.Item.Checked == row.Ticked))
			{
				return;
			}

			bool ticked = e.Item.Checked;
			this._openWindowsEventDepth++;
			try
			{
				this.RunAfterClick(() => this.OpenWindowTicked?.Invoke(row.Program, row.Title, ticked));
			}
			finally
			{
				this._openWindowsEventDepth--;
			}
		}

		// A window dragged from the list takes the selected windows with it when it is one of them (as the Available characters tab's drag
		// does), and goes onto a group of the first column or New group, which show they take it for as long as the drag lasts
		private void OpenWindowsList_ItemDrag(object sender, ItemDragEventArgs e)
		{
			List<string> keys = this.DraggedOpenWindowKeys(e.Item as ListViewItem);
			if (keys.Count == 0)
			{
				return;
			}

			this.MarkCycleGroupDropTargets(true);
			try
			{
				this._openWindowsList.DoDragDrop(new CharacterDragSelection(keys), DragDropEffects.Copy);
			}
			finally
			{
				this.MarkCycleGroupDropTargets(false);
			}
		}

		// What a drag that starts on this item carries: the keys of the selected windows when the item is one of them, else of that item,
		// in the list's order. A window with an entry carries the entry's name, a row of the page; one without carries its title behind
		// a mark (OpenWindowRow.DragKey). Internal so the tests can read it
		internal List<string> DraggedOpenWindowKeys(ListViewItem item)
		{
			if (item == null)
			{
				return new List<string>();
			}

			IEnumerable<ListViewItem> items = item.Selected ? this._openWindowsList.SelectedItems.Cast<ListViewItem>() : new[] { item };
			return items.OrderBy(listed => listed.Index)
				.Select(listed => ((OpenWindowRow)listed.Tag).DragKey)
				.Distinct(StringComparer.Ordinal)
				.ToList();
		}

		// The tab in front takes the grid's place, and the tab left gives it back. Called when the strip's tab changes and after the rows
		// of the grid are replaced (which shows the placeholder and the buttons again by themselves)
		private void ApplyOtherProgramsTabState()
		{
			if ((this._openWindowsList == null) || (this._charactersGrid == null))
			{
				return;
			}

			bool shown = this._otherProgramsTabShown;
			this._openWindowsList.Visible = shown;
			this._openWindowsHint.Visible = shown;
			this._charactersGrid.Visible = !shown;
			Control viewBar = this._characterMoveToGroupButton?.Parent;
			if (viewBar != null)
			{
				viewBar.Visible = !shown;
			}

			if (shown)
			{
				this._charactersPlaceholderPanel.Visible = false;
				this.FillOpenWindowsList();
			}
			else
			{
				this.UpdateCharactersPlaceholder();
			}

			this._openWindowsTimer.Enabled = shown;
		}

		// The player picked the Other programs tab: the list is shown at once as it was last read, and the read is asked for
		private void ChooseOtherProgramsTab()
		{
			this._otherProgramsTabShown = true;
			this.ApplyOtherProgramsTabState();
			this.OpenWindowsRefreshRequested?.Invoke();
		}

		// The player went back to one of the grid's tabs
		private void LeaveOtherProgramsTab()
		{
			if (!this._otherProgramsTabShown)
			{
				return;
			}

			this._otherProgramsTabShown = false;
			this.ApplyOtherProgramsTabState();
		}

		private void RefreshOtherProgramsTexts()
		{
			if (this._openWindowsList == null)
			{
				return;
			}

			this._otherProgramsTabPage.Text = this.CharactersText("CharactersTabs.OtherProgramsTabPage", "Other programs");
			this._openWindowsList.Columns[0].Text = this.CharactersText("OpenWindowTitleColumn", "Window");
			this._openWindowsList.Columns[1].Text = this.CharactersText("OpenWindowProgramColumn", "Program");
			this._openWindowsHint.Text = this.CharactersText("OpenWindowsHintLabel", "Open windows: tick one to keep it, or drag it onto a cycle group.");
			this.FitOpenWindowsHintHeight();
		}

		private void InitOtherProgramsToolTips()
		{
			if (this._openWindowsList == null)
			{
				return;
			}

			this._charactersToolTip.SetToolTip(this._openWindowsList, this.CharactersText("OpenWindowsList.ToolTip",
				"The windows of other programs open now. Tick one to keep it as an entry: it then shows under Available characters, and in the cycle groups that hold it. Unticking takes the entry away. Drag a window onto a cycle group to add it there. EVE's own clients are characters and are not listed. Default: none ticked"));
		}

		// The question before an unticked window's entry goes while cycle groups hold it (the presenter's untick): what the groups keep. The
		// question for an entry no group holds is the one "Remove this entry…" asks (PromptRemoveOtherProgramEntry)
		public bool PromptUntickOpenWindow(string entryName, IReadOnlyList<string> groupNames, string lastOfProgram)
		{
			const string english = "Remove entry \"{0}\"? These cycle groups hold it: {1}. They keep it under its name, with its settings, but no window goes by that name until you tick the window again.";
			string prompt = LocalizationExtensions.Format(this.CharactersText("UntickOpenWindowPrompt", english), english, entryName ?? string.Empty, string.Join(", ", groupNames ?? Array.Empty<string>()));
			if (!string.IsNullOrEmpty(lastOfProgram))
			{
				const string lastEnglish = "It is the last entry of {0}, which shows only its windows with an entry, so {0} leaves the list of programs too.";
				prompt += " " + LocalizationExtensions.Format(this.CharactersText("UntickOpenWindowLastEntry", lastEnglish), lastEnglish, lastOfProgram);
			}

			return this.ShowConfirmDialog(prompt, this.OtherProgramsText("RemoveEntryTitle", "Remove Entry"), defaultNo: true);
		}
	}
}
