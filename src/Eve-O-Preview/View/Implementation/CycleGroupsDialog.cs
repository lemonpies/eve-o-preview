using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Cycle groups…" dialog of the Characters page (G6 Step 3; design note): manages cycle groups (Add, Remove,
	// Rename), their forward and backward hotkeys (with Keys… editor), and Keep place. Reuses the presenter's validation
	// and actions so that it stays in sync with the Hotkeys page.
	internal sealed class CycleGroupsDialog : SettingsPopup
	{
		private readonly MainForm _owner;
		private readonly ToolTip _toolTip = new ToolTip { AutoPopDelay = FormToolTips.PopDelay };
		private int _filling;

		private CardControl _groupsCard;
		private FlowLayoutPanel _groupsContent;
		private FlowLayoutPanel _leftColumn;
		private FlowLayoutPanel _rightColumn;
		private FlowLayoutPanel _groupButtonsFlow;
		private FlowLayoutPanel _forwardRow;
		private FlowLayoutPanel _backRow;
		private Label _forwardLabel;
		private Label _backLabel;

		public ListBox GroupsList { get; private set; }
		public int SelectedGroupIndex => this.GroupsList?.SelectedIndex ?? -1;
		public Button AddButton { get; private set; }
		public Button RemoveButton { get; private set; }
		public Button RenameButton { get; private set; }
		public Button AddFromLauncherButton { get; private set; }
		public HotkeyInputControl ForwardKeyBox { get; private set; }
		public Button ForwardKeysButton { get; private set; }
		public HotkeyInputControl BackKeyBox { get; private set; }
		public Button BackKeysButton { get; private set; }
		public CheckBox KeepPlaceCheckBox { get; private set; }
		public Button CloseButton { get; private set; }

		public CardControl GroupsCard => this._groupsCard;

		public CycleGroupsDialog(MainForm owner)
		{
			this._owner = owner;
			this._filling = 1;
			this.Name = "CycleGroupsDialog";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this.U(12));

			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "CycleGroupsRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			root.Controls.Add(this.BuildGroupsCard());
			root.Controls.Add(this.BuildCloseRow());
			this.Controls.Add(root);

			this.ApplyTexts();
			this._owner.StyleSettingsPopup(this);
			this.SizeCard();
			this.ResumeLayout(true);
			this.PerformLayout();
			this._filling = 0;
			this.UpdateControlsEnabled();
		}

		private Control BuildGroupsCard()
		{
			this._groupsCard = new CardControl
			{
				Name = "CycleGroupsGroupBox",
				Margin = new Padding(0, 0, 0, this.U(8))
			};

			this._groupsContent = new FlowLayoutPanel
			{
				Name = "CycleGroupsContent",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(this.U(4)),
				Margin = Padding.Empty
			};

			// Left column: group list and Add/Remove/Rename buttons
			this._leftColumn = new FlowLayoutPanel
			{
				Name = "LeftColumn",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, this.U(16), 0)
			};

			this.GroupsList = new ListBox
			{
				Name = "CycleGroupsList",
				Size = new Size(this.U(150), this.U(110)),
				IntegralHeight = false,
				Margin = new Padding(0, 0, 0, this.U(6))
			};
			this.GroupsList.SelectedIndexChanged += (sender, e) =>
			{
				this.UpdateControlsEnabled();
				if (this._filling == 0 && this.GroupsList.SelectedIndex >= 0)
				{
					this._owner.CycleGroupSelected?.Invoke(this.GroupsList.SelectedIndex);
				}
			};

			this._groupButtonsFlow = new FlowLayoutPanel
			{
				Name = "CycleGroupButtonsFlow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};

			this.AddButton = this.NewPopupButton("CycleGroupAddButton", "Add", 50);
			this.AddButton.Click += (sender, e) => this._owner.RunAfterClick(() =>
			{
				int loads = this._owner.CharactersProfileLoads;
				string name = this._owner.ShowTextInputDialog(
					this._owner.TabText("CharactersTabPage", "AddCycleGroupPrompt", "Cycle group name:"),
					this._owner.TabText("CharactersTabPage", "AddCycleGroupTitle", "Add Cycle Group"),
					"");
				if (!string.IsNullOrWhiteSpace(name) && (loads == this._owner.CharactersProfileLoads))
				{
					this._owner.CycleGroupAddRequested?.Invoke(name);
				}
			});

			this.RemoveButton = this.NewPopupButton("CycleGroupRemoveButton", "Remove", 50);
			this.RemoveButton.Click += (sender, e) => this._owner.RunAfterClick(() =>
			{
				int index = this.GroupsList.SelectedIndex;
				if (index >= 0)
				{
					// A profile loaded while the box is up has other groups at that index: the answer is dropped, as Rename's
					int loads = this._owner.CharactersProfileLoads;
					string groupName = this.GroupsList.Items[index]?.ToString() ?? string.Empty;
					string prompt = LocalizationExtensions.Format(
						this._owner.TabText("CharactersTabPage", "RemoveCycleGroupPrompt", "Remove cycle group \"{0}\"?"),
						"Remove cycle group \"{0}\"?",
						groupName);
					string title = this._owner.TabText("CharactersTabPage", "RemoveCycleGroupTitle", "Remove Cycle Group");
					if (this._owner.ShowConfirmDialog(prompt, title) && (loads == this._owner.CharactersProfileLoads))
					{
						this._owner.CycleGroupRemoveRequested?.Invoke(index);
					}
				}
			});

			this.RenameButton = this.NewPopupButton("CycleGroupRenameButton", "Rename", 50);
			this.RenameButton.Click += (sender, e) => this._owner.RunAfterClick(() =>
			{
				int index = this.GroupsList.SelectedIndex;
				if (index >= 0)
				{
					int loads = this._owner.CharactersProfileLoads;
					string currentName = this.GroupsList.Items[index]?.ToString() ?? string.Empty;
					string name = this._owner.ShowTextInputDialog(
						this._owner.TabText("CharactersTabPage", "RenameCycleGroupPrompt", "New name:"),
						this._owner.TabText("CharactersTabPage", "RenameCycleGroupTitle", "Rename Cycle Group"),
						currentName);
					if (!string.IsNullOrWhiteSpace(name) && (loads == this._owner.CharactersProfileLoads))
					{
						this._owner.CycleGroupRenameRequested?.Invoke(index, name);
					}
				}
			});

			this._groupButtonsFlow.Controls.Add(this.AddButton);
			this._groupButtonsFlow.Controls.Add(this.RemoveButton);
			this._groupButtonsFlow.Controls.Add(this.RenameButton);

			// the launcher's launch groups as cycle groups, for a player who skipped the setup wizard (the presenter reads them and asks
			// which to add)
			this.AddFromLauncherButton = this.NewPopupButton("CycleGroupAddFromLauncherButton", "Add from launcher…", 50);
			this.AddFromLauncherButton.Margin = new Padding(0, this.U(4), 0, 0);
			this.AddFromLauncherButton.Click += (sender, e) => this._owner.RunAfterClick(() => this._owner.LaunchGroupsAddRequested?.Invoke());

			this._leftColumn.Controls.Add(this.GroupsList);
			this._leftColumn.Controls.Add(this._groupButtonsFlow);
			this._leftColumn.Controls.Add(this.AddFromLauncherButton);

			// Right column: hotkeys and keep place
			this._rightColumn = new FlowLayoutPanel
			{
				Name = "RightColumn",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};

			this._forwardLabel = new Label
			{
				Name = "CycleGroupForwardLabel",
				AutoSize = true,
				Margin = new Padding(0, 0, 0, this.U(2))
			};

			this._forwardRow = new FlowLayoutPanel
			{
				Name = "ForwardRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(6))
			};

			this.ForwardKeyBox = new HotkeyInputControl
			{
				Name = "CycleForwardControl",
				Width = this.U(HotkeyInputControl.DialogBoxWidth),
				Height = this.U(23),
				Margin = new Padding(0, 0, this.U(4), 0)
			};
			this.ForwardKeyBox.HotkeyChanged += (sender, e) =>
			{
				if (this._filling == 0 && this.GroupsList.SelectedIndex >= 0)
				{
					this._owner.CycleGroupHotkeyChanged?.Invoke(this.GroupsList.SelectedIndex, true, this.ForwardKeyBox.Hotkey);
				}
			};

			this.ForwardKeysButton = this.NewPopupButton("CycleForwardKeysButton", "Keys…", 64);
			this.ForwardKeysButton.Click += (sender, e) =>
			{
				if (this.GroupsList.SelectedIndex >= 0)
				{
					this._owner.HotkeyListEditRequested?.Invoke(ViewHotkeyList.CycleForward, this.GroupsList.SelectedIndex);
				}
			};

			this._forwardRow.Controls.Add(this.ForwardKeyBox);
			this._forwardRow.Controls.Add(this.ForwardKeysButton);

			this._backLabel = new Label
			{
				Name = "CycleGroupBackLabel",
				AutoSize = true,
				Margin = new Padding(0, 0, 0, this.U(2))
			};

			this._backRow = new FlowLayoutPanel
			{
				Name = "BackRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(8))
			};

			this.BackKeyBox = new HotkeyInputControl
			{
				Name = "CycleBackwardControl",
				Width = this.U(HotkeyInputControl.DialogBoxWidth),
				Height = this.U(23),
				Margin = new Padding(0, 0, this.U(4), 0)
			};
			this.BackKeyBox.HotkeyChanged += (sender, e) =>
			{
				if (this._filling == 0 && this.GroupsList.SelectedIndex >= 0)
				{
					this._owner.CycleGroupHotkeyChanged?.Invoke(this.GroupsList.SelectedIndex, false, this.BackKeyBox.Hotkey);
				}
			};

			this.BackKeysButton = this.NewPopupButton("CycleBackwardKeysButton", "Keys…", 64);
			this.BackKeysButton.Click += (sender, e) =>
			{
				if (this.GroupsList.SelectedIndex >= 0)
				{
					this._owner.HotkeyListEditRequested?.Invoke(ViewHotkeyList.CycleBackward, this.GroupsList.SelectedIndex);
				}
			};

			this._backRow.Controls.Add(this.BackKeyBox);
			this._backRow.Controls.Add(this.BackKeysButton);

			this.KeepPlaceCheckBox = new CheckBox
			{
				Name = "CycleGroupKeepPlaceCheckBox",
				AutoSize = true,
				Margin = new Padding(0, this.U(4), 0, 0)
			};
			this.KeepPlaceCheckBox.CheckedChanged += (sender, e) =>
			{
				if (this._filling == 0 && this.GroupsList.SelectedIndex >= 0)
				{
					this._owner.CycleGroupKeepPlaceChanged?.Invoke(this.GroupsList.SelectedIndex, this.KeepPlaceCheckBox.Checked);
				}
			};

			this._rightColumn.Controls.Add(this._forwardLabel);
			this._rightColumn.Controls.Add(this._forwardRow);
			this._rightColumn.Controls.Add(this._backLabel);
			this._rightColumn.Controls.Add(this._backRow);
			this._rightColumn.Controls.Add(this.KeepPlaceCheckBox);

			this._groupsContent.Controls.Add(this._leftColumn);
			this._groupsContent.Controls.Add(this._rightColumn);

			this._groupsCard.Controls.Add(this._groupsContent);
			return this._groupsCard;
		}

		private Control BuildCloseRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "CycleGroupsButtons",
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Anchor = AnchorStyles.Right,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};

			this.CloseButton = new Button
			{
				Name = "CycleGroupsCloseButton",
				DialogResult = DialogResult.Cancel,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(84), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Margin = Padding.Empty
			};
			row.Controls.Add(this.CloseButton);
			this.CancelButton = this.CloseButton;
			return row;
		}

		private Button NewPopupButton(string name, string defaultText, int minWidth)
		{
			return new Button
			{
				Name = name,
				Text = defaultText,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.U(26),
				MinimumSize = new Size(this.U(minWidth), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Margin = new Padding(0, 0, this.U(4), 0)
			};
		}

		private void SizeCard()
		{
			SettingsPopup.SizeCardAround(this._groupsCard, this._groupsContent);
		}

		private void ApplyTexts()
		{
			this.Text = this._owner.CharactersText("CycleGroupsTitle", "Cycle Groups");
			this._groupsCard.Text = this._owner.CharactersText("CycleGroupsCard", "Cycle groups");
			this.AddButton.Text = this._owner.TabText("CharactersTabPage", "CycleGroupAddButton", "Add");
			this.RemoveButton.Text = this._owner.TabText("CharactersTabPage", "CycleGroupRemoveButton", "Remove");
			this.RenameButton.Text = this._owner.TabText("CharactersTabPage", "CycleGroupRenameButton", "Rename");
			this.AddFromLauncherButton.Text = this._owner.TabText("CharactersTabPage", "CycleGroupAddFromLauncherButton", "Add from launcher…");
			this._forwardLabel.Text = this._owner.TabText("CharactersTabPage", "CycleGroupForwardLabel", "Forward:");
			this._backLabel.Text = this._owner.TabText("CharactersTabPage", "CycleGroupBackLabel", "Back:");
			string keysText = this._owner.TabText("CharactersTabPage", "KeysButton", "Keys…");
			this.ForwardKeysButton.Text = keysText;
			this.BackKeysButton.Text = keysText;
			this.KeepPlaceCheckBox.Text = this._owner.TabText("CharactersTabPage", "CycleGroupKeepPlaceCheckBox", "Resume where this group left off");
			this._toolTip.SetToolTip(this.KeepPlaceCheckBox, this._owner.TabText("CharactersTabPage", "CycleGroupKeepPlaceCheckBox.ToolTip", MainForm.CycleKeepPlaceToolTipText));
			this.CloseButton.Text = LocalizationExtensions.GetString("MainForm.DialogCloseButton", "Close");
			this.ForwardKeyBox.FitToEmptyText(this.U(HotkeyInputControl.DialogBoxWidth));
			this.BackKeyBox.FitToEmptyText(this.U(HotkeyInputControl.DialogBoxWidth));

			int maxBtnWidth = Math.Max(this.U(50), Math.Max(
				TextRenderer.MeasureText(this.AddButton.Text, this.AddButton.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.U(12),
				Math.Max(
					TextRenderer.MeasureText(this.RemoveButton.Text, this.RemoveButton.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.U(12),
					TextRenderer.MeasureText(this.RenameButton.Text, this.RenameButton.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.U(12))));
			this.AddButton.AutoSize = false;
			this.RemoveButton.AutoSize = false;
			this.RenameButton.AutoSize = false;
			this.AddButton.Size = new Size(maxBtnWidth, this.U(26));
			this.RemoveButton.Size = new Size(maxBtnWidth, this.U(26));
			this.RenameButton.Size = new Size(maxBtnWidth, this.U(26));
			this.AddButton.MinimumSize = new Size(maxBtnWidth, this.U(26));
			this.RemoveButton.MinimumSize = new Size(maxBtnWidth, this.U(26));
			this.RenameButton.MinimumSize = new Size(maxBtnWidth, this.U(26));
			this.AddButton.MaximumSize = new Size(maxBtnWidth, this.U(26));
			this.RemoveButton.MaximumSize = new Size(maxBtnWidth, this.U(26));
			this.RenameButton.MaximumSize = new Size(maxBtnWidth, this.U(26));
		}

		public void SetGroups(IReadOnlyList<string> groups, int selectedIndex)
		{
			int previousFilling = this._filling;
			this._filling = 1;
			try
			{
				this.GroupsList.BeginUpdate();
				this.GroupsList.Items.Clear();
				if (groups != null)
				{
					foreach (string name in groups)
					{
						this.GroupsList.Items.Add(name);
					}
				}

				if (this.GroupsList.Items.Count > 0)
				{
					int target = Math.Max(0, Math.Min(selectedIndex, this.GroupsList.Items.Count - 1));
					this.GroupsList.SelectedIndex = target;
				}
				else
				{
					this.GroupsList.SelectedIndex = -1;
				}

				this.GroupsList.EndUpdate();
				this.UpdateControlsEnabled();
			}
			finally
			{
				this._filling = previousFilling;
			}
		}

		public void SetGroupDetail(Keys forward, Keys backward, bool keepPlace)
		{
			int previousFilling = this._filling;
			this._filling = 1;
			try
			{
				this.ForwardKeyBox.SetHotkeySilently(forward);
				this.BackKeyBox.SetHotkeySilently(backward);
				this.KeepPlaceCheckBox.Checked = keepPlace;
				this.UpdateControlsEnabled();
			}
			finally
			{
				this._filling = previousFilling;
			}
		}

		public void SelectGroup(int index)
		{
			if (index >= 0 && index < this.GroupsList.Items.Count)
			{
				this.GroupsList.SelectedIndex = index;
			}
		}

		private void UpdateControlsEnabled()
		{
			bool hasGroup = this.GroupsList.SelectedIndex >= 0;
			this.RemoveButton.Enabled = hasGroup;
			this.RenameButton.Enabled = hasGroup;
			this.ForwardKeyBox.Enabled = hasGroup;
			this.ForwardKeysButton.Enabled = hasGroup;
			this.BackKeyBox.Enabled = hasGroup;
			this.BackKeysButton.Enabled = hasGroup;
			this.KeepPlaceCheckBox.Enabled = hasGroup;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._toolTip.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
