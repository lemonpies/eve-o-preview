using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard (settings GUI plan 3.10, step 13b; the ways: wizard redesign step 2). It writes no way of its own: every screen
	// writes through what the pages write through (the Setup page's controls and SaveApplicationSettings, the app settings, the cycle
	// group methods of the Hotkeys page with their key checks, the import's own presenter methods). It opens on the first run only,
	// from OnViewShown, and on the Setup page's "Setup wizard..." button (OpenSetupWizard), and sets the app-wide SetupWizardShown
	// flag when it closes, any way (Finish, Skip, the close box). The import panel of the Characters screen is the one of step 12c.
	// The ways' screens are the form's (WizardFlow); the Login screens, Cycle keys, Previews and Done screens' writes are in
	// MainFormPresenter.Wizard.Ways.cs. A config of 9.x.x.x or newer found at the first start is offered on the wizard's first screen
	public partial class MainFormPresenter
	{
		private bool _wizardOpen;
		// The theme was changed while the wizard was open: the window is recreated once it has closed (a modal dialog
		// can't have its owner's window handle recreated under it)
		private bool _wizardThemeChanged;
		private bool _wizardOpenCharacters;
		// The way ticked on the first screen
		private WizardWay _wizardWay;
		// The config found at the first start that this wizard offers (null: none), and whether the player used it
		private FoundConfig _wizardFound;
		private bool _wizardFoundUsed;
		private bool _wizardFoundChoiceMade;
		// The Done screen's "keep my settings next to EVE-O" is ticked: done when the wizard closes
		private bool _wizardPortableWanted;
		// The characters the import brought in (ticked and named), in the import's order: screen 3's cycle group
		private List<string> _wizardImportTitles = new List<string>();
		// The group the wizard writes to, and the titles it put in it (a second click on the box takes only those out again)
		private int _wizardGroupIndex = -1;
		private List<string> _wizardGroupAdded = new List<string>();
		// the wizard made that group in this run (only such a group gets the default pair, on Next or as the wizard closes), the pair
		// it got (null: none), and whether the player has been told (the Done screen, or the message as the wizard closes)
		private bool _wizardGroupMade;
		private (Keys Forward, Keys Backward)? _wizardDefaultKeys;
		private bool _wizardDefaultKeysTold;

		// Test seam: whether the settings window is on screen as far as the wizard is concerned. null: it is
		// (IsSettingsWindowShowing). A test never shows a window, so Visible is never true in one
		internal Func<bool> WizardWindowShowing { get; set; }

		private void InitWizard()
		{
			this.View.SetupWizardRequested = this.UserEdit(this.OpenSetupWizard);
			this.View.BringCharactersInRequested = this.UserEdit(this.OpenBringCharactersIn);
			this.View.WizardWayChosen = this.UserEdit<WizardWay>(way => this._wizardWay = way);
			this.View.WizardBringInRequested = this.UserEdit<string>(this.WizardBringIn);
			this.View.WizardBringInFolderRequested = this.UserEdit(this.WizardBringInFolder);
			this.View.WizardImportFilesRequested = this.WizardImportFiles;
			this.View.WizardFoundUseRequested = this.WizardUseFound;
			this.View.WizardFoundKeepRequested = this.WizardKeepFound;
			this.View.WizardFoundDeleteRequested = this.WizardDeleteFound;
			this.View.WizardLoginChosen = this.UserEdit<bool, bool>(this.WizardChooseLogin);
			this.View.WizardHideActiveChosen = this.UserEdit<bool>(this.WizardChooseHideActive);
			this.View.WizardHighlightActiveChosen = this.UserEdit<bool>(this.WizardChooseHighlightActive);
			this.View.WizardPortableChosen = this.UserEdit<bool>(wanted => this._wizardPortableWanted = wanted);
			this.View.WizardLanguageChosen = this.UserEdit<string>(this.WizardChooseLanguage);
			this.View.WizardThemeChosen = this.UserEdit<AppTheme>(this.WizardChooseTheme);
			this.View.WizardSwitchingChosen = this.UserEdit<WizardSwitchingChoice>(this.WizardChooseSwitching);
			this.View.WizardPreviewsOnTopChosen = this.UserEdit<bool>(this.WizardChoosePreviewsOnTop);
			this.View.WizardCycleGroupChosen = this.UserEdit<bool>(this.WizardChooseCycleGroup);
			this.View.WizardCycleKeyChosen = this.UserEdit<bool, Keys>(this.WizardChooseCycleKey);
			this.View.WizardCycleKeysNext = this.UserEdit<bool>(this.WizardCycleKeysNext);
			this.View.WizardCycleKeysNoticeRequested = this.WizardCycleKeysNotice;
			this.View.WizardPreviewSizeChosen = this.UserEdit<WizardPreviewSize>(this.WizardChoosePreviewSize);
			this.View.WizardOpacityChosen = this.UserEdit<int>(this.WizardChooseOpacity);
			this.View.WizardSnapChosen = this.UserEdit<bool>(this.WizardChooseSnap);
			this.View.WizardShowAdvancedChosen = this.UserEdit<bool>(this.WizardChooseShowAdvanced);
			this.View.WizardOpenCharactersRequested = this.UserEdit(() => this._wizardOpenCharacters = true);
			this.View.WizardSummaryRequested = this.WizardSummary;
			this.View.WizardManualCharacterAdded = this.UserEdit<string>(this.WizardAddManualCharacter);
			this.View.WizardClientWindowsRequested = this.WizardGetOpenEveClients;
		}

		// The first run only: the storage created the active profile from the defaults (an upgrade has profiles, and the
		// absence of the app settings file says nothing, upgraders lack it too), the wizard has not run, and the window is on
		// screen and not minimized to the tray. Called from OnViewShown, so the service is running and the window is up
		private void OpenSetupWizardOnFirstRun()
		{
			bool showing = this.WizardWindowShowing?.Invoke() ?? this.IsSettingsWindowShowing;
			if (this._wizardOpen || !showing || !this._configurationStorage.ProfileCreatedFromDefaultsAtStart || this._configurationStorage.AppSettings.SetupWizardShown)
			{
				return;
			}

			FirstStartDecision decision = this._configurationStorage.FirstStart;
			this.OpenSetupWizardOn((decision.Action == FirstStartAction.OfferFoundConfig) ? decision.Found : null);
		}

		// Opens the wizard. The Setup page's button calls this once it is enabled; a second call is refused until the wizard has closed
		public void OpenSetupWizard()
		{
			this.OpenSetupWizardOn(null);
		}

		// found: a config of 9.x.x.x or newer found at the first start; the wizard opens on its offer ("use these settings, or run the wizard")
		private void OpenSetupWizardOn(FoundConfig found)
		{
			if (this._wizardOpen)
			{
				return;
			}

			this.BeginWizardSession(found);
			WizardState state = this.WizardStateOf();
			this.ShowWizardSession(state, this.OnSetupWizardClosed);
		}

		// What a wizard form (the wizard, or the standalone "Bring characters in" screen) starts from: it is open, and nothing is chosen or
		// brought in yet
		private void BeginWizardSession(FoundConfig found)
		{
			this._wizardOpen = true;
			this._wizardThemeChanged = false;
			this._wizardOpenCharacters = false;
			this._wizardWay = WizardWay.None;
			this._wizardFound = found;
			this._wizardFoundUsed = false;
			this._wizardFoundChoiceMade = false;
			this._wizardPortableWanted = false;
			this._wizardImportedProfile = null;
			this._wizardImportTitles = new List<string>(this.OpenClientTitles());
			this._wizardGroupIndex = -1;
			this._wizardGroupAdded = new List<string>();
			this._wizardGroupMade = false;
			this._wizardDefaultKeys = null;
			this._wizardDefaultKeysTold = false;
		}

		// Shows the wizard form for the state; onClosed runs once, when it has closed, however it ended
		private void ShowWizardSession(WizardState state, Action<WizardState> onClosed)
		{
			bool closed = false;
			try
			{
				// On a shown window the view opens the wizard on the next message-loop turn, so ShowSetupWizard returns before the
				// wizard has opened: all that follows its closing runs in this continuation, once, when it has closed
				this.View.ShowSetupWizard(state, () =>
				{
					if (!closed)
					{
						closed = true;
						onClosed(state);
					}
				});
			}
			catch
			{
				// The view failed before it could open the wizard (nothing will call the continuation): the wizard may be opened again
				if (!closed)
				{
					this._wizardOpen = false;
				}

				throw;
			}
		}

		// Runs once when the wizard has closed, any way (the view calls it when the wizard is disposed)
		private void OnSetupWizardClosed(WizardState state)
		{
			this._wizardOpen = false;
			bool finished = WizardForm.ConsumeFinished(state) || this._wizardOpenCharacters;
			if (finished)
			{
				this.ForgetExamplesOnWizardFinish();
			}

			// A choice on the Found screen is final; closing without a choice leaves the offer for the next start
			if (this._wizardFound == null || this._wizardFoundChoiceMade)
			{
				this._configurationStorage.AppSettings.SetupWizardShown = true;
				this.SaveAppSettingsOrWarn();
			}
			else
			{
				this._configurationStorage.CleanUpUntouchedFirstStartDefault();
			}

			this.WizardApplyPortable();
			if (this._wizardFoundUsed)
			{
				this.ApplyProfileSwitchToUi();
			}

			if (this._wizardThemeChanged)
			{
				this.View.RecreateWindow();
			}

			bool skipped = WizardForm.ConsumeSkipped(state);
			if (finished)
			{
				this.View.ShowCharactersPage();
			}
			else if (skipped)
			{
				this.View.ShowPage("ProfileGeneralTabPage");
			}

			this.GiveWizardDefaultKeysOnClose();
		}

		// Plan 10.10 MUST-2: finishing the wizard forgets every example row (the same path as ForgetExampleCharacters,
		// without its confirmation dialog). Open example clients are refused by ForgetExamples, as in the button's path
		private void ForgetExamplesOnWizardFinish()
		{
			if (!(this._configuration is ThumbnailConfiguration profile))
			{
				return;
			}

			List<string> open = this.OpenClientTitles();
			List<string> titles = profile.GetClientSettingTitles().Concat(this.AddedCharacterTitles())
				.Where(title => KnownCharacters.IsExample(title) && !open.Contains(title, StringComparer.Ordinal))
				.Distinct(StringComparer.Ordinal).ToList();
			if (titles.Count == 0)
			{
				return;
			}

			profile.ForgetExamples(open);
			this.FinishForget(titles);
		}

		private WizardState WizardStateOf()
		{
			AppSettings app = this._configurationStorage.AppSettings;
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			CycleGroupConfiguration first = (groups.Count > 0) ? groups[0] : null;
			int percent = (int)Math.Round(this._configuration.ThumbnailOpacity * ThumbnailLimits.OpacityMax);
			return new WizardState
			{
				Language = !string.IsNullOrEmpty(this._configuration.Language) ? this._configuration.Language : "en-US",
				Theme = app.Theme,
				Import = this.CharacterImportStateOf(),
				PreviewsOnTop = this._configuration.ShowThumbnailsAlwaysOnTop,
				HideActiveClientPreview = this._configuration.HideActiveClientThumbnail,
				HighlightActiveClient = this._configuration.EnableActiveClientHighlight,
				KeepCharacterAfterLogOff = this._configuration.KeepCharacterAfterLogOff,
				TellLoginScreensApart = app.TellLoginScreensApart,
				Storage = this._configurationStorage.StorageSource,
				FoundPath = this._wizardFound?.Path,
				FoundAppVersion = this._wizardFound?.AppVersion,
				OlderConfigs = this._configurationStorage.FirstStart.OlderConfigs,
				Switching = this.WizardSwitchingOf(),
				PreviewSize = WizardPreviewSizes.Of(this._configuration.ThumbnailSize),
				OpacityPercent = Math.Min(Math.Max(percent, ThumbnailLimits.OpacityMin), ThumbnailLimits.OpacityMax),
				SnapToGrid = this._configuration.ThumbnailSnapToGrid,
				ShowAdvancedOptions = app.ShowAdvancedOptions,
				ForwardKey = (first != null) ? this.FirstHotkey(first.ForwardHotkeys) : Keys.None,
				BackwardKey = (first != null) ? this.FirstHotkey(first.BackwardHotkeys) : Keys.None
			};
		}

		// The first screen, the language: through the window's Language setting (View.Language), as a pick in the Preferences and look
		// window goes. It saves the profile (SaveApplicationSettings) and applies the language to the window (the window's texts follow
		// at once)
		private void WizardChooseLanguage(string language)
		{
			if (!string.IsNullOrEmpty(language))
			{
				this.View.Language = language;
			}
		}

		// The first screen, the theme: the app setting the Preferences and look window's Theme writes (ChangeTheme), without the
		// window being recreated yet: that waits for the wizard to close
		private void WizardChooseTheme(AppTheme theme)
		{
			this._configurationStorage.AppSettings.Theme = theme;
			this._configurationStorage.SaveAppSettings();
			this.View.Theme = theme;
			Program.ApplyColorMode(theme);
			this._wizardThemeChanged = true;
		}

		// The Switching screen: the Setup page's check boxes are set (a push, so they save nothing themselves) and the page's own save runs
		private void WizardChooseSwitching(WizardSwitchingChoice choice)
		{
			if (choice == WizardSwitchingChoice.Mixed)
			{
				// Never picked by the player: the screen ticks neither radio for a mix
				return;
			}

			bool minimize = choice == WizardSwitchingChoice.MinimizeAndPrepare;
			using (this.PushingToView())
			{
				this.View.MinimizeInactiveClients = minimize;
				this.View.UnminimizeNextInCycle = minimize;
			}

			this.SaveApplicationSettings();
		}

		// What the two settings are now: both on is Minimize, both off is Keep open, a mix is no choice of the screen's
		private WizardSwitchingChoice WizardSwitchingOf()
		{
			bool minimize = this._configuration.MinimizeInactiveClients;
			bool prepare = this._configuration.UnminimizeNextInCycle;
			return (minimize && prepare) ? WizardSwitchingChoice.MinimizeAndPrepare : (!minimize && !prepare) ? WizardSwitchingChoice.KeepOpen : WizardSwitchingChoice.Mixed;
		}

		private void WizardChoosePreviewsOnTop(bool onTop)
		{
			using (this.PushingToView())
			{
				this.View.ShowThumbnailsAlwaysOnTop = onTop;
			}

			this.SaveApplicationSettings();
		}

		// The group of the Cycle keys screen: the first one of the profile (made when the profile has none, without keys: Next with both
		// boxes empty gives it the default pair, WizardCycleKeysNext). The characters brought in are
		// added to it in the import's order by the Hotkeys page's own method (one save), after the example members the defaults put
		// in it, which name no real client, are taken out through the tick's method
		private void WizardChooseCycleGroup(bool on)
		{
			int index = this.WizardGroupIndex(createIfMissing: on);
			if (index < 0)
			{
				return;
			}

			CycleGroupConfiguration group = this.CycleGroups[index];
			if (group.ClientsOrder == null)
			{
				group.ClientsOrder = new Dictionary<string, int>();
			}

			if (on)
			{
				foreach (string example in group.ClientsOrder.Keys.Where(KnownCharacters.IsExample).ToList())
				{
					this.SaveCycleGroupMembership(index, example, false);
				}

				this._wizardGroupAdded = this._wizardImportTitles.Where(title => !group.ClientsOrder.ContainsKey(title)).ToList();
				this.AddCycleGroupMembers(index, this._wizardGroupAdded);
			}
			else
			{
				foreach (string title in this._wizardGroupAdded)
				{
					this.SaveCycleGroupMembership(index, title, false);
				}

				this._wizardGroupAdded = new List<string>();
			}

			this.PushWizardCycleGroup(on);
		}

		// A key of the group's boxes: the Hotkeys page's save, with its refusal (a key something else holds is refused by name
		// in a message, and nothing is written). The boxes show the keys as they are set afterwards
		private void WizardChooseCycleKey(bool isForward, Keys key)
		{
			int index = this.WizardGroupIndex(createIfMissing: (key != Keys.None));
			if (index < 0)
			{
				return;
			}

			CycleGroupConfiguration group = this.CycleGroups[index];
			List<string> before = isForward ? group.ForwardHotkeys : group.BackwardHotkeys;
			List<string> shipped = MainFormPresenter.ShippedCycleList(isForward);
			Keys shippedFirst = this._configuration.StringToKey(shipped[0]);

			// the second key of an old profile's first group (Control+F14), which the screen never shows, goes when the box is emptied (that
			// direction has no key left: no key EVE-O used to come with comes back) or gets a key of the player's own (the one key that
			// cycles). Other keys the player added (a mouse button set with Keys...) stay: the save below sets or clears only the first key,
			// as every other box does
			bool shippedSecondKey = (before != null) && (before.Count == shipped.Count)
				&& before.Skip(1).SequenceEqual(shipped.Skip(1), StringComparer.OrdinalIgnoreCase);
			List<string> preset = before;
			if (shippedSecondKey && (key == Keys.None))
			{
				preset = new List<string>();
			}
			else if (shippedSecondKey && (key != shippedFirst))
			{
				preset = new List<string> { before[0] };
			}

			if (!ReferenceEquals(preset, before))
			{
				this.SetWizardCycleList(group, isForward, preset);
			}

			this.SaveCycleGroupHotkey(index, isForward, key);

			// Refused (a key something else holds): the save changed nothing, so the list is still the one set above, and goes back
			if (!ReferenceEquals(preset, before) && ReferenceEquals(isForward ? group.ForwardHotkeys : group.BackwardHotkeys, preset))
			{
				this.SetWizardCycleList(group, isForward, before);
			}

			this.PushWizardCycleGroup(true);
		}

		private void SetWizardCycleList(CycleGroupConfiguration group, bool isForward, List<string> list)
		{
			if (isForward)
			{
				group.ForwardHotkeys = list;
			}
			else
			{
				group.BackwardHotkeys = list;
			}
		}

		private int WizardGroupIndex(bool createIfMissing = false)
		{
			if ((this._wizardGroupIndex >= 0) && (this._wizardGroupIndex < this.CycleGroups.Count))
			{
				return this._wizardGroupIndex;
			}

			if (this.CycleGroups.Count == 0)
			{
				if (!createIfMissing)
				{
					return -1;
				}

				// made without keys; Next with both boxes empty gives it the default pair (WizardCycleKeysNext), and so does leaving the
				// wizard while it has none (GiveWizardDefaultKeysOnClose)
				this.AddCycleGroup("Group 1");
				this._wizardGroupMade = this.CycleGroups.Count > 0;
				this._configuration.CycleGroupSetupOffered = true;
				this._configurationStorage.Save();
			}

			this._wizardGroupIndex = (this.CycleGroups.Count > 0) ? 0 : -1;
			return this._wizardGroupIndex;
		}

		private void PushWizardCycleGroup(bool on)
		{
			CycleGroupConfiguration group = ((this._wizardGroupIndex >= 0) && (this._wizardGroupIndex < this.CycleGroups.Count)) ? this.CycleGroups[this._wizardGroupIndex] : null;
			using (this.PushingToView())
			{
				this.View.SetWizardCycleGroup(on, (group != null) ? this.FirstHotkey(group.ForwardHotkeys) : Keys.None, (group != null) ? this.FirstHotkey(group.BackwardHotkeys) : Keys.None);
			}
		}

		// The import panel's Bring in or Continue, while the wizard is open (FinishCharacterImport): the wizard learns which
		// characters came in, and the main window is left where it is (the import dialog's page change would be behind the wizard)
		private void WizardImported(List<string> titles)
		{
			this._wizardImportTitles = titles ?? new List<string>();
			this.View.SetWizardImported(this._wizardImportTitles);
			// The standalone screen has nothing after the import's Bring in
			this.CompleteBringCharactersIn(this._wizardImportTitles);
		}

		// The Previews screen. A size goes through the same steps as one typed on the Previews page (the configuration, the page's push when
		// it exists, the page's save, and the previews told of the new size)
		private async void WizardChoosePreviewSize(WizardPreviewSize choice)
		{
			Size? size = WizardPreviewSizes.SizeOf(choice);
			if (!size.HasValue || (this._configuration.ThumbnailSize == size.Value))
			{
				return;
			}

			Size min = this._configuration.ThumbnailMinimumSize;
			Size max = this._configuration.ThumbnailMaximumSize;
			Size clamped = new Size(Math.Min(Math.Max(size.Value.Width, min.Width), max.Width), Math.Min(Math.Max(size.Value.Height, min.Height), max.Height));
			this._configuration.ThumbnailSize = clamped;
			this._lastConfiguredThumbnailSize = clamped;
			this.WizardSavePreviews();
			await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
		}

		private void WizardChooseOpacity(int percent)
		{
			int clamped = Math.Min(Math.Max(percent, ThumbnailLimits.OpacityMin), ThumbnailLimits.OpacityMax);
			this._configuration.ThumbnailOpacity = clamped / (double)ThumbnailLimits.OpacityMax;
			this.WizardSavePreviews();
		}

		private void WizardChooseSnap(bool snap)
		{
			this._configuration.ThumbnailSnapToGrid = snap;
			this.WizardSavePreviews();
		}

		// The Previews page's own save reads the page's controls when the page exists, so they are made to show the
		// configuration first (under a push); a page not built yet has nothing to read and is pushed when it is first shown
		private void WizardSavePreviews()
		{
			if (this.View.IsPageBuilt("ThumbnailTabPage"))
			{
				using (this.PushingToView())
				{
					this.PushPreviewsToView();
				}
			}

			this.SaveApplicationSettings();
		}

		// The Done screen's Show advanced options: the Setup page's box and its own handler
		private void WizardChooseShowAdvanced(bool show)
		{
			using (this.PushingToView())
			{
				this.View.ShowAdvancedOptions = show;
			}

			this.ShowAdvancedOptionsChanged_Handler(show);
		}

		// The Done screen's list: what is set now, read back from the settings, so it says what a restart would find
		private IReadOnlyList<string> WizardSummary()
		{
			List<string> lines = new List<string>();
			string language = !string.IsNullOrEmpty(this._configuration.Language) ? this._configuration.Language : "en-US";
			lines.Add(MainFormPresenter.WizardText("SummaryLanguage", "Language: {0}", LanguageNames.Of(language)));
			lines.Add(MainFormPresenter.WizardText("SummaryTheme", "Theme: {0}", this.WizardThemeName(this._configurationStorage.AppSettings.Theme)));
			if (this._wizardImportedProfile != null)
			{
				lines.Add(MainFormPresenter.WizardText("SummaryBroughtIn", "Settings brought in: profile \"{0}\" (active)", this._wizardImportedProfile));
			}

			if (this._wizardImportTitles.Count > 0)
			{
				lines.Add(MainFormPresenter.WizardText("SummaryCharacters", "Characters brought in: {0}", this._wizardImportTitles.Count));
			}

			// Minimize and prepare are two settings; a profile with only one of them (an imported one) is left as it is
			string switching = (this._configuration.MinimizeInactiveClients != this._configuration.UnminimizeNextInCycle)
				? MainFormPresenter.WizardText("SummaryMixed", "left as it is: minimize and prepare differ")
				: this._configuration.MinimizeInactiveClients
					? MainFormPresenter.WizardText("SummaryMinimize", "minimize inactive clients")
					: MainFormPresenter.WizardText("SummaryKeepOpen", "keep clients open");
			lines.Add(MainFormPresenter.WizardText("SummarySwitching", "Switching: {0}", switching));

			bool groupLine = (this._wizardGroupIndex >= 0) && (this._wizardGroupIndex < this.CycleGroups.Count) && (this._wizardGroupAdded.Count > 0);
			if (groupLine)
			{
				CycleGroupConfiguration group = this.CycleGroups[this._wizardGroupIndex];
				lines.Add(MainFormPresenter.WizardText("SummaryGroup", "Cycle group: {0} characters, forward {1}, back {2}", group.ClientsOrder.Count,
					this._configuration.KeyToString(this.FirstHotkey(group.ForwardHotkeys)), this._configuration.KeyToString(this.FirstHotkey(group.BackwardHotkeys))));
			}

			// The group line already names the keys
			if (!groupLine)
			{
				this.AddWizardKeysSummary(lines);
			}

			if (this._wizardWay == WizardWay.FindCharacters)
			{
				lines.Add(MainFormPresenter.WizardText("SummaryLogin", "Login screens: keep character {0}, tell apart {1}",
					this.WizardOnOff(this._configuration.KeepCharacterAfterLogOff),
					// Tell apart needs keep character (its box is greyed without), so it is only on when both are
					this.WizardOnOff(this._configuration.KeepCharacterAfterLogOff && this._configurationStorage.AppSettings.TellLoginScreensApart)));
			}

			Size size = this._configuration.ThumbnailSize;
			int percent = (int)Math.Round(this._configuration.ThumbnailOpacity * ThumbnailLimits.OpacityMax);
			lines.Add(MainFormPresenter.WizardText("SummaryPreviews", "Previews: {0} x {1}, opacity {2}%", size.Width, size.Height, percent));
			return lines;
		}

		private string WizardThemeName(AppTheme theme)
		{
			switch (theme)
			{
				case AppTheme.Light:
					return LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.Light", "Light");
				case AppTheme.FollowWindows:
					return LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.FollowWindows", "Follow Windows");
				default:
					return LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.Dark", "Dark");
			}
		}

		private static string WizardText(string key, string english, params object[] arguments)
		{
			string text = LocalizationExtensions.GetString("MainForm.Wizard." + key, english);
			return (arguments.Length == 0) ? text : LocalizationExtensions.Format(text, english, arguments);
		}
		private IReadOnlyList<string> WizardGetOpenEveClients()
		{
			return this.OpenClientTitles();
		}

		private void WizardAddManualCharacter(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return;
			}

			string trimmed = name.Trim();
			this.AddCharacterRow(trimmed);
			string title = KnownCharacters.TitleOfName(trimmed);
			this.NoteBringCharactersInAdded(title);
			if (!this._wizardImportTitles.Contains(title, StringComparer.Ordinal))
			{
				this._wizardImportTitles.Add(title);
				this.View.SetWizardImported(this._wizardImportTitles);
			}
		}
	}
}
