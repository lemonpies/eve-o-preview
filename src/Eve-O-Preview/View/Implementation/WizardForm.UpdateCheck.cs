using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Done screen's "Check for a newer version when EVE-O starts": the About page's setting, with what it sends. A tick is saved
	// at once, as Hide advanced options is
	public sealed partial class WizardForm
	{
		private Label _checkForUpdatesHintLabel;

		public CheckBox CheckForUpdatesCheckBox { get; private set; }

		public Action<bool> CheckForUpdatesChosen { get; set; }

		private void BuildUpdateCheckRow(TableLayoutPanel screen, WizardState state)
		{
			this.CheckForUpdatesCheckBox = this.NewCheckBox("CheckForUpdatesCheckBox");
			this.CheckForUpdatesCheckBox.Checked = state.CheckForUpdates;
			this.CheckForUpdatesCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.CheckForUpdatesChosen?.Invoke(this.CheckForUpdatesCheckBox.Checked);
				}
			};
			this._checkForUpdatesHintLabel = this.NewHint("CheckForUpdatesHintLabel");

			WizardForm.AddRow(screen, this.CheckForUpdatesCheckBox);
			WizardForm.AddRow(screen, this._checkForUpdatesHintLabel);
		}

		private void RefreshUpdateCheckTexts()
		{
			this.CheckForUpdatesCheckBox.Text = WizardForm.WizardText("CheckForUpdatesCheckBox", "Check for a newer version when EVE-O starts");
			this._checkForUpdatesHintLabel.Text = WizardForm.WizardText("CheckForUpdatesHint",
				"One request to raw.githubusercontent.com for a file that holds the newest version number. Nothing about you, your PC or your characters is sent. It can be turned off on the About page.");
		}
	}
}
