using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The setup wizard's texts of the first screen (language, theme, the privacy notice, the game log box and the ways to get started)
	public sealed partial class WizardForm
	{
		private void RefreshStartTexts()
		{
			this._welcomeLabel.Text = WizardForm.WizardText("Screen1.Intro", "This wizard will help you get setup faster and take you through some new opt-in features.");
			this._languageLabel.Text = WizardForm.WizardText("LanguageLabel", "Language:");
			this.LanguageCombo.AccessibleName = WizardForm.NameFromLabel(this._languageLabel.Text);
			this._themeLabel.Text = WizardForm.WizardText("ThemeLabel", "Theme:");
			this.ThemeCombo.AccessibleName = WizardForm.NameFromLabel(this._themeLabel.Text);
			this.FillThemeItems(this.ThemeCombo.SelectedIndex);
			if (this._olderConfigs.Count > 0)
			{
				const string older = "Older settings were found on this PC, for example: {0}. They are never taken over by themselves, unless they sit in the folder of settings you used or kept. Choose \"Importing a configuration file\" to bring one in.";
				this.OlderConfigsLabel.Text = LocalizationExtensions.Format(WizardForm.WizardText("OlderFound", older), older, this._olderConfigs[0], this._olderConfigs.Count);
			}

			// The privacy notice, one paragraph under its heading, and the second of the two boxes under it
			this.PrivacyNoticeHeadingLabel.Text = WizardForm.WizardText("PrivacyNoticeHeading", "Privacy notice:");
			this.PrivacyNoticeLabel.Text = WizardForm.WizardText("PrivacyNotice",
				"Eve-O-Preview will never gather any of your data, has zero telemetry and it will never ask you to login anywhere, not now and not in the future. Any game log related scans are strictly used for the features the users choses to enable and use.");
			this.DisableGameLogFeaturesCheckBox.Text = WizardForm.WizardText("DisableGameLogFeaturesCheckBox",
				"Disable all game log related features (Import Characters, Status Events and Status Effects, Open Dotlan for current system and Login Screen Support)");

			this._waysHeadingLabel.Text = WizardForm.WizardText("WaysHeading", "Importing configs or characters");
			this._chooseWayLabel.Text = WizardForm.WizardText("ChooseWay", "How would you like to get started?");
			this.WayBringInRadio.Text = WizardForm.WizardText("WayBringIn", "Importing a configuration file");
			this._wayBringInHintLabel.Text = WizardForm.WizardText("WayBringInHint",
				"Importing from any versions config of Eve-O, Eve-X, Eve-APM, Eve-Multipreview etc.");
			this.WayCharactersRadio.Text = WizardForm.WizardText("WayCharacters", "Import characters played on this PC before");
			this._wayCharactersHintLabel.Text = WizardForm.WizardText("WayCharactersHint",
				"Scans launcher logs and file names, looks up CharacterIDs associated character names for you to select and import.");
			// The standalone screen gives this way its own words (RefreshStandaloneTexts): there it types the names now
			this.WayStepRadio.Text = WizardForm.WizardText("WaySetupLater", "Setup manually later.. (not recommended)");
			this._wayStepHintLabel.Text = WizardForm.WizardText("WaySetupLaterHint",
				"Either through launching all characters while Eve-O-Preview is running or manually entering them on Characters page.");
		}
	}
}
