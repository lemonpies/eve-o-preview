using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The setup wizard's texts of the offer to use, keep or delete the settings found on this PC (the Found screen)
	public sealed partial class WizardForm
	{
		private void RefreshFoundTexts()
		{
			const string intro = "Settings saved by EVE-O {1} were found on this PC:\n{0}";
			this._foundIntroLabel.Text = LocalizationExtensions.Format(WizardForm.WizardText("FoundIntro", intro), intro, this._foundPath ?? string.Empty, this._foundVersion ?? string.Empty);
			this.FoundUseButton.Text = WizardForm.WizardText("FoundUse", "Use these settings");
			this._foundUseHintLabel.Text = WizardForm.WizardText("FoundUseHint",
				"Brings in that folder's profiles, profile keys and client record as they are, and makes its newest profile the active one. Nothing there is changed.");
			this.FoundKeepButton.Text = WizardForm.WizardText("FoundKeep", "Keep them, set up anew");
			this._foundKeepHintLabel.Text = WizardForm.WizardText("FoundKeepHint",
				"All of that folder's profiles stay available in the profile list (the active profile does not change); the setup wizard continues.");
			this.FoundDeleteButton.Text = WizardForm.WizardText("FoundDelete", "Delete them");
			this._foundDeleteHintLabel.Text = WizardForm.WizardText("FoundDeleteHint",
				"Sends the found profile file(s) to the Recycle Bin, then the setup wizard continues.");
		}
	}
}
