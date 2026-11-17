using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Cycle keys screen (every way): the forward and the back key of each cycle group the profile has, one row per group (at most
	// WizardFlow.MaxGroups; a profile without a group has one row that makes "Group 1" when a key is pressed). A key pressed replaces the
	// group's first key, and an emptied box leaves that direction without a key; Next with both boxes of a group the wizard made empty gives
	// it the default pair. Which characters a group holds is the Cycle groups screen's
	public sealed partial class WizardForm
	{
		// A group's row: its name (shown when there is more than one group), and its two labelled boxes
		private sealed class CycleKeysRow
		{
			public Label NameLabel;
			// The group's name when more than one group is shown (it is in the boxes' accessible names), else empty
			public string GroupInNames = string.Empty;
			public Label ForwardLabel;
			public Label BackLabel;
			public HotkeyInputControl ForwardBox;
			public HotkeyInputControl BackBox;
			public FlowLayoutPanel Panel;
		}

		private readonly List<CycleKeysRow> _keyRows = new List<CycleKeysRow>();
		private Label _keysIntroLabel;
		private Label _keysNoteLabel;
		private Label _keysMoreLabel;
		private Label _outsideHintLabel;

		// The player ticked or unticked "Keys act only while EVE or EVE-O is in front" (the profile's ContextualDisable)
		public Action<bool> OutsideCheckChosen { get; set; }

		public CheckBox OutsideCheckBox { get; private set; }
		// The first row's boxes (the only row of a profile with one group)
		public HotkeyInputControl ForwardKeyBox => this._keyRows[0].ForwardBox;
		public HotkeyInputControl BackKeyBox => this._keyRows[0].BackBox;
		// Every row's boxes and name label, shown or not
		public IReadOnlyList<HotkeyInputControl> ForwardKeyBoxes => this._keyRows.Select(row => row.ForwardBox).ToList();
		public IReadOnlyList<HotkeyInputControl> BackKeyBoxes => this._keyRows.Select(row => row.BackBox).ToList();
		public IReadOnlyList<Label> KeyRowNameLabels => this._keyRows.Select(row => row.NameLabel).ToList();
		public Label KeysHintLabel { get; private set; }

		private void BuildCycleKeysScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.CycleKeys, "CycleKeysScreen");
			this._keysIntroLabel = this.NewWrappingLabel("KeysIntroLabel");
			this.KeysHintLabel = this.MarkMuted(this.NewWrappingLabel("KeysHintLabel"));
			this._keysNoteLabel = this.MarkMuted(this.NewWrappingLabel("KeysNoteLabel"));
			this._keysMoreLabel = this.NewWrappingLabel("KeysMoreLabel");
			this._keysMoreLabel.Visible = false;

			// whether the keys stand back while another program is in front; unticked by default
			this.OutsideCheckBox = this.NewCheckBox("OutsideCheckBox");
			this.OutsideCheckBox.Checked = state.OutsideCheck;
			this._outsideHintLabel = this.NewHint("OutsideHintLabel");
			this.OutsideCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.OutsideCheckChosen?.Invoke(this.OutsideCheckBox.Checked);
				}
			};

			WizardForm.AddRow(screen, this._keysIntroLabel);
			WizardForm.AddRow(screen, this.NewImportedNote("CycleKeysImportedNote"));
			for (int index = 0; index < WizardFlow.MaxGroups; index++)
			{
				CycleKeysRow row = this.NewCycleKeysRow(index, state);
				this._keyRows.Add(row);
				WizardForm.AddRow(screen, row.NameLabel);
				WizardForm.AddRow(screen, row.Panel);
			}

			WizardForm.AddRow(screen, this.KeysHintLabel);
			WizardForm.AddRow(screen, this._keysNoteLabel);
			WizardForm.AddRow(screen, this._keysMoreLabel);
			WizardForm.AddRow(screen, this.OutsideCheckBox);
			WizardForm.AddRow(screen, this._outsideHintLabel);
			WizardForm.AddRow(screen, WizardForm.NewFill("CycleKeysFill"), true);
		}

		// The first row keeps the names of the screen with one group (the boxes start with the keys the state has); the others are hidden
		// until the profile has that many groups
		private CycleKeysRow NewCycleKeysRow(int index, WizardState state)
		{
			string suffix = (index == 0) ? string.Empty : (index + 1).ToString();
			CycleKeysRow row = new CycleKeysRow();
			row.NameLabel = new Label { Name = "KeysGroupNameLabel" + suffix, AutoSize = true, Font = this._boldFont, Margin = new Padding(0, 6, 0, 2), Visible = false };
			row.ForwardLabel = new Label { Name = "ForwardLabel" + suffix, AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
			row.ForwardBox = this.NewKeyBox("ForwardKeyBox" + suffix, (index == 0) ? state.ForwardKey : Keys.None, index, true);
			row.BackLabel = new Label { Name = "BackLabel" + suffix, AutoSize = true, Margin = new Padding(16, 6, 8, 0) };
			row.BackBox = this.NewKeyBox("BackKeyBox" + suffix, (index == 0) ? state.BackwardKey : Keys.None, index, false);
			row.Panel = this.NewRow("KeysRow" + suffix);
			row.Panel.Controls.Add(row.ForwardLabel);
			row.Panel.Controls.Add(row.ForwardBox);
			row.Panel.Controls.Add(row.BackLabel);
			row.Panel.Controls.Add(row.BackBox);
			row.Panel.Visible = index == 0;
			return row;
		}

		private HotkeyInputControl NewKeyBox(string name, Keys key, int rowIndex, bool isForward)
		{
			HotkeyInputControl box = new HotkeyInputControl { Name = name, Width = this.LogicalToDeviceUnits(190), Margin = new Padding(0, 2, 0, 0) };
			box.SetHotkeySilently(key);
			box.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.CycleKeyChosen?.Invoke(rowIndex, isForward, box.Hotkey);
				}
			};
			return box;
		}

		// The rows as the presenter set them, one per group (None: an empty box). The first row is shown for a profile without a group too
		public void ShowCycleKeys(IReadOnlyList<WizardGroupKeys> keys)
		{
			if (keys == null)
			{
				return;
			}

			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				int groups = keys.Count;
				for (int index = 0; index < this._keyRows.Count; index++)
				{
					CycleKeysRow row = this._keyRows[index];
					bool has = index < groups;
					row.Panel.Visible = has || (index == 0);
					row.NameLabel.Visible = has && (groups > 1);
					row.NameLabel.Text = has ? keys[index].Name : string.Empty;
					row.GroupInNames = (has && (groups > 1)) ? keys[index].Name : string.Empty;
					row.ForwardBox.SetHotkeySilently(has ? keys[index].Forward : Keys.None);
					row.BackBox.SetHotkeySilently(has ? keys[index].Backward : Keys.None);
				}

				this._keysMoreLabel.Visible = groups > this._keyRows.Count;
			}
			finally
			{
				this._suppress = previous;
			}

			this.RefreshKeyBoxNames();
			this.ApplyWidths();
		}

		// Each box is named by its label, with its group's name when more than one group is shown: the boxes of two groups would read alike
		private void RefreshKeyBoxNames()
		{
			foreach (CycleKeysRow row in this._keyRows)
			{
				string group = (row.GroupInNames.Length > 0) ? " (" + row.GroupInNames + ")" : string.Empty;
				row.ForwardBox.AccessibleName = WizardForm.NameFromLabel(row.ForwardLabel.Text) + group;
				row.BackBox.AccessibleName = WizardForm.NameFromLabel(row.BackLabel.Text) + group;
			}
		}

		// The Cycle keys screen is shown: its rows are the profile's groups as they are now (the Cycle groups screen may have changed them)
		private void PrimeCycleKeys()
		{
			this.ShowCycleKeys(this.CycleKeysRequested?.Invoke());
		}

		private bool IsKeyBoxFocused()
		{
			if (this.CurrentScreen != WizardScreenId.CycleKeys)
			{
				return false;
			}

			return this._keyRows.Any(row => row.ForwardBox.Focused || row.BackBox.Focused || (this.ActiveControl == row.ForwardBox) || (this.ActiveControl == row.BackBox))
				|| (this.ActiveControl is HotkeyInputControl);
		}

		private void RefreshCycleKeysRowTexts()
		{
			foreach (CycleKeysRow row in this._keyRows)
			{
				row.ForwardLabel.Text = WizardForm.WizardText("ForwardLabel", "Forward key:");
				row.BackLabel.Text = WizardForm.WizardText("BackLabel", "Back key:");
				row.ForwardBox.RefreshText();
				row.BackBox.RefreshText();
			}

			this._keysMoreLabel.Text = WizardForm.WizardText("KeysMoreGroups", "The other groups keep their keys. Change them on the Characters page.");
		}
	}
}
