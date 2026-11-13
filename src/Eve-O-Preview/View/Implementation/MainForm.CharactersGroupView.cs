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
	// How the Characters page lists its characters
	public enum CharactersView
	{
		// One section per cycle group, in the groups' order, with the members in cycle order; "Not in a group" last. A character in
		// two groups has a row in each section
		Groups,

		// Every character once, as the page always listed them (the character order, the "#N" group columns)
		List
	}

	// The "Characters" page, part 6 (B2a of the design note 446): the groups view. The grid is the same virtual grid; its rows are
	// CharacterGridItems, a section header (painted over the whole row by CharactersGrid_RowPrePaint) or a character's row. In the
	// Groups view the per-group "#N" columns give way to one Place column, and Move up / Move down move the selected member in its
	// group's cycle (Alt+Up and Alt+Down too); in the List view they order the list, as before. The "Add member…" picker and the group's
	// menu are in MainForm.CharactersAddMembers.cs
	public partial class MainForm
	{
		private const string CharacterPlaceColumn = "PlaceColumn";

		// One row of the grid. A header names a section: a cycle group (GroupIndex 0 or more) or "Not in a group" (-1). A character's
		// row names its section's group (-1: in no group, or the List view) and, for a character in two groups, the other groups
		internal sealed class CharacterGridItem
		{
			private CharacterGridItem(CharacterRow row, int groupIndex, bool isHeader, int memberCount, string alsoIn)
			{
				this.Row = row;
				this.GroupIndex = groupIndex;
				this.IsHeader = isHeader;
				this.MemberCount = memberCount;
				this.AlsoIn = alsoIn;
			}

			public static CharacterGridItem Member(CharacterRow row, int groupIndex, string alsoIn)
			{
				return new CharacterGridItem(row, groupIndex, false, 0, alsoIn);
			}

			public static CharacterGridItem Header(int groupIndex, int memberCount)
			{
				return new CharacterGridItem(null, groupIndex, true, memberCount, null);
			}

			// Null for a header
			public CharacterRow Row { get; }
			public int GroupIndex { get; }
			public bool IsHeader { get; }
			// A header's members: the group's size, or the characters in no group
			public int MemberCount { get; }
			// The names of the other groups the character is in, joined; null when it is in no other group
			public string AlsoIn { get; }
		}

		// The rows of the grid, in the grid's order
		private readonly List<CharacterGridItem> _characterGridItems = new List<CharacterGridItem>();
		// The rows above were built as sections (the Groups view with at least one group). The mode may change before they are built again
		private bool _characterGridGroupsLayout;
		// The player's choice of view (true: Groups); null until they chose, then the view follows the groups the profile has
		private bool? _charactersGroupsChoice;
		private ComboBox _charactersViewCombo;
		private Button _characterMoveToGroupButton;

		public Action<bool> CharactersGroupsViewChanged { get; set; }
		public Action<int, int> CycleGroupMoveRequested { get; set; }

		public ComboBox CharactersViewCombo
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersViewCombo;
			}
		}

		public Button CharacterMoveToGroupButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterMoveToGroupButton;
			}
		}

		internal IReadOnlyList<CharacterGridItem> CharacterGridItems => this._characterGridItems;

		// The saved choice, pushed by the presenter; the player's pick (the View box) reports through CharactersGroupsViewChanged
		public bool? CharactersGroupsView
		{
			get => this._charactersGroupsChoice;
			set => this._charactersGroupsChoice = value;
		}

		private IReadOnlyList<(Keys Forward, Keys Backward, bool KeepPlace)> _cycleGroupHeaders = Array.Empty<(Keys, Keys, bool)>();

		// The keys and the resume choice of each group, pushed by the presenter; the section headers show the keys, the gear menu the choice
		public IReadOnlyList<(Keys Forward, Keys Backward, bool KeepPlace)> CycleGroupHeaders
		{
			get => this._cycleGroupHeaders;
			set
			{
				this._cycleGroupHeaders = value ?? Array.Empty<(Keys, Keys, bool)>();
				this._charactersGrid?.Invalidate();
			}
		}

		// The group's keys as its header shows them: "F13 / Ctrl+F13" (forward / backward), one alone when only one is set, empty for none
		internal string GroupKeysText(int groupIndex)
		{
			if ((groupIndex < 0) || (groupIndex >= this._cycleGroupHeaders.Count))
			{
				return string.Empty;
			}

			(Keys forward, Keys backward, bool _) = this._cycleGroupHeaders[groupIndex];
			return string.Join(" / ", new[] { forward, backward }.Where(key => key != Keys.None).Select(HotkeyText.Format));
		}

		// Whether the group resumes where it left off, as last pushed
		internal bool GroupKeepsPlace(int groupIndex)
		{
			return (groupIndex >= 0) && (groupIndex < this._cycleGroupHeaders.Count) && this._cycleGroupHeaders[groupIndex].KeepPlace;
		}

		// The view the page shows now: the player's choice, else Groups while the profile has a cycle group and List while it has none
		public CharactersView CharactersViewMode => (this._charactersGroupsChoice ?? (this._cycleGroupNames.Count > 0)) ? CharactersView.Groups : CharactersView.List;

		// The Groups view lists sections only when there is a group to make one
		private bool GroupsLayout => (this.CharactersViewMode == CharactersView.Groups) && (this._cycleGroupNames.Count > 0);

		private Control BuildCharactersViewCombo()
		{
			this._charactersViewCombo = new ComboBox
			{
				Name = "CharactersViewCombo",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = this.LogicalToDeviceUnits(120),
				Margin = new Padding(0, 1, 8, 0)
			};
			this._charactersViewCombo.SelectedIndexChanged += (s, e) =>
			{
				if (!this._suppressCharacterEvents)
				{
					this.ChooseCharactersView(this._charactersViewCombo.SelectedIndex == 0);
				}
			};
			return this._charactersViewCombo;
		}

		private Button BuildCharactersMoveToGroupButton()
		{
			this._characterMoveToGroupButton = new Button
			{
				Name = "CharacterMoveToGroupButton",
				Text = this.CharactersText("MoveToGroupButton", "Move to group…"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(0, 0, 4, 0),
				Enabled = false
			};
			this._characterMoveToGroupButton.Click += (s, e) => this.RunAfterClick(() =>
			{
				CharacterGridItem item = this.CurrentGridItem();
				if ((item != null) && !item.IsHeader)
				{
					this.ShowHeaderMenu(this.BuildCharacterGroupMenu(item));
				}
			});
			return this._characterMoveToGroupButton;
		}

		// The player picked a view: remembered, and the rows are listed again
		internal void ChooseCharactersView(bool groups)
		{
			this._charactersGroupsChoice = groups;
			this.CharactersGroupsViewChanged?.Invoke(groups);
			this.RefreshShownCharacterRows();
		}

		// The wiring of the grid for sections: called when the grid is built
		private void WireCharactersGroupView(DataGridView grid)
		{
			grid.RowPrePaint += this.CharactersGrid_RowPrePaint;
			grid.MouseClick += this.CharactersGrid_MouseClick;
			grid.CellBeginEdit += this.CharactersGrid_CellBeginEdit;
			this.WireCharactersDrag(grid);
			// The names are measured in the grid's font, which the page's styling sets after the first rows are shown
			grid.FontChanged += (sender, e) => this.FitCharacterNameColumn();
		}

		// The Place column and the group columns: the Groups view shows Place (while there is a group), the List view the group columns
		private void ApplyCharactersViewColumns()
		{
			DataGridView grid = this._charactersGrid;
			if (grid == null)
			{
				return;
			}

			bool groups = this.CharactersViewMode == CharactersView.Groups;
			this.SetCharacterColumnVisible(grid.Columns[MainForm.CharacterPlaceColumn], groups && (this._cycleGroupNames.Count > 0));
			foreach (DataGridViewColumn column in grid.Columns.Cast<DataGridViewColumn>().Where(MainForm.IsCycleGroupColumn).ToList())
			{
				this.SetCharacterColumnVisible(column, !groups);
			}
		}

		private void SetCharacterColumnVisible(DataGridViewColumn column, bool visible)
		{
			if ((column == null) || (column.Visible == visible))
			{
				return;
			}

			DataGridView grid = this._charactersGrid;
			this.HideCharacterHotkeyEditor();
			if (!visible && ReferenceEquals(grid.CurrentCell?.OwningColumn, column))
			{
				// The current cell moves to the name cell of its row: a hidden column can't hold it
				int rowIndex = grid.CurrentCell.RowIndex;
				grid.CurrentCell = (rowIndex >= 0) && (rowIndex < grid.RowCount) ? grid.Rows[rowIndex].Cells[MainForm.CharacterNameColumn] : null;
			}

			column.Visible = visible;
		}

		// The View box shows the view the page is in
		private void SyncCharactersViewCombo()
		{
			if ((this._charactersViewCombo == null) || (this._charactersViewCombo.Items.Count < 2))
			{
				return;
			}

			int index = (this.CharactersViewMode == CharactersView.Groups) ? 0 : 1;
			if (this._charactersViewCombo.SelectedIndex != index)
			{
				bool suppress = this._suppressCharacterEvents;
				this._suppressCharacterEvents = true;
				this._charactersViewCombo.SelectedIndex = index;
				this._suppressCharacterEvents = suppress;
			}
		}

		// The texts of this part, in the window's language: the View box, the Place column, the hint under the grid and the tooltips of the
		// buttons that differ per view. Called with the grid's texts
		private void RefreshCharactersGroupViewTexts()
		{
			DataGridView grid = this._charactersGrid;
			if (grid == null)
			{
				return;
			}

			DataGridViewColumn place = grid.Columns[MainForm.CharacterPlaceColumn];
			place.HeaderText = this.CharactersText(MainForm.CharacterPlaceColumn, "Place");
			place.ToolTipText = this.CharactersText(MainForm.CharacterPlaceColumn + ".ToolTip",
				"This character's place in its group's cycle order; the cycle keys skip places nobody holds. Type a number from 1 to 999 to set it; a character that had that number leaves the group (0 or empty removes the character from the group). Default: last in the group");

			if (this._charactersViewCombo != null)
			{
				bool suppress = this._suppressCharacterEvents;
				this._suppressCharacterEvents = true;
				this._charactersViewCombo.Items.Clear();
				this._charactersViewCombo.Items.Add(this.CharactersText("CharactersViewCombo.Groups", "View: Groups"));
				this._charactersViewCombo.Items.Add(this.CharactersText("CharactersViewCombo.List", "View: List"));
				this._charactersViewCombo.SelectedIndex = (this.CharactersViewMode == CharactersView.Groups) ? 0 : 1;
				this._suppressCharacterEvents = suppress;
				int widest = this._charactersViewCombo.Items.Cast<string>().Max(text => TextRenderer.MeasureText(text, this._charactersViewCombo.Font).Width);
				this._charactersViewCombo.Width = Math.Max(this.LogicalToDeviceUnits(100), widest + this.LogicalToDeviceUnits(30));
			}

			if (this._characterMoveToGroupButton != null)
			{
				this._characterMoveToGroupButton.Text = this.CharactersText("MoveToGroupButton", "Move to group…");
			}
		}

		// The hint under the grid and the tooltips of Move up and Move down, per view
		private void RefreshCharactersViewHints()
		{
			bool groups = this._characterGridGroupsLayout;
			if (this._charactersGroupColumnsHint != null)
			{
				this._charactersGroupColumnsHint.Text = groups
					? this.CharactersText("CharactersGroupsViewHintLabel", "Type a place number in the Place column (0 removes; a character that has it leaves the group), or use Move up and Move down.")
					: this.CharactersText("CharactersGroupColumnsHintLabel", "Type a place number in a group column (0 removes).");
			}

			if (this._charactersToolTip == null)
			{
				return;
			}

			this._charactersToolTip.SetToolTip(this._characterMoveUpButton, groups
				? this.CharactersText("CharacterMoveUpButton.Groups.ToolTip", "Moves the selected character earlier in its group's cycle (Alt+Up). Default: new members go last")
				: this.CharactersText("CharacterMoveUpButton.ToolTip", "Moves the selected character up in this list (Alt+Up). Default: alphabetical order"));
			this._charactersToolTip.SetToolTip(this._characterMoveDownButton, groups
				? this.CharactersText("CharacterMoveDownButton.Groups.ToolTip", "Moves the selected character later in its group's cycle (Alt+Down). Default: new members go last")
				: this.CharactersText("CharacterMoveDownButton.ToolTip", "Moves the selected character down in this list (Alt+Down). Default: alphabetical order"));
			this._charactersToolTip.SetToolTip(this._characterMoveToGroupButton, this.CharactersText("MoveToGroupButton.ToolTip",
				"Moves the selected character to another cycle group, adds it to one more, or takes it out of its group. Default: none"));
			if (this._charactersViewCombo != null)
			{
				this._charactersToolTip.SetToolTip(this._charactersViewCombo, this.CharactersText("CharactersViewCombo.ToolTip",
					"Groups lists the characters under their cycle groups, in cycle order. List lists every character once. Default: Groups when the profile has a cycle group, else List"));
			}
		}

		// --- The rows of the grid ---

		private CharacterGridItem GridItemAt(int rowIndex)
		{
			return ((rowIndex >= 0) && (rowIndex < this._characterGridItems.Count)) ? this._characterGridItems[rowIndex] : null;
		}

		// The grid's current row, or null
		private CharacterGridItem CurrentGridItem()
		{
			DataGridViewCell current = this._charactersGrid?.CurrentCell;
			return (current == null) ? null : this.GridItemAt(current.RowIndex);
		}

		// The row's text of the name column: the name, what is known about the title, and for a character in two groups the others
		internal string CharacterNameCellText(CharacterGridItem item)
		{
			string text = item.Row.Label + this.CharacterStatusText(item.Row);
			if (item.AlsoIn != null)
			{
				text += " · " + LocalizationExtensions.Format(this.CharactersText("AlsoInGroup", "also in {0}"), "also in {0}", item.AlsoIn);
			}

			return text;
		}

		// The grid row of the first character shown (a section header is none), or 0 when there is none
		private int FirstCharacterRowIndex()
		{
			int index = this._characterGridItems.FindIndex(item => !item.IsHeader);
			return (index < 0) ? 0 : index;
		}

		// The grid row of the first row for this title, or -1
		internal int CharactersGridRowOf(string title)
		{
			return this.IndexOfShownCharacter(title);
		}

		// The grid rows of the rows for this title: two for a character in two groups
		internal IReadOnlyList<int> CharactersGridRowsOf(string title)
		{
			List<int> rows = new List<int>();
			for (int i = 0; i < this._characterGridItems.Count; i++)
			{
				if (!this._characterGridItems[i].IsHeader && (this._characterGridItems[i].Row.Title == title))
				{
					rows.Add(i);
				}
			}

			return rows;
		}

		// The rows of the sections (the Groups view) or of the list, from the rows the filter and the Show choice leave
		private List<CharacterGridItem> BuildCharacterGridItems(List<CharacterRow> shown)
		{
			List<CharacterGridItem> items = new List<CharacterGridItem>();
			int groupCount = this._cycleGroupNames.Count;
			if (!this.GroupsLayout)
			{
				items.AddRange(shown.Select(row => CharacterGridItem.Member(row, -1, null)));
				return items;
			}

			// A filter or the Show choice that left rows out leaves a section with no row out as well
			bool narrowed = shown.Count < this._characterRows.Count;
			for (int group = 0; group < groupCount; group++)
			{
				int groupIndex = group;
				List<CharacterRow> members = shown
					.Select((row, index) => (Row: row, Index: index, Place: MainForm.CyclePositionOf(row, groupIndex)))
					.Where(entry => entry.Place > 0)
					.OrderBy(entry => entry.Place)
					.ThenBy(entry => entry.Index)
					.Select(entry => entry.Row)
					.ToList();
				if ((members.Count == 0) && narrowed)
				{
					continue;
				}

				items.Add(CharacterGridItem.Header(groupIndex, this._characterRows.Count(row => MainForm.CyclePositionOf(row, groupIndex) > 0)));
				items.AddRange(members.Select(row => CharacterGridItem.Member(row, groupIndex, this.OtherGroupNames(row, groupIndex))));
			}

			List<CharacterRow> loose = shown.Where(row => !this.GroupIndexesOf(row).Any()).ToList();
			// An empty one while a character is dragged, so a drop can take it out of its group
			if ((loose.Count > 0) || this._characterDragOffersOut)
			{
				items.Add(CharacterGridItem.Header(-1, loose.Count));
				items.AddRange(loose.Select(row => CharacterGridItem.Member(row, -1, null)));
			}

			return items;
		}

		// The indexes of the cycle groups the character is in
		private IEnumerable<int> GroupIndexesOf(CharacterRow row)
		{
			for (int group = 0; group < this._cycleGroupNames.Count; group++)
			{
				if (MainForm.CyclePositionOf(row, group) > 0)
				{
					yield return group;
				}
			}
		}

		// The names of the groups the character is in besides this one, joined; null when there are none
		private string OtherGroupNames(CharacterRow row, int groupIndex)
		{
			List<string> others = this.GroupIndexesOf(row).Where(group => group != groupIndex).Select(group => this._cycleGroupNames[group]).ToList();
			return (others.Count == 0) ? null : string.Join(", ", others);
		}

		// The members of a group in its cycle order (every row of the page, whatever the filter shows)
		private List<string> CycleGroupMemberTitles(int groupIndex)
		{
			return this._characterRows
				.Select((row, index) => (Row: row, Index: index, Place: MainForm.CyclePositionOf(row, groupIndex)))
				.Where(entry => entry.Place > 0)
				.OrderBy(entry => entry.Place)
				.ThenBy(entry => entry.Index)
				.Select(entry => entry.Row.Title)
				.ToList();
		}

		// Tells a row apart across a push of the rows: the title and the section; a section's header by its group
		private static string GridItemKey(CharacterGridItem item)
		{
			if (item == null)
			{
				return null;
			}

			return item.IsHeader ? "\u0001header\u0001" + item.GroupIndex : item.Row.Title + "\u0001" + item.GroupIndex;
		}

		// The grid row of the item with this key; else, for a character, of the first row with its title; else -1
		private int IndexOfGridItemKey(string key, string title)
		{
			if (key != null)
			{
				for (int i = 0; i < this._characterGridItems.Count; i++)
				{
					if (MainForm.GridItemKey(this._characterGridItems[i]) == key)
					{
						return i;
					}
				}
			}

			return this.IndexOfShownCharacter(title);
		}

		// Shows the rows given, keeping the selected cell, the first row shown and the hotkey box on their rows (plan 4.6)
		private void RefreshCharactersGrid(List<CharacterRow> rows)
		{
			DataGridView grid = this._charactersGrid;
			if (grid == null)
			{
				return;
			}

			List<CharacterGridItem> previous = this._characterGridItems.ToList();
			CharacterGridItem selected = this.GridItemAt(grid.CurrentCell?.RowIndex ?? -1);
			string selectedKey = MainForm.GridItemKey(selected);
			string selectedTitle = selected?.Row?.Title;
			int selectedColumn = grid.CurrentCell?.ColumnIndex ?? 0;
			int first = grid.FirstDisplayedScrollingRowIndex;
			CharacterGridItem firstItem = ((first >= 0) && (first < previous.Count)) ? previous[first] : null;
			bool hotkeyBoxShown = this._characterHotkeyRowIndex >= 0;
			CharacterGridItem hotkeyItem = ((this._characterHotkeyRowIndex >= 0) && (this._characterHotkeyRowIndex < previous.Count)) ? previous[this._characterHotkeyRowIndex] : null;
			// Hiding the box moves the focus off it and showing it again brings the focus back anew: its time limit is carried across
			(long? Deadline, bool EndedAtTimeLimit) hotkeyTimeLimit = this._characterHotkeyBox?.CaptureTimeLimitState ?? default;
			if ((this._characterTitleToSelect != null) && rows.Any(row => row.Title == this._characterTitleToSelect))
			{
				selectedKey = null;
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

			this._characterGridGroupsLayout = this.GroupsLayout;
			this._characterGridItems.Clear();
			this._characterGridItems.AddRange(this.BuildCharacterGridItems(rows));
			this._shownCharacterRows.Clear();
			this._shownCharacterRows.AddRange(this._characterGridItems.Where(item => !item.IsHeader).Select(item => item.Row));
			this.ApplyCharactersViewColumns();
			this.SyncCharactersViewCombo();
			if (grid.RowCount != this._characterGridItems.Count)
			{
				grid.RowCount = this._characterGridItems.Count;
			}

			grid.Invalidate();

			int selectedIndex = this.IndexOfGridItemKey(selectedKey, selectedTitle);
			if (selectedIndex >= 0)
			{
				int column = ((selectedColumn >= 0) && (selectedColumn < grid.ColumnCount) && grid.Columns[selectedColumn].Visible) ? selectedColumn : grid.Columns[MainForm.CharacterNameColumn].Index;
				DataGridViewCell cell = grid.Rows[selectedIndex].Cells[column];
				if (grid.CurrentCell != cell)
				{
					grid.CurrentCell = cell;
				}
			}

			int firstIndex = this.IndexOfGridItemKey(MainForm.GridItemKey(firstItem), firstItem?.Row?.Title);
			if ((firstIndex >= 0) && (firstIndex < grid.RowCount) && grid.IsHandleCreated && (grid.FirstDisplayedScrollingRowIndex != firstIndex))
			{
				grid.FirstDisplayedScrollingRowIndex = firstIndex;
			}

			int hotkeyIndex = this.IndexOfGridItemKey(MainForm.GridItemKey(hotkeyItem), hotkeyItem?.Row?.Title);
			if (hotkeyBoxShown && (hotkeyIndex >= 0) && !this._characterGridItems[hotkeyIndex].IsHeader)
			{
				this.ShowCharacterHotkeyEditor(hotkeyIndex);
				this._characterHotkeyBox.RestoreCaptureTimeLimit(hotkeyTimeLimit);
			}

			this.RefreshCharactersViewHints();
			this.FitCharacterNameColumn();
			this.UpdateCharactersSelection();
		}

		// --- Move up, Move down, Alt+Up, Alt+Down ---

		// Move up / Move down follow the selected row: in the Groups view the member moves in its group's cycle, next to the row above or
		// below it in its section; in the List view the row moves in the list (only with no filter and Show = All, as the order of
		// the list is the whole page's)
		private void UpdateCharactersMoveButtons()
		{
			if ((this._characterMoveUpButton == null) || (this._characterMoveDownButton == null) || (this._characterMoveToGroupButton == null))
			{
				return;
			}

			CharacterGridItem item = this.CurrentGridItem();
			int rowIndex = this._charactersGrid?.CurrentCell?.RowIndex ?? -1;
			bool up = false;
			bool down = false;
			bool moveToGroup = false;
			if ((item != null) && !item.IsHeader)
			{
				if (this._characterGridGroupsLayout)
				{
					up = (item.GroupIndex >= 0) && this.IsMemberOfGroupAt(rowIndex - 1, item.GroupIndex);
					down = (item.GroupIndex >= 0) && this.IsMemberOfGroupAt(rowIndex + 1, item.GroupIndex);
					moveToGroup = true;
				}
				else
				{
					string filter = (this._charactersFilterBox?.Text ?? string.Empty).Trim();
					bool canReorder = (filter.Length == 0) && (this.ShownKind() == CharactersShown.All);
					up = canReorder && (rowIndex > 0);
					down = canReorder && (rowIndex < this._characterGridItems.Count - 1);
				}
			}

			this._characterMoveUpButton.Enabled = up;
			this._characterMoveDownButton.Enabled = down;
			// Move to group… is a Groups view button: the List view's row has no room to spare for it
			this._characterMoveToGroupButton.Visible = this._characterGridGroupsLayout;
			this._characterMoveToGroupButton.Enabled = moveToGroup;
		}

		private bool IsMemberOfGroupAt(int rowIndex, int groupIndex)
		{
			CharacterGridItem item = this.GridItemAt(rowIndex);
			return (item != null) && !item.IsHeader && (item.GroupIndex == groupIndex);
		}

		// The buttons and Alt+Up / Alt+Down: the selected row moves one place, and stays selected with the grid in focus, so the key or
		// the button can be used again
		private void MoveSelectedInView(int offset)
		{
			if (!(offset < 0 ? this._characterMoveUpButton : this._characterMoveDownButton).Enabled)
			{
				return;
			}

			CharacterGridItem item = this.CurrentGridItem();
			if ((item == null) || item.IsHeader)
			{
				return;
			}

			if (this._characterGridGroupsLayout)
			{
				CharacterGridItem neighbour = this.GridItemAt(this._charactersGrid.CurrentCell.RowIndex + offset);
				List<string> order = this.CycleGroupMemberTitles(item.GroupIndex);
				int own = order.IndexOf(item.Row.Title);
				int other = order.IndexOf(neighbour.Row.Title);
				if ((own < 0) || (other < 0))
				{
					return;
				}

				(order[own], order[other]) = (order[other], order[own]);
				this.InCharactersGridEvent(() => this.CycleGroupMembershipRenumberRequested?.Invoke(item.GroupIndex, order));
			}
			else
			{
				this.InCharactersGridEvent(() => this.CharacterOrderMoveRequested?.Invoke(item.Row.Title, offset));
			}

			this._charactersGrid.Focus();
		}

		// --- Keys and mouse on the grid ---

		// Alt+Up and Alt+Down move the selected row; Enter on a group's header opens "Add member…"; the menu key (or Shift+F10) opens the
		// menu of the row or header. true: the key is handled
		private bool HandleCharactersGroupKey(KeyEventArgs e)
		{
			if (this.CharactersTextEditIsOpen())
			{
				return false;
			}

			if (e.Alt && !e.Control && !e.Shift && ((e.KeyCode == Keys.Up) || (e.KeyCode == Keys.Down)))
			{
				this.MoveSelectedInView((e.KeyCode == Keys.Up) ? -1 : 1);
			}
			else if ((e.KeyCode == Keys.Apps) || (e.Shift && (e.KeyCode == Keys.F10)))
			{
				this.ShowMenuOfGridItem(this.CurrentGridItem());
			}
			else if ((e.KeyCode == Keys.Enter) && (this.CurrentGridItem() is CharacterGridItem header) && header.IsHeader && (header.GroupIndex >= 0))
			{
				this.ActivateGroupHeader(header.GroupIndex, GroupHeaderPart.Add);
			}
			else
			{
				return false;
			}

			e.Handled = true;
			e.SuppressKeyPress = true;
			return true;
		}

		// A cell that belongs to a header can't be edited, nor a Place cell of a row in no group
		private void CharactersGrid_CellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
		{
			CharacterGridItem item = this.GridItemAt(e.RowIndex);
			if ((item == null) || item.IsHeader || ((this._charactersGrid.Columns[e.ColumnIndex].Name == MainForm.CharacterPlaceColumn) && (item.GroupIndex < 0)))
			{
				e.Cancel = true;
			}
		}

		// A click on a header's "Add member…" or its gear, a right click on a header (the group's menu) or on a character's row (its group
		// menu). The rest is the grid's own
		private void CharactersGrid_MouseClick(object sender, MouseEventArgs e)
		{
			DataGridView.HitTestInfo hit = this._charactersGrid.HitTest(e.X, e.Y);
			CharacterGridItem item = (hit.Type == DataGridViewHitTestType.Cell) ? this.GridItemAt(hit.RowIndex) : null;
			if (item == null)
			{
				return;
			}

			if (e.Button == MouseButtons.Right)
			{
				this._charactersGrid.CurrentCell = this._charactersGrid.Rows[hit.RowIndex].Cells[hit.ColumnIndex];
				this.RunAfterClick(() => this.ShowMenuOfGridItem(item));
			}
			else if ((e.Button == MouseButtons.Left) && item.IsHeader && (item.GroupIndex >= 0))
			{
				GroupHeaderPart part = this.HitGroupHeaderPart(hit.RowIndex, e.Location);
				if (part != GroupHeaderPart.None)
				{
					this.RunAfterClick(() => this.ActivateGroupHeader(item.GroupIndex, part));
				}
			}
		}

		// The menu of a header (the group's) or of a character's row (its groups)
		private void ShowMenuOfGridItem(CharacterGridItem item)
		{
			if (item == null)
			{
				return;
			}

			if (item.IsHeader)
			{
				if (item.GroupIndex >= 0)
				{
					this.ShowHeaderMenu(this.BuildGroupSectionMenu(item.GroupIndex));
				}
			}
			else if (this._cycleGroupNames.Count > 0)
			{
				this.ShowHeaderMenu(this.BuildCharacterGroupMenu(item));
			}
		}

		// --- The section headers ---

		internal enum GroupHeaderPart
		{
			None,
			Add,
			Gear
		}

		private const string GroupGearGlyph = "⚙";

		// Where "Add member…" and the gear are in a header's band; empty for "Not in a group", which has neither
		private (Rectangle Add, Rectangle Gear) GroupHeaderParts(Rectangle band, bool hasGroupActions)
		{
			if (!hasGroupActions)
			{
				return (Rectangle.Empty, Rectangle.Empty);
			}

			int pad = this.LogicalToDeviceUnits(6);
			Rectangle gear = new Rectangle(band.Right - this.LogicalToDeviceUnits(26) - pad, band.Y, this.LogicalToDeviceUnits(26), band.Height);
			int addWidth = TextRenderer.MeasureText(this.CharactersText("AddMemberLink", "Add member…"), MainForm.BodyFont).Width + (2 * pad);
			return (new Rectangle(gear.X - addWidth, band.Y, addWidth, band.Height), gear);
		}

		// The width of a header's band: the grid's client area without the vertical scroll bar, which the grid shows over its right edge
		// when the rows need one (the gear would lie half under it)
		internal int GroupHeaderBandWidth()
		{
			return this.CharacterScrollingArea().Right;
		}

		private Rectangle GroupHeaderBand(int rowIndex)
		{
			Rectangle row = this.CharacterCellBounds(MainForm.CharacterNameColumn, rowIndex);
			return row.IsEmpty ? Rectangle.Empty : new Rectangle(0, row.Y, this.GroupHeaderBandWidth(), row.Height);
		}

		// Which part of a group's header a point of the grid (its client coordinates) is on
		internal GroupHeaderPart HitGroupHeaderPart(int rowIndex, Point clientPoint)
		{
			Rectangle band = this.GroupHeaderBand(rowIndex);
			(Rectangle add, Rectangle gear) = this.GroupHeaderParts(band, true);
			if (gear.Contains(clientPoint))
			{
				return GroupHeaderPart.Gear;
			}

			return add.Contains(clientPoint) ? GroupHeaderPart.Add : GroupHeaderPart.None;
		}

		// "Add member…" opens the picker for the group, the gear its menu
		internal void ActivateGroupHeader(int groupIndex, GroupHeaderPart part)
		{
			if (part == GroupHeaderPart.Add)
			{
				this.PromptAddMembers(groupIndex);
			}
			else if (part == GroupHeaderPart.Gear)
			{
				this.ShowHeaderMenu(this.BuildGroupSectionMenu(groupIndex));
			}
		}

		private string GroupHeaderName(CharacterGridItem item)
		{
			return (item.GroupIndex >= 0) && (item.GroupIndex < this._cycleGroupNames.Count)
				? this._cycleGroupNames[item.GroupIndex]
				: this.CharactersText("NotInAGroup", "Not in a group");
		}

		// A section header is painted over the whole row: its name and size, then "Add member…" and the gear, in the palette's colors. The
		// grid does not paint the row's cells
		private void CharactersGrid_RowPrePaint(object sender, DataGridViewRowPrePaintEventArgs e)
		{
			CharacterGridItem item = this.GridItemAt(e.RowIndex);
			if ((item == null) || !item.IsHeader)
			{
				return;
			}

			DataGridView grid = this._charactersGrid;
			UiPalette palette = Ui.CurrentPalette;
			Rectangle band = new Rectangle(0, e.RowBounds.Y, this.GroupHeaderBandWidth(), e.RowBounds.Height);
			bool current = (grid.CurrentCell != null) && (grid.CurrentCell.RowIndex == e.RowIndex);
			using (SolidBrush back = new SolidBrush((current && grid.Focused) ? palette.GridSelectionBack : palette.GridHeaderBack))
			{
				e.Graphics.FillRectangle(back, band);
			}

			using (Pen line = new Pen(palette.CardBorder))
			{
				e.Graphics.DrawLine(line, band.Left, band.Bottom - 1, band.Right, band.Bottom - 1);
			}

			(Rectangle add, Rectangle gear) = this.GroupHeaderParts(band, item.GroupIndex >= 0);
			int right = (item.GroupIndex >= 0) ? add.X : band.Right;
			Rectangle text = new Rectangle(band.X + this.LogicalToDeviceUnits(6), band.Y, Math.Max(0, right - band.X - this.LogicalToDeviceUnits(10)), band.Height);
			TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
			string title = this.GroupHeaderName(item) + "  (" + item.MemberCount + ")";
			TextRenderer.DrawText(e.Graphics, title, MainForm.BodyBoldFont, text, palette.BodyText, flags);
			string keys = this.GroupKeysText(item.GroupIndex);
			if (keys.Length > 0)
			{
				// The keys follow the name in the muted color, in what room the name leaves
				int keysX = text.X + TextRenderer.MeasureText(e.Graphics, title, MainForm.BodyBoldFont, text.Size, flags).Width + this.LogicalToDeviceUnits(12);
				Rectangle keysBox = new Rectangle(keysX, text.Y, Math.Max(0, text.Right - keysX), text.Height);
				TextRenderer.DrawText(e.Graphics, keys, MainForm.BodyFont, keysBox, palette.HeaderMutedText, flags);
			}

			if (item.GroupIndex >= 0)
			{
				TextRenderer.DrawText(e.Graphics, this.CharactersText("AddMemberLink", "Add member…"), MainForm.BodyFont, add, palette.HeaderLinkText,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
				using (Font symbols = new Font("Segoe UI Symbol", MainForm.BodyFont.Size + 3f))
				{
					TextRenderer.DrawText(e.Graphics, MainForm.GroupGearGlyph, symbols, gear, palette.BodyText,
						TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
				}
			}

			if (current && grid.Focused)
			{
				ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(band, -1, -1));
			}

			this.PaintCharacterDropLine(e.Graphics, e.RowIndex, e.RowBounds);
			e.Handled = true;
		}
	}
}
