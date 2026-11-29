using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, the third column's actions (the GUI walk of 2026-11-28, items 5 and 10: "Third column only"). The page
	// has no gear and no right-click menu any more; what they held is here, for the subject it acts on, through the presenter path
	// the menu item used:
	// - a cycle group: Add member… (the picker of the group's header), Move group up, Move group down and Remove group (with its question).
	//   Its name, keys and resume choice are the boxes above, so Rename group…, Configure hotkeys… and the resume toggle need no button,
	//   and Add new group… is the first column's New group;
	// - a character: More settings…, the character's own window (CharacterOtherForm), which still holds what this column does not (whether
	// its game log is read, and another program's entry and program settings), and Forget…, greyed while its client is open, with the hint
	// under it. The "Cycle groups" ticks of the gear's menu went: a drag, the bin and New group's drop set a character's groups. Forget is
	// offered on the Available characters tab only, and its question names the cycle groups that still hold the character. For an entry of
	// another program's window it takes the entry away, as the Other programs tab's untick does
	public partial class MainForm
	{
		private FlowLayoutPanel _groupActionsPanel;
		private Button _groupAddMemberButton;
		private Button _groupMoveUpButton;
		private Button _groupMoveDownButton;
		private Button _groupRemoveButton;
		private FlowLayoutPanel _characterActionsPanel;
		private FlowLayoutPanel _characterActionsRow;
		private Button _characterOtherWindowButton;
		private Button _characterForgetButton;
		private Label _characterForgetHintLabel;

		public Button GroupAddMemberButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._groupAddMemberButton;
			}
		}

		public Button GroupMoveUpButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._groupMoveUpButton;
			}
		}

		public Button GroupMoveDownButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._groupMoveDownButton;
			}
		}

		public Button GroupRemoveButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._groupRemoveButton;
			}
		}

		public FlowLayoutPanel CharacterActionsPanel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterActionsPanel;
			}
		}

		public Button CharacterOtherWindowButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterOtherWindowButton;
			}
		}

		public Button CharacterForgetButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterForgetButton;
			}
		}

		public Label CharacterForgetHintLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterForgetHintLabel;
			}
		}

		// The group's buttons, a row under its resume box that wraps when the column is narrower than they are
		private FlowLayoutPanel BuildGroupActions()
		{
			this._groupAddMemberButton = this.NewSettingsActionButton("GroupAddMemberButton", "Add member…");
			this._groupAddMemberButton.Click += (sender, e) => this.RunAfterClick(() => this.PromptAddMembers(this._settingsPanelGroupIndex));
			this._groupMoveUpButton = this.NewSettingsActionButton("GroupMoveUpButton", "Move group up");
			this._groupMoveUpButton.Click += (sender, e) => this.MoveSettingsPanelGroup(-1);
			this._groupMoveDownButton = this.NewSettingsActionButton("GroupMoveDownButton", "Move group down");
			this._groupMoveDownButton.Click += (sender, e) => this.MoveSettingsPanelGroup(1);
			this._groupRemoveButton = this.NewSettingsActionButton("GroupRemoveButton", "Remove group");
			this._groupRemoveButton.Click += (sender, e) => this.RunAfterClick(this.RemoveSettingsPanelGroup);

			this._groupActionsPanel = MainForm.NewSettingsActionsRow("GroupActionsPanel");
			this._groupActionsPanel.Margin = new Padding(0, this.LogicalToDeviceUnits(8), 0, 0);
			this._groupActionsPanel.Controls.AddRange(new Control[] { this._groupAddMemberButton, this._groupMoveUpButton, this._groupMoveDownButton, this._groupRemoveButton });
			return this._groupActionsPanel;
		}

		// The character's buttons, under the rest of its settings, and the hint that says why Forget… waits
		private FlowLayoutPanel BuildCharacterActions()
		{
			this._characterOtherWindowButton = this.NewSettingsActionButton("CharacterOtherWindowButton", "More settings…");
			this._characterOtherWindowButton.Click += (sender, e) =>
			{
				CharacterRow row = this.CharacterPanelRow();
				this.RunAfterClick(() => this.ShowCharacterOther(row));
			};
			this._characterForgetButton = this.NewSettingsActionButton("CharacterForgetButton", "Forget…");
			this._characterForgetButton.Click += (sender, e) =>
			{
				string title = this.CharacterPanelRow()?.Title;
				if (title != null)
				{
					this.RunAfterClick(() => this.CharacterForgetRequested?.Invoke(title));
				}
			};
			this._characterActionsRow = MainForm.NewSettingsActionsRow("CharacterActionsRow");
			this._characterActionsRow.Controls.AddRange(new Control[] { this._characterOtherWindowButton, this._characterForgetButton });

			// A disabled button shows no tooltip: the hint says it, as the saved places' Reset hint does
			this._characterForgetHintLabel = new Label
			{
				Name = "CharacterForgetHintLabel",
				AutoSize = true,
				Margin = new Padding(0, this.LogicalToDeviceUnits(2), 0, 0),
				Visible = false
			};

			// The last part of the character's panel, shown with it
			this._characterActionsPanel = MainForm.NewSettingsPanelPart("CharacterActionsPanel");
			this._characterActionsPanel.Visible = true;
			this._characterActionsPanel.Margin = new Padding(0, this.LogicalToDeviceUnits(8), 0, 0);
			this._characterActionsPanel.Controls.AddRange(new Control[] { this._characterActionsRow, this._characterForgetHintLabel });
			return this._characterActionsPanel;
		}

		private Button NewSettingsActionButton(string name, string defaultText)
		{
			Button button = this.NewCharactersWindowButton(name, defaultText);
			button.Margin = new Padding(0, 0, this.LogicalToDeviceUnits(4), this.LogicalToDeviceUnits(4));
			return button;
		}

		private static FlowLayoutPanel NewSettingsActionsRow(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
		}

		// The widest of the buttons, alone: the column is at least as wide as that, and a row whose buttons don't fit side by side wraps
		private int SettingsActionsWantedWidth()
		{
			return this.SettingsActionButtons().Max(button => button.GetPreferredSize(Size.Empty).Width + button.Margin.Horizontal);
		}

		private Button[] SettingsActionButtons()
		{
			return new[] { this._groupAddMemberButton, this._groupMoveUpButton, this._groupMoveDownButton, this._groupRemoveButton, this._characterOtherWindowButton, this._characterForgetButton };
		}

		// The rows wrap in the column's inner width, and the hint wraps there too
		private void FitSettingsActions(int inner)
		{
			this._groupActionsPanel.MaximumSize = new Size(inner, 0);
			this._characterActionsRow.MaximumSize = new Size(inner, 0);
			this._characterForgetHintLabel.MaximumSize = new Size(inner, 0);
		}

		// The group shown: it moves up while it is not the first, down while it is not the last
		private void FillGroupActions(int groupIndex)
		{
			this._groupMoveUpButton.Enabled = groupIndex > 0;
			this._groupMoveDownButton.Enabled = groupIndex < this._cycleGroupNames.Count - 1;
		}

		// The character shown: Forget… while the presenter allows it (not while its client is open; an entry of another program's window open
		// or not), and the hint while an open client holds it back. Both only on the Available characters tab: a character is forgotten from
		// there alone, so the Cycle groups tab, where the bin takes a member out of its group, shows neither (ChooseCharactersView fills them
		// again when the tab changes)
		private void FillCharacterActions(CharacterRow row)
		{
			bool offered = this.CharactersViewMode == CharactersView.Available;
			this._characterForgetButton.Visible = offered;
			this._characterForgetButton.Enabled = row.Details.CanForget;
			this._characterForgetHintLabel.Visible = offered && row.IsOpen && !row.Details.CanForget;
		}

		// Move group up or down: the menu item's request, and the column follows the group to its new place (the presenter's selection does
		// too, MainFormPresenter.MoveCycleGroup). The column takes the new place before the request, as the presenter's push of the groups
		// may come before the request returns
		private void MoveSettingsPanelGroup(int offset)
		{
			int index = this._settingsPanelGroupIndex;
			int target = index + offset;
			if ((index < 0) || (target < 0) || (target >= this._cycleGroupNames.Count))
			{
				return;
			}

			this._settingsPanelGroupIndex = target;
			this.CycleGroupMoveRequested?.Invoke(index, offset);
		}

		// Remove group, with the menu item's question. A profile loaded while the question is up has other groups at that index: the answer
		// is dropped. The column shows no group once the group is gone
		private void RemoveSettingsPanelGroup()
		{
			int index = this._settingsPanelGroupIndex;
			if ((index < 0) || (index >= this._cycleGroupNames.Count))
			{
				return;
			}

			int loads = this._charactersProfileLoads;
			string prompt = LocalizationExtensions.Format(
				this.TabText("CharactersTabPage", "RemoveCycleGroupPrompt", "Remove cycle group \"{0}\"?"),
				"Remove cycle group \"{0}\"?",
				this._cycleGroupNames[index]);
			string title = this.TabText("CharactersTabPage", "RemoveCycleGroupTitle", "Remove Cycle Group");
			if (!this.ShowConfirmDialog(prompt, title) || (loads != this._charactersProfileLoads))
			{
				return;
			}

			this._settingsPanelGroupIndex = -1;
			this.CycleGroupRemoveRequested?.Invoke(index);
			this.RefreshCharactersSettingsPanel();
		}

		private void RefreshSettingsActionTexts()
		{
			this._groupAddMemberButton.Text = this.CharactersText("AddMemberLink", "Add member…");
			this._groupMoveUpButton.Text = this.CharactersText("GroupMoveUpButton", "Move group up");
			this._groupMoveDownButton.Text = this.CharactersText("GroupMoveDownButton", "Move group down");
			this._groupRemoveButton.Text = this.CharactersText("GroupRemoveButton", "Remove group");
			this._characterOtherWindowButton.Text = this.CharactersText("CharacterOtherWindowButton", "More settings…");
			this._characterForgetButton.Text = this.CharactersText("CharacterForgetButton", "Forget…");
			this._characterForgetHintLabel.Text = this.CharactersText("CharacterForgetHintLabel", "Close the client first to forget it.");
		}

		private void InitSettingsActionToolTips()
		{
			this._charactersToolTip.SetToolTip(this._groupAddMemberButton, this.CharactersText("GroupAddMemberButton.ToolTip",
				"Lists the characters that are not in this group; the ones you tick join its end, in the order you tick them. Default: none"));
			this._charactersToolTip.SetToolTip(this._groupMoveUpButton, this.CharactersText("GroupMoveUpButton.ToolTip",
				"Moves this group one place up in the first column's list. Default: none"));
			this._charactersToolTip.SetToolTip(this._groupMoveDownButton, this.CharactersText("GroupMoveDownButton.ToolTip",
				"Moves this group one place down in the first column's list. Default: none"));
			this._charactersToolTip.SetToolTip(this._groupRemoveButton, this.CharactersText("GroupRemoveButton.ToolTip",
				"Removes this cycle group, after asking. Its characters and their settings stay. Default: none"));
			this._charactersToolTip.SetToolTip(this._characterOtherWindowButton, this.CharactersText("CharacterOtherWindowButton.ToolTip",
				"Opens this character's own window, which also holds what this column does not: whether its game log is read and, for another program's window, its entry and its program's settings. Default: none"));
			this._charactersToolTip.SetToolTip(this._characterForgetButton, this.CharactersText("CharacterForgetButton.ToolTip",
				"Takes this character's settings out of this profile, after asking. Not available while its client is open. For another program's window it takes away its entry, as unticking the window on the Other programs tab does. Default: none"));
		}
	}
}
