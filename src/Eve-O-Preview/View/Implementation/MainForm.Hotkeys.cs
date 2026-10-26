using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// Cycle-group master/detail controls (issue: unlimited named cycle groups). The per-client hotkey rows the tab had
		// (issue #13) are the Characters page's Hotkey column now (settings GUI plan 4.4); the member list is an order editor
		// of the selected group's members, with "Add member…" and "Remove from group" (the ticks are the page's group columns)
		private ListBox _cycleGroupsList;
		private HotkeyInputControl _cycleForwardControl;
		private HotkeyInputControl _cycleBackwardControl;
		private ListBox _cycleMembersList;
		private Button _cycleAddMemberButton;
		private Button _cycleRemoveMemberButton;
		private CheckBox _cycleKeepPlaceCheckBox;
		private ToolTip _cycleKeepPlaceToolTip;
		private ToolTip _hotkeysOffToolTip;
		private HotkeyInputControl _minimizeAllControl;
		private HotkeyInputControl _refreshAllControl;
		private HotkeyInputControl _hideAllPreviewsControl;
		private HotkeyInputControl _toggleHotkeysControl;
		private CheckBox _contextualDisableCheckBox;
		private CheckBox _caretDisableCheckBox;
		private bool _suppressCycleEvents;
		public Label HotkeysIntroLabel { get; private set; }
		public GroupBox CycleGroupsGroupBox { get; private set; }
		public GroupBox GlobalHotkeysGroupBox { get; private set; }
		// Builds the "Hotkeys" page in code so the large generated designer file is left untouched;
		// registered with RegisterPage in MainForm.Shell.cs.
		private void InitHotkeysTab()
		{
			UserControl hotkeysPage = new UserControl
			{
				Name = "HotkeysTabPage",
				Dock = DockStyle.Fill,
				AutoScroll = true,
				MinimumSize = new Size(400, 345)
			};
			hotkeysPage.SuspendLayout();
			hotkeysPage.AutoScaleMode = AutoScaleMode.Dpi;
			hotkeysPage.AutoScaleDimensions = new SizeF(96F, 96F);
			hotkeysPage.Padding = new Padding(6);

			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "HotkeysTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(20),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 0),
				Margin = new Padding(0)
			};

			this.HotkeysIntroLabel = new Label
			{
				Name = "HotkeysIntroLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.HotkeysTabPage.IntroLabel",
					"Cycle groups, client navigation keys, and global hotkeys."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			topPanel.Controls.Add(this.HotkeysIntroLabel);

			GroupBox minimizeGroup = this.BuildMinimizeAllRow();
			GroupBox cycleGroup = this.BuildCycleGroupsPanel();

			hotkeysPage.Controls.Add(cycleGroup);
			hotkeysPage.Controls.Add(minimizeGroup);
			hotkeysPage.Controls.Add(topPanel);
			hotkeysPage.Controls.SetChildIndex(topPanel, 2);
			hotkeysPage.Controls.SetChildIndex(minimizeGroup, 1);
			hotkeysPage.Controls.SetChildIndex(cycleGroup, 0);

			hotkeysPage.ResumeLayout(false);
			hotkeysPage.PerformLayout();

			hotkeysPage.ParentChanged += (sender, e) => this.LayoutGlobalHotkeyRows();
			hotkeysPage.VisibleChanged += (sender, e) =>
			{
				if (hotkeysPage.Visible)
				{
					this.LayoutGlobalHotkeyRows();
				}
			};
			cycleGroup.Layout += (sender, e) => this.AlignCycleKeysButtons();
			this.AlignCycleKeysButtons();

			this._hotkeysPage = hotkeysPage;
		}

		internal const string CycleKeepPlaceToolTipText = "When this group's key is pressed while a client outside the group is in front, it goes on after the group's client that was last in front (the next one, or the one before for the back key) instead of starting again at the first one. If that client is gone, it starts at the first one";
		private const string ToggleHotkeysToolTipText = "Turns all other hotkeys off and on again (they are on at launch)";
		private const string ContextualDisableToolTipText = "In other applications the keys of EVE-O Preview's hotkeys work as normal keys";
		private const string CaretDisableToolTipText = "While a text box with a blinking cursor has the focus in another application or in these settings, its keys are typed. EVE draws its own text cursor, so EVE's chat and other in-game text boxes can't be detected";

		// Master/detail editor for unlimited named cycle groups.
		private GroupBox BuildCycleGroupsPanel()
		{
			GroupBox group = new GroupBox
			{
				Name = "CycleGroupsGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.HotkeysTabPage.CycleGroupsGroupBox", "Cycle groups"),
				Dock = DockStyle.Top,
				Height = 240
			};
			this.CycleGroupsGroupBox = group;

			Label header = new Label
			{
				Name = "CycleGroupsLabel",
				Text = "Cycle Groups",
				Font = MainForm.BodyBoldFont,
				Location = new Point(3, 3),
				AutoSize = true,
				Visible = false
			};

			this._cycleGroupsList = new ListBox
			{
				Name = "CycleGroupsListBox",
				Location = new Point(6, 20),
				Size = new Size(150, 98),
				IntegralHeight = false
			};
			this._cycleGroupsList.SelectedIndexChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents)
				{
					this.CycleGroupSelected?.Invoke(this._cycleGroupsList.SelectedIndex);
				}
			};

			Button addButton = new Button { Name = "CycleGroupAddButton", Text = "Add", Size = new Size(55, 26), Margin = new Padding(0, 0, 3, 0) };
			addButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				int loads = this._charactersProfileLoads;
				string name = this.ShowTextInputDialog(this.TabText("HotkeysTabPage", "AddCycleGroupPrompt", "Cycle group name:"),
					this.TabText("HotkeysTabPage", "AddCycleGroupTitle", "Add Cycle Group"), "");
				if (!string.IsNullOrWhiteSpace(name) && (loads == this._charactersProfileLoads))
				{
					this.CycleGroupAddRequested?.Invoke(name);
				}
			});

			Button removeButton = new Button { Name = "CycleGroupRemoveButton", Text = "Remove", Size = new Size(55, 26), Margin = new Padding(0, 0, 3, 0) };
			removeButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				int index = this._cycleGroupsList.SelectedIndex;
				if (index >= 0)
				{
					string groupName = this._cycleGroupsList.Items[index]?.ToString() ?? string.Empty;
					string prompt = LocalizationExtensions.Format(this.TabText("HotkeysTabPage", "RemoveCycleGroupPrompt", "Remove cycle group \"{0}\"?"), "Remove cycle group \"{0}\"?", groupName);
					string title = this.TabText("HotkeysTabPage", "RemoveCycleGroupTitle", "Remove Cycle Group");
					if (this.ShowConfirmDialog(prompt, title))
					{
						this.CycleGroupRemoveRequested?.Invoke(index);
					}
				}
			});

			Button renameButton = new Button { Name = "CycleGroupRenameButton", Text = "Rename", Size = new Size(55, 26), Margin = new Padding(0, 0, 0, 0) };
			renameButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				int groupIndex = this._cycleGroupsList.SelectedIndex;
				if (groupIndex >= 0)
				{
					int loads = this._charactersProfileLoads;
					string name = this.ShowTextInputDialog(this.TabText("HotkeysTabPage", "RenameCycleGroupPrompt", "New name:"),
						this.TabText("HotkeysTabPage", "RenameCycleGroupTitle", "Rename Cycle Group"), this._cycleGroupsList.Items[groupIndex].ToString());
					if (!string.IsNullOrWhiteSpace(name) && (loads == this._charactersProfileLoads))
					{
						this.CycleGroupRenameRequested?.Invoke(groupIndex, name);
					}
				}
			});

			Label forwardLabel = new Label { Name = "CycleGroupForwardLabel", Text = "Forward:", Location = new Point(176, 22), AutoSize = true };
			this._cycleForwardControl = new HotkeyInputControl { Location = new Point(forwardLabel.Right + 3, 19), Size = new Size(200, 23) };
			this._cycleForwardControl.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents && (this._cycleGroupsList.SelectedIndex >= 0))
				{
					this.CycleGroupHotkeyChanged?.Invoke(this._cycleGroupsList.SelectedIndex, true, this._cycleForwardControl.Hotkey);
				}
			};

			Label backLabel = new Label { Name = "CycleGroupBackLabel", Text = "Back:", Location = new Point(176, 48), AutoSize = true };
			this._cycleBackwardControl = new HotkeyInputControl { Location = new Point(forwardLabel.Right + 3, 45), Size = new Size(200, 23) };
			this._cycleBackwardControl.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents && (this._cycleGroupsList.SelectedIndex >= 0))
				{
					this.CycleGroupHotkeyChanged?.Invoke(this._cycleGroupsList.SelectedIndex, false, this._cycleBackwardControl.Hotkey);
				}
			};

			// The members in their cycle order; a member is added from the Characters page (its group column) or with
			// "Add member…" below, and taken out with "Remove from group" or the page
			Label membersLabel = new Label { Name = "CycleGroupMembersLabel", Text = "Members:", Location = new Point(176, 74), AutoSize = true };
			this._cycleMembersList = new ListBox
			{
				Name = "CycleGroupMembersList",
				Location = new Point(176, 92),
				Size = new Size(262, 64),
				IntegralHeight = false
			};

			Button upButton = new Button { Text = "↑", Location = new Point(this._cycleMembersList.Right + 6, this._cycleMembersList.Top), Size = new Size(32, 32) };
			upButton.Click += (sender, e) => this.MoveSelectedCycleMember(-1);

			Button downButton = new Button { Text = "↓", Location = new Point(this._cycleMembersList.Right + 6, this._cycleMembersList.Bottom - 32), Size = new Size(32, 32) };
			downButton.Click += (sender, e) => this.MoveSelectedCycleMember(1);

			this._cycleAddMemberButton = new Button { Name = "CycleGroupAddMemberButton", Text = "Add member…", Size = new Size(128, 26), Margin = new Padding(0, 0, 4, 3) };
			this.KeepButtonWide(this._cycleAddMemberButton, 128);
			this._cycleAddMemberButton.Click += (sender, e) => this.RunAfterClick(this.AddCycleGroupMembersByDialog);

			this._cycleRemoveMemberButton = new Button { Name = "CycleGroupRemoveMemberButton", Text = "Remove from group", Size = new Size(130, 26), Margin = new Padding(0, 0, 4, 3) };
			this.KeepButtonWide(this._cycleRemoveMemberButton, 130);
			this._cycleRemoveMemberButton.Click += (sender, e) => this.RemoveSelectedCycleMember();

			// KeepPlace: from another group, the group's key continues after its member last in front (see CycleGroupResume)
			this._cycleKeepPlaceCheckBox = new CheckBox
			{
				Name = "CycleGroupKeepPlaceCheckBox",
				Text = "Resume where this group left off",
				Margin = new Padding(0, 3, 0, 0),
				AutoSize = true
			};
			// The text wraps within the flow's width, whatever the language's text needs A box that wraps is not AutoSize and keeps
			// no maximum size: scaling a box with a maximum height of 0 leaves it 0 high
			Action fitKeepPlace = () =>
			{
				this.UpdateMultilineCheckBox(this._cycleKeepPlaceCheckBox, this.LogicalToDeviceUnits(356));
				if (!this._cycleKeepPlaceCheckBox.AutoSize)
				{
					this._cycleKeepPlaceCheckBox.MaximumSize = Size.Empty;
				}
			};
			this._cycleKeepPlaceCheckBox.TextChanged += (sender, e) => fitKeepPlace();
			fitKeepPlace();
			this._cycleKeepPlaceCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents && (this._cycleGroupsList.SelectedIndex >= 0))
				{
					this.CycleGroupKeepPlaceChanged?.Invoke(this._cycleGroupsList.SelectedIndex, this._cycleKeepPlaceCheckBox.Checked);
				}
			};
			this._cycleKeepPlaceToolTip = FormToolTips.For(this);
			this._cycleKeepPlaceToolTip.SetToolTip(this._cycleKeepPlaceCheckBox, MainForm.CycleKeepPlaceToolTipText);

			group.Controls.Add(header);
			group.Controls.Add(this._cycleGroupsList);
			// Add, Remove and Rename in one row under the list and the members' buttons (the row is wider than the column the list is in, so it cannot sit beside the members), all as wide as the widest text of the window's language needs
			FlowLayoutPanel groupButtons = new FlowLayoutPanel { Name = "CycleGroupButtonsFlow", Location = new Point(6, 212), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
			this.KeepButtonsEqual(new[] { addButton, removeButton, renameButton }, 55);
			group.Controls.Add(groupButtons);
			groupButtons.Controls.Add(addButton);
			groupButtons.Controls.Add(removeButton);
			groupButtons.Controls.Add(renameButton);
			group.Controls.Add(forwardLabel);
			group.Controls.Add(this._cycleForwardControl);
			group.Controls.Add(backLabel);
			group.Controls.Add(this._cycleBackwardControl);
			group.Controls.Add(membersLabel);
			group.Controls.Add(this._cycleMembersList);
			group.Controls.Add(upButton);
			group.Controls.Add(downButton);
			// "Add member…", "Remove from group" and the keep-place box: a flow that wraps, the box wrapping its own text, so no translation is cut
			FlowLayoutPanel memberActions = new FlowLayoutPanel { Name = "CycleGroupMemberActionsFlow", Location = new Point(176, this._cycleMembersList.Bottom + 4), MinimumSize = new Size(360, 0), MaximumSize = new Size(360, 0), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
			group.Controls.Add(memberActions);
			memberActions.Controls.Add(this._cycleAddMemberButton);
			memberActions.Controls.Add(this._cycleRemoveMemberButton);
			memberActions.Controls.Add(this._cycleKeepPlaceCheckBox);
			// The panel is as high as what its two flows need: they wrap in a language that needs the room The row of
			// buttons goes under the members' buttons, the list of groups reaches down to it
			EventHandler fitPanelHeight = (sender, e) =>
			{
				groupButtons.Top = Math.Max(memberActions.Bottom, this._cycleGroupsList.Top + 98) + 4;
				this._cycleGroupsList.Height = groupButtons.Top - 4 - this._cycleGroupsList.Top;
				group.Height = groupButtons.Bottom + 6;
			};
			groupButtons.SizeChanged += fitPanelHeight;
			memberActions.SizeChanged += fitPanelHeight;
			fitPanelHeight(group, EventArgs.Empty);

			// The "Keys…" editors of the forward and back lists (the boxes keep the first key); a group must be selected for them
			this._cycleForwardKeysButton = this.CreateHotkeyListButton(ViewHotkeyList.CycleForward, this._cycleForwardControl);
			this._cycleBackwardKeysButton = this.CreateHotkeyListButton(ViewHotkeyList.CycleBackward, this._cycleBackwardControl);
			this._cycleForwardKeysButton.Enabled = false;
			this._cycleBackwardKeysButton.Enabled = false;
			group.Controls.Add(this._cycleForwardKeysButton);
			group.Controls.Add(this._cycleBackwardKeysButton);
			return group;
		}

		private void MoveSelectedCycleMember(int offset)
		{
			int index = this._cycleMembersList.SelectedIndex;
			int targetIndex = index + offset;

			if ((index < 0) || (targetIndex < 0) || (targetIndex >= this._cycleMembersList.Items.Count))
			{
				return;
			}

			object item = this._cycleMembersList.Items[index];
			this._cycleMembersList.Items.RemoveAt(index);
			this._cycleMembersList.Items.Insert(targetIndex, item);
			this._cycleMembersList.SelectedIndex = targetIndex;

			List<string> clientMembers = Enumerable.Range(0, this._cycleMembersList.Items.Count)
				.Select(i => MainForm.ClientKeyOf(this._cycleMembersList.Items[i]))
				.ToList();
			this.CycleGroupMembershipRenumberRequested?.Invoke(this._cycleGroupsList.SelectedIndex, clientMembers);
		}

		// "Remove from group": the selected member leaves the group, as unticking it did
		private void RemoveSelectedCycleMember()
		{
			int index = this._cycleMembersList.SelectedIndex;
			if ((index < 0) || (this._cycleGroupsList.SelectedIndex < 0))
			{
				return;
			}

			string title = MainForm.ClientKeyOf(this._cycleMembersList.Items[index]);
			this.CycleGroupMembershipChanged?.Invoke(this._cycleGroupsList.SelectedIndex, title, false);
		}

		// "Add member…": a checklist of the known characters not in the group (the Characters page's rows); the ticked ones
		// join the group in the list's order
		private void AddCycleGroupMembersByDialog()
		{
			int groupIndex = this._cycleGroupsList.SelectedIndex;
			if ((groupIndex < 0) || (groupIndex >= this._cycleGroupsList.Items.Count))
			{
				return;
			}

			List<string> picked = this.PromptAddMembers(this._cycleGroupsList.Items[groupIndex].ToString(), this.CycleGroupMemberCandidates(groupIndex));
			if ((picked != null) && (picked.Count > 0))
			{
				this.CycleGroupMembersAddRequested?.Invoke(groupIndex, picked);
			}
		}

		// A label of the global hotkey rows: the column left of the boxes is 164 wide, so a long translation wraps onto a second line
		// instead of running under the box, and its row grows (LayoutGlobalHotkeyRows)
		private static Label NewHotkeyRowLabel(string name, string text, int top)
		{
			return new Label
			{
				Name = name,
				Text = text,
				Location = new Point(6, top),
				Size = new Size(164, 26),
				AutoSize = false,
				TextAlign = ContentAlignment.MiddleLeft
			};
		}

		private GroupBox BuildMinimizeAllRow()
		{
			GroupBox group = new GroupBox
			{
				Name = "GlobalHotkeysGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.HotkeysTabPage.GlobalHotkeysGroupBox", "Global hotkeys"),
				Dock = DockStyle.Top,
				Height = 172
			};
			this.GlobalHotkeysGroupBox = group;

			Label minimizeAllLabel = MainForm.NewHotkeyRowLabel("MinimizeAllLabel", "Minimize all clients:", 2);
			this._minimizeAllControl = new HotkeyInputControl { Location = new Point(176, minimizeAllLabel.Top + 4), Size = new Size(262, 23) };
			this._minimizeAllControl.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents)
				{
					this.MinimizeAllHotkeyChanged?.Invoke(this._minimizeAllControl.Hotkey);
				}
			};

			Label refreshAllLabel = MainForm.NewHotkeyRowLabel("RefreshAllLabel", "Refresh all clients:", minimizeAllLabel.Bottom + 2);
			this._refreshAllControl = new HotkeyInputControl { Location = new Point(176, refreshAllLabel.Top + 4), Size = new Size(262, 23) };
			this._refreshAllControl.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents)
				{
					this.RefreshAllHotkeyChanged?.Invoke(this._refreshAllControl.Hotkey);
				}
			};

			Label hideAllPreviewsLabel = MainForm.NewHotkeyRowLabel("HideAllPreviewsLabel", "Hide all previews (toggle):", refreshAllLabel.Bottom + 2);
			this._hideAllPreviewsControl = new HotkeyInputControl { Location = new Point(176, hideAllPreviewsLabel.Top + 4), Size = new Size(262, 23) };
			this._hideAllPreviewsControl.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents)
				{
					this.HideAllPreviewsHotkeyChanged?.Invoke(this._hideAllPreviewsControl.Hotkey);
				}
			};

			Label toggleHotkeysLabel = MainForm.NewHotkeyRowLabel("ToggleHotkeysLabel", "Toggle hotkeys:", hideAllPreviewsLabel.Bottom + 2);
			this._toggleHotkeysControl = new HotkeyInputControl { HintPrefix = MainForm.ToggleHotkeysToolTipText, Location = new Point(176, toggleHotkeysLabel.Top + 4), Size = new Size(262, 23) };
			this._toggleHotkeysControl.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppressCycleEvents)
				{
					this.ToggleHotkeysHotkeyChanged?.Invoke(this._toggleHotkeysControl.Hotkey);
				}
			};

			// Hotkeys off outside EVE (ContextualDisable) and while typing in a text box outside EVE (CaretDisable)
			this._contextualDisableCheckBox = new CheckBox { Name = "ContextualDisableCheckBox", Text = "Hotkeys are disabled when using other application than Eve and Eve-O-Preview", Location = new Point(6, toggleHotkeysLabel.Bottom + 6), AutoSize = true };
			this._caretDisableCheckBox = new CheckBox { Name = "CaretDisableCheckBox", Text = "Hotkeys are disabled when typing is detected in supported text editors and browsers.", Location = new Point(6, toggleHotkeysLabel.Bottom + 32), AutoSize = true };

			EventHandler hotkeysOffChanged = (sender, e) =>
			{
				if (!this._suppressCycleEvents)
				{
					this.HotkeysOffSettingsChanged?.Invoke(this._caretDisableCheckBox.Checked, this._contextualDisableCheckBox.Checked);
				}
			};
			this._contextualDisableCheckBox.CheckedChanged += hotkeysOffChanged;
			this._caretDisableCheckBox.CheckedChanged += hotkeysOffChanged;

			// English until InitializeLanguageControls puts them in the window's language
			this._hotkeysOffToolTip = FormToolTips.For(this);
			this._hotkeysOffToolTip.SetToolTip(this._contextualDisableCheckBox, MainForm.ContextualDisableToolTipText);
			this._hotkeysOffToolTip.SetToolTip(this._caretDisableCheckBox, MainForm.CaretDisableToolTipText);

			// The "Keys…" editors of the four global lists (the boxes keep the first key)
			group.Controls.Add(this.CreateHotkeyListButton(ViewHotkeyList.MinimizeAll, this._minimizeAllControl));
			group.Controls.Add(this.CreateHotkeyListButton(ViewHotkeyList.RefreshAll, this._refreshAllControl));
			group.Controls.Add(this.CreateHotkeyListButton(ViewHotkeyList.HideAllPreviews, this._hideAllPreviewsControl));
			group.Controls.Add(this.CreateHotkeyListButton(ViewHotkeyList.ToggleHotkeys, this._toggleHotkeysControl));

			group.Controls.Add(minimizeAllLabel);
			group.Controls.Add(this._minimizeAllControl);

			group.Controls.Add(refreshAllLabel);
			group.Controls.Add(this._refreshAllControl);

			group.Controls.Add(hideAllPreviewsLabel);
			group.Controls.Add(this._hideAllPreviewsControl);

			group.Controls.Add(toggleHotkeysLabel);
			group.Controls.Add(this._toggleHotkeysControl);

			group.Controls.Add(this._contextualDisableCheckBox);
			group.Controls.Add(this._caretDisableCheckBox);
			this._globalHotkeyRowPanel = group;
			this._globalHotkeyRows = new[]
			{
				(minimizeAllLabel, this._minimizeAllControl, ViewHotkeyList.MinimizeAll),
				(refreshAllLabel, this._refreshAllControl, ViewHotkeyList.RefreshAll),
				(hideAllPreviewsLabel, this._hideAllPreviewsControl, ViewHotkeyList.HideAllPreviews),
				(toggleHotkeysLabel, this._toggleHotkeysControl, ViewHotkeyList.ToggleHotkeys)
			};
			foreach (var row in this._globalHotkeyRows)
			{
				row.Label.TextChanged += (sender, e) => this.LayoutGlobalHotkeyRows();
			}
			group.ParentChanged += (sender, e) => this.LayoutGlobalHotkeyRows();
			this.LayoutGlobalHotkeyRows();
			return group;
		}

		public void SetCycleGroups(IReadOnlyList<string> groupNames, int selectedIndex)
		{
			this._selectedCycleGroupIndex = selectedIndex;
			this.UpdateCycleGroupsDialog(groupNames, selectedIndex);

			if (this._cycleGroupsList == null)
			{
				return;
			}

			this._suppressCycleEvents = true;
			this._cycleGroupsList.BeginUpdate();
			this._cycleGroupsList.Items.Clear();
			foreach (string name in groupNames)
			{
				this._cycleGroupsList.Items.Add(name);
			}
			if ((selectedIndex >= 0) && (selectedIndex < this._cycleGroupsList.Items.Count))
			{
				this._cycleGroupsList.SelectedIndex = selectedIndex;
			}
			this._cycleGroupsList.EndUpdate();
			this._suppressCycleEvents = false;
		}

		public void SetCycleGroupDetail(Keys forward, Keys backward, IReadOnlyList<string> memberClients, bool keepPlace)
		{
			this.UpdateCycleGroupDetailDialog(forward, backward, keepPlace);

			if (this._cycleForwardControl == null)
			{
				return;
			}

			this._suppressCycleEvents = true;

			this._cycleForwardControl.SetHotkeySilently(forward);
			this._cycleBackwardControl.SetHotkeySilently(backward);
			this._cycleKeepPlaceCheckBox.Checked = keepPlace;
			bool groupSelected = this._cycleGroupsList.SelectedIndex >= 0;
			this._cycleKeepPlaceCheckBox.Enabled = groupSelected;
			this._cycleAddMemberButton.Enabled = groupSelected;
			this._cycleRemoveMemberButton.Enabled = groupSelected;
			this._cycleForwardKeysButton.Enabled = groupSelected;
			this._cycleBackwardKeysButton.Enabled = groupSelected;
			this.RefreshHotkeyListButtons();

			// The selected group's members in their cycle order, the selection kept on its member
			string selectedTitle = (this._cycleMembersList.SelectedItem != null) ? MainForm.ClientKeyOf(this._cycleMembersList.SelectedItem) : null;
			this._cycleMembersList.BeginUpdate();
			this._cycleMembersList.Items.Clear();
			foreach (string title in memberClients ?? new List<string>())
			{
				int index = this._cycleMembersList.Items.Add(new ClientListItem(title, this.LabelOf(title)));
				if (title == selectedTitle)
				{
					this._cycleMembersList.SelectedIndex = index;
				}
			}
			this._cycleMembersList.EndUpdate();

			this._suppressCycleEvents = false;
		}

		public void SetMinimizeAllHotkey(Keys hotkey)
		{
			this._minimizeAllControl?.SetHotkeySilently(hotkey);
		}
		public void SetRefreshAllHotkey(Keys hotkey)
		{
			this._refreshAllControl?.SetHotkeySilently(hotkey);
		}
		public void SetToggleHideAllPreviewsHotkey(Keys hotkey)
		{
			this._hideAllPreviewsControl?.SetHotkeySilently(hotkey);
		}
		public void SetToggleHotkeysHotkey(Keys hotkey)
		{
			this._toggleHotkeysControl?.SetHotkeySilently(hotkey);
		}
		public void SetHotkeysOffSettings(bool caretDisable, bool contextualDisable)
		{
			if (this._caretDisableCheckBox == null)
			{
				return;
			}

			this._suppressCycleEvents = true;
			this._caretDisableCheckBox.Checked = caretDisable;
			this._contextualDisableCheckBox.Checked = contextualDisable;
			this._suppressCycleEvents = false;
		}

		// (title, hotkey): the Characters page's Hotkey column (the tab's per-client rows before it); see MainForm.CharactersGrid.cs
		public Action<string, Keys> ClientHotkeyChanged { get; set; }

		public Action<int> CycleGroupSelected { get; set; }
		public Action<string> CycleGroupAddRequested { get; set; }
		public Action<int> CycleGroupRemoveRequested { get; set; }
		public Action<int, string> CycleGroupRenameRequested { get; set; }
		public Action<int, bool, Keys> CycleGroupHotkeyChanged { get; set; }
		public Action<int, string, bool> CycleGroupMembershipChanged { get; set; }
		public Action<int, List<string>> CycleGroupMembershipRenumberRequested { get; set; }
		public Action<int, bool> CycleGroupKeepPlaceChanged { get; set; }
		public Action<Keys> MinimizeAllHotkeyChanged { get; set; }
		public Action<Keys> RefreshAllHotkeyChanged { get; set; }
		public Action<Keys> HideAllPreviewsHotkeyChanged { get; set; }
		public Action<Keys> ToggleHotkeysHotkeyChanged { get; set; }
		public Action<bool, bool> HotkeysOffSettingsChanged { get; set; }
		public Action PushSelectedCycleGroupDetailRequested { get; set; }

	}
}
