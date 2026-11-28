using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, the third column: the settings of one subject, and it says which: the character clicked in the middle column's
	// grid or the group clicked in the first column, whichever was clicked last. A character: its label, the tick boxes that were the row's
	// (MainForm.CharacterPanelTicks.cs), under them the rest of its settings as drawn (EnsureCharacterPanelPart), and its actions. A cycle
	// group: its name, its two cycle keys and whether it resumes where it left off, the work the Cycle groups window does (that window
	// stays: the search and the presenter open it), and its actions. The actions are what the gears and the right-click menus held
	// (MainForm.CharactersSettingsActions.cs). Every edit goes to the presenter by the path the grid or the window uses, and the
	// presenter's pushes fill the column again
	public partial class MainForm
	{
		private const int SettingsPanelKeyBoxWidth = 120;

		private GroupBox _settingsColumnGroupBox;
		private FlowLayoutPanel _settingsPanelFlow;
		private Label _settingsSubjectLabel;
		private FlowLayoutPanel _characterSettingsPanel;
		private Label _characterLabelLabel;
		private TextBox _characterLabelBox;
		private FlowLayoutPanel _groupSettingsPanel;
		private Label _groupNameLabel;
		private TextBox _groupNameBox;
		private Label _groupForwardLabel;
		private HotkeyInputControl _groupForwardKeyBox;
		private Button _groupForwardKeysButton;
		private Label _groupBackLabel;
		private HotkeyInputControl _groupBackKeyBox;
		private Button _groupBackKeysButton;
		private CheckBox _groupKeepPlaceCheckBox;
		// The subject: a character's title, or a group's index; neither while nothing was picked
		private string _settingsPanelCharacterTitle;
		private int _settingsPanelGroupIndex = -1;
		private bool _suppressSettingsPanelEvents;

		internal string SettingsPanelCharacterTitle => this._settingsPanelCharacterTitle;
		internal int SettingsPanelGroupIndex => this._settingsPanelGroupIndex;

		public GroupBox SettingsColumnGroupBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._settingsColumnGroupBox;
			}
		}

		public Label SettingsSubjectLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._settingsSubjectLabel;
			}
		}

		public TextBox CharacterLabelBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterLabelBox;
			}
		}

		public TextBox GroupNameBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._groupNameBox;
			}
		}

		public HotkeyInputControl GroupForwardKeyBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._groupForwardKeyBox;
			}
		}

		public HotkeyInputControl GroupBackKeyBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._groupBackKeyBox;
			}
		}

		public CheckBox GroupKeepPlaceCheckBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._groupKeepPlaceCheckBox;
			}
		}

		private GroupBox BuildCharactersSettingsPanel()
		{
			this._settingsColumnGroupBox = this.NewCharactersCard("SettingsColumnGroupBox", "Settings");
			// A character's panel fits the page with its folding sections closed, as they are at first, so the column shows no scroll bar at the
			// default size; the sections the player opens may pass the page, and the column then scrolls down, never sideways
			this._settingsPanelFlow = new FlowLayoutPanel
			{
				Name = "CharactersSettingsFlowPanel",
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoScroll = true,
				Padding = new Padding(0, 2, 0, 0),
				Margin = new Padding(0)
			};
			this._settingsSubjectLabel = new Label
			{
				Name = "SettingsSubjectLabel",
				AutoSize = true,
				Font = MainForm.BodyBoldFont,
				Margin = new Padding(0, 2, 0, 6)
			};

			this._characterSettingsPanel = MainForm.NewSettingsPanelPart("CharacterSettingsPanel");
			this._characterLabelLabel = MainForm.NewSettingsPanelLabel("CharacterLabelLabel", "Label:");
			this._characterLabelBox = new TextBox { Name = "CharacterLabelBox", MaxLength = 64, Margin = new Padding(0, 0, 0, 6) };
			this._characterLabelBox.Leave += (sender, e) => this.CommitCharacterLabel();
			// Esc reverts through CancelCharacterLabelEdit, not the refresh: the refresh keeps the text of a focused, modified box, and the box has the focus when Esc comes
			this._characterLabelBox.KeyDown += (sender, e) => MainForm.SettingsPanelBoxKey(e, this.CommitCharacterLabel, this.CancelCharacterLabelEdit);
			this._characterSettingsPanel.Controls.Add(this._characterLabelLabel);
			this._characterSettingsPanel.Controls.Add(this._characterLabelBox);
			this.BuildCharacterPanelTicks();
			// The character's actions end its part: shown and hidden with it, never laid out after the group's part (EnsureCharacterPanelPart
			// keeps them last when it adds the rest of the character's settings)
			this._characterSettingsPanel.Controls.Add(this.BuildCharacterActions());

			this._groupSettingsPanel = MainForm.NewSettingsPanelPart("GroupSettingsPanel");
			this._groupNameLabel = MainForm.NewSettingsPanelLabel("GroupNameLabel", "Name:");
			this._groupNameBox = new TextBox { Name = "GroupNameBox", MaxLength = 64, Margin = new Padding(0, 0, 0, 6) };
			this._groupNameBox.Leave += (sender, e) => this.CommitGroupName();
			this._groupNameBox.KeyDown += (sender, e) => MainForm.SettingsPanelBoxKey(e, this.CommitGroupName, this.RefreshCharactersSettingsPanel);
			this._groupForwardLabel = MainForm.NewSettingsPanelLabel("GroupForwardLabel", this.TabText("CharactersTabPage", "CycleGroupForwardLabel", "Forward:"));
			this._groupForwardKeyBox = this.NewSettingsPanelKeyBox("GroupForwardKeyBox", true);
			this._groupForwardKeysButton = this.NewSettingsPanelKeysButton("GroupForwardKeysButton", ViewHotkeyList.CycleForward);
			this._groupBackLabel = MainForm.NewSettingsPanelLabel("GroupBackLabel", this.TabText("CharactersTabPage", "CycleGroupBackLabel", "Back:"));
			this._groupBackKeyBox = this.NewSettingsPanelKeyBox("GroupBackKeyBox", false);
			this._groupBackKeysButton = this.NewSettingsPanelKeysButton("GroupBackKeysButton", ViewHotkeyList.CycleBackward);
			this._groupKeepPlaceCheckBox = new CheckBox
			{
				Name = "GroupKeepPlaceCheckBox",
				AutoSize = true,
				Margin = new Padding(0, 4, 0, 0)
			};
			this._groupKeepPlaceCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppressSettingsPanelEvents && (this._settingsPanelGroupIndex >= 0))
				{
					this.CycleGroupKeepPlaceChanged?.Invoke(this._settingsPanelGroupIndex, this._groupKeepPlaceCheckBox.Checked);
				}
			};
			this._groupSettingsPanel.Controls.Add(this._groupNameLabel);
			this._groupSettingsPanel.Controls.Add(this._groupNameBox);
			this._groupSettingsPanel.Controls.Add(this._groupForwardLabel);
			this._groupSettingsPanel.Controls.Add(MainForm.NewSettingsPanelKeyRow("GroupForwardKeyRow", this._groupForwardKeyBox, this._groupForwardKeysButton));
			this._groupSettingsPanel.Controls.Add(this._groupBackLabel);
			this._groupSettingsPanel.Controls.Add(MainForm.NewSettingsPanelKeyRow("GroupBackKeyRow", this._groupBackKeyBox, this._groupBackKeysButton));
			this._groupSettingsPanel.Controls.Add(this._groupKeepPlaceCheckBox);
			this._groupSettingsPanel.Controls.Add(this.BuildGroupActions());

			this._settingsPanelFlow.Controls.Add(this._settingsSubjectLabel);
			this._settingsPanelFlow.Controls.Add(this._characterSettingsPanel);
			this._settingsPanelFlow.Controls.Add(this._groupSettingsPanel);
			this._settingsPanelFlow.Resize += (sender, e) => this.FitSettingsPanelWidths();
			this._settingsColumnGroupBox.Controls.Add(this._settingsPanelFlow);
			this.RefreshCharactersSettingsPanel();
			return this._settingsColumnGroupBox;
		}

		private static FlowLayoutPanel NewSettingsPanelPart(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0),
				Visible = false
			};
		}

		private static Label NewSettingsPanelLabel(string name, string text)
		{
			return new Label { Name = name, Text = text, AutoSize = true, Margin = new Padding(0, 0, 0, 2) };
		}

		private HotkeyInputControl NewSettingsPanelKeyBox(string name, bool isForward)
		{
			HotkeyInputControl box = new HotkeyInputControl
			{
				Name = name,
				Width = this.LogicalToDeviceUnits(MainForm.SettingsPanelKeyBoxWidth),
				Height = this.LogicalToDeviceUnits(23),
				Margin = new Padding(0, 0, this.LogicalToDeviceUnits(4), 0)
			};
			box.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppressSettingsPanelEvents && (this._settingsPanelGroupIndex >= 0))
				{
					// The presenter refuses a key that is taken (RefuseFirstKey) and pushes the group's detail again, which puts the box back
					this.CycleGroupHotkeyChanged?.Invoke(this._settingsPanelGroupIndex, isForward, box.Hotkey);
				}
			};
			return box;
		}

		private Button NewSettingsPanelKeysButton(string name, ViewHotkeyList list)
		{
			Button button = this.NewCharactersWindowButton(name, "Keys…");
			button.Text = this.TabText("CharactersTabPage", "KeysButton", "Keys…");
			button.Click += (sender, e) =>
			{
				if (this._settingsPanelGroupIndex >= 0)
				{
					this.HotkeyListEditRequested?.Invoke(list, this._settingsPanelGroupIndex);
				}
			};
			return button;
		}

		private static FlowLayoutPanel NewSettingsPanelKeyRow(string name, HotkeyInputControl box, Button keys)
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0, 0, 0, 6)
			};
			row.Controls.Add(box);
			row.Controls.Add(keys);
			return row;
		}

		// Enter commits the box, Escape puts the pushed value back
		private static void SettingsPanelBoxKey(KeyEventArgs e, Action commit, Action revert)
		{
			if (e.KeyCode == Keys.Enter)
			{
				commit();
			}
			else if (e.KeyCode == Keys.Escape)
			{
				revert();
			}
			else
			{
				return;
			}

			e.Handled = true;
			e.SuppressKeyPress = true;
		}

		// The width the column needs for its rows in the window's language: a key box with its button, the widest label, a character's preview
		// mode row or the widest action button, and room for the scroll bar the sections a player opens may need
		private int SettingsPanelWantedWidth()
		{
			if (this._settingsPanelFlow == null)
			{
				return 0;
			}

			int keyRow = this._groupForwardKeyBox.Width + this._groupForwardKeyBox.Margin.Horizontal
				+ Math.Max(this._groupForwardKeysButton.GetPreferredSize(Size.Empty).Width, this._groupBackKeysButton.GetPreferredSize(Size.Empty).Width);
			int labels = new[] { this._characterLabelLabel, this._groupNameLabel, this._groupForwardLabel, this._groupBackLabel }.Max(label => label.GetPreferredSize(Size.Empty).Width);
			int rows = Math.Max(Math.Max(keyRow, labels), Math.Max(this.CharacterPanelWantedWidth(), this.SettingsActionsWantedWidth()));
			return rows + SystemInformation.VerticalScrollBarWidth;
		}

		// The boxes take the column's width less the scroll bar's, whether it shows or not (a width that followed the bar would make it come and
		// go), and the texts that are longer wrap in it
		private void FitSettingsPanelWidths()
		{
			if (this._settingsPanelFlow == null)
			{
				return;
			}

			int inner = Math.Max(this.LogicalToDeviceUnits(60), this._settingsPanelFlow.Width - SystemInformation.VerticalScrollBarWidth - this.LogicalToDeviceUnits(2));
			this.FitCharacterPanelWidths(inner);
			this.FitCharacterPanelTicks(inner);
			this._settingsSubjectLabel.MaximumSize = new Size(inner, 0);
			this._characterLabelBox.Width = inner;
			this._groupNameBox.Width = inner;
			this.FitSettingsActions(inner);
			// The resume box wraps when the column is narrower than its words (the native glyph takes about 20 px)
			int glyph = this.LogicalToDeviceUnits(20);
			Size words = TextRenderer.MeasureText(this._groupKeepPlaceCheckBox.Text, this._groupKeepPlaceCheckBox.Font, new Size(Math.Max(1, inner - glyph - 2), int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
			this._groupKeepPlaceCheckBox.AutoSize = false;
			this._groupKeepPlaceCheckBox.Size = new Size(inner, Math.Max(this.LogicalToDeviceUnits(20), words.Height + this.LogicalToDeviceUnits(4)));
		}

		// The grid's current character, or a click on a character's row: the column shows its settings
		internal void ShowCharacterInSettingsPanel(string title)
		{
			bool another = title != this._settingsPanelCharacterTitle;
			this._settingsPanelCharacterTitle = title;
			this._settingsPanelGroupIndex = -1;
			this.RefreshCharactersSettingsPanel();
			if (another && (this._settingsPanelFlow != null))
			{
				// Another character's panel starts at its top
				this._settingsPanelFlow.AutoScrollPosition = Point.Empty;
			}
		}

		// A group picked in the first column (PickCycleGroup, which has checked the index): the column shows the group's settings
		private void ShowGroupInSettingsPanel(int groupIndex)
		{
			this._settingsPanelGroupIndex = groupIndex;
			this._settingsPanelCharacterTitle = null;
			this.RefreshCharactersSettingsPanel();
		}

		// The presenter pushed the selected group's detail (a key it refused, or set): the boxes show it while the column shows that group
		private void ShowGroupDetailInSettingsPanel(Keys forward, Keys backward, bool keepPlace)
		{
			if ((this._settingsPanelGroupIndex < 0) || (this._settingsPanelGroupIndex != this._selectedCycleGroupIndex) || (this._groupForwardKeyBox == null))
			{
				return;
			}

			this._suppressSettingsPanelEvents = true;
			try
			{
				this._groupForwardKeyBox.SetHotkeySilently(forward);
				this._groupBackKeyBox.SetHotkeySilently(backward);
				this._groupKeepPlaceCheckBox.Checked = keepPlace;
			}
			finally
			{
				this._suppressSettingsPanelEvents = false;
			}
		}

		// The column's controls from the rows and headers last pushed. A subject that is gone (a forgotten character, a removed group) leaves the
		// column empty; a box the player is typing in keeps their text
		private void RefreshCharactersSettingsPanel()
		{
			if (this._settingsColumnGroupBox == null)
			{
				return;
			}

			CharacterRow character = (this._settingsPanelCharacterTitle == null) ? null : this._characterRows.FirstOrDefault(row => row.Title == this._settingsPanelCharacterTitle);
			if (character == null)
			{
				this._settingsPanelCharacterTitle = null;
			}

			if (this._settingsPanelGroupIndex >= this._cycleGroupNames.Count)
			{
				this._settingsPanelGroupIndex = -1;
			}

			this._suppressSettingsPanelEvents = true;
			try
			{
				if (character != null)
				{
					this._settingsSubjectLabel.Text = LocalizationExtensions.Format(this.CharactersText("SettingsSubjectCharacter", "Character: {0}"), "Character: {0}", character.Label);
					if (!(this._characterLabelBox.Focused && this._characterLabelBox.Modified))
					{
						this._characterLabelBox.Text = character.ClientLabel;
						this._characterLabelBox.Modified = false;
					}

					// Its tick boxes under its label (MainForm.CharacterPanelTicks.cs), and the rest of its settings under them (FillCharacterPanel)
					this.FillCharacterPanelTicks(character);
					this.FillCharacterPanel(character);
					this.FillCharacterActions(character);
				}
				else if (this._settingsPanelGroupIndex >= 0)
				{
					int index = this._settingsPanelGroupIndex;
					this._settingsSubjectLabel.Text = LocalizationExtensions.Format(this.CharactersText("SettingsSubjectGroup", "Cycle group: {0}"), "Cycle group: {0}", this._cycleGroupNames[index]);
					if (!(this._groupNameBox.Focused && this._groupNameBox.Modified))
					{
						this._groupNameBox.Text = this._cycleGroupNames[index];
						this._groupNameBox.Modified = false;
					}

					(Keys forward, Keys backward, bool keepPlace) = (index < this._cycleGroupHeaders.Count) ? this._cycleGroupHeaders[index] : (Keys.None, Keys.None, false);
					this._groupForwardKeyBox.SetHotkeySilently(forward);
					this._groupBackKeyBox.SetHotkeySilently(backward);
					this._groupKeepPlaceCheckBox.Checked = keepPlace;
					this.FillGroupActions(index);
				}
				else
				{
					this._settingsSubjectLabel.Text = this.CharactersText("SettingsSubjectNone", "Nothing picked");
				}

				this._characterSettingsPanel.Visible = character != null;
				this._groupSettingsPanel.Visible = (character == null) && (this._settingsPanelGroupIndex >= 0);
			}
			finally
			{
				this._suppressSettingsPanelEvents = false;
			}
		}

		// The label box: the request the grid's Label column made while it was edited there, and the row shows it at once
		private void CommitCharacterLabel()
		{
			CharacterRow row = (this._settingsPanelCharacterTitle == null) ? null : this._characterRows.FirstOrDefault(r => r.Title == this._settingsPanelCharacterTitle);
			if ((row == null) || this._suppressSettingsPanelEvents)
			{
				return;
			}

			string label = (this._characterLabelBox.Text ?? string.Empty).Trim();
			this._characterLabelBox.Modified = false;
			if (label == row.ClientLabel)
			{
				return;
			}

			row.ClientLabel = label;
			this._charactersGrid?.Invalidate();
			this.CharacterLabelChanged?.Invoke(row.Title, label);
		}

		// The name box: the request Rename… of the group's menu made previously took the menu away. The presenter refuses a name another
		// group has and pushes nothing then, so the box shows the group's name again
		private void CommitGroupName()
		{
			int index = this._settingsPanelGroupIndex;
			if ((index < 0) || (index >= this._cycleGroupNames.Count) || this._suppressSettingsPanelEvents)
			{
				return;
			}

			string name = (this._groupNameBox.Text ?? string.Empty).Trim();
			this._groupNameBox.Modified = false;
			if ((name.Length > 0) && (name != this._cycleGroupNames[index]))
			{
				this.CycleGroupRenameRequested?.Invoke(index, name);
			}

			this.RefreshCharactersSettingsPanel();
		}

		private void RefreshCharactersSettingsPanelTexts()
		{
			if (this._settingsColumnGroupBox == null)
			{
				return;
			}

			this._settingsColumnGroupBox.Text = this.CharactersText("SettingsColumnGroupBox", "Settings");
			this._characterLabelLabel.Text = this.CharactersText("CharacterLabelLabel", "Label:");
			this._groupNameLabel.Text = this.CharactersText("GroupNameLabel", "Name:");
			this._groupForwardLabel.Text = this.TabText("CharactersTabPage", "CycleGroupForwardLabel", "Forward:");
			this._groupBackLabel.Text = this.TabText("CharactersTabPage", "CycleGroupBackLabel", "Back:");
			string keys = this.TabText("CharactersTabPage", "KeysButton", "Keys…");
			this._groupForwardKeysButton.Text = keys;
			this._groupBackKeysButton.Text = keys;
			this._groupKeepPlaceCheckBox.Text = this.TabText("CharactersTabPage", "CycleGroupKeepPlaceCheckBox", "Resume where this group left off");
			this._groupForwardKeyBox.FitToEmptyText(this.LogicalToDeviceUnits(MainForm.SettingsPanelKeyBoxWidth));
			this._groupBackKeyBox.FitToEmptyText(this.LogicalToDeviceUnits(MainForm.SettingsPanelKeyBoxWidth));
			this.RefreshSettingsActionTexts();
			this.RefreshCharacterPanelTickTexts();
			this.RefreshCharacterPanelTexts();
			this.FitSettingsPanelWidths();
			this.RefreshCharactersSettingsPanel();
		}

		private void InitCharactersSettingsPanelToolTips()
		{
			this._charactersToolTip.SetToolTip(this._characterLabelBox, this.CharactersText(MainForm.CharacterLabelColumn + ".ToolTip",
				"A role or any text for this character (\"Scout\", \"Hauler\"), drawn on its preview at the Label position of the Overlay page whenever it is set. Default: none"));
			this.InitCharacterPanelTickToolTips();
			this._charactersToolTip.SetToolTip(this._groupNameBox, this.CharactersText("GroupNameBox.ToolTip",
				"Renames the cycle group: type the new name and press Enter, or leave the box. Default: the name it was made with"));
			this._charactersToolTip.SetToolTip(this._groupKeepPlaceCheckBox, this.TabText("CharactersTabPage", "CycleGroupKeepPlaceCheckBox.ToolTip", MainForm.CycleKeepPlaceToolTipText));
			this.InitSettingsActionToolTips();
		}
	}
}
