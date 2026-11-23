using System;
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
			this.RefreshGameLogTexts();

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
			this.GameLogFolderTextBox.AccessibleName = WizardForm.NameFromLabel(this.GameLogCustomFolderRadio.Text);
			this.ManualNameTextBox.AccessibleName = WizardForm.NameFromLabel(this._manualTypeLabel.Text);
			this.OpacityTrackBar.AccessibleName = WizardForm.NameFromLabel(this._opacityLabel.Text);
			this.BringInList.AccessibleName = WizardForm.NameFromLabel(this._bringInFoundLabel.Text);
			this.LiveClientsList.AccessibleName = WizardForm.NameFromLabel(this._liveClientsLabel.Text);
			this.SummaryList.AccessibleName = WizardForm.NameFromLabel(this._doneIntroLabel.Text);
			this.GroupsList.AccessibleName = WizardForm.NameFromLabel(WizardForm.WizardText("ScreenGroups.Title", "Cycle groups"));
			this.LaunchGroupsList.AccessibleName = WizardForm.NameFromLabel(LocalizationExtensions.GetString(WizardForm.CharactersKeyPrefix + "LaunchGroupsTitle", "Add from launcher"));
			this.RefreshKeyBoxNames();
		}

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

		private void RefreshLoginAndSwitchingTexts()
		{
			this._loginIntroLabel.Text = WizardForm.WizardText("LoginIntro",
				"A login screen is an EVE client that has not logged in yet, or has logged off. These two settings let EVE-O give it its character's keys and place. Both are on to start with.");
			this.KeepCharacterCheckBox.Text = WizardForm.WizardText("KeepCheckBox", "Clients keep their character after logging off");
			this._keepHintLabel.Text = WizardForm.WizardText("KeepHint",
				"A client that logs off keeps its keys, groups and preview place until another character logs in on it or it closes. Turned off, it becomes a plain login screen at once.");
			this.TellLoginScreensCheckBox.Text = WizardForm.WizardText("TellCheckBox", "Tell login screens apart");
			this._tellHintLabel.Text = WizardForm.WizardText("TellHint",
				"For clients started by the EVE launcher. EVE-O reads the launcher's log file (read only) and each client's start time to see which account and character it was started for, so a login screen already has its character's keys and place. What it learns stays on this PC, except the character ids it sends to CCP's ESI if you turn on the name lookup. Start accounts at least 1 second apart. Needs the box above.");

			this._switchingIntroLabel.Text = WizardForm.WizardText("Screen3.Intro", "How should EVE-O handle your clients when you switch between them?");
			this.SwitchMinimizeRadio.Text = WizardForm.WizardText("SwitchMinimize", "Minimize inactive clients and prepare the next one (recommended for many clients)");
			this._switchMinimizeHintLabel.Text = WizardForm.WizardText("SwitchMinimizeHint",
				"Helps performance: minimized clients use less of your graphics card, and EVE-O gets the next client ready behind the one in front, so switching stays quick. But the previews of minimized clients are not live.");
			this.SwitchKeepOpenRadio.Text = WizardForm.WizardText("SwitchKeepOpen", "Keep clients open (a few clients, several monitors)");
			this._switchKeepOpenHintLabel.Text = WizardForm.WizardText("SwitchKeepOpenHint",
				"Every client stays open and keeps drawing, so every preview stays live. It uses more of your graphics card and processor.");
		}

		private void RefreshKeysAndPreviewsTexts()
		{
			this._keysIntroLabel.Text = WizardForm.WizardText("KeysIntro", "Two keys take you from client to client: one goes forward, one goes back.");
			this.RefreshCycleKeysRowTexts();
			this.KeysHintLabel.Text = WizardForm.WizardText("KeysHint", "Click a box and press a key. Mouse buttons (not left or right) and the wheel work as keys too.");
			this._keysNoteLabel.Text = WizardForm.WizardText("KeysNote",
				"With both boxes left empty, Next gives a group the wizard makes the first free pair from F13 to F24 (F13 forward and Ctrl+F13 back, unless something else holds them). Most keyboards have no such keys: put them on mouse buttons in your mouse's own software, or press keys of your own. A group with no characters in it takes you through all open clients, in the order EVE-O found them.");
			this.OutsideCheckBox.Text = WizardForm.WizardText("OutsideCheck", "Keys act only while EVE or EVE-O is in front");
			this._outsideHintLabel.Text = WizardForm.WizardText("OutsideCheckHint",
				"Ticked: the keys do nothing while another program (a browser or chat, say) is in front, so you can type there. The desktop and taskbar don't count as another program. Unticked: the keys always cycle your clients, whatever is in front.");

			this._previewsIntroLabel.Text = WizardForm.WizardText("Screen4.Intro", "How big should the previews be?");
			this.SizeEditor.Note = WizardForm.WizardText("SizeHint", "Each character can have its own size later.");
			this.SizeEditor.ApplyTexts();
			this._opacityLabel.Text = WizardForm.WizardText("OpacityLabel", "Opacity:");
			this._opacityHintLabel.Text = WizardForm.WizardText("OpacityHint", "Lower is more see-through: a preview hides less of what is behind it.");
			this.OnTopCheckBox.Text = WizardForm.WizardText("OnTopCheckBox", "Previews stay on top");
			this._onTopHintLabel.Text = WizardForm.WizardText("OnTopHint", "Previews stay above all other windows, EVE included. Without it, other windows can cover them.");
			this.SnapCheckBox.Text = WizardForm.WizardText("SnapCheckBox", "Snap previews to a grid");
			this._snapHintLabel.Text = WizardForm.WizardText("SnapHint", "When you drag a preview it snaps to the grid, so it lines up with the others.");
			this.HideActiveCheckBox.Text = WizardForm.WizardText("HideActiveCheckBox", "Hide the preview of the client in front");
			this._hideActiveHintLabel.Text = WizardForm.WizardText("HideActiveHint", "You see that client already, so its preview would only repeat it. The other previews stay.");
			this.HighlightActiveCheckBox.Text = WizardForm.WizardText("HighlightActiveCheckBox", "Highlight active client");
			this._highlightActiveHintLabel.Text = WizardForm.WizardText("HighlightActiveHint", "A border marks the preview of the client in front. Its color, line and thickness are on the Overlay page.");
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
					title = WizardForm.WizardText("ScreenBringIn.Title", "Bring in settings");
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
				case WizardScreenId.GameLog:
					title = WizardForm.WizardText("ScreenGameLog.Title", "Game log");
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
