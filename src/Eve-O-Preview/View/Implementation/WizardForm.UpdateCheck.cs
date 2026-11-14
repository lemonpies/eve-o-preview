using System;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The Game log screen's "Check for a newer version when EVE-O starts", under the game log's settings (the Done screen has no room
	// left): the About page's setting, with what it sends. A tick is saved at once, as Hide advanced options is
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
			// The About page's tooltip of the same setting, with its default
			FormToolTips.For(this).SetToolTip(this.CheckForUpdatesCheckBox, LocalizationExtensions.GetString("MainForm.ContentTabControl.AboutTabPage.CheckForUpdatesCheckBox.ToolTip",
				"At each start EVE-O asks for one small file on GitHub (raw.githubusercontent.com) that holds the newest version number, and shows a notice when a newer version is out. Nothing about you, your PC or your characters is sent. Shown only in the first seconds after EVE-O starts; otherwise the next start tries again. Default: On"));
			this._checkForUpdatesHintLabel.Text = WizardForm.WizardText("CheckForUpdatesHint",
				"One request to raw.githubusercontent.com for a file that holds the newest version number. Nothing about you, your PC or your characters is sent. It can be turned off on the About page.");
		}
	}
}
