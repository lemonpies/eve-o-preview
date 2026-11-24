using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The start screen's "Disable notifications about available updates." (the first wizard page; the box turned round), under the
	// privacy notice: the Preferences window's update check, ticked when it is off. Unticked on a fresh profile, as the check is on by
	// default. A tick is saved at once, as Hide advanced options is
	public sealed partial class WizardForm
	{
		public CheckBox DisableUpdateNotificationsCheckBox { get; private set; }

		// Raised with the setting's own value (AppSettings.CheckForUpdates): false when the box is ticked
		public Action<bool> CheckForUpdatesChosen { get; set; }

		private void BuildUpdateCheckRow(TableLayoutPanel screen, WizardState state)
		{
			this.DisableUpdateNotificationsCheckBox = this.NewCheckBox("DisableUpdateNotificationsCheckBox");
			this.DisableUpdateNotificationsCheckBox.Checked = !state.CheckForUpdates;
			this.DisableUpdateNotificationsCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.CheckForUpdatesChosen?.Invoke(!this.DisableUpdateNotificationsCheckBox.Checked);
				}
			};

			WizardForm.AddRow(screen, this.DisableUpdateNotificationsCheckBox);
		}

		private void RefreshUpdateCheckTexts()
		{
			this.DisableUpdateNotificationsCheckBox.Text = WizardForm.WizardText("CheckForUpdatesCheckBox", "Disable notifications about available updates.");
		}
	}
}
