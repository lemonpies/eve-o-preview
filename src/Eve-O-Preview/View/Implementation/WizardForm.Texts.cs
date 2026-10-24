using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The texts of the setup wizard, in the window's language (the keys are MainForm.Wizard.<name>; the English here is what
	// shows when EVE-O-Preview.locale has no text for a language)
	public sealed partial class WizardForm
	{
		// Every text, read again: at the start, and after the language was changed on screen 1
		public void RefreshTexts()
		{
			this.Text = WizardForm.WizardText("Title", "Setup wizard");

			this._welcomeLabel.Text = WizardForm.WizardText("Screen1.Intro",
				"A few questions to get EVE-O set up. Each answer is saved as you give it, you can change everything later in the settings, and you can leave at any time.");
			this._languageLabel.Text = WizardForm.WizardText("LanguageLabel", "Language:");
			this._themeLabel.Text = WizardForm.WizardText("ThemeLabel", "Theme:");
			this.FillThemeItems(this.ThemeCombo.SelectedIndex);

			this._switchingIntroLabel.Text = WizardForm.WizardText("Screen3.Intro", "How should EVE-O handle your clients when you switch between them?");
			this.SwitchMinimizeRadio.Text = WizardForm.WizardText("SwitchMinimize", "Minimize inactive clients and prepare the next one (recommended for many clients)");
			this.SwitchKeepOpenRadio.Text = WizardForm.WizardText("SwitchKeepOpen", "Keep clients open (a few clients, several monitors)");
			this.SwitchLaterRadio.Text = WizardForm.WizardText("SwitchLater", "Decide later");
			this.OnTopCheckBox.Text = WizardForm.WizardText("OnTopCheckBox", "Previews stay on top");
			this.GroupNoneLabel.Text = WizardForm.WizardText("GroupNone", "Bring in characters on the previous screen to cycle through them with two keys.");
			this._forwardLabel.Text = WizardForm.WizardText("ForwardLabel", "Forward key:");
			this._backLabel.Text = WizardForm.WizardText("BackLabel", "Back key:");
			this.KeysHintLabel.Text = WizardForm.WizardText("KeysHint", "Click a box and press a key. Mouse buttons (not left or right) and the wheel work as keys too.");
			this.ForwardKeyBox.RefreshText();
			this.BackKeyBox.RefreshText();

			this._previewsIntroLabel.Text = WizardForm.WizardText("Screen4.Intro", "How big should the previews be?");
			this.SizeSmallRadio.Text = WizardForm.WizardText("SizeSmall", "Small (192 \u00d7 108)");
			this.SizeMediumRadio.Text = WizardForm.WizardText("SizeMedium", "Medium (384 \u00d7 216)");
			this.SizeLargeRadio.Text = WizardForm.WizardText("SizeLarge", "Large (576 \u00d7 324)");
			this._opacityLabel.Text = WizardForm.WizardText("OpacityLabel", "Opacity:");
			this.SnapCheckBox.Text = WizardForm.WizardText("SnapCheckBox", "Snap previews to a grid");

			this._doneIntroLabel.Text = WizardForm.WizardText("Screen5.Intro", "This is set now:");
			this.ShowAdvancedCheckBox.Text = WizardForm.WizardText("ShowAdvancedCheckBox", "Hide advanced options");
			this.OpenCharactersButton.Text = WizardForm.WizardText("OpenCharactersButton", "Open the Characters page");

			this.BackButton.Text = WizardForm.WizardText("BackButton", "Back");
			this.NextButton.Text = WizardForm.WizardText("NextButton", "Next");
			this.SkipButton.Text = WizardForm.WizardText("SkipButton", "Skip setup");
			this.FinishButton.Text = WizardForm.WizardText("FinishButton", "Finish");

			// Screen 2's panel has its own texts
			this.ImportPanel.RefreshTexts();
			this.RefreshScreenTexts();
			if (this._screen == WizardForm.ScreenCount - 1)
			{
				this.ShowSummary();
			}
		}

		// The texts that follow the screen shown and what was brought in
		private void RefreshScreenTexts()
		{
			string[] titles =
			{
				WizardForm.WizardText("Screen1.Title", "Welcome"),
				WizardForm.WizardText("Screen2.Title", "Find the characters on this PC"),
				WizardForm.WizardText("Screen3.Title", "Switching"),
				WizardForm.WizardText("Screen4.Title", "Previews"),
				WizardForm.WizardText("Screen5.Title", "Done")
			};
			this._titleLabel.Text = titles[this._screen];
			this._stepLabel.Text = string.Format(WizardForm.WizardText("StepFormat", "Step {0} of {1}"), this._screen + 1, WizardForm.ScreenCount);

			int count = this._importTitles.Count;
			this.ImportedLabel.Text = string.Format(WizardForm.WizardText("ImportedLabel", "{0} characters brought in"), count);
			this.GroupCheckBox.Text = string.Format(WizardForm.WizardText("GroupCheckBox", "Cycle through the {0} characters brought in, with these keys:"), count);
		}
	}
}
