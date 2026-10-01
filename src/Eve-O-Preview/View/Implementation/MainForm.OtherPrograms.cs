using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Other programs" tab: the programs of ExecutablesToPreview besides EVE's (a browser, for example), each one's
	// Preview setting and its entries (see OtherProgramConfiguration, WindowIdentity). Plain WinForms, built in code like
	// the Hotkeys and Profiles tabs. The presenter holds the settings; the tab shows copies and hands every edit back.
	public partial class MainForm
	{
		private const string OtherProgramsTab = "OtherProgramsTabPage";
		// The room the tab wants for its entries grid (the window grows to it on this tab, see ResizeToActiveTab)
		private const int OTHER_PROGRAMS_TAB_WIDTH = 640;
		private const int OTHER_PROGRAMS_TAB_HEIGHT = 470;

		// The Preview choices, in the order the list shows them
		private static readonly OtherProgramPreview[] PreviewChoices = { OtherProgramPreview.WithEntry, OtherProgramPreview.EveryWindow, OtherProgramPreview.MainWindowOnly };

		private ListBox _otherProgramsList;
		private Button _otherProgramRemoveButton;
		private Label _otherProgramPreviewLabel;
		private ComboBox _otherProgramPreviewCombo;
		private Label _otherProgramNote;
		private DataGridView _entriesGrid;
		private DataGridViewComboBoxColumn _entryBackgroundColumn;
		private Button _entryAddButton;
		private Button _entryRemoveButton;
		private Button _entryFromWindowButton;
		private string _otherProgramShown;
		private bool _otherProgramShownIsEve;
		private string _eveProgram;
		private bool _suppressOtherProgramEvents;
		// Client names and how the window shows them (see SetClientLabels)
		private readonly Dictionary<string, string> _clientLabels = new Dictionary<string, string>(StringComparer.Ordinal);

		public Action<string> OtherProgramSelected { get; set; }
		public Action OtherProgramAddRequested { get; set; }
		public Action<string> OtherProgramRemoveRequested { get; set; }
		public Action<string, OtherProgramPreview> OtherProgramPreviewChanged { get; set; }
		public Action<string> OtherProgramEntryAddRequested { get; set; }
		public Action<string, int> OtherProgramEntryRemoveRequested { get; set; }
		public Action<string, int, OtherProgramEntry> OtherProgramEntryChanged { get; set; }
		public Action<string> OtherProgramNewEntryFromWindowRequested { get; set; }

		// A program in the list, with its text
		private sealed class ProgramListItem
		{
			public ProgramListItem(string program, string text)
			{
				this.Program = program;
				this.Text = text;
			}

			public string Program { get; }
			public string Text { get; }
			public override string ToString() => this.Text;
		}

		// A choice of the entries' "while another tab is in front" column
		private sealed class BackgroundChoice
		{
			public BackgroundChoice(EntryBackground value, string text)
			{
				this.Value = value;
				this.Text = text;
			}

			public EntryBackground Value { get; }
			public string Text { get; }
		}

		// A client in the cycle group's member list: its name (the key the group saves) and how it shows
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

		// How a client's name shows in the window: another program's entry with the program in brackets
		private string LabelOf(string key)
		{
			return ((key != null) && this._clientLabels.TryGetValue(key, out string label)) ? label : key;
		}

		public void SetClientLabels(IReadOnlyDictionary<string, string> labels)
		{
			this._clientLabels.Clear();
			foreach (KeyValuePair<string, string> label in labels ?? new Dictionary<string, string>())
			{
				this._clientLabels[label.Key] = label.Value;
			}

			// The rows shown already
			foreach (KeyValuePair<string, Panel> row in this._clientHotkeyRows)
			{
				Label text = row.Value.Controls.OfType<Label>().FirstOrDefault();
				if (text != null)
				{
					text.Text = this.LabelOf(row.Key);
				}
			}

			if (this._cycleMembersList != null)
			{
				bool allow = this._allowCycleMemberListCheckToggle;
				bool suppress = this._suppressCycleEvents;
				this._allowCycleMemberListCheckToggle = true;
				this._suppressCycleEvents = true;
				for (int i = 0; i < this._cycleMembersList.Items.Count; i++)
				{
					string key = MainForm.ClientKeyOf(this._cycleMembersList.Items[i]);
					bool isChecked = this._cycleMembersList.GetItemChecked(i);
					this._cycleMembersList.Items[i] = new ClientListItem(key, this.LabelOf(key));
					this._cycleMembersList.SetItemChecked(i, isChecked);
				}
				this._suppressCycleEvents = suppress;
				this._allowCycleMemberListCheckToggle = allow;
			}
		}

		// The tab's requests go to the presenter in the order they were made, after the grid's own events: an edit a click
		// ended (a cell left for a button, the list or the Preview choice) comes before what the click asks for
		private void PostOtherProgramRequest(Action request)
		{
			if (this.IsHandleCreated)
			{
				this.BeginInvoke(request);
			}
			else
			{
				request();
			}
		}

		private string OtherProgramsText(string name, string english)
		{
			return this.TabText(MainForm.OtherProgramsTab, name, english);
		}

		private void InitOtherProgramsTab()
		{
			TabControl tabControl = this.Controls.Find("ContentTabControl", true).FirstOrDefault() as TabControl;
			if (tabControl == null)
			{
				return;
			}

			// Programs, their buttons and the Preview setting
			Panel programsPanel = new Panel { Dock = DockStyle.Top, Height = 150 };
			Label programsLabel = new Label { Name = "OtherProgramsLabel", Text = "Programs", Font = new Font(this.Font, FontStyle.Bold), Location = new Point(3, 3), AutoSize = true };
			this._otherProgramsList = new ListBox { Location = new Point(6, 26), Size = new Size(200, 118), IntegralHeight = false };
			this._otherProgramsList.SelectedIndexChanged += (sender, e) =>
			{
				if (!this._suppressOtherProgramEvents && (this._otherProgramsList.SelectedItem is ProgramListItem item))
				{
					this.PostOtherProgramRequest(() => this.OtherProgramSelected?.Invoke(item.Program));
				}
			};

			Button addButton = new Button { Name = "OtherProgramAddButton", Text = "Add program…", Location = new Point(214, 26), Size = new Size(160, 32) };
			addButton.Click += (sender, e) => this.OtherProgramAddRequested?.Invoke();

			this._otherProgramRemoveButton = new Button { Name = "OtherProgramRemoveButton", Text = "Remove program", Location = new Point(214, 61), Size = new Size(160, 32) };
			this._otherProgramRemoveButton.Click += (sender, e) =>
			{
				if (!string.IsNullOrEmpty(this._otherProgramShown) && !this._otherProgramShownIsEve)
				{
					this.OtherProgramRemoveRequested?.Invoke(this._otherProgramShown);
				}
			};

			this._otherProgramPreviewLabel = new Label { Name = "OtherProgramPreviewLabel", Text = "Preview:", Location = new Point(214, 100), AutoSize = true };
			this._otherProgramPreviewCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(214, 118), Size = new Size(290, 23) };
			this._otherProgramPreviewCombo.SelectedIndexChanged += (sender, e) =>
			{
				int index = this._otherProgramPreviewCombo.SelectedIndex;
				if (!this._suppressOtherProgramEvents && !string.IsNullOrEmpty(this._otherProgramShown) && (index >= 0) && (index < MainForm.PreviewChoices.Length))
				{
					string program = this._otherProgramShown;
					this.PostOtherProgramRequest(() => this.OtherProgramPreviewChanged?.Invoke(program, MainForm.PreviewChoices[index]));
				}
			};

			programsPanel.Controls.Add(programsLabel);
			programsPanel.Controls.Add(this._otherProgramsList);
			programsPanel.Controls.Add(addButton);
			programsPanel.Controls.Add(this._otherProgramRemoveButton);
			programsPanel.Controls.Add(this._otherProgramPreviewLabel);
			programsPanel.Controls.Add(this._otherProgramPreviewCombo);

			Panel notePanel = new Panel { Dock = DockStyle.Top, Height = 44 };
			this._otherProgramNote = new Label { Dock = DockStyle.Fill, Padding = new Padding(3, 2, 3, 0) };
			notePanel.Controls.Add(this._otherProgramNote);

			Label entriesLabel = new Label { Name = "OtherProgramEntriesLabel", Text = "Entries", Font = new Font(this.Font, FontStyle.Bold), Dock = DockStyle.Top, Height = 22, Padding = new Padding(3, 4, 3, 0) };

			this._entriesGrid = new DataGridView
			{
				Dock = DockStyle.Fill,
				AllowUserToAddRows = false,
				AllowUserToDeleteRows = false,
				AllowUserToResizeRows = false,
				RowHeadersVisible = false,
				MultiSelect = false,
				SelectionMode = DataGridViewSelectionMode.CellSelect,
				AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
				ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
			};
			this._entriesGrid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
			this._entriesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "EntryNameColumn", HeaderText = "Name", Width = 110, MaxInputLength = 256 });
			this._entriesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "EntryTitleContainsColumn", HeaderText = "Title contains", Width = 130 });
			this._entriesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "EntryAppWindowColumn", HeaderText = "App window", Width = 90 });
			this._entriesGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "EntryKeepUntilClosedColumn", HeaderText = "Keep until closed", Width = 70 });
			this._entryBackgroundColumn = new DataGridViewComboBoxColumn
			{
				Name = "EntryBackgroundColumn",
				HeaderText = "While another tab is in front",
				Width = 120,
				ValueMember = "Value",
				DisplayMember = "Text",
				ValueType = typeof(EntryBackground),
				DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
				FlatStyle = FlatStyle.Flat
			};
			this._entriesGrid.Columns.Add(this._entryBackgroundColumn);
			this._entriesGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "EntryRestorePositionColumn", HeaderText = "Restore this window's position", Width = 90 });

			// A tick or a pick counts at once, not only when the cell is left
			this._entriesGrid.CurrentCellDirtyStateChanged += (sender, e) =>
			{
				if (this._entriesGrid.IsCurrentCellDirty && ((this._entriesGrid.CurrentCell is DataGridViewCheckBoxCell) || (this._entriesGrid.CurrentCell is DataGridViewComboBoxCell)))
				{
					this._entriesGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
				}
			};
			this._entriesGrid.CellValueChanged += (sender, e) =>
			{
				if (this._suppressOtherProgramEvents || (e.RowIndex < 0) || string.IsNullOrEmpty(this._otherProgramShown))
				{
					return;
				}

				string program = this._otherProgramShown;
				int index = e.RowIndex;
				// After the grid is done with its event (the presenter may fill it again), with the row as it is then: an
				// edit of another cell of it meanwhile goes along, and a row filled anew in between sends what it shows
				this.PostOtherProgramRequest(() =>
				{
					if (string.Equals(program, this._otherProgramShown, StringComparison.OrdinalIgnoreCase) && (index < this._entriesGrid.Rows.Count))
					{
						this.OtherProgramEntryChanged?.Invoke(program, index, this.EntryFromRow(this._entriesGrid.Rows[index]));
					}
				});
			};
			this._entriesGrid.DataError += (sender, e) => e.ThrowException = false;

			FlowLayoutPanel entryButtons = new FlowLayoutPanel
			{
				Dock = DockStyle.Bottom,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true
			};

			this._entryAddButton = new Button { Name = "OtherProgramEntryAddButton", Text = "Add entry", Width = 110, Height = 32, Margin = new Padding(3) };
			this._entryAddButton.Click += (sender, e) =>
			{
				if (!string.IsNullOrEmpty(this._otherProgramShown))
				{
					// A cell being edited is taken first
					string program = this._otherProgramShown;
					this._entriesGrid.EndEdit();
					this.PostOtherProgramRequest(() => this.OtherProgramEntryAddRequested?.Invoke(program));
				}
			};

			this._entryRemoveButton = new Button { Name = "OtherProgramEntryRemoveButton", Text = "Remove entry", Width = 120, Height = 32, Margin = new Padding(3) };
			this._entryRemoveButton.Click += (sender, e) =>
			{
				int index = this._entriesGrid.CurrentCell?.RowIndex ?? -1;
				if (!string.IsNullOrEmpty(this._otherProgramShown) && (index >= 0))
				{
					// The cell being edited is in the row that goes
					string program = this._otherProgramShown;
					this._entriesGrid.CancelEdit();
					this.PostOtherProgramRequest(() => this.OtherProgramEntryRemoveRequested?.Invoke(program, index));
				}
			};

			this._entryFromWindowButton = new Button { Name = "OtherProgramEntryFromWindowButton", Text = "New entry from window…", Width = 200, Height = 32, Margin = new Padding(3) };
			this._entryFromWindowButton.Click += (sender, e) =>
			{
				if (!string.IsNullOrEmpty(this._otherProgramShown))
				{
					string program = this._otherProgramShown;
					this._entriesGrid.EndEdit();
					this.PostOtherProgramRequest(() => this.OtherProgramNewEntryFromWindowRequested?.Invoke(program));
				}
			};

			entryButtons.Controls.Add(this._entryAddButton);
			entryButtons.Controls.Add(this._entryRemoveButton);
			entryButtons.Controls.Add(this._entryFromWindowButton);

			TabPage tab = new TabPage
			{
				Name = MainForm.OtherProgramsTab,
				Text = "Other programs",
				UseVisualStyleBackColor = true,
				Padding = new Padding(6)
			};

			// Fill first, then the docked edges (the last added docks outermost)
			tab.Controls.Add(this._entriesGrid);
			tab.Controls.Add(entryButtons);
			tab.Controls.Add(entriesLabel);
			tab.Controls.Add(notePanel);
			tab.Controls.Add(programsPanel);

			tabControl.TabPages.Add(tab);
			this.RefreshOtherProgramsTexts();
			this.EnableOtherProgramDetail(false, false);
		}

		// The texts that aren't a control's own (ApplyLocalization sets those): the lists' choices, the column headers, the note
		private void RefreshOtherProgramsTexts()
		{
			if (this._entriesGrid == null)
			{
				return;
			}

			bool suppress = this._suppressOtherProgramEvents;
			this._suppressOtherProgramEvents = true;

			int previewIndex = this._otherProgramPreviewCombo.SelectedIndex;
			this._otherProgramPreviewCombo.Items.Clear();
			this._otherProgramPreviewCombo.Items.Add(this.OtherProgramsText("PreviewWithEntry", "Only windows with an entry"));
			this._otherProgramPreviewCombo.Items.Add(this.OtherProgramsText("PreviewEveryWindow", "Every window"));
			this._otherProgramPreviewCombo.Items.Add(this.OtherProgramsText("PreviewMainWindowOnly", "Main window only (as before)"));
			this._otherProgramPreviewCombo.SelectedIndex = previewIndex;

			this._entriesGrid.Columns["EntryNameColumn"].HeaderText = this.OtherProgramsText("EntryNameColumn", "Name");
			this._entriesGrid.Columns["EntryNameColumn"].ToolTipText = this.OtherProgramsText("EntryNameColumn.ToolTip",
				"The window's name in EVE-O: its hotkey, hidden preview, cycle groups, preview place, colours and alias are saved under it");
			this._entriesGrid.Columns["EntryTitleContainsColumn"].HeaderText = this.OtherProgramsText("EntryTitleContainsColumn", "Title contains");
			this._entriesGrid.Columns["EntryTitleContainsColumn"].ToolTipText = this.OtherProgramsText("EntryTitleContainsColumn.ToolTip",
				"Text the window's title contains, in any case; a * stands for any text in between. * alone matches every window");
			this._entriesGrid.Columns["EntryAppWindowColumn"].HeaderText = this.OtherProgramsText("EntryAppWindowColumn", "App window");
			this._entriesGrid.Columns["EntryAppWindowColumn"].ToolTipText = this.OtherProgramsText("EntryAppWindowColumn.ToolTip",
				"The app ID of an installed web app's window: matched instead of the title");
			this._entriesGrid.Columns["EntryKeepUntilClosedColumn"].HeaderText = this.OtherProgramsText("EntryKeepUntilClosedColumn", "Keep until closed");
			this._entriesGrid.Columns["EntryKeepUntilClosedColumn"].ToolTipText = this.OtherProgramsText("EntryKeepUntilClosedColumn.ToolTip",
				"The window keeps this entry whatever its title becomes, until it closes. Off: it lets go when the title stops matching");
			this._entriesGrid.Columns["EntryBackgroundColumn"].HeaderText = this.OtherProgramsText("EntryBackgroundColumn", "While another tab is in front");
			this._entriesGrid.Columns["EntryBackgroundColumn"].ToolTipText = this.OtherProgramsText("EntryBackgroundColumn.ToolTip",
				"What the preview shows while the window's title doesn't match (another tab in front). A preview hidden in Active Clients stays hidden");
			this._entriesGrid.Columns["EntryRestorePositionColumn"].HeaderText = this.OtherProgramsText("EntryRestorePositionColumn", "Restore this window's position");
			this._entriesGrid.Columns["EntryRestorePositionColumn"].ToolTipText = this.OtherProgramsText("EntryRestorePositionColumn.ToolTip",
				"With Track client locations on: the window's position is saved under the entry and restored when the window appears");

			this._entryBackgroundColumn.DataSource = new List<BackgroundChoice>
			{
				new BackgroundChoice(EntryBackground.Placeholder, this.OtherProgramsText("BackgroundPlaceholder", "Placeholder")),
				new BackgroundChoice(EntryBackground.Show, this.OtherProgramsText("BackgroundShow", "Show it")),
				new BackgroundChoice(EntryBackground.Hide, this.OtherProgramsText("BackgroundHide", "Hide the preview"))
			};

			for (int i = 0; i < this._otherProgramsList.Items.Count; i++)
			{
				if (this._otherProgramsList.Items[i] is ProgramListItem item)
				{
					this._otherProgramsList.Items[i] = new ProgramListItem(item.Program, this.OtherProgramText(item.Program));
				}
			}

			this.RefreshOtherProgramNote();
			this._suppressOtherProgramEvents = suppress;
		}

		// A program's line in the list: EVE's is marked
		private string OtherProgramText(string program)
		{
			return string.Equals(program, this._eveProgram, StringComparison.OrdinalIgnoreCase)
				? string.Format(this.OtherProgramsText("EveProgramItem", "{0} (EVE)"), program)
				: program;
		}

		private void RefreshOtherProgramNote()
		{
			if (this._otherProgramNote == null)
			{
				return;
			}

			this._otherProgramNote.Text = string.IsNullOrEmpty(this._otherProgramShown)
				? this.OtherProgramsText("NoteNoProgram", "Programs whose windows get a preview. Pick one to set how its windows are found and named.")
				: this._otherProgramShownIsEve
					? this.OtherProgramsText("NoteEve", "EVE clients: each goes by its window title (its character's name). Entries are for other programs.")
					: this.OtherProgramsText("NoteEntries", "An entry names a window of this program: its settings go under the entry's name, whatever page the window shows.");
		}

		private void EnableOtherProgramDetail(bool shown, bool isEve)
		{
			bool editable = shown && !isEve;
			this._otherProgramRemoveButton.Enabled = editable;
			this._otherProgramPreviewCombo.Enabled = editable;
			this._otherProgramPreviewLabel.Enabled = editable;
			this._entriesGrid.Enabled = editable;
			this._entryAddButton.Enabled = editable;
			this._entryRemoveButton.Enabled = editable;
			this._entryFromWindowButton.Enabled = editable;
		}

		public void SetOtherPrograms(IReadOnlyList<string> programs, string eveProgram, string selected)
		{
			if (this._otherProgramsList == null)
			{
				return;
			}

			this._eveProgram = eveProgram;
			this._suppressOtherProgramEvents = true;
			this._otherProgramsList.BeginUpdate();
			this._otherProgramsList.Items.Clear();
			int selectedIndex = -1;
			foreach (string program in programs ?? new List<string>())
			{
				int index = this._otherProgramsList.Items.Add(new ProgramListItem(program, this.OtherProgramText(program)));
				if (string.Equals(program, selected, StringComparison.OrdinalIgnoreCase))
				{
					selectedIndex = index;
				}
			}
			this._otherProgramsList.SelectedIndex = selectedIndex;
			this._otherProgramsList.EndUpdate();
			this._suppressOtherProgramEvents = false;

			if (selectedIndex < 0)
			{
				this.SetOtherProgramDetail(null, false, OtherProgramPreview.MainWindowOnly, new List<OtherProgramEntry>());
			}
		}

		public void SetOtherProgramDetail(string program, bool isEve, OtherProgramPreview preview, IReadOnlyList<OtherProgramEntry> entries)
		{
			if (this._entriesGrid == null)
			{
				return;
			}

			entries = entries ?? new List<OtherProgramEntry>();
			bool sameProgram = string.Equals(program, this._otherProgramShown, StringComparison.OrdinalIgnoreCase);
			this._otherProgramShown = program;
			this._otherProgramShownIsEve = isEve;

			this._suppressOtherProgramEvents = true;
			try
			{
				this._otherProgramPreviewCombo.SelectedIndex = (program == null) || isEve ? -1 : Array.IndexOf(MainForm.PreviewChoices, preview);

				// The grid shows these entries already (the presenter took the edit as it was): only the rows' entries are
				// taken, so a cell being edited isn't disturbed
				if (sameProgram && (this._entriesGrid.Rows.Count == entries.Count)
					&& Enumerable.Range(0, entries.Count).All(i => MainForm.SameEntry(this.EntryFromRow(this._entriesGrid.Rows[i]), entries[i])))
				{
					for (int i = 0; i < entries.Count; i++)
					{
						this._entriesGrid.Rows[i].Tag = entries[i];
					}
				}
				else
				{
					Point current = (this._entriesGrid.CurrentCell != null) ? new Point(this._entriesGrid.CurrentCell.ColumnIndex, this._entriesGrid.CurrentCell.RowIndex) : new Point(-1, -1);
					this._entriesGrid.CancelEdit();
					this._entriesGrid.Rows.Clear();
					foreach (OtherProgramEntry entry in entries)
					{
						int index = this._entriesGrid.Rows.Add(entry.Name, entry.TitleContains, entry.AppWindow ?? "", entry.KeepUntilClosed, entry.Background, entry.RestorePosition);
						this._entriesGrid.Rows[index].Tag = entry;
					}

					if (sameProgram && (current.Y >= 0) && (current.Y < this._entriesGrid.Rows.Count) && (current.X >= 0))
					{
						this._entriesGrid.CurrentCell = this._entriesGrid.Rows[current.Y].Cells[current.X];
					}
				}
			}
			finally
			{
				this._suppressOtherProgramEvents = false;
			}

			this.EnableOtherProgramDetail(program != null, isEve);
			this.RefreshOtherProgramNote();
		}

		// A row as an entry: its own entry (the presenter's copy) with the cells' values
		private OtherProgramEntry EntryFromRow(DataGridViewRow row)
		{
			OtherProgramEntry entry = ((row.Tag as OtherProgramEntry) ?? new OtherProgramEntry()).Clone();
			entry.Name = (row.Cells["EntryNameColumn"].Value as string ?? "").Trim();
			entry.TitleContains = (row.Cells["EntryTitleContainsColumn"].Value as string ?? "").Trim();
			string appWindow = (row.Cells["EntryAppWindowColumn"].Value as string ?? "").Trim();
			entry.AppWindow = (appWindow.Length > 0) ? appWindow : null;
			entry.KeepUntilClosed = (row.Cells["EntryKeepUntilClosedColumn"].Value as bool?) ?? true;
			entry.Background = (row.Cells["EntryBackgroundColumn"].Value is EntryBackground background) ? background : EntryBackground.Placeholder;
			entry.RestorePosition = (row.Cells["EntryRestorePositionColumn"].Value as bool?) ?? false;
			return entry;
		}

		private static bool SameEntry(OtherProgramEntry a, OtherProgramEntry b)
		{
			return string.Equals(a.Name ?? "", b.Name ?? "", StringComparison.Ordinal)
				&& string.Equals(a.TitleContains ?? "", b.TitleContains ?? "", StringComparison.Ordinal)
				&& string.Equals(a.AppWindow ?? "", b.AppWindow ?? "", StringComparison.Ordinal)
				&& (a.KeepUntilClosed == b.KeepUntilClosed) && (a.Background == b.Background) && (a.RestorePosition == b.RestorePosition);
		}

		public bool PromptOnlyWindowsWithEntry(string program)
		{
			return MessageBox.Show(this,
				string.Format(this.OtherProgramsText("EntryModePrompt", "Show only the windows of {0} that have an entry? Its other windows get no preview."), program),
				this.OtherProgramsText("EntryModeTitle", "Only windows with an entry"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
		}

		public bool PromptRemoveOtherProgram(string program, int entryCount)
		{
			string prompt = (entryCount == 1)
				? string.Format(this.OtherProgramsText("RemoveProgramPromptSingle", "Remove {0} and its 1 entry?"), program)
				: string.Format(this.OtherProgramsText("RemoveProgramPromptPlural", "Remove {0} and its {1} entries?"), program, entryCount);
			return MessageBox.Show(this, prompt,
				this.OtherProgramsText("RemoveProgramTitle", "Remove Program"),
				MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
		}

		public string PromptAddProgram(IReadOnlyList<string> runningPrograms)
		{
			using (Form dialog = this.CreateDialog(this.OtherProgramsText("AddProgramTitle", "Add Program"), new Size(360, 330)))
			{
				Label prompt = new Label { Text = this.OtherProgramsText("AddProgramPrompt", "Pick a running program, or type its name (without .exe):"), Location = new Point(9, 10), Size = new Size(340, 20) };
				ListBox list = new ListBox { Location = new Point(12, 34), Size = new Size(336, 200), IntegralHeight = false };
				foreach (string program in runningPrograms ?? new List<string>())
				{
					list.Items.Add(program);
				}
				TextBox name = new TextBox { Location = new Point(12, 242), Size = new Size(336, 23) };
				list.SelectedIndexChanged += (sender, e) => name.Text = list.SelectedItem?.ToString() ?? name.Text;
				list.DoubleClick += (sender, e) =>
				{
					if (list.SelectedItem != null)
					{
						dialog.DialogResult = DialogResult.OK;
					}
				};

				dialog.Controls.Add(prompt);
				dialog.Controls.Add(list);
				dialog.Controls.Add(name);
				this.AddDialogButtons(dialog, 290);
				dialog.Shown += (sender, e) => name.Focus();

				return (dialog.ShowDialog(this) == DialogResult.OK) ? name.Text.Trim() : null;
			}
		}

		public NewEntryChoice PromptNewEntryFromWindow(string program, IReadOnlyList<OtherProgramWindow> windows, Func<string, string> suggestName, Func<string, string> nameProblem)
		{
			using (Form dialog = this.CreateDialog(string.Format(this.OtherProgramsText("NewEntryTitle", "New entry from a window of {0}"), program), new Size(460, 440)))
			{
				Label windowLabel = new Label { Text = this.OtherProgramsText("NewEntryWindowLabel", "Window:"), Location = new Point(9, 10), AutoSize = true };
				ListBox list = new ListBox { Location = new Point(12, 30), Size = new Size(436, 150), IntegralHeight = false, HorizontalScrollbar = true };
				foreach (OtherProgramWindow window in windows)
				{
					list.Items.Add(window.Title);
				}

				Label nameLabel = new Label { Text = this.OtherProgramsText("NewEntryNameLabel", "Name:"), Location = new Point(9, 192), AutoSize = true };
				TextBox name = new TextBox { Location = new Point(130, 189), Size = new Size(318, 23), MaxLength = 256 };
				Label matchLabel = new Label { Text = this.OtherProgramsText("NewEntryMatchLabel", "Title contains:"), Location = new Point(9, 222), AutoSize = true };
				TextBox match = new TextBox { Location = new Point(130, 219), Size = new Size(318, 23) };
				CheckBox appWindow = new CheckBox { Location = new Point(12, 252), Size = new Size(436, 40), Enabled = false };
				CheckBox move = new CheckBox { Location = new Point(12, 296), Size = new Size(436, 40), Enabled = false,
					Text = this.OtherProgramsText("NewEntryMove", "Move the settings saved under this window's title to the new entry (cycle groups, hotkey, hidden preview, places, colours, alias)") };

				string noAppId = this.OtherProgramsText("NewEntryNoAppWindow", "Match by app window: this window has no app ID");
				appWindow.Text = noAppId;
				list.SelectedIndexChanged += (sender, e) =>
				{
					if (list.SelectedIndex < 0)
					{
						return;
					}

					OtherProgramWindow window = windows[list.SelectedIndex];
					name.Text = suggestName(window.Title);
					match.Text = EveOPreview.Services.WindowIdentity.SuggestMatch(window.Title);
					bool hasAppId = !string.IsNullOrEmpty(window.AppId);
					appWindow.Enabled = hasAppId;
					appWindow.Checked = false;
					appWindow.Text = hasAppId ? string.Format(this.OtherProgramsText("NewEntryAppWindow", "Match by app window (an installed web app): {0}"), window.AppId) : noAppId;
					move.Enabled = window.HasSettings;
					move.Checked = window.HasSettings;
				};

				dialog.Controls.Add(windowLabel);
				dialog.Controls.Add(list);
				dialog.Controls.Add(nameLabel);
				dialog.Controls.Add(name);
				dialog.Controls.Add(matchLabel);
				dialog.Controls.Add(match);
				dialog.Controls.Add(appWindow);
				dialog.Controls.Add(move);
				Button ok = this.AddDialogButtons(dialog, 400);

				// Refused while no window is picked or the name can't be used: the dialog stays open
				ok.Click += (sender, e) =>
				{
					string problem = (list.SelectedIndex < 0) ? this.OtherProgramsText("NewEntryPickWindow", "Pick a window.") : nameProblem(name.Text.Trim());
					if (problem != null)
					{
						MessageBox.Show(dialog, problem, dialog.Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
						dialog.DialogResult = DialogResult.None;
					}
				};

				if (list.Items.Count > 0)
				{
					list.SelectedIndex = 0;
				}

				if (dialog.ShowDialog(this) != DialogResult.OK)
				{
					return null;
				}

				OtherProgramWindow chosen = windows[list.SelectedIndex];
				return new NewEntryChoice
				{
					WindowTitle = chosen.Title,
					Name = name.Text.Trim(),
					TitleContains = match.Text.Trim(),
					AppWindow = appWindow.Checked ? chosen.AppId : null,
					MoveSettings = move.Enabled && move.Checked
				};
			}
		}

		// A modal dialog in the window's theme
		private Form CreateDialog(string title, Size clientSize)
		{
			Form dialog = new Form
			{
				Text = title,
				FormBorderStyle = FormBorderStyle.FixedDialog,
				StartPosition = FormStartPosition.CenterParent,
				ClientSize = clientSize,
				MinimizeBox = false,
				MaximizeBox = false,
				ShowInTaskbar = false
			};
			dialog.Shown += (sender, e) =>
			{
				dialog.TopMost = true;
				dialog.TopMost = false;
				dialog.Activate();
			};
			dialog.Load += (sender, e) =>
			{
				bool dark = this._darkModeCheckBox?.Checked ?? false;
				Color back = this.BackColor;
				Color fore = this.ForeColor;
				dialog.BackColor = back;
				dialog.ForeColor = fore;
				foreach (Control child in dialog.Controls)
				{
					this.ApplyThemeToControl(child, back, fore, dark ? Color.FromArgb(51, 51, 55) : SystemColors.Window, dark ? Color.Gainsboro : SystemColors.WindowText, dark);
				}
			};
			return dialog;
		}

		// OK and Cancel at the dialog's bottom right; returns OK
		private Button AddDialogButtons(Form dialog, int top)
		{
			Button okButton = new Button { Text = LocalizationExtensions.GetString($"{this.Name}.DialogOkButton", "OK"), DialogResult = DialogResult.OK };
			okButton.SetBounds(dialog.ClientSize.Width - 166, top, 75, 26);
			Button cancelButton = new Button { Text = LocalizationExtensions.GetString($"{this.Name}.DialogCancelButton", "Cancel"), DialogResult = DialogResult.Cancel };
			cancelButton.SetBounds(dialog.ClientSize.Width - 87, top, 75, 26);
			dialog.Controls.Add(okButton);
			dialog.Controls.Add(cancelButton);
			dialog.AcceptButton = okButton;
			dialog.CancelButton = cancelButton;
			return okButton;
		}
	}
}
