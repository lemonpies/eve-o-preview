using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.View
{
	// The "Characters" page, part 2: the grid. Virtual mode (settings GUI plan 9.2 rule 4): the rows are the snapshot the presenter pushed,
	// read by CellValueNeeded and written back by CellValuePushed; no control per cell. The row's columns: the name (with what is known about
	// the title), the custom label (read only: it is edited in the Settings column), Hotkey (one shared HotkeyInputControl over the cell, made
	// on the first edit), and on the Cycle groups tab the Place column, "#N", the member's place in the group's cycle order (plan 4.3), and
	// the bin. Show name, Hide preview, Never minimize and the login-screen mark were columns here previously moved them to the Settings
	// column (MainForm.CharacterPanelTicks.cs); the column per cycle group of the Available characters tab went with, as the first column and
	// the Cycle groups tab show the groups. Every edit goes to the presenter one at a time, to the path the old control used. The rows are the
	// grid items of MainForm.CharactersGroupView.cs: a character's row, or a section header on the Cycle groups tab
	public partial class MainForm
	{
		private const string CharacterNameColumn = "NameColumn";
		private const string CharacterLabelColumn = "LabelColumn";
		private const string CharacterHotkeyColumn = "HotkeyColumn";
		private const string CharacterGearColumn = "GearColumn";
		// The least width of the hotkey cell the box is placed over while the grid is scrolled sideways, in logical pixels
		private const int MinHotkeyBoxWidth = 24;

		private DataGridView _charactersGrid;
		private HotkeyInputControl _characterHotkeyBox;
		// The shown row the hotkey box edits, or -1
		private int _characterHotkeyRowIndex = -1;
		// Above zero while the grid (or the hotkey box) is in one of its own events: SetCharacters then defers the rebuild
		private int _charactersGridEventDepth;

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

			// Compact widths (plan 10.10 MUST-4, A9): the fixed columns fit the pane at the default window size and at 150 % bounds without
			// horizontal clipping; LabelColumn takes the slack (Fill)
			this._charactersGrid.Columns.Add(this.CreateCharacterTextColumn(MainForm.CharacterNameColumn, 96, readOnly: true, frozen: true));
			// The label as the row shows it; the Settings column's box edits it
			DataGridViewTextBoxColumn labelColumn = this.CreateCharacterTextColumn(MainForm.CharacterLabelColumn, 48, readOnly: true, frozen: false);
			labelColumn.MinimumWidth = this.LogicalToDeviceUnits(48);
			labelColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
			this._charactersGrid.Columns.Add(labelColumn);
			DataGridViewTextBoxColumn hotkeyColumn = this.CreateCharacterTextColumn(MainForm.CharacterHotkeyColumn, 62, readOnly: true, frozen: false);
			hotkeyColumn.CellTemplate = new CharacterHotkeyCell();
			hotkeyColumn.MaxInputLength = 64;
			this._charactersGrid.Columns.Add(hotkeyColumn);
			// The Cycle groups tab's Place column (hidden on the Available characters tab, and while there is no group)
			DataGridViewTextBoxColumn placeColumn = this.CreateCharacterTextColumn(MainForm.CharacterPlaceColumn, 52, readOnly: false, frozen: false);
			placeColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
			placeColumn.Visible = false;
			this._charactersGrid.Columns.Add(placeColumn);
			// The bin of a member's row (MainForm.CharactersGear.cs) follows the Place column, so the gear stays the last column; the Groups
			// layout shows it with the Place column
			this._charactersGrid.Columns.Add(this.BuildCharacterRemoveColumn());
			// The gear of every row is the last column: narrow, with no header text (CharactersGrid_CellPainting draws the glyph; its click
			// opens the row's menu, MainForm.CharactersGear.cs)
			this._charactersGrid.Columns.Add(new DataGridViewButtonColumn
			{
				Name = MainForm.CharacterGearColumn,
				HeaderText = string.Empty,
				Width = this.LogicalToDeviceUnits(32),
				SortMode = DataGridViewColumnSortMode.NotSortable,
				Text = MainForm.GroupGearGlyph,
				UseColumnTextForButtonValue = true,
				FlatStyle = FlatStyle.Standard
			});

			this._charactersGrid.CellValueNeeded += this.CharactersGrid_CellValueNeeded;
			this._charactersGrid.CellValuePushed += this.CharactersGrid_CellValuePushed;
			this._charactersGrid.CellFormatting += this.CharactersGrid_CellFormatting;
			this._charactersGrid.CellToolTipTextNeeded += this.CharactersGrid_CellToolTipTextNeeded;
			this._charactersGrid.CellClick += this.CharactersGrid_CellClick;
			this._charactersGrid.CellContentClick += this.CharactersGrid_CellContentClick;
			this._charactersGrid.CellPainting += this.CharactersGrid_CellPainting;
			this._charactersGrid.CellPainting += this.CharactersGrid_RemoveCellPainting;
			// Move to group… and the Settings column follow the selected row
			this._charactersGrid.CurrentCellChanged += (sender, e) => this.UpdateCharactersSelection();
			// Rows the presenter pushed while a cell was being edited wait for the edit to end (SetCharacters)
			this._charactersGrid.CellEndEdit += (sender, e) => this.ShowCharactersPushedDuringEdit();
			this._charactersGrid.KeyDown += this.CharactersGrid_KeyDown;
			// The grid raises DataError for a value a cell can't take. Nothing in this grid is known to raise it: its columns are text
			// box columns and button columns (CreateCharacterTextColumn, BuildCharacterRemoveColumn), a text cell takes any string, and
			// a non-text push into the Place column reads as an empty text (ApplyCycleGroupPositionEdit, `as string`). The handler stays
			// so that such a value is shown as the cell's default, not as a dialog, as the Other programs grid does
			this._charactersGrid.DataError += (sender, e) => e.ThrowException = false;
			// The hotkey box sits over its cell: it follows the cell, and goes when the cell scrolls out of sight
			this._charactersGrid.Scroll += (sender, e) => _ = this.PlaceCharacterHotkeyEditor();
			this._charactersGrid.Resize += (sender, e) =>
			{
				this.FitCharacterColumnsToGrid();
				_ = this.PlaceCharacterHotkeyEditor();
			};
			this._charactersGrid.ColumnWidthChanged += (sender, e) => _ = this.PlaceCharacterHotkeyEditor();
			this.WireCharactersGroupView(this._charactersGrid);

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

		// The column headers and tooltips, in the window's language
		private void RefreshCharactersGridTexts()
		{
			if (this._charactersGrid == null)
			{
				return;
			}

			DataGridViewColumnCollection columns = this._charactersGrid.Columns;
			columns[MainForm.CharacterNameColumn].HeaderText = this.CharactersText(MainForm.CharacterNameColumn, "Character");
			columns[MainForm.CharacterLabelColumn].HeaderText = this.CharactersText(MainForm.CharacterLabelColumn, "Custom label");
			columns[MainForm.CharacterLabelColumn].ToolTipText = this.CharactersText(MainForm.CharacterLabelColumn + ".ToolTip",
				"A role or any text for this character (\"Scout\", \"Hauler\"), drawn on its preview where the Overlay page's Custom label row puts it, while that row is on. Default: none");
			columns[MainForm.CharacterHotkeyColumn].HeaderText = this.CharactersText(MainForm.CharacterHotkeyColumn, "Hotkey");
			columns[MainForm.CharacterHotkeyColumn].ToolTipText = this.CharactersText(MainForm.CharacterHotkeyColumn + ".ToolTip",
				"The key, mouse button or wheel that switches to this client: click the cell, then press it; Backspace clears it. Default: none");
			// The gear column has no header text; its tooltip, on the header and on the cells, says what the menu holds
			columns[MainForm.CharacterGearColumn].ToolTipText = this.CharactersText(MainForm.CharacterGearColumn + ".ToolTip",
				"Opens this character's menu: its settings window (preview mode, colors, preview size, zoom anchor, core mask, saved places), its cycle groups and, on the Available characters tab, Forget. Default: no overrides");
			// The bin column has no header text either; its tooltip says what a click does, and that nothing is asked
			columns[MainForm.CharacterRemoveColumn].ToolTipText = this.CharactersText(MainForm.CharacterRemoveColumn + ".ToolTip",
				"Takes this character out of this cycle group only, with no question: its settings and its other groups stay, and a drag from the Available characters tab puts it back. Default: none");

			this.RefreshCharactersGroupViewTexts();
			this.FitCharacterColumnHeaders();
		}

		// Every fixed column is at least as wide as the longest word of its header in the window's language (the header wraps at
		// spaces, and the row of headers grows in height with the lines), so no header is cut at the side
		private void FitCharacterColumnHeaders()
		{
			DataGridView grid = this._charactersGrid;
			// The names are measured in the window's language (the name column's natural width counts the longest)
			this.MeasureCharacterNameWidth();
			// The headers are drawn in the V6 bold body font (StyleV6Grid)
			Font font = grid.ColumnHeadersDefaultCellStyle.Font ?? MainForm.BodyBoldFont;
			foreach (DataGridViewColumn column in grid.Columns)
			{
				if (string.IsNullOrEmpty(column.HeaderText))
				{
					continue;
				}

				// The Label column's header stays on one line, whole: by design took the tick box columns away no other header wraps, so the row
				// of headers is one line high and a second line of it would be cut
				string[] parts = (column.Name == MainForm.CharacterLabelColumn) ? new[] { column.HeaderText } : column.HeaderText.Split(' ');
				int longest = parts.Max(word => TextRenderer.MeasureText(word, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width);
				// The room around the header word: what the cell's padding takes (12 px, 8 logical px at larger scales)
				int targetWidth = longest + Math.Max(12, this.LogicalToDeviceUnits(8));
				if (MainForm.CharacterColumnFloors.ContainsKey(column.Name))
				{
					// Its width is set by the grid's budget below, which leaves a hidden column (the Place column on the Available characters
					// tab) as it is: that one takes its natural width in this language now, so a language and back leave it as it was
					this.NoteCharacterColumnNaturalWidth(column, targetWidth);
					if (!column.Visible)
					{
						column.Width = this._characterColumnNaturalWidths[column.Name];
					}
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

		// The character of a grid row; null for a section header and for a row that isn't there
		private CharacterRow ShownCharacterAt(int rowIndex)
		{
			return this.GridItemAt(rowIndex)?.Row;
		}

		// The grid row of the first row of this character (a character in two groups has two), or -1
		private int IndexOfShownCharacter(string title)
		{
			if (title == null)
			{
				return -1;
			}

			for (int i = 0; i < this._characterGridItems.Count; i++)
			{
				if (!this._characterGridItems[i].IsHeader && (this._characterGridItems[i].Row.Title == title))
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
			CharacterGridItem item = this.GridItemAt(e.RowIndex);
			CharacterRow row = item?.Row;
			if ((row == null) || (e.ColumnIndex < 0) || (e.ColumnIndex >= this._charactersGrid.ColumnCount))
			{
				return;
			}

			DataGridViewColumn column = this._charactersGrid.Columns[e.ColumnIndex];
			switch (column.Name)
			{
				case MainForm.CharacterNameColumn:
					e.Value = this.CharacterNameCellText(item);
					break;
				case MainForm.CharacterLabelColumn:
					e.Value = row.ClientLabel;
					break;
				case MainForm.CharacterHotkeyColumn:
					e.Value = (row.Hotkey == Keys.None) ? string.Empty : HotkeyText.Format(row.Hotkey);
					break;
				case MainForm.CharacterPlaceColumn:
					int place = MainForm.CyclePositionOf(row, item.GroupIndex);
					e.Value = (place > 0) ? "#" + place : string.Empty;
					break;
			}
		}

		// An edit of a place: the row shows it at once, the presenter saves it and pushes the rows again
		private void CharactersGrid_CellValuePushed(object sender, DataGridViewCellValueEventArgs e)
		{
			CharacterGridItem item = this.GridItemAt(e.RowIndex);
			CharacterRow row = item?.Row;
			if ((row == null) || this._suppressCharacterEvents || (e.ColumnIndex < 0) || (e.ColumnIndex >= this._charactersGrid.ColumnCount))
			{
				return;
			}

			this.InCharactersGridEvent(() =>
			{
				if (this._charactersGrid.Columns[e.ColumnIndex].Name == MainForm.CharacterPlaceColumn)
				{
					// The Place column edits the place in the group of the section the row is in
					this.ApplyCycleGroupPositionEdit(row, item.GroupIndex, e.Value, MainForm.CharacterPlaceColumn);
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
		// the Other... column at the default window)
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
			else if ((column == MainForm.CharacterGearColumn) || (column == MainForm.CharacterRemoveColumn))
			{
				e.ToolTipText = this._charactersGrid.Columns[column].ToolTipText;
			}
		}

		private void CharactersGrid_CellClick(object sender, DataGridViewCellEventArgs e)
		{
			CharacterRow row = this.ShownCharacterAt(e.RowIndex);
			if ((row == null) || (e.ColumnIndex < 0) || (e.ColumnIndex >= this._charactersGrid.ColumnCount))
			{
				return;
			}

			if (row.Title != this._settingsPanelCharacterTitle)
			{
				// A click picks the character even on the row that is current already: the rows' refresh makes the first row current
				// without its being a pick (UpdateCharactersSelection), so the current cell does not change for a click there
				this.ShowCharacterInSettingsPanel(row.Title);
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
		}

		// The gear and the bin are button cells: a click on the button and Space on the focused cell both raise this event, and so does the
		// cell's accessible default action (Gear_AccessibleDefaultAction_OpensTheMenuOnce), so the menu opens once per click, and the bin
		// takes the character out of its group once
		private void CharactersGrid_CellContentClick(object sender, DataGridViewCellEventArgs e)
		{
			if ((e.ColumnIndex < 0) || (e.ColumnIndex >= this._charactersGrid.ColumnCount))
			{
				return;
			}

			string column = this._charactersGrid.Columns[e.ColumnIndex].Name;
			if (column == MainForm.CharacterGearColumn)
			{
				this.HideCharacterHotkeyEditor();
				this.ShowCharacterGearMenu(this.GridItemAt(e.RowIndex));
			}
			else if (column == MainForm.CharacterRemoveColumn)
			{
				this.HideCharacterHotkeyEditor();
				this.RemoveFromSection(this.GridItemAt(e.RowIndex));
			}
		}

		// F2 or Enter on a hotkey cell opens the hotkey box, as a click does; on a gear cell they open its menu, on a bin cell they take the
		// character out of its group (Space does both, as the cells are buttons)
		private void CharactersGrid_KeyDown(object sender, KeyEventArgs e)
		{
			DataGridViewCell current = this._charactersGrid.CurrentCell;
			if ((current == null) || this.HandleCharactersGroupKey(e) || ((e.KeyCode != Keys.F2) && (e.KeyCode != Keys.Enter)))
			{
				return;
			}

			string column = this._charactersGrid.Columns[current.ColumnIndex].Name;
			if (column == MainForm.CharacterHotkeyColumn)
			{
				this.ShowCharacterHotkeyEditor(current.RowIndex);
				this._characterHotkeyBox?.StartCaptureTimeLimit();
			}
			else if (column == MainForm.CharacterGearColumn)
			{
				this.ShowCharacterGearMenu(this.GridItemAt(current.RowIndex));
			}
			else if (column == MainForm.CharacterRemoveColumn)
			{
				this.RemoveFromSection(this.GridItemAt(current.RowIndex));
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

		// An in-cell edit of the Place column: typing a number (1 to CycleGroupPositions.MaxPosition) puts the character at
		// that position as typed, gaps kept; a character that held it leaves the group. 0 or empty removes it. Invalid or
		// refused entries change nothing. The cell of the column named is shown again after an invalid entry
		private void ApplyCycleGroupPositionEdit(CharacterRow row, int groupIndex, object rawValue, string columnName)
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
				int columnIndex = this._charactersGrid.Columns[columnName]?.Index ?? -1;
				// A character in two groups has a row in each section: the cell typed in may be in either
				foreach (int rowIndex in this.CharactersGridRowsOf(row.Title))
				{
					if (columnIndex >= 0)
					{
						this._charactersGrid.InvalidateCell(columnIndex, rowIndex);
					}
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

			if (this._charactersGrid == null)
			{
				return;
			}

			// A character in two groups has two rows
			foreach (int index in this.CharactersGridRowsOf(title))
			{
				this._charactersGrid.InvalidateCell(this._charactersGrid.Columns[MainForm.CharacterHotkeyColumn].Index, index);
				if ((this._characterHotkeyRowIndex == index) && (this._characterHotkeyBox != null))
				{
					this._characterHotkeyBox.SetHotkeySilently(hotkey);
				}
			}
		}
	}
}
