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
			this.RefreshBringInTexts();
			this.RefreshLoginAndSwitchingTexts();
			this.RefreshKeysAndPreviewsTexts();
			this.RefreshCycleGroupsTexts();
			this.RefreshSetupByHandTexts();

			this._doneIntroLabel.Text = WizardForm.WizardText("Screen5.Intro", "This is set now:");
			this.MouseNoteLabel.Text = WizardForm.WizardText("MouseNote",
				"On a preview, a click brings that client to the front, Shift + click leaves it out of cycling (or takes it back in) and a right-button drag moves the preview. The Previews page lists every mouse action under Mouse on previews.");
			this.ShowAdvancedCheckBox.Text = WizardForm.WizardText("ShowAdvancedCheckBox", "Hide advanced options");
			FormToolTips.For(this).SetToolTip(this.ShowAdvancedCheckBox, WizardForm.WizardText("ShowAdvancedCheckBox.ToolTip", "Hide advanced settings across all pages"));
			this.RefreshWhereNextTexts();
			this.PortableCheckBox.Text = WizardForm.WizardText("PortableCheckBox", "Keep my settings next to EVE-O (portable)");
			this._portableHintLabel.Text = this._portableIsOn
				? WizardForm.WizardText("PortableHintOn", "EVE-O keeps your settings in a Profiles folder next to EVE-O.exe, so the whole folder can be moved or copied.")
				: WizardForm.WizardText("PortableHint", "Your settings are in %APPDATA%\\EVE-O Preview, so they survive when the EVE-O folder is replaced or deleted. Ticked, EVE-O copies them into a Profiles folder next to EVE-O.exe when this wizard closes and uses that from then on, so the whole folder can be moved or copied. The folder must be writable.");
			this.RefreshUpdateCheckTexts();

			this.BackButton.Text = WizardForm.WizardText("BackButton", "Back");
			this.NextButton.Text = WizardForm.WizardText("NextButton", "Next");
			this.SkipButton.Text = WizardForm.WizardText("SkipButton", "Skip setup");
			this.FinishButton.Text = WizardForm.WizardText("FinishButton", "Finish");
			if (this._standalone)
			{
				this.RefreshStandaloneTexts();
			}

			// The Characters screen's panel has its own texts
			this.ImportPanel.RefreshTexts();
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

		// The names of the boxes and lists that sit beside a label (the two combos get theirs with their labels, the key boxes of the Cycle
		// keys screen with their rows). A list with no label of its own beside it takes its screen's or section's title
		private void RefreshAccessibleNames()
		{
			this.ManualNameTextBox.AccessibleName = WizardForm.NameFromLabel(this._manualTypeLabel.Text);
			this.OpacityTrackBar.AccessibleName = WizardForm.NameFromLabel(this._opacityLabel.Text);
			this.BringInList.AccessibleName = WizardForm.NameFromLabel(this._bringInFoundLabel.Text);
			this.LiveClientsList.AccessibleName = WizardForm.NameFromLabel(this._liveClientsLabel.Text);
			this.SummaryList.AccessibleName = WizardForm.NameFromLabel(this._doneIntroLabel.Text);
			this.DotlanSystemKeyBox.AccessibleName = WizardForm.NameFromLabel(this._dotlanSystemKeyLabel.Text);
			this.DotlanClipboardKeyBox.AccessibleName = WizardForm.NameFromLabel(this._dotlanClipboardKeyLabel.Text);
			this.DotlanPageCombo.AccessibleName = WizardForm.NameFromLabel(this._dotlanPageLabel.Text);
			this.GroupsList.AccessibleName = WizardForm.NameFromLabel(WizardForm.WizardText("ScreenGroups.Title", "Cycle groups"));
			this.LaunchGroupsList.AccessibleName = WizardForm.NameFromLabel(LocalizationExtensions.GetString(WizardForm.CharactersKeyPrefix + "LaunchGroupsTitle", "Add from launcher"));
			this.RefreshKeyBoxNames();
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
				case WizardScreenId.BringIn:
					title = WizardForm.WizardText("ScreenBringIn.Title", "Import configuration");
					break;
				case WizardScreenId.Characters:
					title = WizardForm.WizardText("Screen2.Title", "Find the characters on this PC");
					break;
				case WizardScreenId.SetupByHand:
					title = WizardForm.WizardText("ScreenSetupByHand.Title", "Set up characters by hand");
					break;
				case WizardScreenId.LoginScreens:
					title = WizardForm.WizardText("ScreenLogin.Title", "Login screens");
					break;
				case WizardScreenId.Switching:
					title = WizardForm.WizardText("Screen3.Title", "Switching");
					break;
				case WizardScreenId.CycleKeys:
					title = WizardForm.WizardText("ScreenKeys.Title", "Cycle keys");
					break;
				case WizardScreenId.CycleGroups:
					title = WizardForm.WizardText("ScreenGroups.Title", "Cycle groups");
					break;
				case WizardScreenId.Previews:
					title = WizardForm.WizardText("Screen4.Title", "Previews");
					break;
				case WizardScreenId.Done:
					title = WizardForm.WizardText("Screen5.Title", "Done");
					break;
				default:
					title = this._standalone ? WizardForm.WizardText("StandaloneTitle", "Bring characters in") : WizardForm.WizardText("Screen1.Title", "Welcome");
					break;
			}

			this._titleLabel.Text = title;
			// The steps are the way's screens, so there is no count before a way is ticked (nor on the found config offer)
			bool counted = (this.Way != WizardWay.None) && (this.CurrentScreen != WizardScreenId.Found);
			this._stepLabel.Text = counted
				? LocalizationExtensions.Format(WizardForm.WizardText("StepFormat", "Step {0} of {1}"), "Step {0} of {1}", this._screen + 1, this._flow.Count)
				: string.Empty;

			int count = this._importedCounted;
			this.ImportedLabel.Text = LocalizationExtensions.Format(WizardForm.WizardText("ImportedLabel", "{0} characters brought in"), "{0} characters brought in", count);
		}
	}
}
