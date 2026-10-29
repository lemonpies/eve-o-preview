using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Cycle keys screen (every way): the forward and the back key of the first cycle group, as it has them. A key pressed replaces the
	// group's first key, and an emptied box leaves that direction without a key; Next with both boxes empty gives a group the wizard made
	// the default pair. With characters brought in the group can be limited to them
	public sealed partial class WizardForm
	{
		private Label _keysIntroLabel;
		private Label _forwardLabel;
		private Label _backLabel;
		private Label _keysNoteLabel;
		private Label _groupHintLabel;
		private Label _outsideHintLabel;

		// The player ticked or unticked "Keys act only while EVE or EVE-O is in front" (the profile's ContextualDisable)
		public Action<bool> OutsideCheckChosen { get; set; }

		public CheckBox GroupCheckBox { get; private set; }
		public CheckBox OutsideCheckBox { get; private set; }
		public HotkeyInputControl ForwardKeyBox { get; private set; }
		public HotkeyInputControl BackKeyBox { get; private set; }
		public Label KeysHintLabel { get; private set; }

		private void BuildCycleKeysScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.CycleKeys, "CycleKeysScreen");
			this._keysIntroLabel = this.NewWrappingLabel("KeysIntroLabel");

			this._forwardLabel = new Label { Name = "ForwardLabel", AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
			this.ForwardKeyBox = this.NewKeyBox("ForwardKeyBox", state.ForwardKey, true);
			this._backLabel = new Label { Name = "BackLabel", AutoSize = true, Margin = new Padding(16, 6, 8, 0) };
			this.BackKeyBox = this.NewKeyBox("BackKeyBox", state.BackwardKey, false);
			FlowLayoutPanel keysRow = this.NewRow("KeysRow");
			keysRow.Controls.Add(this._forwardLabel);
			keysRow.Controls.Add(this.ForwardKeyBox);
			keysRow.Controls.Add(this._backLabel);
			keysRow.Controls.Add(this.BackKeyBox);
			this.KeysHintLabel = this.NewWrappingLabel("KeysHintLabel");
			this.KeysHintLabel.ForeColor = SystemColors.GrayText;
			this._keysNoteLabel = this.NewWrappingLabel("KeysNoteLabel");
			this._keysNoteLabel.ForeColor = SystemColors.GrayText;

			// The group's members: only once characters were brought in
			this.GroupCheckBox = this.NewCheckBox("GroupCheckBox");
			this.GroupCheckBox.Visible = false;
			this._groupHintLabel = this.NewHint("GroupHintLabel");
			this._groupHintLabel.Visible = false;
			this.GroupCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.CycleGroupChosen?.Invoke(this.GroupCheckBox.Checked);
				}
			};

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
			WizardForm.AddRow(screen, keysRow);
			WizardForm.AddRow(screen, this.KeysHintLabel);
			WizardForm.AddRow(screen, this._keysNoteLabel);
			WizardForm.AddRow(screen, this.GroupCheckBox);
			WizardForm.AddRow(screen, this._groupHintLabel);
			WizardForm.AddRow(screen, this.OutsideCheckBox);
			WizardForm.AddRow(screen, this._outsideHintLabel);
			WizardForm.AddRow(screen, WizardForm.NewFill("CycleKeysFill"), true);
		}

		private HotkeyInputControl NewKeyBox(string name, Keys key, bool isForward)
		{
			HotkeyInputControl box = new HotkeyInputControl { Name = name, Width = this.LogicalToDeviceUnits(190), Margin = new Padding(0, 2, 0, 0) };
			box.SetHotkeySilently(key);
			box.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.CycleKeyChosen?.Invoke(isForward, box.Hotkey);
				}
			};
			return box;
		}

		// The group's boxes as the presenter set them: ticked or not, and the keys shown (None: empty)
		public void ShowCycleGroup(bool on, Keys forward, Keys backward)
		{
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				this.GroupCheckBox.Checked = on;
				this.ForwardKeyBox.SetHotkeySilently(forward);
				this.BackKeyBox.SetHotkeySilently(backward);
			}
			finally
			{
				this._suppress = previous;
			}
		}
	}
}
