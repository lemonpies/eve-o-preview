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
		// The first-run wizard closed on its Found offer without a choice: it is not opened again in this run (every resize and tray
		// restore of the window calls OnViewShown), the offer comes back at the next start
		private bool _wizardOfferSkippedThisRun;
		// The exit has begun (Close took its exiting branch): the wizard's closed handler may still run, after the main window has gone
		private bool _exitInProgress;
		// The theme was changed while the wizard was open: the window is recreated once it has closed (a modal dialog
		// can't have its owner's window handle recreated under it)
		private bool _wizardThemeChanged;
		// The page the player chose in the Done screen's "Where next?" list (its key; null: none, Finish goes to the recommended one)
		private string _wizardNextPage;
		// The config found at the first start that this wizard offers (null: none), and whether the player used it
		private FoundConfig _wizardFound;
		private bool _wizardFoundUsed;
		private bool _wizardFoundChoiceMade;
		// The Done screen's "keep my settings next to EVE-O" is ticked: done when the wizard closes
		private bool _wizardPortableWanted;
		// The characters the imports brought in (ticked and named) and the names typed, in the order they came: the count the wizard and its
		// Done screen show, and the first of the Cycle groups screen's characters (MainFormPresenter.Wizard.Groups.cs, which holds the state
		// of the groups). An import adds to it, so a name typed before it is kept
		private List<string> _wizardBroughtIn = new List<string>();
		// The clients open when the wizard opened or since: the Cycle groups screen's characters after the ones brought in. Never counted as
		// brought in
		private List<string> _wizardImportTitles = new List<string>();
		// whether the player has been told which keys the groups the wizard made got by themselves (the Done screen, or the message
		// as the wizard closes)
		private bool _wizardDefaultKeysTold;

		// Test seam: whether the settings window is on screen as far as the wizard is concerned. null: it is
		// (IsSettingsWindowShowing). A test never shows a window, so Visible is never true in one
		internal Func<bool> WizardWindowShowing { get; set; }

		private void InitWizard()
		{
			this.View.SetupWizardRequested = this.UserEdit(this.OpenSetupWizard);
			this.View.BringCharactersInRequested = this.UserEdit(this.OpenBringCharactersIn);
			this.View.WizardBringInRequested = this.UserEdit<string>(this.WizardBringIn);
			this.View.WizardBringInFolderRequested = this.UserEdit(this.WizardBringInFolder);
			this.View.WizardImportFilesRequested = this.WizardImportFiles;
			this.View.WizardFoundUseRequested = this.WizardUseFound;
			this.View.WizardFoundKeepRequested = this.WizardKeepFound;
			this.View.WizardFoundDeleteRequested = this.WizardDeleteFound;
			this.View.WizardLoginChosen = this.UserEdit<bool, bool>(this.WizardChooseLogin);
			this.View.WizardRoutingRequested = this.WizardRoutingNow;
			this.View.WizardIntelRoutingChosen = this.UserEdit<bool>(this.WizardChooseIntelRouting);
			this.View.WizardDotlanRoutingChosen = this.UserEdit<bool>(this.WizardChooseDotlanRouting);
			this.View.WizardDotlanPageChosen = this.UserEdit<DotlanPage>(this.WizardChooseDotlanPage);
			this.View.WizardDotlanHotkeyChosen = this.UserEdit<DotlanAction, Keys>(this.SaveDotlanHotkey);
			this.View.WizardIntelHideChosen = this.UserEdit<bool>(this.WizardChooseIntelHide);
			this.View.WizardIntelHotkeyChosen = this.UserEdit<Keys>(this.SaveIntelHotkey);
			this.View.WizardDotlanHideChosen = this.UserEdit<bool>(this.WizardChooseDotlanHide);
			this.View.WizardHideActiveChosen = this.UserEdit<bool>(this.WizardChooseHideActive);
			this.View.WizardHighlightActiveChosen = this.UserEdit<bool>(this.WizardChooseHighlightActive);
			this.View.WizardPortableChosen = this.UserEdit<bool>(wanted => this._wizardPortableWanted = wanted);
			this.View.WizardLanguageChosen = this.UserEdit<string>(this.WizardChooseLanguage);
			this.View.WizardThemeChosen = this.UserEdit<AppTheme>(this.WizardChooseTheme);
			this.View.WizardGameLogFeaturesDisabledChosen = this.UserEdit<bool>(this.WizardChooseGameLogFeaturesDisabled);
			this.View.WizardSwitchingChosen = this.UserEdit<WizardSwitchingChoice>(this.WizardChooseSwitching);
			this.View.WizardPreviewsOnTopChosen = this.UserEdit<bool>(this.WizardChoosePreviewsOnTop);
			this.View.WizardCycleKeyChosen = this.UserEdit<int, bool, Keys>(this.WizardChooseCycleKey);
			this.View.WizardCycleKeysNext = this.UserEdit(this.WizardCycleKeysNext);
			this.InitWizardGroups();
			this.View.WizardCycleKeysNoticeRequested = this.WizardCycleKeysNotice;
			this.View.WizardOutsideCheckChosen = this.UserEdit<bool>(this.WizardChooseOutsideCheck);
			this.View.WizardPreviewSizeChosen = this.UserEdit<WizardPreviewSize>(this.WizardChoosePreviewSize);
			this.View.WizardOpacityChosen = this.UserEdit<int>(this.WizardChooseOpacity);
			this.View.WizardSnapChosen = this.UserEdit<bool>(this.WizardChooseSnap);
			this.View.WizardShowAdvancedChosen = this.UserEdit<bool>(this.WizardChooseShowAdvanced);
			this.View.WizardOpenPageRequested = this.UserEdit<string>(page => this._wizardNextPage = page);
			this.View.WizardRecommendedPageRequested = this.WizardRecommendedPage;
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
			if (this._wizardOpen || this._wizardOfferSkippedThisRun || !showing || !this._configurationStorage.ProfileCreatedFromDefaultsAtStart || this._configurationStorage.AppSettings.SetupWizardShown)
			{
				// a first start whose only reason for no wizard is the hidden window (minimized to the tray) gets no wizard to wait for, so
				// the start's held update check is released now. It stays held for a wizard that is open (it asks when it closes)
				if (!showing && !this._wizardOpen && !this._wizardOfferSkippedThisRun
					&& this._configurationStorage.ProfileCreatedFromDefaultsAtStart && !this._configurationStorage.AppSettings.SetupWizardShown)
				{
					this.RunStartUpdateCheck();
				}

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
			this._wizardNextPage = null;
			this._wizardFound = found;
			this._wizardFoundUsed = false;
			this._wizardFoundChoiceMade = false;
			this._wizardPortableWanted = false;
			this._wizardImportedProfile = null;
			this._wizardBroughtIn = new List<string>();
			this._wizardImportTitles = new List<string>(this.OpenClientTitles());
			this.ResetWizardGroups();
			this._wizardPreviewSizeTouched = false;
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

		// The exit while the Found offer is open and nothing is chosen: it is the same as closing the wizard without a choice, but the
		// wizard's closed handler runs only when its dispose has run, which is after the main window's own close has finished (the wizard is
		// modal, so that close runs inside its loop). Called by the exit, before it saves the window's place
		private void KeepOpenFoundOfferForNextStart()
		{
			// Close calls this, every time, on the branch where the exit goes on (the tray menu's Exit, a close with no tray to minimize to,
			// Windows shutting down), so it is also where the exit is known: the closed handler that follows sends no update check
			this._exitInProgress = true;
			if (this._wizardOpen && this._wizardFound != null && !this._wizardFoundChoiceMade)
			{
				this._wizardOfferSkippedThisRun = true;
				this._configurationStorage.CleanUpUntouchedFirstStartDefault();
			}
		}

		// Runs once when the wizard has closed, any way (the view calls it when the wizard is disposed)
		private void OnSetupWizardClosed(WizardState state)
		{
			this._wizardOpen = false;
			bool finished = WizardForm.ConsumeFinished(state);
			// A choice on the Found screen is final; closing without a choice leaves the offer for the next start
			if (this._wizardFound == null || this._wizardFoundChoiceMade)
			{
				this._configurationStorage.AppSettings.SetupWizardShown = true;
				this.SaveAppSettingsOrWarn();
			}
			else
			{
				this._wizardOfferSkippedThisRun = true;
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

			// Finished lands on the page chosen in the Done screen, or on the recommended one; Skip, Esc and the close box change no page
			if (finished)
			{
				this.View.ShowPage(this._wizardNextPage ?? this.WizardRecommendedPage());
			}

			this.GiveWizardDefaultKeysOnClose();

			// the start's update check, held until now when this start opened the wizard (a later wizard run finds none held)
			this.RunStartUpdateCheck();
		}

		private WizardState WizardStateOf()
		{
			AppSettings app = this._configurationStorage.AppSettings;
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			CycleGroupConfiguration first = (groups.Count > 0) ? groups[0] : null;
			int percent = ThumbnailLimits.OpacityPercentOf(this._configuration.ThumbnailOpacity);
			return new WizardState
			{
				Language = !string.IsNullOrEmpty(this._configuration.Language) ? this._configuration.Language : "en-US",
				Theme = app.Theme,
				Import = this.CharacterImportStateOf(),
				PreviewsOnTop = this._configuration.ShowThumbnailsAlwaysOnTop,
				HideActiveClientPreview = this._configuration.HideActiveClientThumbnail,
				HighlightActiveClient = this._configuration.EnableActiveClientHighlight,
				OutsideCheck = this._configuration.ContextualDisable,
				KeepCharacterAfterLogOff = this.KeepCharacterShown(),
				TellLoginScreensApart = app.TellLoginScreensApart,
				Storage = this._configurationStorage.StorageSource,
				FoundPath = this._wizardFound?.Path,
				FoundAppVersion = this._wizardFound?.AppVersion,
				OlderConfigs = this._configurationStorage.FirstStart.OlderConfigs,
				Switching = this.WizardSwitchingOf(),
				PreviewSizeRequested = this.WizardPreviewSizeNow,
				OpacityPercent = Math.Min(Math.Max(percent, ThumbnailLimits.OpacityMin), ThumbnailLimits.OpacityMax),
				SnapToGrid = this._configuration.ThumbnailSnapToGrid,
				ShowAdvancedOptions = app.ShowAdvancedOptions,
				CheckForUpdates = app.CheckForUpdates,
				DisableGameLogFeatures = app.DisableGameLogFeatures,
				MinimizeToTray = this._configuration.MinimizeToTray,
				ForwardKey = (first != null) ? this.FirstHotkey(first.ForwardHotkeys) : Keys.None,
				BackwardKey = (first != null) ? this.FirstHotkey(first.BackwardHotkeys) : Keys.None
			};
		}

		// what the Login screens page's Dotlan section shows, as the profile has it now
		private WizardRoutingSource WizardRoutingNow()
		{
			return new WizardRoutingSource
			{
				DotlanPage = this._configuration.DotlanButtonPage,
				DotlanSystemKey = this._configuration.StringToKey(this._configuration.DotlanSystemHotkey),
				DotlanClipboardKey = this._configuration.StringToKey(this._configuration.DotlanClipboardHotkey),
				IntelButtonHidden = this._configuration.IntelButtonHidden,
				IntelClipboardKey = this._configuration.StringToKey(this._configuration.IntelClipboardHotkey),
				DotlanButtonHidden = this._configuration.DotlanButtonHidden
			};
		}

		// the page's two hide boxes write what the cards' hide boxes write, at once; its paste key box goes through the card's key save
		// (SaveIntelHotkey)
		private void WizardChooseIntelHide(bool hidden)
		{
			using (this.PushingToView())
			{
				this.View.IntelButtonHidden = hidden;
			}

			this.SaveIntelButtonHidden(hidden);
		}

		private void WizardChooseDotlanHide(bool hidden)
		{
			using (this.PushingToView())
			{
				this.View.DotlanButtonHidden = hidden;
			}

			this.SaveDotlanButtonHidden(hidden);
		}

		// The page's intel box, its Dotlan box and its page box write what the Intel page's cards write: the card is made to show it (a push,
		// so it saves nothing itself) and the card's own save runs. Its two key boxes go through the card's key save (SaveDotlanHotkey)
		private void WizardChooseIntelRouting(bool on)
		{
			using (this.PushingToView())
			{
				this.View.IntelButtonEnabled = on;
			}

			this.SaveIntelButtonEnabled(on);
		}

		private void WizardChooseDotlanRouting(bool on)
		{
			using (this.PushingToView())
			{
				this.View.DotlanButtonEnabled = on;
			}

			this.SaveDotlanButtonEnabled(on);
		}

		private void WizardChooseDotlanPage(DotlanPage page)
		{
			using (this.PushingToView())
			{
				this.View.DotlanButtonPage = page;
			}

			this.SaveDotlanButtonPage(page);
		}

		// The first screen's "Disable all game log related features": the player's refusal, saved app-wide. A tick also leaves the four
		// features' boxes unticked wherever they are shown: the name lookup and Tell login screens apart (app-wide), and the active profile's
		// status effect and event markers and Dotlan button; the Keep the character box is shown unticked and the profile keeps the player's
		// value (the refusal unticking it is not the player doing it, so it empties no restart record, KeepCharacterShown). An untick only
		// saves the setting: the other features are the player's to tick again, and Keep the character shows the player's own value again.
		// Whether a feature runs while it is refused is not decided here
		private void WizardChooseGameLogFeaturesDisabled(bool disabled)
		{
			AppSettings app = this._configurationStorage.AppSettings;
			if (app.DisableGameLogFeatures != disabled)
			{
				app.DisableGameLogFeatures = disabled;
				this.SaveAppSettingsOrWarn();
				if (!disabled)
				{
					using (this.PushingToView())
					{
						this.View.KeepCharacterAfterLogOff = this.KeepCharacterShown();
					}
				}
			}

			if (!disabled)
			{
				return;
			}

			// The lookup's own save: the app setting, the Login screens… window's box and the wizard's open import panel
			this.SaveCharacterImportLookup(false);
			this._configuration.GameLogEnabled = false;
			this._configuration.DotlanButtonEnabled = false;
			// The Dotlan button off takes its hotkeys with it
			this.SyncDotlanHotkeys();
			using (this.PushingToView())
			{
				this.View.KeepCharacterAfterLogOff = false;
				this.View.TellLoginScreensApart = false;
				this.PushGameLogToView();
				this.PushDotlanButtonToView();
			}

			// Writes the login screen settings from the view, as the Login screens page's Next does, and saves the profile
			this.SaveApplicationSettings();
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
			Program.ApplyColorMode(theme);
			this.View.Theme = theme;
			this._wizardThemeChanged = true;
		}

		// The Switching screen: the Setup page's check boxes are set (a push, so they save nothing themselves) and the page's own save runs.
		// The two settings are the page's two choices (minimize, and prewarm under it); the screen leaves prewarm clear when minimize is
		// picked, so the player ticks it themselves
		private void WizardChooseSwitching(WizardSwitchingChoice choice)
		{
			using (this.PushingToView())
			{
				this.View.MinimizeInactiveClients = choice.Minimize;
				this.View.UnminimizeNextInCycle = choice.Prewarm;
			}

			this.SaveApplicationSettings();
		}

		// What the two settings are now, as they are: the screen ticks the first radio for minimize on and the box for prewarm on
		private WizardSwitchingChoice WizardSwitchingOf()
		{
			return new WizardSwitchingChoice(this._configuration.MinimizeInactiveClients, this._configuration.UnminimizeNextInCycle);
		}

		private void WizardChoosePreviewsOnTop(bool onTop)
		{
			using (this.PushingToView())
			{
				this.View.ShowThumbnailsAlwaysOnTop = onTop;
			}

			this.SaveApplicationSettings();
		}

		// A key of a group's boxes (the row is the group's place in the profile's groups): the Hotkeys page's save, with its refusal (a key
		// something else holds is refused by name in a message, and nothing is written). The rows show the keys as they are set afterwards
		private void WizardChooseCycleKey(int row, bool isForward, Keys key)
		{
			int index = this.WizardKeysGroupIndex(row, createIfMissing: (key != Keys.None));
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

			this.PushWizardCycleKeys();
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

		// The import panel's Bring in or Continue, while the wizard is open (FinishCharacterImport): the wizard learns which
		// characters came in, and the main window is left where it is (the import dialog's page change would be behind the wizard)
		private void WizardImported(List<string> titles)
		{
			foreach (string title in titles ?? new List<string>())
			{
				this.WizardNoteBroughtIn(title);
			}

			this.View.SetWizardImported(this._wizardBroughtIn);
			// The standalone screen has nothing after the import's Bring in
			this.CompleteBringCharactersIn(titles);
		}

		private bool WizardNoteBroughtIn(string title)
		{
			if (this._wizardBroughtIn.Contains(title, StringComparer.Ordinal))
			{
				return false;
			}

			this._wizardBroughtIn.Add(title);
			return true;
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

			if (this._wizardBroughtIn.Count > 0)
			{
				lines.Add(MainFormPresenter.WizardText("SummaryCharacters", "Characters brought in: {0}", this._wizardBroughtIn.Count));
			}

			// Minimize and prewarm are two settings, each told by itself. Prewarm only has an effect with minimize (the Setup page greys its
			// box without), so it is only on when both are
			lines.Add(MainFormPresenter.WizardText("SummarySwitching", "Switching: minimize inactive clients {0}, prewarm the next client {1}",
				this.WizardOnOff(this._configuration.MinimizeInactiveClients),
				this.WizardOnOff(this._configuration.MinimizeInactiveClients && this._configuration.UnminimizeNextInCycle)));

			// The group lines already name the keys
			if (!this.AddWizardGroupsSummary(lines))
			{
				this.AddWizardKeysSummary(lines);
			}

			// The Login screens page is on every way and comes before Done on each, so the line needs no way guard
			lines.Add(MainFormPresenter.WizardText("SummaryLogin", "Login screens: keep character {0}, tell apart {1}",
				this.WizardOnOff(this.KeepCharacterShown()),
				// Tell apart needs keep character (its box is greyed without), so it is only on when both are
				this.WizardOnOff(this.KeepCharacterShown() && this._configurationStorage.AppSettings.TellLoginScreensApart)));

			Size size = this._configuration.ThumbnailSize;
			int percent = ThumbnailLimits.OpacityPercentOf(this._configuration.ThumbnailOpacity);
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
			if (this.WizardNoteBroughtIn(title))
			{
				this.View.SetWizardImported(this._wizardBroughtIn);
			}
		}
	}
}
