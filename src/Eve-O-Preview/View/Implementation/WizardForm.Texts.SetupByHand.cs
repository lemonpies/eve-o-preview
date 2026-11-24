namespace EveOPreview.View
{
	// The setup wizard's texts of the Set up characters by hand screen
	public sealed partial class WizardForm
	{
		private void RefreshSetupByHandTexts()
		{
			if (this._setupByHandIntroLabel == null)
			{
				return;
			}

			this._setupByHandIntroLabel.Text = WizardForm.WizardText("SetupByHandIntro",
				"Start all your EVE clients now so EVE-O recognises them by their window title, or type character names or window titles below.");
			this._liveClientsLabel.Text = WizardForm.WizardText("SetupByHandLiveHeading", "Recognised EVE clients:");
			this._noClientsLabel.Text = WizardForm.WizardText("SetupByHandNoClients", "No EVE clients open yet. Start your clients or type names below.");
			this._manualTypeLabel.Text = WizardForm.WizardText("SetupByHandTypeHeading", "Type character name or window title (e.g. EVE - Character):");
			this.ManualAddButton.Text = WizardForm.WizardText("SetupByHandAddButton", "+ Add");
			this._manualHintLabel.Text = WizardForm.WizardText("SetupByHandHint", "Click + Add or press Enter to add the character to your profile.");
		}
	}
}
