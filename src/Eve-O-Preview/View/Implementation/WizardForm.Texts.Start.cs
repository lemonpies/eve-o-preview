using System;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The setup wizard's texts of the first screen (language, theme, privacy statement and the ways to get started)
	public sealed partial class WizardForm
	{
		private void RefreshStartTexts()
		{
			this._welcomeLabel.Text = WizardForm.WizardText("Screen1.Intro",
				"A few questions to get EVE-O set up. Each answer is saved as you give it, you can change everything later in the settings, and you can leave at any time.");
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

			// What leaves the PC, in the four statements (Decision 26), one paragraph each
			this.PrivacyLabel.Text = string.Join(Environment.NewLine,
				WizardForm.WizardText("PrivacyNoLogin", "EVE-O Preview needs no login: no EVE account, no character sign-in, no API key."),
				WizardForm.WizardText("PrivacyNothingKept",
					"It has no telemetry and no analytics, it never sends anything about you or about how you use it, and it keeps nothing anywhere else: your settings stay in a file on this PC, and text it takes from the clipboard is read once and never written down."),
				WizardForm.WizardText("PrivacyWhatLeaves",
					"Anything that leaves your PC does so only for a feature you switch on: character ids and names to CCP's public ESI, and a version file fetched from GitHub while the update check above is on."),
				WizardForm.WizardText("PrivacyIntel",
					"When you press the intel button, what you copied goes to the site that answers it - a d-scan to dscan.info, Local's list to localthreat - and that answer's page opens in your browser. zKillboard and Dotlan pages are only opened in your browser, and are sent nothing."));

			this._waysHeadingLabel.Text = WizardForm.WizardText("WaysHeading", "Importing configs or characters");
			this._chooseWayLabel.Text = WizardForm.WizardText("ChooseWay", "How would you like to get started?");
			this.WayBringInRadio.Text = WizardForm.WizardText("WayBringIn", "Importing a configuration file");
			this._wayBringInHintLabel.Text = WizardForm.WizardText("WayBringInHint",
				"Supports importing config from any version of Eve-O, Eve-X, Eve-APM, Eve-Multipreview etc.");
			this.WayCharactersRadio.Text = WizardForm.WizardText("WayCharacters", "Import characters played on this PC before");
			this._wayCharactersHintLabel.Text = WizardForm.WizardText("WayCharactersHint",
				"Reads launcher logs and file names, performs public ESI lookup of found CharacterIDs and presents you a list of character names to import.");
			// The standalone screen gives this way its own words (RefreshStandaloneTexts): there it types the names now
			this.WayStepRadio.Text = WizardForm.WizardText("WaySetupLater", "Setup manually later, not recommended.");
			this._wayStepHintLabel.Text = WizardForm.WizardText("WaySetupLaterHint",
				"Either through launching all characters while Eve-O-Preview is running or manually entering them on Characters page.");
		}
	}
}
