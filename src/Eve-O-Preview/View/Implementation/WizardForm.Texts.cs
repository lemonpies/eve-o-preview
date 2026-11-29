using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The texts of the setup wizard, in the window's language (the keys are MainForm.Wizard.<name>; the English here is what
	// shows when EVE-O-Preview.locale has no text for a language). Every choice has a hint that says what it does
	public sealed partial class WizardForm
	{
		// Every text, read again: at the start, and after the language was changed on the first screen
		public void RefreshTexts()
		{
			this.Text = WizardForm.WizardText("Title", "Setup wizard");
			this.RefreshFoundTexts();
			this.RefreshStartTexts();
			this.RefreshImportedNoteTexts();
			this.RefreshLoginAndSwitchingTexts();
			this.RefreshPreviewsTexts();
			this.RefreshCycleGroupsTexts();
			this.RefreshOverlayPageTexts();

			this._doneIntroLabel.Text = WizardForm.WizardText("Screen5.Intro", "This is set now:");
			this.MouseNoteLabel.Text = WizardForm.WizardText("MouseNote",
				"On a preview, a click brings that client to the front, Shift + click leaves it out of cycling (or takes it back in) and a right-button drag moves the preview. The Previews page lists every mouse action under Mouse on previews.");
			this.ShowAdvancedCheckBox.Text = WizardForm.WizardText("ShowAdvancedCheckBox", "Hide advanced options");
			FormToolTips.For(this).SetToolTip(this.ShowAdvancedCheckBox, WizardForm.WizardText("ShowAdvancedCheckBox.ToolTip", "Hide advanced settings across all pages"));
			// The tray line follows the profile brought in (ShowImportedProfile sets the state's setting, then calls this)
			this.StartNoteLabel.Text = this._state.MinimizeToTray
				? WizardForm.WizardText("StartNote", "Start your EVE clients in window mode, not fullscreen, and keep EVE-O running.")
				: WizardForm.WizardText("StartNoteNoTray", "Start your EVE clients in window mode, not fullscreen, and keep EVE-O running. Closing this window ends EVE-O.");
			this.PortableCheckBox.Text = WizardForm.WizardText("PortableCheckBox", "Keep my settings next to EVE-O (portable)");
			this._portableHintLabel.Text = this._portableIsOn
				? WizardForm.WizardText("PortableHintOn", "EVE-O keeps your settings in a Profiles folder next to EVE-O.exe, so the whole folder can be moved or copied.")
				: WizardForm.WizardText("PortableHint", "Your settings are in %APPDATA%\\EVE-O Preview, so they survive when the EVE-O folder is replaced or deleted. Ticked, EVE-O copies them into a Profiles folder next to EVE-O.exe when this wizard closes and uses that from then on, so the whole folder can be moved or copied. The folder must be writable.");
			this.RefreshUpdateCheckTexts();

			this.BackButton.Text = WizardForm.WizardText("BackButton", "Back");
			this.NextButton.Text = WizardForm.WizardText("NextButton", "Next");
			this.SkipButton.Text = WizardForm.WizardText("SkipButton", "Skip setup");
			this.FinishButton.Text = WizardForm.WizardText("FinishButton", "Finish");
			this.RefreshAccessibleNames();
			this.RefreshScreenTexts();
			if (this.CurrentScreen == WizardScreenId.Done)
			{
				this.ShowSummary();
			}
		}

		// What a screen reader says for a control: the text of the label beside it, without its colon
		internal static string NameFromLabel(string labelText)
		{
			return (labelText ?? string.Empty).TrimEnd(':', ' ', '：');
		}

		// The names of the boxes and lists that sit beside a label (the two combos get theirs with their labels). A list with no label of its
		// own beside it takes its screen's or section's title
		private void RefreshAccessibleNames()
		{
			this.OpacityTrackBar.AccessibleName = WizardForm.NameFromLabel(this._opacityLabel.Text);
			this.SummaryList.AccessibleName = WizardForm.NameFromLabel(this._doneIntroLabel.Text);
			this.DotlanSystemKeyBox.AccessibleName = WizardForm.NameFromLabel(this._dotlanSystemKeyLabel.Text);
			this.DotlanClipboardKeyBox.AccessibleName = WizardForm.NameFromLabel(this._dotlanClipboardKeyLabel.Text);
			this.DotlanPageCombo.AccessibleName = WizardForm.NameFromLabel(this._dotlanPageLabel.Text);
			this.LaunchGroupsList.AccessibleName = WizardForm.NameFromLabel(WizardForm.WizardText("FoundGroupsTitle", "Groups found"));
		}

		// The texts that follow the screen shown and what was brought in
		private void RefreshScreenTexts()
		{
			string title;
			switch (this.CurrentScreen)
			{
				case WizardScreenId.Found:
					title = WizardForm.WizardText("ScreenFound.Title", "Found your settings");
					break;
				case WizardScreenId.LoginScreens:
					title = WizardForm.WizardText("ScreenLogin.Title", "Login screens");
					break;
				case WizardScreenId.Switching:
					title = WizardForm.WizardText("Screen3.Title", "Switching");
					break;
				case WizardScreenId.CharactersPage:
					// The settings window's own name for the page the screen shows
					title = LocalizationExtensions.GetString("MainForm.ContentTabControl.CharactersTabPage", "Characters");
					break;
				case WizardScreenId.Previews:
					title = WizardForm.WizardText("Screen4.Title", "Previews");
					break;
				case WizardScreenId.OverlayPage:
					title = WizardForm.WizardText("ScreenOverlay.Title", "Overlay");
					break;
				case WizardScreenId.Done:
					title = WizardForm.WizardText("Screen5.Title", "Done");
					break;
				default:
					title = WizardForm.WizardText("Screen1.Title", "Welcome");
					break;
			}

			this._titleLabel.Text = title;
			// The steps are the wizard's screens (WizardFlow), the first page included; the found config offer is not one of them
			bool counted = this.CurrentScreen != WizardScreenId.Found;
			this._stepLabel.Text = counted
				? LocalizationExtensions.Format(WizardForm.WizardText("StepFormat", "Step {0} of {1}"), "Step {0} of {1}", this._screen + 1, this._flow.Count)
				: string.Empty;

			int count = this._importedCounted;
			this.ImportedLabel.Text = LocalizationExtensions.Format(WizardForm.WizardText("ImportedLabel", "{0} characters brought in"), "{0} characters brought in", count);
		}
	}
}
