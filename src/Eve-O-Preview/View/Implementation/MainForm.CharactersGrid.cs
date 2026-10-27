using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.View
{
	// The "Characters" page, part 2: the grid. Virtual mode (settings GUI plan 9.2 rule 4): the rows are the snapshot the
	// presenter pushed, read by CellValueNeeded and written back by CellValuePushed; no control per cell. The daily columns
	// (plan 4.2): the name (with what is known about the title), Show name, Label, Hotkey (one shared HotkeyInputControl over the cell,
	// made on the first edit), Hide preview, Never auto-minimize, and one column per cycle group showing "#N", the place in
	// the group's cycle order (plan 4.3, 10.10 MUST-4); beyond MaxCycleGroupColumns groups one "Groups" column with a
	// checklist replaces them. A read-only marker column shows a login-screen character (plan 10.11 P16 C), and the "Other…" button of every row
	// follows the Hotkey column (P16 A). Every edit goes to the presenter one at a time, to the path the old control used.
	public partial class MainForm
	{
		private const string CharacterNameColumn = "NameColumn";
		private const string CharacterShowNameColumn = "ShowNameColumn";
		private const string CharacterLabelColumn = "LabelColumn";
		private const string CharacterHotkeyColumn = "HotkeyColumn";
		private const string CharacterHidePreviewColumn = "HidePreviewColumn";
		private const string CharacterNeverAutoMinimizeColumn = "NeverAutoMinimizeColumn";
		private const string CharacterLoginMarkColumn = "LoginMarkColumn";
		private const string CharacterOtherColumn = "OtherColumn";
		private const string CharacterCycleGroupColumnPrefix = "CycleGroupColumn";
		private const string CharacterCycleGroupsColumn = "CycleGroupsColumn";
		// Beyond this many cycle groups the grid shows one "Groups" column with a checklist instead of a column per group
		public const int MaxCycleGroupColumns = 6;
		// The widest a group column grows for its group's name, in logical pixels
		private const int MaxCycleGroupColumnWidth = 100;
		// The least width of the hotkey cell the box is placed over while the grid is scrolled sideways, in logical pixels
		private const int MinHotkeyBoxWidth = 24;

		private DataGridView _charactersGrid;
		private HotkeyInputControl _characterHotkeyBox;
		// The shown row the hotkey box edits, or -1
		private int _characterHotkeyRowIndex = -1;
		// Above zero while the grid (or the hotkey box) is in one of its own events: SetCharacters then defers the rebuild
		private int _charactersGridEventDepth;
		// The group names the group columns were last built for
		private IReadOnlyList<string> _cycleGroupColumnNames = Array.Empty<string>();
		private int _cycleGroupsPickLoad;
		private int _addMembersPickLoad;

		public DataGridView CharactersGrid
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersGrid;
			}
		}

		public HotkeyInputControl CharacterHotkeyBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterHotkeyBox;
			}
		}

		public int CharacterHotkeyRowIndex => this._characterHotkeyRowIndex;

		private DataGridView BuildCharactersGrid()
		{
			this._charactersGrid = new CharactersGridView
			{
				Name = "CharactersGrid",
				Dock = DockStyle.Fill,
				VirtualMode = true,
				AllowUserToAddRows = false,
				AllowUserToDeleteRows = false,
				AllowUserToResizeRows = false,
				AllowUserToOrderColumns = false,
				RowHeadersVisible = false,
				MultiSelect = false,
				SelectionMode = DataGridViewSelectionMode.CellSelect,
				AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
				ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
				ShowCellToolTips = true,
				StandardTab = true
			};
			this._charactersGrid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
			this._charactersGrid.ColumnHeadersDefaultCellStyle.Font = MainForm.BodyBoldFont;
			MainForm.ApplyGridSystemColors(this._charactersGrid);

			// Compact widths (plan 10.10 MUST-4, A9): the fixed columns and two group columns fit the pane at the default
			// window size and at 150 % bounds without horizontal clipping; LabelColumn takes the slack (Fill)
			this._charactersGrid.Columns.Add(this.CreateCharacterTextColumn(MainForm.CharacterNameColumn, 96, readOnly: true, frozen: true));
			this._charactersGrid.Columns.Add(this.CreateCharacterCheckColumn(MainForm.CharacterShowNameColumn, 48));
			DataGridViewTextBoxColumn labelColumn = this.CreateCharacterTextColumn(MainForm.CharacterLabelColumn, 48, readOnly: false, frozen: false);
			labelColumn.MinimumWidth = this.LogicalToDeviceUnits(48);
			labelColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
			this._charactersGrid.Columns.Add(labelColumn);
			this._charactersGrid.Columns.Add(this.CreateCharacterTextColumn(MainForm.CharacterHotkeyColumn, 62, readOnly: true, frozen: false));
			this._charactersGrid.Columns.Add(this.CreateCharacterCheckColumn(MainForm.CharacterHidePreviewColumn, 48));
			this._charactersGrid.Columns.Add(this.CreateCharacterCheckColumn(MainForm.CharacterNeverAutoMinimizeColumn, 64));
			// The marker of an account's login-screen character, read only
			DataGridViewTextBoxColumn loginMark = this.CreateCharacterTextColumn(MainForm.CharacterLoginMarkColumn, 28, readOnly: true, frozen: false);
			loginMark.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
			this._charactersGrid.Columns.Add(loginMark);
			// The "Other…" button of every row is the last column, after the cycle group columns (RebuildCycleGroupColumns keeps it there)
			this._charactersGrid.Columns.Add(new DataGridViewButtonColumn
			{
				Name = MainForm.CharacterOtherColumn,
				Width = this.LogicalToDeviceUnits(66),
				SortMode = DataGridViewColumnSortMode.NotSortable,
				UseColumnTextForButtonValue = true,
				FlatStyle = FlatStyle.Standard
			});

			this._charactersGrid.CellValueNeeded += this.CharactersGrid_CellValueNeeded;
			this._charactersGrid.CellValuePushed += this.CharactersGrid_CellValuePushed;
			this._charactersGrid.CellFormatting += this.CharactersGrid_CellFormatting;
			this._charactersGrid.CellToolTipTextNeeded += this.CharactersGrid_CellToolTipTextNeeded;
			this._charactersGrid.CellClick += this.CharactersGrid_CellClick;
			this._charactersGrid.CellPainting += this.CharactersGrid_CellPainting;
			// Forget follows the selected row
			this._charactersGrid.CurrentCellChanged += (sender, e) => this.UpdateCharactersSelection();
			// Rows the presenter pushed while a cell was being edited wait for the edit to end (SetCharacters)
			this._charactersGrid.CellEndEdit += (sender, e) => this.ShowCharactersPushedDuringEdit();
			this._charactersGrid.KeyDown += this.CharactersGrid_KeyDown;
			// A tick counts at once, not only when the cell is left
			this._charactersGrid.CurrentCellDirtyStateChanged += (sender, e) =>
			{
				if (this._charactersGrid.IsCurrentCellDirty && (this._charactersGrid.CurrentCell is DataGridViewCheckBoxCell))
				{
					this._charactersGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
				}
			};
			// The grid raises DataError for a value a cell can't take (a push of a null into a check box cell); it is shown
			// as the cell's default, not as a dialog, as the Other programs grid does
			this._charactersGrid.DataError += (sender, e) => e.ThrowException = false;
			// The hotkey box sits over its cell: it follows the cell, and goes when the cell scrolls out of sight
			this._charactersGrid.Scroll += (sender, e) => _ = this.PlaceCharacterHotkeyEditor();
			this._charactersGrid.Resize += (sender, e) =>
			{
				this.FitCharacterColumnsToGrid();
				_ = this.PlaceCharacterHotkeyEditor();
			};
			this._charactersGrid.ColumnWidthChanged += (sender, e) => _ = this.PlaceCharacterHotkeyEditor();
			this._charactersGrid.ColumnHeaderMouseClick += this.CharactersGrid_ColumnHeaderMouseClick;

			return this._charactersGrid;
		}

		private DataGridViewTextBoxColumn CreateCharacterTextColumn(string name, int logicalWidth, bool readOnly, bool frozen)
		{
			return new DataGridViewTextBoxColumn
			{
				Name = name,
				Width = this.LogicalToDeviceUnits(logicalWidth),
				ReadOnly = readOnly,
				Frozen = frozen,
				SortMode = DataGridViewColumnSortMode.NotSortable,
				MaxInputLength = 64
			};
		}

		private DataGridViewCheckBoxColumn CreateCharacterCheckColumn(string name, int logicalWidth)
		{
			return new DataGridViewCheckBoxColumn
			{
				Name = name,
				Width = this.LogicalToDeviceUnits(logicalWidth),
				SortMode = DataGridViewColumnSortMode.NotSortable,
				ValueType = typeof(bool),
				TrueValue = true,
				FalseValue = false
			};
		}

		// The column headers and tooltips, in the window's language
		private void RefreshCharactersGridTexts()
		{
			if (this._charactersGrid == null)
			{
				return;
			}

			DataGridViewColumnCollection columns = this._charactersGrid.Columns;
			columns[MainForm.CharacterNameColumn].HeaderText = this.CharactersText(MainForm.CharacterNameColumn, "Character");
			columns[MainForm.CharacterShowNameColumn].HeaderText = this.CharactersText(MainForm.CharacterShowNameColumn, "Show name");
			columns[MainForm.CharacterShowNameColumn].ToolTipText = this.CharactersText(MainForm.CharacterShowNameColumn + ".ToolTip",
				"Shows the character's name on its preview; off hides the name (the global Show overlay switch hides all names). Default: On");
			columns[MainForm.CharacterLabelColumn].HeaderText = this.CharactersText(MainForm.CharacterLabelColumn, "Label");
			columns[MainForm.CharacterLabelColumn].ToolTipText = this.CharactersText(MainForm.CharacterLabelColumn + ".ToolTip",
				"A role or any text for this character (\"Scout\", \"Hauler\"), drawn on its preview at the Label position of the Overlay page whenever it is set. Default: none");
			columns[MainForm.CharacterHotkeyColumn].HeaderText = this.CharactersText(MainForm.CharacterHotkeyColumn, "Hotkey");
			columns[MainForm.CharacterHotkeyColumn].ToolTipText = this.CharactersText(MainForm.CharacterHotkeyColumn + ".ToolTip",
				"The key, mouse button or wheel that switches to this client: click the cell, then press it; Backspace clears it. Default: none");
			columns[MainForm.CharacterHidePreviewColumn].HeaderText = this.CharactersText(MainForm.CharacterHidePreviewColumn, "Hide preview");
			columns[MainForm.CharacterHidePreviewColumn].ToolTipText = this.CharactersText(MainForm.CharacterHidePreviewColumn + ".ToolTip",
				"No preview for this client. Default: Off");
			columns[MainForm.CharacterNeverAutoMinimizeColumn].HeaderText = this.CharactersText(MainForm.CharacterNeverAutoMinimizeColumn, "Never minimize");
			columns[MainForm.CharacterNeverAutoMinimizeColumn].ToolTipText = this.CharactersText(MainForm.CharacterNeverAutoMinimizeColumn + ".ToolTip",
				"Keeps this client up and its preview live; not the CPU or GPU boost. Default: Off");

			columns[MainForm.CharacterLoginMarkColumn].HeaderText = this.CharactersText(MainForm.CharacterLoginMarkColumn, "Login");
			columns[MainForm.CharacterLoginMarkColumn].ToolTipText = this.CharactersText(MainForm.CharacterLoginMarkColumn + ".ToolTip",
				"A dot marks a character listed as a login-screen character. It is set in the Login screens… window of this page. Default: none");
			DataGridViewButtonColumn other = (DataGridViewButtonColumn)columns[MainForm.CharacterOtherColumn];
			other.HeaderText = this.CharactersText(MainForm.CharacterOtherColumn, "Other");
			other.Text = this.CharactersText("OtherButton", "Other…");
			other.ToolTipText = this.CharactersText(MainForm.CharacterOtherColumn + ".ToolTip",
				"Opens a small window with this character's other settings: preview mode, colors, preview size, zoom anchor, core mask and saved places. Default: no overrides");

			foreach (DataGridViewColumn column in columns)
			{
				if (column.Name == MainForm.CharacterCycleGroupsColumn)
				{
					column.HeaderText = this.CharactersText(MainForm.CharacterCycleGroupsColumn, "Groups");
					column.ToolTipText = this.CharactersText(MainForm.CharacterCycleGroupsColumn + ".ToolTip",
						"How many of the cycle groups this client is in. Click to pick its groups; the order within a group is set in the group editor on the Characters page. Default: none");
				}
				else if (column.Tag is int groupIndex)
				{
					// Names the group: its header may show only the start of a long name
					string generic = this.CharactersText("CycleGroupColumns.ToolTip",
						"One column per cycle group: #N is this client's place in the group's cycle order. Type a number from 1 to 999 to set its place; the cycle keys skip empty places, and a client that had that number leaves the group (0 or empty removes it). Default: not a member");
					column.ToolTipText = ((groupIndex >= 0) && (groupIndex < this._cycleGroupNames.Count)) ? this._cycleGroupNames[groupIndex] + ": " + generic : generic;
				}
			}

			this.FitCharacterColumnHeaders();
		}

		// Every fixed column is at least as wide as the longest word of its header in the window's language (the header wraps at
		// spaces, and the row of headers grows in height with the lines), so no header is cut at the side. The cycle group
		// columns are sized for their group's name (CycleGroupColumnWidth)
		private void FitCharacterColumnHeaders()
		{
			DataGridView grid = this._charactersGrid;
			// The headers are drawn in the V6 bold body font (StyleV6Grid)
			Font font = grid.ColumnHeadersDefaultCellStyle.Font ?? MainForm.BodyBoldFont;
			foreach (DataGridViewColumn column in grid.Columns)
			{
				if ((column.Tag is int) || string.IsNullOrEmpty(column.HeaderText))
				{
					continue;
				}

				int longest = column.HeaderText.Split(' ').Max(word => TextRenderer.MeasureText(word, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width);
				// The room around the header word: what the cell's padding takes (12 px, 8 logical px at larger scales)
				int targetWidth = longest + Math.Max(12, this.LogicalToDeviceUnits(8));
				if (MainForm.CharacterColumnFloors.ContainsKey(column.Name))
				{
					// Its width is set by the grid's budget below
					this.NoteCharacterColumnNaturalWidth(column, targetWidth);
				}
				else if (column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill)
				{
					column.MinimumWidth = Math.Max(column.MinimumWidth, targetWidth);
				}
				else
				{
					column.Width = Math.Max(column.Width, targetWidth);
				}
			}

			this.FitCharacterColumnsToGrid();
		}

		// One column per cycle group, in the groups' order, or one "Groups" column beyond MaxCycleGroupColumns groups. Built
		// again only when the groups changed (added, removed, renamed or reordered)
		private void RebuildCycleGroupColumns()
		{
			if (this._charactersGrid == null || this._cycleGroupColumnNames.SequenceEqual(this._cycleGroupNames, StringComparer.Ordinal))
			{
				return;
			}

			this.HideCharacterHotkeyEditor();
			foreach (DataGridViewColumn column in this._charactersGrid.Columns.Cast<DataGridViewColumn>().Where(MainForm.IsCycleGroupColumn).ToList())
			{
				this._charactersGrid.Columns.Remove(column);
			}

			// The button column leaves while the group columns are added, and comes back last
			DataGridViewColumn other = this._charactersGrid.Columns[MainForm.CharacterOtherColumn];
			this._charactersGrid.Columns.Remove(other);

			if (this._cycleGroupNames.Count > MainForm.MaxCycleGroupColumns)
			{
				DataGridViewTextBoxColumn groups = this.CreateCharacterTextColumn(MainForm.CharacterCycleGroupsColumn, 70, readOnly: true, frozen: false);
				this._charactersGrid.Columns.Add(groups);
			}
			else
			{
				for (int i = 0; i < this._cycleGroupNames.Count; i++)
				{
					DataGridViewTextBoxColumn column = this.CreateCharacterTextColumn(MainForm.CharacterCycleGroupColumnPrefix + i, 46, readOnly: false, frozen: false);
					column.HeaderText = this._cycleGroupNames[i];
					column.Width = this.CycleGroupColumnWidth(this._cycleGroupNames[i], column.Width);
					column.Tag = i;
					column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
					this._charactersGrid.Columns.Add(column);
				}
			}

			this._charactersGrid.Columns.Add(other);
			// A column that was removed and added again keeps the display place it had, which put it before the group columns on screen
			other.DisplayIndex = this._charactersGrid.Columns.Count - 1;
			this._cycleGroupColumnNames = this._cycleGroupNames.ToList();
			this.RefreshCharactersGridTexts();
		}

		// A group column is as wide as the longest word of its group's name (the header wraps at spaces), up to a cap; a name
		// longer than the cap is cut, and the header's tooltip names the group in full (plan 10.10 MUST-4: compact headers)
		private int CycleGroupColumnWidth(string groupName, int minimumWidth)
		{
			Font font = this._charactersGrid.ColumnHeadersDefaultCellStyle.Font ?? MainForm.BodyBoldFont;
			int longestWord = (groupName ?? string.Empty).Split(' ').Max(word => TextRenderer.MeasureText(word, font).Width);
			return Math.Max(minimumWidth, Math.Min(this.LogicalToDeviceUnits(MainForm.MaxCycleGroupColumnWidth), longestWord + this.LogicalToDeviceUnits(10)));
		}

		private static bool IsCycleGroupColumn(DataGridViewColumn column)
		{
			return (column.Tag is int) || (column.Name == MainForm.CharacterCycleGroupsColumn);
		}

		// The cycle group columns of the grid, in the groups' order (none while the "Groups" column stands in for them)
		public IReadOnlyList<DataGridViewColumn> CycleGroupColumns
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersGrid.Columns.Cast<DataGridViewColumn>().Where(column => column.Tag is int).OrderBy(column => (int)column.Tag).ToList();
			}
		}

		private CharacterRow ShownCharacterAt(int rowIndex)
		{
			return ((rowIndex >= 0) && (rowIndex < this._shownCharacterRows.Count)) ? this._shownCharacterRows[rowIndex] : null;
		}

		private int IndexOfShownCharacter(string title)
		{
			if (title == null)
			{
				return -1;
			}

			for (int i = 0; i < this._shownCharacterRows.Count; i++)
			{
				if (this._shownCharacterRows[i].Title == title)
				{
					return i;
				}
			}

			return -1;
		}

		private static int CyclePositionOf(CharacterRow row, int groupIndex)
		{
			return ((groupIndex >= 0) && (groupIndex < row.CycleGroupPositions.Count)) ? row.CycleGroupPositions[groupIndex] : 0;
		}

		// Shows the rows given, keeping the selected cell, the first row shown and the hotkey box on their titles (plan 4.6)
		private void RefreshCharactersGrid(List<CharacterRow> rows)
		{
			DataGridView grid = this._charactersGrid;
			if (grid == null)
			{
				return;
			}

			List<CharacterRow> previous = this._shownCharacterRows.ToList();
			string selectedTitle = (grid.CurrentCell != null) && (grid.CurrentCell.RowIndex >= 0) && (grid.CurrentCell.RowIndex < previous.Count) ? previous[grid.CurrentCell.RowIndex].Title : null;
			int selectedColumn = grid.CurrentCell?.ColumnIndex ?? 0;
			int first = grid.FirstDisplayedScrollingRowIndex;
			string firstTitle = ((first >= 0) && (first < previous.Count)) ? previous[first].Title : null;
			bool hotkeyBoxShown = this._characterHotkeyRowIndex >= 0;
			string hotkeyTitle = ((this._characterHotkeyRowIndex >= 0) && (this._characterHotkeyRowIndex < previous.Count)) ? previous[this._characterHotkeyRowIndex].Title : null;
			// Hiding the box moves the focus off it and showing it again brings the focus back anew: its time limit is carried across
			(long? Deadline, bool EndedAtTimeLimit) hotkeyTimeLimit = this._characterHotkeyBox?.CaptureTimeLimitState ?? default;
			if ((this._characterTitleToSelect != null) && rows.Any(row => row.Title == this._characterTitleToSelect))
			{
				selectedTitle = this._characterTitleToSelect;
			}

			// Asked for once: a row the filter or the Show choice hides isn't selected by a later refresh
			this._characterTitleToSelect = null;

			this.HideCharacterHotkeyEditor();
			if (grid.IsCurrentCellInEditMode)
			{
				// A typed label is taken before the rows change under it
				grid.EndEdit();
			}
			this._shownCharacterRows.Clear();
			this._shownCharacterRows.AddRange(rows);
			if (grid.RowCount != this._shownCharacterRows.Count)
			{
				grid.RowCount = this._shownCharacterRows.Count;
			}
			grid.Invalidate();

			int selectedIndex = this.IndexOfShownCharacter(selectedTitle);
			if ((selectedIndex >= 0) && (selectedColumn >= 0) && (selectedColumn < grid.ColumnCount))
			{
				DataGridViewCell cell = grid.Rows[selectedIndex].Cells[selectedColumn];
				if (grid.CurrentCell != cell)
				{
					grid.CurrentCell = cell;
				}
			}

			int firstIndex = this.IndexOfShownCharacter(firstTitle);
			if ((firstIndex >= 0) && (firstIndex < grid.RowCount) && grid.IsHandleCreated && (grid.FirstDisplayedScrollingRowIndex != firstIndex))
			{
				grid.FirstDisplayedScrollingRowIndex = firstIndex;
			}

			int hotkeyIndex = this.IndexOfShownCharacter(hotkeyTitle);
			if (hotkeyBoxShown && (hotkeyIndex >= 0))
			{
				this.ShowCharacterHotkeyEditor(hotkeyIndex);
				this._characterHotkeyBox.RestoreCaptureTimeLimit(hotkeyTimeLimit);
			}

			this.UpdateCharactersSelection();
		}

		// Runs a handler of the grid's own events: a push of the rows meanwhile waits for the event to end
		private void InCharactersGridEvent(Action handler)
		{
			this._charactersGridEventDepth++;
			try
			{
				handler();
			}
			finally
			{
				this._charactersGridEventDepth--;
			}
		}

		private void CharactersGrid_CellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
		{
			CharacterRow row = this.ShownCharacterAt(e.RowIndex);
			if ((row == null) || (e.ColumnIndex < 0) || (e.ColumnIndex >= this._charactersGrid.ColumnCount))
			{
				return;
			}

			DataGridViewColumn column = this._charactersGrid.Columns[e.ColumnIndex];
			switch (column.Name)
			{
				case MainForm.CharacterNameColumn:
					e.Value = row.Label + this.CharacterStatusText(row);
					break;
				case MainForm.CharacterShowNameColumn:
					e.Value = row.ShowName;
					break;
				case MainForm.CharacterLabelColumn:
					e.Value = row.ClientLabel;
					break;
				case MainForm.CharacterHotkeyColumn:
					e.Value = (row.Hotkey == Keys.None) ? string.Empty : HotkeyText.Format(row.Hotkey);
					break;
				case MainForm.CharacterHidePreviewColumn:
					e.Value = row.HidePreview;
					break;
				case MainForm.CharacterNeverAutoMinimizeColumn:
					e.Value = row.NeverAutoMinimize;
					break;
				case MainForm.CharacterLoginMarkColumn:
					e.Value = row.IsLoginScreenCharacter ? "●" : string.Empty;
					break;
				case MainForm.CharacterCycleGroupsColumn:
					e.Value = row.CycleGroupPositions.Count(position => position > 0) + " / " + this._cycleGroupNames.Count;
					break;
				default:
					if (column.Tag is int groupIndex)
					{
						int position = MainForm.CyclePositionOf(row, groupIndex);
						e.Value = (position > 0) ? "#" + position : string.Empty;
					}
					break;
			}
		}

		// An edit of the Label column or a tick of Show name, Hide preview or Never auto-minimize: the row shows it at once, the presenter
		// saves it and pushes the rows again
		private void CharactersGrid_CellValuePushed(object sender, DataGridViewCellValueEventArgs e)
		{
			CharacterRow row = this.ShownCharacterAt(e.RowIndex);
			if ((row == null) || this._suppressCharacterEvents || (e.ColumnIndex < 0) || (e.ColumnIndex >= this._charactersGrid.ColumnCount))
			{
				return;
			}

			this.InCharactersGridEvent(() =>
			{
				DataGridViewColumn column = this._charactersGrid.Columns[e.ColumnIndex];
				switch (column.Name)
				{
					case MainForm.CharacterShowNameColumn:
						row.ShowName = !(e.Value is bool shown) || shown;
						this.CharacterShowNameChanged?.Invoke(row.Title, row.ShowName);
						break;
					case MainForm.CharacterLabelColumn:
						string label = ((e.Value as string) ?? string.Empty).Trim();
						row.ClientLabel = label;
						this.CharacterLabelChanged?.Invoke(row.Title, label);
						break;
					case MainForm.CharacterHidePreviewColumn:
						row.HidePreview = (e.Value is bool hidden) && hidden;
						this.ThumbnailStateChanged?.Invoke(row.Title, row.HidePreview);
						break;
					case MainForm.CharacterNeverAutoMinimizeColumn:
						row.NeverAutoMinimize = (e.Value is bool never) && never;
						this.CharacterNeverAutoMinimizeChanged?.Invoke(row.Title, row.NeverAutoMinimize);
						break;
					default:
						if (column.Tag is int groupIndex)
						{
							this.ApplyCycleGroupPositionEdit(row, groupIndex, e.Value);
						}
						break;
				}
			});
		}

		// A row that isn't open is greyed
		private void CharactersGrid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
		{
			CharacterRow row = this.ShownCharacterAt(e.RowIndex);
			if ((row != null) && !row.IsOpen)
			{
				e.CellStyle.ForeColor = SystemColors.GrayText;
			}
		}

		// The name cell's tooltip is the title itself (the key every setting uses) and the status words after it, which the narrow frozen column may not show in full; the
		// hotkey cell's is the hotkey in full ("Ctrl+Alt+Shift+F12" is wider than the narrow column, which has to leave room for
		// the Other... column at the default window); the login marker's says what the dot means
		private void CharactersGrid_CellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
		{
			CharacterRow row = this.ShownCharacterAt(e.RowIndex);
			if ((row == null) || (e.ColumnIndex < 0) || (e.ColumnIndex >= this._charactersGrid.ColumnCount))
			{
				return;
			}

			string column = this._charactersGrid.Columns[e.ColumnIndex].Name;
			if (column == MainForm.CharacterNameColumn)
			{
				e.ToolTipText = row.Title + this.CharacterStatusText(row);
			}
			else if ((column == MainForm.CharacterHotkeyColumn) && (row.Hotkey != Keys.None))
			{
				e.ToolTipText = HotkeyText.Format(row.Hotkey);
			}
			else if ((column == MainForm.CharacterLoginMarkColumn) && row.IsLoginScreenCharacter)
			{
				e.ToolTipText = this.CharactersText("LoginMarkCellText", "Listed as a login-screen character (set in the Login screens… window).");
			}
		}

		private void CharactersGrid_CellClick(object sender, DataGridViewCellEventArgs e)
		{
			CharacterRow row = this.ShownCharacterAt(e.RowIndex);
			if ((row == null) || (e.ColumnIndex < 0) || (e.ColumnIndex >= this._charactersGrid.ColumnCount))
			{
				return;
			}

			DataGridViewColumn column = this._charactersGrid.Columns[e.ColumnIndex];
			if (column.Name == MainForm.CharacterHotkeyColumn)
			{
				this.ShowCharacterHotkeyEditor(e.RowIndex);
				// The cell opened for a key: the box waits for it with the time limit a click on a box has
				this._characterHotkeyBox?.StartCaptureTimeLimit();
				return;
			}

			this.HideCharacterHotkeyEditor();
			if (column.Name == MainForm.CharacterCycleGroupsColumn)
			{
				this.RunAfterClick(() => this.PromptCharacterCycleGroups(row));
			}
			else if (column.Name == MainForm.CharacterOtherColumn)
			{
				this.ShowCharacterOther(row);
			}
		}

		// F2 or Enter on a hotkey cell opens the hotkey box, as a click does; on an "Other…" cell they open its window (Space
		// does, as the cell is a button)
		private void CharactersGrid_KeyDown(object sender, KeyEventArgs e)
		{
			DataGridViewCell current = this._charactersGrid.CurrentCell;
			if ((current == null) || ((e.KeyCode != Keys.F2) && (e.KeyCode != Keys.Enter)))
			{
				return;
			}

			string column = this._charactersGrid.Columns[current.ColumnIndex].Name;
			if (column == MainForm.CharacterHotkeyColumn)
			{
				this.ShowCharacterHotkeyEditor(current.RowIndex);
				this._characterHotkeyBox?.StartCaptureTimeLimit();
			}
			else if (column == MainForm.CharacterOtherColumn)
			{
				this.ShowCharacterOther(this.ShownCharacterAt(current.RowIndex));
			}
			else
			{
				return;
			}

			e.Handled = true;
			e.SuppressKeyPress = true;
		}

		// The grid's current row, or null (no row, or the rows are being replaced)
		private CharacterRow SelectedCharacterRow()
		{
			DataGridViewCell current = this._charactersGrid?.CurrentCell;
			return (current == null) ? null : this.ShownCharacterAt(current.RowIndex);
		}

		// An in-cell edit of a cycle group column: typing a number (1 to CycleGroupPositions.MaxPosition) puts the character at
		// that position as typed, gaps kept; a character that held it leaves the group. 0 or empty removes it. Invalid or
		// refused entries change nothing
		private void ApplyCycleGroupPositionEdit(CharacterRow row, int groupIndex, object rawValue)
		{
			string text = (rawValue as string)?.Trim() ?? string.Empty;
			if (text.StartsWith("#", StringComparison.Ordinal))
			{
				text = text.Substring(1).Trim();
			}

			int targetPosition;
			if (string.IsNullOrEmpty(text) || (text == "0"))
			{
				targetPosition = 0;
			}
			else if (!int.TryParse(text, out targetPosition) || (targetPosition < 0) || (targetPosition > CycleGroupPositions.MaxPosition))
			{
				int columnIndex = this._charactersGrid.Columns[MainForm.CharacterCycleGroupColumnPrefix + groupIndex]?.Index ?? -1;
				int rowIndex = this.IndexOfShownCharacter(row.Title);
				if ((columnIndex >= 0) && (rowIndex >= 0))
				{
					this._charactersGrid.InvalidateCell(columnIndex, rowIndex);
				}
				return;
			}

			int currentPosition = MainForm.CyclePositionOf(row, groupIndex);
			if (targetPosition == currentPosition)
			{
				return;
			}

			this.CharacterCycleGroupPositionChanged?.Invoke(groupIndex, row.Title, targetPosition);
		}

		// --- The hotkey box: one HotkeyInputControl, made on the first edit, placed over the hotkey cell being edited ---

		private void EnsureCharacterHotkeyBox()
		{
			if (this._characterHotkeyBox != null)
			{
				return;
			}

			this._characterHotkeyBox = new HotkeyInputControl
			{
				Name = "CharacterHotkeyBox",
				Visible = false,
				BorderStyle = BorderStyle.FixedSingle,
				// The cell's height, not the font's
				AutoSize = false
			};
			this._characterHotkeyBox.HotkeyChanged += (sender, e) =>
			{
				CharacterRow row = this.ShownCharacterAt(this._characterHotkeyRowIndex);
				if ((row == null) || this._suppressCharacterEvents)
				{
					return;
				}

				row.Hotkey = this._characterHotkeyBox.Hotkey;
				this._charactersGrid.InvalidateCell(this._charactersGrid.Columns[MainForm.CharacterHotkeyColumn].Index, this._characterHotkeyRowIndex);
				// The same path as the Hotkeys tab's per-client rows: the presenter refuses a profile hotkey's key through
				// SetClientHotkey, else saves and registers the hotkeys anew
				this.InCharactersGridEvent(() => this.ClientHotkeyChanged?.Invoke(row.Title, row.Hotkey));
			};
			this._characterHotkeyBox.Leave += (sender, e) => this.HideCharacterHotkeyEditor();
			this._charactersGrid.Controls.Add(this._characterHotkeyBox);
		}

		private void ShowCharacterHotkeyEditor(int rowIndex)
		{
			CharacterRow row = this.ShownCharacterAt(rowIndex);
			if (row == null)
			{
				return;
			}

			this.EnsureCharacterHotkeyBox();
			this._characterHotkeyRowIndex = rowIndex;
			this._characterHotkeyBox.SetHotkeySilently(row.Hotkey);
			if (this.PlaceCharacterHotkeyEditor())
			{
				this._characterHotkeyBox.BringToFront();
				this._characterHotkeyBox.Focus();
			}
		}

		// The box over its cell (true), or hidden while the cell is scrolled out of sight or under the frozen column (false). The box's own Visible
		// isn't read anywhere: it answers false whenever an ancestor isn't shown, so the edited row's index is the state
		private bool PlaceCharacterHotkeyEditor()
		{
			if ((this._characterHotkeyBox == null) || (this._characterHotkeyRowIndex < 0))
			{
				return false;
			}

			// Only the part of the cell in the area that scrolls: the box never lies over the frozen name column or the grid's
			// scroll bar, and goes when too little of the cell is left to type into
			Rectangle visible = Rectangle.Intersect(this.CharacterCellBounds(MainForm.CharacterHotkeyColumn, this._characterHotkeyRowIndex), this.CharacterScrollingArea());
			if (visible.Width < this.LogicalToDeviceUnits(MainForm.MinHotkeyBoxWidth))
			{
				this._characterHotkeyBox.Visible = false;
				return false;
			}

			this._characterHotkeyBox.Bounds = visible;
			this._characterHotkeyBox.Visible = true;
			return true;
		}

		// The part of the grid's client area in which the columns that aren't frozen scroll: right of the frozen columns, left
		// of the vertical scroll bar when the rows need one, above the horizontal one when the columns need one
		private Rectangle CharacterScrollingArea()
		{
			DataGridView grid = this._charactersGrid;
			int left = grid.Columns.Cast<DataGridViewColumn>().Where(column => column.Visible && column.Frozen).Sum(column => column.Width);
			int columnsWidth = grid.Columns.Cast<DataGridViewColumn>().Where(column => column.Visible).Sum(column => column.Width);
			int rowsHeight = grid.Rows.GetRowsHeight(DataGridViewElementStates.Visible) + grid.ColumnHeadersHeight;
			bool verticalBar = rowsHeight > grid.ClientSize.Height;
			int right = grid.ClientSize.Width - (verticalBar ? SystemInformation.VerticalScrollBarWidth : 0);
			bool horizontalBar = columnsWidth > right;
			int bottom = grid.ClientSize.Height - (horizontalBar ? SystemInformation.HorizontalScrollBarHeight : 0);
			return new Rectangle(left, 0, Math.Max(0, right - left), Math.Max(0, bottom));
		}

		// Where a cell is in the grid's client area, from the grid's scroll position and the sizes of its headers, rows and
		// columns; empty for a row scrolled out of sight. Computed here rather than asked of the grid
		// (GetCellDisplayRectangle), which answers an empty rectangle whenever an ancestor of the grid isn't shown
		internal Rectangle CharacterCellBounds(string columnName, int rowIndex)
		{
			DataGridView grid = this._charactersGrid;
			DataGridViewColumn column = grid.Columns[columnName];
			int first = grid.FirstDisplayedScrollingRowIndex;
			int shown = grid.DisplayedRowCount(true);
			if ((column == null) || (rowIndex < 0) || (rowIndex >= grid.RowCount) || (first < 0) || (rowIndex < first) || (rowIndex >= first + shown))
			{
				return Rectangle.Empty;
			}

			int y = grid.ColumnHeadersVisible ? grid.ColumnHeadersHeight : 0;
			for (int i = first; i < rowIndex; i++)
			{
				y += grid.Rows[i].Height;
			}

			// Frozen columns don't scroll sideways; the others start after them, less the scrolling offset
			int x = 0;
			foreach (DataGridViewColumn other in grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && (c.DisplayIndex < column.DisplayIndex)))
			{
				x += other.Width;
			}

			if (!column.Frozen)
			{
				x -= grid.HorizontalScrollingOffset;
			}

			return new Rectangle(x, y, column.Width, grid.Rows[rowIndex].Height);
		}

		private void HideCharacterHotkeyEditor()
		{
			this._characterHotkeyRowIndex = -1;
			if (this._characterHotkeyBox != null)
			{
				this._characterHotkeyBox.Visible = false;
			}
		}

		// Shows a client's hotkey in its row without reporting it back (a key the presenter refused), as the Hotkeys tab's
		// row did
		public void SetClientHotkey(string title, Keys hotkey)
		{
			foreach (CharacterRow row in this._characterRows)
			{
				if (row.Title == title)
				{
					row.Hotkey = hotkey;
				}
			}

			int index = this.IndexOfShownCharacter(title);
			if ((index < 0) || (this._charactersGrid == null))
			{
				return;
			}

			this._charactersGrid.InvalidateCell(this._charactersGrid.Columns[MainForm.CharacterHotkeyColumn].Index, index);
			if ((this._characterHotkeyRowIndex == index) && (this._characterHotkeyBox != null))
			{
				this._characterHotkeyBox.SetHotkeySilently(hotkey);
			}
		}

		// --- The "Groups" checklist (more than MaxCycleGroupColumns groups) and the group editor's "Add member…" picker ---

		// The checklist of a client's cycle groups, ticked where it is a member
		internal DialogBase BuildCycleGroupsPickDialog(CharacterRow row, out CheckedListBox list)
		{
			this._cycleGroupsPickLoad = this._charactersProfileLoads;
			DialogBase dialog = this.CreateDialog(LocalizationExtensions.Format(this.CharactersText("CycleGroupsPickTitle", "Cycle groups of {0}"), "Cycle groups of {0}", row.Label), new Size(360, 330));
			Label prompt = new Label { Text = this.CharactersText("CycleGroupsPickPrompt", "Tick the cycle groups this client is in:"), Location = new Point(9, 10), Size = new Size(340, 20) };
			CheckedListBox groups = new CheckedListBox { Location = new Point(12, 34), Size = new Size(336, 240), IntegralHeight = false, CheckOnClick = true };
			for (int i = 0; i < this._cycleGroupNames.Count; i++)
			{
				groups.Items.Add(this._cycleGroupNames[i], MainForm.CyclePositionOf(row, i) > 0);
			}

			dialog.Controls.Add(prompt);
			dialog.Controls.Add(groups);
			dialog.AddDialogButtons(290);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			list = groups;
			return dialog;
		}

		private void PromptCharacterCycleGroups(CharacterRow row)
		{
			using (DialogBase dialog = this.BuildCycleGroupsPickDialog(row, out CheckedListBox list))
			{
				if (this.ShowModalDialog(dialog) == DialogResult.OK)
				{
					this.ApplyCharacterCycleGroupPick(row, list);
				}
			}
		}

		// The groups ticked in the checklist go to the presenter as one request (one save, one registration of the hotkeys),
		// and in a grid event: a push of the rows meanwhile waits for it, as for a click on a group column. Nothing is sent
		// when no tick differs from the groups the client is in
		internal void ApplyCharacterCycleGroupPick(CharacterRow row, CheckedListBox list)
		{
			if (this._cycleGroupsPickLoad != this._charactersProfileLoads)
			{
				return;
			}

			List<int> picked = new List<int>();
			bool changed = false;
			for (int i = 0; i < list.Items.Count; i++)
			{
				bool ticked = list.GetItemChecked(i);
				changed |= ticked != (MainForm.CyclePositionOf(row, i) > 0);
				if (ticked)
				{
					picked.Add(i);
				}
			}

			if (changed)
			{
				this.InCharactersGridEvent(() => this.CharacterCycleGroupsSet?.Invoke(row.Title, picked));
			}
		}

		// The rows that aren't in the group, as the "Add member…" picker lists them (the page's order: open clients first)
		internal IReadOnlyList<CharacterRow> CycleGroupMemberCandidates(int groupIndex)
		{
			return this._characterRows.Where(row => MainForm.CyclePositionOf(row, groupIndex) == 0).ToList();
		}

		// The group editor's "Add member…" (plan decision 7): a checklist of the characters not in the group; the ticked ones
		// join the group in the list's order
		internal DialogBase BuildAddMembersDialog(string groupName, IReadOnlyList<CharacterRow> candidates, out CheckedListBox list)
		{
			this._addMembersPickLoad = this._charactersProfileLoads;
			DialogBase dialog = this.CreateDialog(LocalizationExtensions.Format(this.TabText("CharactersTabPage", "AddMembersTitle", "Add members to {0}"), "Add members to {0}", groupName), new Size(360, 330));
			Label prompt = new Label { Text = this.TabText("CharactersTabPage", "AddMembersPrompt", "Tick the characters to add; they go to the end of the group in this order:"), Location = new Point(9, 10), Size = new Size(340, 20) };
			CheckedListBox members = new CheckedListBox { Location = new Point(12, 34), Size = new Size(336, 240), IntegralHeight = false, CheckOnClick = true };
			foreach (CharacterRow row in candidates ?? new List<CharacterRow>())
			{
				members.Items.Add(new ClientListItem(row.Title, row.Label));
			}

			dialog.Controls.Add(prompt);
			dialog.Controls.Add(members);
			dialog.AddDialogButtons(290);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			list = members;
			return dialog;
		}

		// The picked titles in the list's order, or null if cancelled
		private List<string> PromptAddMembers(string groupName, IReadOnlyList<CharacterRow> candidates)
		{
			using (DialogBase dialog = this.BuildAddMembersDialog(groupName, candidates, out CheckedListBox list))
			{
				if ((this.ShowModalDialog(dialog) != DialogResult.OK) || (this._addMembersPickLoad != this._charactersProfileLoads))
				{
					return null;
				}

				return list.CheckedItems.Cast<object>().Select(MainForm.ClientKeyOf).ToList();
			}
		}

		// A client in the "Add member…" list: its name (the key the group saves) and how it shows
		private sealed class ClientListItem
		{
			public ClientListItem(string key, string label)
			{
				this.Key = key;
				this.Label = label;
			}

			public string Key { get; }
			public string Label { get; }
			public override string ToString() => this.Label;
		}

		private static string ClientKeyOf(object item)
		{
			return (item is ClientListItem client) ? client.Key : item?.ToString();
		}
	}
}
