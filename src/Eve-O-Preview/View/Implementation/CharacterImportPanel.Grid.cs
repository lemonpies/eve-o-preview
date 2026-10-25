using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The import panel's grid (settings GUI plan 4.8 item 2): virtual mode over the rows the presenter pushed, grouped by the
	// settings folders a character was found in. Each group has a header row whose tick ticks the folder; a character's row
	// has a tick, its name (or "id N" in grey while it has none, where the name may be typed), the folders and its status.
	// Open and known characters are ticked and greyed, and their tick can't be changed. The filter box narrows the rows by
	// name or id; a group whose rows are all filtered out is not shown.
	public partial class CharacterImportPanel
	{
		public const string TickColumn = "TickColumn";
		public const string NameColumn = "NameColumn";
		public const string FoundInColumn = "FoundInColumn";
		public const string StatusColumn = "StatusColumn";

		// One line of the grid: a folder group's header, or a character's row
		public sealed class ImportGridItem
		{
			public ImportGridItem(string groupName, IReadOnlyList<CharacterImportRowView> groupRows)
			{
				this.GroupName = groupName;
				this.GroupRows = groupRows;
			}

			public ImportGridItem(CharacterImportRowView row)
			{
				this.Row = row;
			}

			public bool IsGroup => this.Row == null;
			public string GroupName { get; }
			// Every row of the folder group, filtered or not: the group's tick ticks them all
			public IReadOnlyList<CharacterImportRowView> GroupRows { get; }
			public CharacterImportRowView Row { get; }
		}

		private readonly List<ImportGridItem> _shownItems = new List<ImportGridItem>();
		private Font _groupFont;
		// Above zero while the grid is in one of its own events (a tick, a typed name): a push that changes the number of lines
		// then waits for the event to end (a change of RowCount inside one sets the current cell again from within the grid,
		// which the DataGridView refuses, as the Characters grid found)
		private int _gridEventDepth;

		public DataGridView Grid { get; private set; }
		// The lines the grid shows: group headers and the rows that pass the filter, in the grid's order
		public IReadOnlyList<ImportGridItem> ShownItems => this._shownItems;

		private DataGridView BuildGrid()
		{
			this.Grid = new DataGridView
			{
				Name = "ImportGrid",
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
				StandardTab = true,
				BackgroundColor = SystemColors.Window
			};
			this.Grid.RowTemplate.Height = this.LogicalToDeviceUnits(22);

			this.Grid.Columns.Add(new DataGridViewCheckBoxColumn
			{
				Name = CharacterImportPanel.TickColumn,
				Width = this.LogicalToDeviceUnits(30),
				SortMode = DataGridViewColumnSortMode.NotSortable,
				ValueType = typeof(bool),
				TrueValue = true,
				FalseValue = false
			});
			DataGridViewTextBoxColumn nameColumn = this.CreateTextColumn(CharacterImportPanel.NameColumn, 190, readOnly: false);
			nameColumn.MinimumWidth = this.LogicalToDeviceUnits(160);
			nameColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
			this.Grid.Columns.Add(nameColumn);
			this.Grid.Columns.Add(this.CreateTextColumn(CharacterImportPanel.FoundInColumn, 150, readOnly: true));
			this.Grid.Columns.Add(this.CreateTextColumn(CharacterImportPanel.StatusColumn, 110, readOnly: true));

			this.Grid.CellValueNeeded += this.Grid_CellValueNeeded;
			this.Grid.CellValuePushed += this.Grid_CellValuePushed;
			this.Grid.CellBeginEdit += this.Grid_CellBeginEdit;
			this.Grid.EditingControlShowing += this.Grid_EditingControlShowing;
			this.Grid.CellFormatting += this.Grid_CellFormatting;
			this.Grid.CellToolTipTextNeeded += this.Grid_CellToolTipTextNeeded;
			// A tick counts at once, not only when the cell is left (as on the Characters page)
			this.Grid.CurrentCellDirtyStateChanged += (sender, e) =>
			{
				if (this.Grid.IsCurrentCellDirty && (this.Grid.CurrentCell is DataGridViewCheckBoxCell))
				{
					this.Grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
				}
			};
			// The grid raises DataError for a value a cell can't take; it is shown as the cell's default, not as a dialog, as the
			// Characters grid does
			this.Grid.DataError += (sender, e) => e.ThrowException = false;
			return this.Grid;
		}

		private DataGridViewTextBoxColumn CreateTextColumn(string name, int logicalWidth, bool readOnly)
		{
			return new DataGridViewTextBoxColumn
			{
				Name = name,
				Width = this.LogicalToDeviceUnits(logicalWidth),
				ReadOnly = readOnly,
				SortMode = DataGridViewColumnSortMode.NotSortable,
				MaxInputLength = 100
			};
		}

		private void RefreshGridTexts()
		{
			DataGridViewColumnCollection columns = this.Grid.Columns;
			columns[CharacterImportPanel.TickColumn].HeaderText = string.Empty;
			columns[CharacterImportPanel.TickColumn].ToolTipText = CharacterImportPanel.ImportText("TickColumn.ToolTip",
				"Ticked rows are brought in. A folder's row ticks the whole folder. Default: nothing of yours is ticked");
			columns[CharacterImportPanel.NameColumn].HeaderText = CharacterImportPanel.ImportText("NameColumn", "Name");
			columns[CharacterImportPanel.NameColumn].ToolTipText = CharacterImportPanel.ImportText("NameColumn.ToolTip",
				"The character's name, from what EVE-O knows or from ESI. A row without one shows its id in grey: type the exact name there (a name that is not the character's exact name never matches a client). Default: none");
			columns[CharacterImportPanel.FoundInColumn].HeaderText = CharacterImportPanel.ImportText("FoundInColumn", "Found in");
			columns[CharacterImportPanel.FoundInColumn].ToolTipText = CharacterImportPanel.ImportText("FoundInColumn.ToolTip",
				"The settings folders (the launcher's groups) the character was found in. Default: none");
			columns[CharacterImportPanel.StatusColumn].HeaderText = CharacterImportPanel.ImportText("StatusColumn", "Status");
			columns[CharacterImportPanel.StatusColumn].ToolTipText = CharacterImportPanel.ImportText("StatusColumn.ToolTip",
				"open now, on the page (already a row of the Characters page), new, or no name. Default: none");
		}

		// The rows through the filter, grouped by the folders found in (the groups by name), named rows first in each group
		private void RefreshShownItems()
		{
			string filter = (this.FilterBox.Text ?? string.Empty).Trim();
			this._shownItems.Clear();
			foreach (IGrouping<string, CharacterImportRowView> group in this._state.Rows.GroupBy(row => row.FoundIn, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
			{
				List<CharacterImportRowView> shown = group.Where(row => CharacterImportPanel.RowMatches(row, filter))
					.OrderBy(row => row.HasName ? 0 : 1)
					.ThenBy(row => row.Name ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
					.ThenBy(row => row.Id)
					.ToList();
				if (shown.Count == 0)
				{
					continue;
				}

				this._shownItems.Add(new ImportGridItem(group.Key, group.ToList()));
				this._shownItems.AddRange(shown.Select(row => new ImportGridItem(row)));
			}

			if (this.Grid.RowCount != this._shownItems.Count)
			{
				if ((this._gridEventDepth > 0) && this.IsHandleCreated)
				{
					this.BeginInvoke(new Action(this.RefreshShownItems));
					return;
				}

				this.Grid.RowCount = this._shownItems.Count;
			}

			this.Grid.Invalidate();
		}

		// Runs a handler of the grid's own events (see _gridEventDepth)
		private void InGridEvent(Action handler)
		{
			this._gridEventDepth++;
			try
			{
				handler();
			}
			finally
			{
				this._gridEventDepth--;
			}
		}

		private static bool RowMatches(CharacterImportRowView row, string filter)
		{
			return (filter.Length == 0)
				|| ((row.Name != null) && (row.Name.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0))
				|| row.Id.ToString(CultureInfo.InvariantCulture).Contains(filter, StringComparison.Ordinal);
		}

		private ImportGridItem ShownItemAt(int rowIndex)
		{
			return ((rowIndex >= 0) && (rowIndex < this._shownItems.Count)) ? this._shownItems[rowIndex] : null;
		}

		private string ColumnNameAt(int columnIndex)
		{
			return ((columnIndex >= 0) && (columnIndex < this.Grid.ColumnCount)) ? this.Grid.Columns[columnIndex].Name : null;
		}

		// A group's tick: every row of the folder that can be ticked is ticked (a folder of open and known characters only shows ticked)
		private static bool GroupTicked(ImportGridItem item)
		{
			List<CharacterImportRowView> tickable = item.GroupRows.Where(row => !row.IsLocked).ToList();
			return (tickable.Count == 0) || tickable.All(row => row.Ticked);
		}

		public string StatusText(CharacterImportRowStatus status)
		{
			switch (status)
			{
				case CharacterImportRowStatus.OpenNow:
					return CharacterImportPanel.ImportText("StatusOpenNow", "open now");
				case CharacterImportRowStatus.OnThePage:
					return CharacterImportPanel.ImportText("StatusOnThePage", "on the page");
				case CharacterImportRowStatus.NoName:
					return CharacterImportPanel.ImportText("StatusNoName", "no name");
				default:
					return CharacterImportPanel.ImportText("StatusNew", "new");
			}
		}

		private string IdText(CharacterImportRowView row)
		{
			return LocalizationExtensions.Format(CharacterImportPanel.ImportText("NameUnnamed", "id {0}"), "id {0}", row.Id.ToString(CultureInfo.InvariantCulture));
		}

		private void Grid_CellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
		{
			ImportGridItem item = this.ShownItemAt(e.RowIndex);
			string column = this.ColumnNameAt(e.ColumnIndex);
			if ((item == null) || (column == null))
			{
				return;
			}

			if (item.IsGroup)
			{
				switch (column)
				{
					case CharacterImportPanel.TickColumn:
						e.Value = CharacterImportPanel.GroupTicked(item);
						break;
					case CharacterImportPanel.NameColumn:
						e.Value = LocalizationExtensions.Format(CharacterImportPanel.ImportText("GroupHeader", "{0} ({1})"), "{0} ({1})", item.GroupName, item.GroupRows.Count);
						break;
					default:
						e.Value = string.Empty;
						break;
				}

				return;
			}

			switch (column)
			{
				case CharacterImportPanel.TickColumn:
					e.Value = item.Row.Ticked;
					break;
				case CharacterImportPanel.NameColumn:
					e.Value = item.Row.HasName ? item.Row.Name : this.IdText(item.Row);
					break;
				case CharacterImportPanel.FoundInColumn:
					e.Value = item.Row.FoundIn;
					break;
				case CharacterImportPanel.StatusColumn:
					e.Value = this.StatusText(item.Row.Status);
					break;
			}
		}

		// A tick (of a row or a folder) or a name typed into a row without one
		private void Grid_CellValuePushed(object sender, DataGridViewCellValueEventArgs e)
		{
			ImportGridItem item = this.ShownItemAt(e.RowIndex);
			string column = this.ColumnNameAt(e.ColumnIndex);
			if ((item == null) || (column == null))
			{
				return;
			}

			if (column == CharacterImportPanel.TickColumn)
			{
				bool ticked = (e.Value is bool value) && value;
				IEnumerable<CharacterImportRowView> rows = item.IsGroup ? item.GroupRows : new[] { item.Row };
				foreach (CharacterImportRowView row in rows.Where(row => !row.IsLocked))
				{
					row.Ticked = ticked;
				}

				this.InGridEvent(this.ReportTicks);
			}
			else if ((column == CharacterImportPanel.NameColumn) && !item.IsGroup && !item.Row.HasName)
			{
				string name = ((e.Value as string) ?? string.Empty).Trim();
				if (name.Length > 0)
				{
					this.InGridEvent(() => this.NameTyped?.Invoke(item.Row.Id, item.Row.Tenant, name));
				}
			}
		}

		// Only a row's name while it has none, and the tick of a row or folder that isn't locked, can be edited
		private void Grid_CellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
		{
			ImportGridItem item = this.ShownItemAt(e.RowIndex);
			string column = this.ColumnNameAt(e.ColumnIndex);
			if ((item == null) || (column == null))
			{
				e.Cancel = true;
				return;
			}

			if (column == CharacterImportPanel.TickColumn)
			{
				e.Cancel = item.IsGroup ? item.GroupRows.All(row => row.IsLocked) : item.Row.IsLocked;
			}
			else if (column == CharacterImportPanel.NameColumn)
			{
				e.Cancel = item.IsGroup || item.Row.HasName;
			}
			else
			{
				e.Cancel = true;
			}
		}

		// The name cell of a row without one shows "id N"; the box to type the name in starts empty
		private void Grid_EditingControlShowing(object sender, DataGridViewEditingControlShowingEventArgs e)
		{
			DataGridViewCell current = this.Grid.CurrentCell;
			ImportGridItem item = (current != null) ? this.ShownItemAt(current.RowIndex) : null;
			if ((item != null) && !item.IsGroup && !item.Row.HasName && (e.Control is TextBox box) && (this.ColumnNameAt(current.ColumnIndex) == CharacterImportPanel.NameColumn))
			{
				box.Text = string.Empty;
			}
		}

		// Folder headers in bold; rows without a name, and locked rows, in grey
		private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
		{
			ImportGridItem item = this.ShownItemAt(e.RowIndex);
			if (item == null)
			{
				return;
			}

			if (item.IsGroup)
			{
				this._groupFont ??= new Font(this.Grid.Font, FontStyle.Bold);
				e.CellStyle.Font = this._groupFont;
			}
			else if (item.Row.IsLocked || (!item.Row.HasName && (this.ColumnNameAt(e.ColumnIndex) == CharacterImportPanel.NameColumn)))
			{
				e.CellStyle.ForeColor = Ui.CurrentPalette?.MutedText ?? SystemColors.GrayText;
			}
		}

		private void Grid_CellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
		{
			ImportGridItem item = this.ShownItemAt(e.RowIndex);
			string column = this.ColumnNameAt(e.ColumnIndex);
			if ((item == null) || (column == null))
			{
				return;
			}

			if (item.IsGroup)
			{
				e.ToolTipText = CharacterImportPanel.ImportText("GroupTick.ToolTip", "Tick this folder");
			}
			else if (column == CharacterImportPanel.NameColumn)
			{
				e.ToolTipText = this.IdText(item.Row) + ", " + this.StatusText(item.Row.Status);
			}
		}
	}
}
