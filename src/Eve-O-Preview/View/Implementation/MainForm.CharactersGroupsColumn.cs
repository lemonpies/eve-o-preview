using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, the first column (laid out top down as did on 2026-11-27): the buttons Import characters, Import cycle groups,
	// Import launch groups and Add character… (before them Import configuration…, only while the page is in the setup wizard;
	// MainForm.CharactersImportConfiguration.cs), a gap, New group, then one row per cycle group with its name, its member count, both cycle
	// keys and whether it resumes where it left off. The picked row is the group the middle column's Cycle groups tab shows, and a click on
	// a row (the keyboard moving to it) also shows the group's settings in the third column, every time (the row's gear did until then).
	// With no cycle group at all the column holds its buttons and nothing else: nothing here makes a group for the player. The rows and the
	// New group button are the drop targets of a drag from the Available characters tab (MainForm.CharactersDrag.cs): they take only its
	// CharacterDragSelection (a member's reorder drag carries a CharacterGridItem, which they refuse), both show they will take the drop for
	// the length of the drag, a drop on a row adds the characters to that group's end, and a drop on the button asks the New group question
	// with them in the group it makes
	public partial class MainForm
	{
		private const string CycleGroupNameColumn = "GroupColumn";
		// The frame the drop targets show while a drag is on, in logical pixels
		private const int DropTargetFrameWidth = 2;

		// What a row of the column carries, as last built from the rows and the headers the presenter pushed
		internal sealed class CycleGroupListRow
		{
			public CycleGroupListRow(string name, int memberCount, Keys forward, Keys backward, bool keepPlace)
			{
				this.Name = name;
				this.MemberCount = memberCount;
				this.Forward = forward;
				this.Backward = backward;
				this.KeepPlace = keepPlace;
			}

			public string Name { get; }
			public int MemberCount { get; }
			public Keys Forward { get; }
			public Keys Backward { get; }
			public bool KeepPlace { get; }
		}

		private GroupBox _cycleGroupsColumnGroupBox;
		private DataGridView _cycleGroupsGrid;
		private Button _newCycleGroupButton;
		private Button _importCycleGroupsButton;
		private Button _charactersImportButton;
		private Button _importLaunchGroupsButton;
		private Button _addCharacterByNameButton;
		// Above zero while the rows of the column are rebuilt or its selection is set from the page: a selection change then picks nothing
		private int _cycleGroupsGridSync;
		private readonly List<CycleGroupListRow> _cycleGroupColumnRows = new List<CycleGroupListRow>();
		// True for the length of a drag from the Available characters tab: the rows and the New group button show they take the drop
		private bool _cycleGroupDropTargetsMarked;
		// The row the drag is over (-1: none), and whether it is over the New group button
		private int _cycleGroupDropRow = -1;
		private bool _newGroupDropHover;

		internal IReadOnlyList<CycleGroupListRow> CycleGroupColumnRows => this._cycleGroupColumnRows;

		// New group, and a drop of characters on it: the titles the group starts with, none for the button
		public Action<List<string>> CycleGroupCreateRequested { get; set; }

		// Import cycle groups: the button asks the presenter, which asks for the file
		public Action CycleGroupsImportRequested { get; set; }

		// Whether the drop targets show they take a drop (a drag from the Available characters tab is on), and the row the drag is over
		internal bool CycleGroupDropTargetsMarked => this._cycleGroupDropTargetsMarked;
		internal int CycleGroupDropRow => this._cycleGroupDropRow;

		public DataGridView CycleGroupsGrid
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._cycleGroupsGrid;
			}
		}

		public Button NewCycleGroupButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._newCycleGroupButton;
			}
		}

		// gives it its work: until then it is there, and off
		public Button ImportCycleGroupsButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._importCycleGroupsButton;
			}
		}

		public Button CharactersImportButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersImportButton;
			}
		}

		public Button ImportLaunchGroupsButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._importLaunchGroupsButton;
			}
		}

		public Button AddCharacterByNameButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._addCharacterByNameButton;
			}
		}

		// The group the column has picked: the one the presenter selected last (SetCycleGroups) or the player picked here, else the first
		// while there is one; -1 with no group
		internal int PickedCycleGroupIndex
		{
			get
			{
				if ((this._selectedCycleGroupIndex >= 0) && (this._selectedCycleGroupIndex < this._cycleGroupNames.Count))
				{
					return this._selectedCycleGroupIndex;
				}

				return (this._cycleGroupNames.Count > 0) ? 0 : -1;
			}
		}

		private GroupBox BuildCharactersGroupsColumn()
		{
			this._cycleGroupsColumnGroupBox = this.NewCharactersCard("CycleGroupsColumnGroupBox", "Cycle groups");

			// The ways in, on top: they wrap onto more rows as the column needs, and a gap of a group's width parts them from New group
			FlowLayoutPanel imports = new FlowLayoutPanel
			{
				Name = "CycleGroupsImportFlowPanel",
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				WrapContents = true,
				Padding = new Padding(0, 2, 0, Ui.Px(this, Ui.GroupGap)),
				Margin = new Padding(0)
			};
			imports.Controls.Add(this.BuildImportConfigurationButton());
			// The import we ship (the "Import characters" dialog, which the Setup page's button opens too)
			this._charactersImportButton = this.NewCharactersWindowButton("CharactersImportButton", "Import characters");
			this._charactersImportButton.Margin = new Padding(0, 0, 4, 4);
			this._charactersImportButton.Click += (sender, e) => this.CharacterImportRequested?.Invoke();
			this._importCycleGroupsButton = this.NewCharactersWindowButton("ImportCycleGroupsButton", "Import cycle groups");
			this._importCycleGroupsButton.Margin = new Padding(0, 0, 4, 4);
			this._importCycleGroupsButton.Click += (sender, e) => this.RunAfterClick(() => this.CycleGroupsImportRequested?.Invoke());
			// The launch groups' question the Cycle groups window's "Add from launcher…" asks, in its own window over this one
			// (PromptLaunchGroups)
			this._importLaunchGroupsButton = this.NewCharactersWindowButton("ImportLaunchGroupsButton", "Import launch groups");
			this._importLaunchGroupsButton.Margin = new Padding(0, 0, 4, 4);
			this._importLaunchGroupsButton.Click += (sender, e) => this.RunAfterClick(() => this.LaunchGroupsAddRequested?.Invoke());
			this._addCharacterByNameButton = this.NewCharactersWindowButton("AddCharacterByNameButton", "Add character…");
			this._addCharacterByNameButton.Margin = new Padding(0, 0, 4, 4);
			this._addCharacterByNameButton.Click += (sender, e) => this.RunAfterClick(this.AddCharacterByName);
			imports.Controls.Add(this._charactersImportButton);
			imports.Controls.Add(this._importCycleGroupsButton);
			imports.Controls.Add(this._importLaunchGroupsButton);
			imports.Controls.Add(this._addCharacterByNameButton);

			FlowLayoutPanel toolbar = new FlowLayoutPanel
			{
				Name = "CycleGroupsToolbarFlowPanel",
				Dock = DockStyle.Top,
				MinimumSize = new Size(0, Ui.Px(this, 30)),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				WrapContents = true,
				Padding = new Padding(0, 2, 0, 2),
				Margin = new Padding(0)
			};
			this._newCycleGroupButton = this.NewCharactersWindowButton("NewCycleGroupButton", "New group");
			this._newCycleGroupButton.Click += (sender, e) => this.RunAfterClick(this.RequestNewCycleGroup);
			// A drop of characters from the Available characters tab makes the group with them
			this._newCycleGroupButton.AllowDrop = true;
			this._newCycleGroupButton.DragEnter += this.NewCycleGroupButton_DragOver;
			this._newCycleGroupButton.DragOver += this.NewCycleGroupButton_DragOver;
			this._newCycleGroupButton.DragLeave += (sender, e) => this.ShowNewGroupDropHover(false);
			this._newCycleGroupButton.DragDrop += (sender, e) =>
			{
				this.ShowNewGroupDropHover(false);
				this.DropOnNewGroup(e.Data);
			};
			this._newCycleGroupButton.Paint += this.NewCycleGroupButton_Paint;
			toolbar.Controls.Add(this._newCycleGroupButton);

			// Fill first, then the docked rows (the last added docks outermost): the ways in on top, New group under them, then the list
			this._cycleGroupsColumnGroupBox.Controls.Add(this.BuildCycleGroupsGrid());
			this._cycleGroupsColumnGroupBox.Controls.Add(toolbar);
			this._cycleGroupsColumnGroupBox.Controls.Add(imports);
			return this._cycleGroupsColumnGroupBox;
		}

		// The column's buttons, for its width: Import configuration… only while the page is in the wizard, the one place it is shown
		private IEnumerable<Button> GroupsColumnButtons()
		{
			IEnumerable<Button> buttons = new[] { this._charactersImportButton, this._importCycleGroupsButton, this._importLaunchGroupsButton, this._addCharacterByNameButton, this._newCycleGroupButton };
			return this.CharactersPageLent ? buttons.Prepend(this._importConfigurationButton) : buttons;
		}

		// The rows: one text cell painted as two lines (the name with the member count, then the keys and the resume choice)
		private DataGridView BuildCycleGroupsGrid()
		{
			this._cycleGroupsGrid = new DataGridView
			{
				Name = "CycleGroupsGrid",
				Dock = DockStyle.Fill,
				ReadOnly = true,
				AllowUserToAddRows = false,
				AllowUserToDeleteRows = false,
				AllowUserToResizeRows = false,
				AllowUserToResizeColumns = false,
				AllowUserToOrderColumns = false,
				RowHeadersVisible = false,
				ColumnHeadersVisible = false,
				MultiSelect = false,
				SelectionMode = DataGridViewSelectionMode.FullRowSelect,
				AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
				ScrollBars = ScrollBars.Vertical,
				ShowCellToolTips = true,
				StandardTab = true
			};
			MainForm.ApplyGridSystemColors(this._cycleGroupsGrid);
			this._cycleGroupsGrid.RowTemplate.Height = (2 * MainForm.BodyFont.Height) + Ui.Px(this, 8);
			this._cycleGroupsGrid.Columns.Add(new DataGridViewTextBoxColumn
			{
				Name = MainForm.CycleGroupNameColumn,
				// The headers are hidden; without a text of its own the header would be the column's name
				HeaderText = string.Empty,
				AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
				MinimumWidth = Ui.Px(this, 60),
				ReadOnly = true,
				SortMode = DataGridViewColumnSortMode.NotSortable
			});

			this._cycleGroupsGrid.CellPainting += this.CycleGroupsGrid_CellPainting;
			// The keyboard (or a click) moved the current row to another group: that group is picked. A row the column's own refresh made
			// current is no pick (_cycleGroupsGridSync), nor is the row that holds the picked group already. Read once the current cell has
			// moved: while the selection changes, CurrentCell still names the row it leaves
			this._cycleGroupsGrid.CurrentCellChanged += (sender, e) =>
			{
				int row = this._cycleGroupsGrid.CurrentCell?.RowIndex ?? -1;
				if ((this._cycleGroupsGridSync == 0) && (row >= 0) && (row != this.PickedCycleGroupIndex))
				{
					this.PickCycleGroup(row);
				}
			};
			// A click on a row picks its group even when the row is current already, so the Settings column shows the group again after a
			// character was shown there (the GUI walk of 2026-11-28, item 10)
			this._cycleGroupsGrid.CellClick += (sender, e) =>
			{
				if (e.RowIndex >= 0)
				{
					this.PickCycleGroup(e.RowIndex);
				}
			};
			this._cycleGroupsGrid.CellToolTipTextNeeded += (sender, e) =>
			{
				if ((e.RowIndex >= 0) && (e.ColumnIndex >= 0))
				{
					e.ToolTipText = this.CycleGroupRowTitleText(e.RowIndex) + Environment.NewLine + this.CycleGroupRowDetailText(e.RowIndex);
				}
			};
			// A value a cell can't take is shown as the cell's default, not as a dialog, as the Characters grid does
			this._cycleGroupsGrid.DataError += (sender, e) => e.ThrowException = false;
			// A drop of characters from the Available characters tab on a row adds them to that group
			this._cycleGroupsGrid.AllowDrop = true;
			this._cycleGroupsGrid.DragEnter += this.CycleGroupsGrid_DragOver;
			this._cycleGroupsGrid.DragOver += this.CycleGroupsGrid_DragOver;
			this._cycleGroupsGrid.DragLeave += (sender, e) => this.ShowCycleGroupDropRow(-1);
			this._cycleGroupsGrid.DragDrop += (sender, e) =>
			{
				int row = this.CycleGroupRowAt(e);
				this.ShowCycleGroupDropRow(-1);
				this.DropOnCycleGroup(e.Data, row);
			};
			this._cycleGroupsGrid.RowPostPaint += this.CycleGroupsGrid_RowPostPaint;
			return this._cycleGroupsGrid;
		}

		// --- The drop targets of a drag from the Available characters tab ---

		// The row of the column under a drag's point, or -1
		private int CycleGroupRowAt(DragEventArgs e)
		{
			Point point = this._cycleGroupsGrid.PointToClient(new Point(e.X, e.Y));
			return this._cycleGroupsGrid.HitTest(point.X, point.Y).RowIndex;
		}

		private void CycleGroupsGrid_DragOver(object sender, DragEventArgs e)
		{
			int row = this.CycleGroupRowAt(e);
			e.Effect = this.CycleGroupDropEffect(e.Data, row);
			this.ShowCycleGroupDropRow((e.Effect == DragDropEffects.None) ? -1 : row);
		}

		private void NewCycleGroupButton_DragOver(object sender, DragEventArgs e)
		{
			e.Effect = this.NewGroupDropEffect(e.Data);
			this.ShowNewGroupDropHover(e.Effect != DragDropEffects.None);
		}

		// What a drop on a row of the column would do: Copy (the characters join the group, and stay listed as available) for the
		// Available characters tab's selection over a group; None for anything else, a member's reorder drag (a CharacterGridItem) included
		internal DragDropEffects CycleGroupDropEffect(IDataObject data, int row)
		{
			bool selection = MainForm.DraggedSelection(data) != null;
			return (selection && (row >= 0) && (row < this._cycleGroupNames.Count)) ? DragDropEffects.Copy : DragDropEffects.None;
		}

		// What a drop on the New group button would do: Copy for the Available characters tab's selection, None for anything else
		internal DragDropEffects NewGroupDropEffect(IDataObject data)
		{
			return (MainForm.DraggedSelection(data) != null) ? DragDropEffects.Copy : DragDropEffects.None;
		}

		// A drop on a row: the characters join the end of that group's cycle, in the order they were listed, as "Add member…" adds them
		// (one request, one save). true: a request was sent. Internal so the tests can drop without a mouse
		internal bool DropOnCycleGroup(IDataObject data, int groupIndex)
		{
			if (this.CycleGroupDropEffect(data, groupIndex) == DragDropEffects.None)
			{
				return false;
			}

			List<string> titles = MainForm.DraggedSelection(data).Titles.ToList();
			this.InCharactersGridEvent(() => this.CycleGroupMembersAddRequested?.Invoke(groupIndex, titles));
			return true;
		}

		// A drop on New group: the New group question, with the characters in the group it makes. Asked after the drop's handler has
		// returned (RunAfterClick), as the button's click asks it, so the question doesn't open inside the drag. true: it was asked for
		internal bool DropOnNewGroup(IDataObject data)
		{
			if (this.NewGroupDropEffect(data) == DragDropEffects.None)
			{
				return false;
			}

			List<string> titles = MainForm.DraggedSelection(data).Titles.ToList();
			this.RunAfterClick(() => this.CycleGroupCreateRequested?.Invoke(titles));
			return true;
		}

		// Both targets answer the drag as it starts: on for the length of a drag from the Available characters tab,
		// off when it ends however it ends. Internal so the tests can run the drag's start and end
		internal void MarkCycleGroupDropTargets(bool marked)
		{
			if (this._cycleGroupDropTargetsMarked == marked)
			{
				return;
			}

			this._cycleGroupDropTargetsMarked = marked;
			this._cycleGroupsGrid?.Invalidate();
			this._newCycleGroupButton?.Invalidate();
		}

		// The row the drag is over (-1: none) is shown filled
		private void ShowCycleGroupDropRow(int row)
		{
			if (this._cycleGroupDropRow == row)
			{
				return;
			}

			this._cycleGroupDropRow = row;
			this._cycleGroupsGrid?.Invalidate();
		}

		private void ShowNewGroupDropHover(bool over)
		{
			if (this._newGroupDropHover == over)
			{
				return;
			}

			this._newGroupDropHover = over;
			this._newCycleGroupButton?.Invalidate();
		}

		// While a drag is on, every row wears the accent frame, and the row the drag is over is filled with the accent as well
		private void CycleGroupsGrid_RowPostPaint(object sender, DataGridViewRowPostPaintEventArgs e)
		{
			if (!this._cycleGroupDropTargetsMarked)
			{
				return;
			}

			int width = this._cycleGroupsGrid.Columns.GetColumnsWidth(DataGridViewElementStates.Visible);
			Rectangle band = new Rectangle(e.RowBounds.X, e.RowBounds.Y, Math.Min(width, e.RowBounds.Width), e.RowBounds.Height);
			Color accent = Ui.CurrentPalette.Accent;
			if (e.RowIndex == this._cycleGroupDropRow)
			{
				using (SolidBrush fill = new SolidBrush(Color.FromArgb(56, accent)))
				{
					e.Graphics.FillRectangle(fill, band);
				}
			}

			MainForm.PaintDropTargetFrame(e.Graphics, band, accent, Ui.Px(this, MainForm.DropTargetFrameWidth));
		}

		// While a drag is on, the New group button wears the accent frame, thicker while the drag is over it
		private void NewCycleGroupButton_Paint(object sender, PaintEventArgs e)
		{
			if (!this._cycleGroupDropTargetsMarked)
			{
				return;
			}

			int thickness = Ui.Px(this, MainForm.DropTargetFrameWidth) * (this._newGroupDropHover ? 2 : 1);
			MainForm.PaintDropTargetFrame(e.Graphics, this._newCycleGroupButton.ClientRectangle, Ui.CurrentPalette.Accent, thickness);
		}

		// A frame of solid pixels along the inside of the bounds, no anti-aliasing, so the corner pixels are the accent itself
		private static void PaintDropTargetFrame(Graphics graphics, Rectangle bounds, Color color, int thickness)
		{
			int t = Math.Max(1, Math.Min(thickness, Math.Min(bounds.Width, bounds.Height) / 2));
			using (SolidBrush brush = new SolidBrush(color))
			{
				graphics.FillRectangle(brush, new Rectangle(bounds.X, bounds.Y, bounds.Width, t));
				graphics.FillRectangle(brush, new Rectangle(bounds.X, bounds.Bottom - t, bounds.Width, t));
				graphics.FillRectangle(brush, new Rectangle(bounds.X, bounds.Y, t, bounds.Height));
				graphics.FillRectangle(brush, new Rectangle(bounds.Right - t, bounds.Y, t, bounds.Height));
			}
		}

		// The rows of the column from the groups, the rows and the headers last pushed, with the picked group selected
		private void RefreshCycleGroupsColumn()
		{
			if (this._cycleGroupsGrid == null)
			{
				return;
			}

			this._cycleGroupColumnRows.Clear();
			for (int group = 0; group < this._cycleGroupNames.Count; group++)
			{
				int groupIndex = group;
				int members = this._characterRows.Count(row => MainForm.CyclePositionOf(row, groupIndex) > 0);
				(Keys forward, Keys backward, bool keepPlace) = (groupIndex < this._cycleGroupHeaders.Count) ? this._cycleGroupHeaders[groupIndex] : (Keys.None, Keys.None, false);
				this._cycleGroupColumnRows.Add(new CycleGroupListRow(this._cycleGroupNames[groupIndex], members, forward, backward, keepPlace));
			}

			this._cycleGroupsGridSync++;
			try
			{
				if (this._cycleGroupsGrid.RowCount != this._cycleGroupColumnRows.Count)
				{
					this._cycleGroupsGrid.Rows.Clear();
					foreach (CycleGroupListRow row in this._cycleGroupColumnRows)
					{
						this._cycleGroupsGrid.Rows.Add(row.Name);
					}
				}
				else
				{
					for (int i = 0; i < this._cycleGroupColumnRows.Count; i++)
					{
						this._cycleGroupsGrid.Rows[i].Cells[MainForm.CycleGroupNameColumn].Value = this._cycleGroupColumnRows[i].Name;
					}
				}

				this.SyncCycleGroupsGridSelection();
			}
			finally
			{
				this._cycleGroupsGridSync--;
			}

			this._cycleGroupsGrid.Invalidate();
		}

		// The grid's selected row is the picked group
		private void SyncCycleGroupsGridSelection()
		{
			int picked = this.PickedCycleGroupIndex;
			if ((picked < 0) || (picked >= this._cycleGroupsGrid.RowCount))
			{
				return;
			}

			this._cycleGroupsGridSync++;
			try
			{
				DataGridViewCell cell = this._cycleGroupsGrid.Rows[picked].Cells[MainForm.CycleGroupNameColumn];
				if (this._cycleGroupsGrid.CurrentCell != cell)
				{
					this._cycleGroupsGrid.CurrentCell = cell;
				}

				this._cycleGroupsGrid.ClearSelection();
				this._cycleGroupsGrid.Rows[picked].Selected = true;
			}
			finally
			{
				this._cycleGroupsGridSync--;
			}
		}

		// The player picked a group (a click on its row, the keyboard moving to it, or a test): the group is the one the Cycle groups tab
		// shows (SelectCycleGroup), column 2 opens the Cycle groups tab (except while the page is lent to the setup wizard) and saves the
		// tab choice, and the settings column shows its settings, whatever it showed before (before, only while it showed a group, so a
		// group picked after a character did not reach it)
		internal void PickCycleGroup(int index)
		{
			if (!this.SelectCycleGroup(index))
			{
				return;
			}

			if (!this.CharactersPageLent && (this._charactersTabs != null)
				&& ((this._charactersTabs.SelectedTab != this._cycleGroupsTabPage) || this._otherProgramsTabShown || (this.CharactersViewMode != CharactersView.Groups)))
			{
				this.BringCharactersTabToFront(this._cycleGroupsTabPage);
			}

			this.ShowGroupInSettingsPanel(index);
		}

		// The group the Cycle groups tab shows: its members there, and the presenter's selection follows (the Cycle groups window opens on
		// it). The settings column is left as it is. false: there is no such group
		private bool SelectCycleGroup(int index)
		{
			if ((index < 0) || (index >= this._cycleGroupNames.Count))
			{
				return false;
			}

			bool changed = index != this.PickedCycleGroupIndex;
			this._selectedCycleGroupIndex = index;
			this.SyncCycleGroupsGridSelection();
			if (changed)
			{
				this.CycleGroupSelected?.Invoke(index);
				this.RefreshShownCharacterRows();
			}

			return true;
		}

		// "Fleet · 2 members"
		internal string CycleGroupRowTitleText(int index)
		{
			if ((index < 0) || (index >= this._cycleGroupColumnRows.Count))
			{
				return string.Empty;
			}

			CycleGroupListRow row = this._cycleGroupColumnRows[index];
			string members = (row.MemberCount == 1)
				? this.CharactersText("GroupRowMemberOne", "1 member")
				: LocalizationExtensions.Format(this.CharactersText("GroupRowMembers", "{0} members"), "{0} members", row.MemberCount);
			return row.Name + " · " + members;
		}

		// "F13 / Ctrl+F13 · resumes where it left off", "no keys" for a group without keys
		internal string CycleGroupRowDetailText(int index)
		{
			if ((index < 0) || (index >= this._cycleGroupColumnRows.Count))
			{
				return string.Empty;
			}

			CycleGroupListRow row = this._cycleGroupColumnRows[index];
			string keys = this.GroupKeysText(index);
			string text = (keys.Length > 0) ? keys : this.CharactersText("GroupRowNoKeys", "no keys");
			return row.KeepPlace ? text + " · " + this.CharactersText("GroupRowKeepsPlace", "resumes where it left off") : text;
		}

		// The name cell as two lines: the title in the body font, the detail under it in the muted colour
		private void CycleGroupsGrid_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
		{
			if ((e.RowIndex < 0) || (e.ColumnIndex != this._cycleGroupsGrid.Columns[MainForm.CycleGroupNameColumn].Index))
			{
				return;
			}

			e.PaintBackground(e.ClipBounds, true);
			UiPalette palette = Ui.CurrentPalette;
			bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
			Color text = selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor;
			Color muted = selected ? e.CellStyle.SelectionForeColor : palette.HeaderMutedText;
			int pad = Ui.Px(this, 4);
			int lineHeight = MainForm.BodyFont.Height;
			Rectangle first = new Rectangle(e.CellBounds.X + pad, e.CellBounds.Y + pad, Math.Max(0, e.CellBounds.Width - (2 * pad)), lineHeight);
			Rectangle second = new Rectangle(first.X, first.Bottom, first.Width, lineHeight);
			TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
			TextRenderer.DrawText(e.Graphics, this.CycleGroupRowTitleText(e.RowIndex), MainForm.BodyBoldFont, first, text, flags);
			TextRenderer.DrawText(e.Graphics, this.CycleGroupRowDetailText(e.RowIndex), MainForm.BodyFont, second, muted, flags);
			if ((e.State & DataGridViewElementStates.Selected) != 0 && this._cycleGroupsGrid.Focused && (e.PaintParts & DataGridViewPaintParts.Focus) != 0)
			{
				ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(e.CellBounds, -1, -1));
			}

			e.Handled = true;
		}

		// "New group" (the button; the header menus' "Add new group…" previously): the presenter asks the one question (PromptNewCycleGroup:
		// the name, the keys, the resume choice) and adds the group, which the column then picks. An empty name gives the next free "Cycle
		// group N". A drop on the button asks the same question with the dropped characters (DropOnNewGroup)
		private void RequestNewCycleGroup()
		{
			this.CycleGroupCreateRequested?.Invoke(new List<string>());
		}

		// the New group question, the keys window with a name box and the resume choice (CycleGroupKeysDialog), modal. A test runs the window
		// through ModalDialogSeam and never shows it. A window that is not shown at all (the settings window is closing) is a Cancel
		public NewCycleGroupChoice PromptNewCycleGroup(string genericName, int memberCount, string emptyKeysHint, Func<bool, Keys, Keys, bool> refuse, Func<string, string> nameProblem)
		{
			NewCycleGroupQuestion question = new NewCycleGroupQuestion(genericName, memberCount, nameProblem);
			using (CycleGroupKeysDialog dialog = new CycleGroupKeysDialog(this, genericName, emptyKeysHint, refuse, question))
			{
				this.ThemeSettingsPopup(dialog);
				return dialog.NewGroupChoiceFor(this.ShowModalDialog(dialog));
			}
		}

		private void RefreshCycleGroupsColumnTexts()
		{
			if (this._cycleGroupsColumnGroupBox == null)
			{
				return;
			}

			this._cycleGroupsColumnGroupBox.Text = this.CharactersText("CycleGroupsColumnGroupBox", "Cycle groups");
			this._newCycleGroupButton.Text = this.CharactersText("NewCycleGroupButton", "New group");
			this._importCycleGroupsButton.Text = this.CharactersText("ImportCycleGroupsButton", "Import cycle groups");
			this._charactersImportButton.Text = this.CharactersText("CharactersImportButton", "Import characters");
			this._importLaunchGroupsButton.Text = this.CharactersText("ImportLaunchGroupsButton", "Import launch groups");
			this._addCharacterByNameButton.Text = this.CharactersText("AddCharacterByNameButton", "Add character…");
			this._importConfigurationButton.Text = this.CharactersText("ImportConfigurationButton", "Import configuration…");
			this.RefreshCycleGroupsColumn();
		}

		private void InitCycleGroupsColumnToolTips()
		{
			this._charactersToolTip.SetToolTip(this._newCycleGroupButton, this.CharactersText("NewCycleGroupButton.ToolTip",
				"Makes a cycle group: it asks for the name, the keys and whether it resumes where it left off. Drop characters from the Available characters tab on it to start the group with them. Default: none"));
			this._charactersToolTip.SetToolTip(this._importCycleGroupsButton, this.CharactersText("ImportCycleGroupsButton.ToolTip",
				"Brings only the cycle groups of another configuration in, beside the ones you have: none is replaced or merged. A group whose name is taken comes in as \"Name (2)\", and a key another group already holds is left off. Default: none"));
			this._charactersToolTip.SetToolTip(this._charactersImportButton, this.CharactersText("ImportCharactersButton.ToolTip",
				"Lists the characters EVE knows on this PC (file names only, nothing is opened) and brings the ones you tick onto this page. Default: none"));
			this._charactersToolTip.SetToolTip(this._importLaunchGroupsButton, this.CharactersText("ImportLaunchGroupsButton.ToolTip",
				"Lists the launch groups the EVE launcher's logs show and makes the ones you tick cycle groups, with their characters in the launcher's order and the next free keys. Default: none"));
			this._charactersToolTip.SetToolTip(this._addCharacterByNameButton, this.CharactersText("AddCharacterByNameButton.ToolTip",
				"A row for a character that hasn't logged in yet, so its hotkey and cycle groups can be set before it does. Its window is titled EVE - <name>. Default: none"));
			this._charactersToolTip.SetToolTip(this._importConfigurationButton, this.CharactersText("ImportConfigurationButton.ToolTip",
				"Brings in the settings of EVE-O Preview or another preview program: a file found on this PC, or a file or folder you pick, with a preview of what comes over. The profile brought in becomes the active one, and the next steps show its settings. Default: none"));
		}

		// Import launch groups reads the launcher's logs, which the wizard's first page refuses with the other game log features. While they
		// are refused it asks with (MainForm.GameLogFeaturesBackPrompt's words), naming this button; modal to the wizard while the page is in
		// it (ShowConfirmDialog)
		public bool PromptLaunchGroupsGameLogFeaturesBack()
		{
			string prompt = LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.GameLogFeaturesBack.Prompt", MainForm.GameLogFeaturesBackEnglish),
				MainForm.GameLogFeaturesBackEnglish, this.CharactersText("ImportLaunchGroupsButton", "Import launch groups"));
			return this.ShowConfirmDialog(prompt, MainForm.GameLogFeaturesBackTitle());
		}
	}
}
