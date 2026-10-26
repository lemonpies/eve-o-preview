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
		internal const string OtherProgramsTab = "OtherProgramsTabPage";

		// The Preview choices, in the order the list shows them
		private static readonly OtherProgramPreview[] PreviewChoices = { OtherProgramPreview.WithEntry, OtherProgramPreview.EveryWindow, OtherProgramPreview.MainWindowOnly };

		public GroupBox OtherProgramsGroupBox { get; private set; }
		public Label OtherProgramsIntroLabel { get; private set; }
		public GroupBox OtherProgramEntriesGroupBox { get; private set; }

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

			// The group editor's member list shown already (the Characters rows come with their labels from the presenter)
			if (this._cycleMembersList != null)
			{
				bool suppress = this._suppressCycleEvents;
				this._suppressCycleEvents = true;
				for (int i = 0; i < this._cycleMembersList.Items.Count; i++)
				{
					string key = MainForm.ClientKeyOf(this._cycleMembersList.Items[i]);
					this._cycleMembersList.Items[i] = new ClientListItem(key, this.LabelOf(key));
				}
				this._suppressCycleEvents = suppress;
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
			// Programs, their buttons and the Preview setting
			GroupBox programsGroup = new GroupBox
			{
				Name = "OtherProgramsGroupBox",
				Text = this.OtherProgramsText("OtherProgramsGroupBox", "Programs"),
				Dock = DockStyle.Top,
				Height = 150
			};
			this.OtherProgramsGroupBox = programsGroup;

			Label programsLabel = new Label { Name = "OtherProgramsLabel", Text = "Programs", Font = MainForm.BodyBoldFont, Location = new Point(3, 3), AutoSize = true, Visible = false };
			this._otherProgramsList = new ListBox { Location = new Point(6, 20), Size = new Size(200, 122), IntegralHeight = false };
			this._otherProgramsList.SelectedIndexChanged += (sender, e) =>
			{
				if (!this._suppressOtherProgramEvents && (this._otherProgramsList.SelectedItem is ProgramListItem item))
				{
					this.PostOtherProgramRequest(() => this.OtherProgramSelected?.Invoke(item.Program));
				}
			};

			Button addButton = new Button { Name = "OtherProgramAddButton", Text = "Add program…", Location = new Point(214, 20), Size = new Size(160, 26) };
			this.KeepButtonWide(addButton, 160);
			addButton.Click += (sender, e) => this.RunAfterClick(() => this.OtherProgramAddRequested?.Invoke());

			this._otherProgramRemoveButton = new Button { Name = "OtherProgramRemoveButton", Text = "Remove program", Location = new Point(214, 50), Size = new Size(160, 26) };
			this.KeepButtonWide(this._otherProgramRemoveButton, 160);
			this._otherProgramRemoveButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				if (!string.IsNullOrEmpty(this._otherProgramShown) && !this._otherProgramShownIsEve)
				{
					this.OtherProgramRemoveRequested?.Invoke(this._otherProgramShown);
				}
			});

			this._otherProgramPreviewLabel = new Label { Name = "OtherProgramPreviewLabel", Text = "Preview:", Location = new Point(214, 88), AutoSize = true };
			this._otherProgramPreviewCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(214, 108), Size = new Size(290, 23) };
			this._otherProgramPreviewCombo.SelectedIndexChanged += (sender, e) =>
			{
				int index = this._otherProgramPreviewCombo.SelectedIndex;
				if (!this._suppressOtherProgramEvents && !string.IsNullOrEmpty(this._otherProgramShown) && (index >= 0) && (index < MainForm.PreviewChoices.Length))
				{
					string program = this._otherProgramShown;
					this.PostOtherProgramRequest(() => this.OtherProgramPreviewChanged?.Invoke(program, MainForm.PreviewChoices[index]));
				}
			};

			programsGroup.Controls.Add(programsLabel);
			programsGroup.Controls.Add(this._otherProgramsList);
			programsGroup.Controls.Add(addButton);
			programsGroup.Controls.Add(this._otherProgramRemoveButton);
			programsGroup.Controls.Add(this._otherProgramPreviewLabel);
			programsGroup.Controls.Add(this._otherProgramPreviewCombo);

			GroupBox entriesGroup = new GroupBox
			{
				Name = "OtherProgramEntriesGroupBox",
				Text = this.OtherProgramsText("OtherProgramEntriesGroupBox", "Entries"),
				Dock = DockStyle.Fill
			};
			this.OtherProgramEntriesGroupBox = entriesGroup;

			Panel notePanel = new Panel { Dock = DockStyle.Top, Height = 44 };
			this._otherProgramNote = new Label { Dock = DockStyle.Fill, Padding = new Padding(3, 2, 3, 0) };
			notePanel.Controls.Add(this._otherProgramNote);

			Label entriesLabel = new Label { Name = "OtherProgramEntriesLabel", Text = "Entries", Font = MainForm.BodyBoldFont, Dock = DockStyle.Top, Height = 22, Padding = new Padding(3, 4, 3, 0), Visible = false };

			this._entriesGrid = new DataGridView
			{
				Name = "OtherProgramEntriesGrid",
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
			MainForm.ApplyGridSystemColors(this._entriesGrid);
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
						this.OtherProgramEntryChanged?.Invoke(program, index, MainForm.EntryFromRow(this._entriesGrid.Rows[index]));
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

			this._entryAddButton = new Button { Name = "OtherProgramEntryAddButton", Text = "Add entry", Size = new Size(110, 26), Margin = new Padding(3) };
			this.KeepButtonWide(this._entryAddButton, 110);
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

			this._entryRemoveButton = new Button { Name = "OtherProgramEntryRemoveButton", Text = "Remove entry", Size = new Size(120, 26), Margin = new Padding(3) };
			this.KeepButtonWide(this._entryRemoveButton, 120);
			this._entryRemoveButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				int index = this._entriesGrid.CurrentCell?.RowIndex ?? -1;
				if (!string.IsNullOrEmpty(this._otherProgramShown) && (index >= 0))
				{
					string entryName = this._entriesGrid.Rows[index].Cells["EntryNameColumn"]?.Value?.ToString();
					if (string.IsNullOrWhiteSpace(entryName))
					{
						entryName = this._entriesGrid.Rows[index].Cells["EntryTitleContainsColumn"]?.Value?.ToString();
					}

					string prompt = string.IsNullOrWhiteSpace(entryName)
						? this.OtherProgramsText("RemoveEntryPromptNoTitle", "Remove this entry? Its settings stay in the profile.")
						: LocalizationExtensions.Format(this.OtherProgramsText("RemoveEntryPrompt", "Remove entry \"{0}\"? Its settings stay in the profile."), "Remove entry \"{0}\"? Its settings stay in the profile.", entryName);
					string title = this.OtherProgramsText("RemoveEntryTitle", "Remove Entry");

					if (this.ShowConfirmDialog(prompt, title))
					{
						// The cell being edited is in the row that goes
						string program = this._otherProgramShown;
						this._entriesGrid.CancelEdit();
						this.PostOtherProgramRequest(() => this.OtherProgramEntryRemoveRequested?.Invoke(program, index));
					}
				}
			});

			this._entryFromWindowButton = new Button { Name = "OtherProgramEntryFromWindowButton", Text = "New entry from window…", Size = new Size(200, 26), Margin = new Padding(3) };
			this.KeepButtonWide(this._entryFromWindowButton, 200);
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

			UserControl tab = new UserControl
			{
				Name = MainForm.OtherProgramsTab,
				Dock = DockStyle.Fill,
				AutoScroll = true,
				MinimumSize = new Size(400, 345)
			};
			tab.SuspendLayout();
			tab.AutoScaleMode = AutoScaleMode.Dpi;
			tab.AutoScaleDimensions = new SizeF(96F, 96F);
			tab.Padding = new Padding(6);

			// Fill first, then the docked edges
			entriesGroup.Controls.Add(this._entriesGrid);
			entriesGroup.Controls.Add(entryButtons);
			entriesGroup.Controls.Add(entriesLabel);
			entriesGroup.Controls.Add(notePanel);

			// The intro line, as on the other pages: docked above the programs
			this.OtherProgramsIntroLabel = new Label
			{
				Name = "OtherProgramsIntroLabel",
				Text = this.OtherProgramsText("IntroLabel", "Programs other than EVE that get previews, and how their windows are named."),
				Dock = DockStyle.Top,
				AutoSize = true,
				Padding = new Padding(2, 2, 2, 6)
			};

			tab.Controls.Add(entriesGroup);
			tab.Controls.Add(programsGroup);
			tab.Controls.Add(this.OtherProgramsIntroLabel);
			programsGroup.SendToBack();
			this.OtherProgramsIntroLabel.SendToBack();
			entriesGroup.BringToFront();

			tab.ResumeLayout(false);
			tab.PerformLayout();

			this._otherProgramsPage = tab;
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

			this.OtherProgramsIntroLabel.Text = this.OtherProgramsText("IntroLabel", "Programs other than EVE that get previews, and how their windows are named.");
			this._entriesGrid.Columns["EntryNameColumn"].HeaderText = this.OtherProgramsText("EntryNameColumn", "Name");
			this._entriesGrid.Columns["EntryNameColumn"].ToolTipText = this.OtherProgramsText("EntryNameColumn.ToolTip",
				"The window's name in EVE-O: its hotkey, hidden preview, cycle groups, preview place, colours, name and label are saved under it");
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
				"What the preview shows while the window's title doesn't match (another tab in front). A preview hidden on the Characters page stays hidden");
			this._entriesGrid.Columns["EntryRestorePositionColumn"].HeaderText = this.OtherProgramsText("EntryRestorePositionColumn", "Restore this window's position");
			this._entriesGrid.Columns["EntryRestorePositionColumn"].ToolTipText = this.OtherProgramsText("EntryRestorePositionColumn.ToolTip",
				"With Track client locations on: the window's position is saved under the entry and restored when the window appears");
			this.FitEntryColumnWidths();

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
				? LocalizationExtensions.Format(this.OtherProgramsText("EveProgramItem", "{0} (EVE)"), "{0} (EVE)", program)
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
					&& Enumerable.Range(0, entries.Count).All(i => MainForm.SameEntry(MainForm.EntryFromRow(this._entriesGrid.Rows[i]), entries[i])))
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
		private static OtherProgramEntry EntryFromRow(DataGridViewRow row)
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

	}
}
