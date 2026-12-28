using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard. It writes no way of its own: its Steps 2 to 6 are the settings window's pages on the wizard's drawing of them, which write
	// through the pages' own handlers; what is the wizard's alone is here and in MainFormPresenter.Wizard.Ways.cs (Step 1's language, theme and
	// game-log refusal, Step 6's login screen support, Step 7's summary and storage, the found offer). It opens on the first run only, from
	// OnViewShown, and on the Setup page's "Setup wizard…" (OpenSetupWizard), and sets the app-wide SetupWizardShown flag when it closes, any way
	// (Finish, Skip setup, the close). A config of 9.x.x.x or newer found at the first start is offered on its found screen
	public partial class MainFormPresenter
	{
		private bool _wizardOpen;
		// The first-run wizard closed on its found offer without a choice: it is not opened again in this run (every resize and tray restore
		// of the window calls OnViewShown), the offer comes back at the next start
		private bool _wizardOfferSkippedThisRun;
		// The exit has begun (Close took its exiting branch): the wizard's closed handler may still run, after the main window has gone
		private bool _exitInProgress;
		// The theme was changed while the wizard was open: the window is recreated once it has closed (a modal dialog can't have its owner's
		// window handle recreated under it)
		private bool _wizardThemeChanged;
		// The config found at the first start that this wizard offers (null: none), and whether the player used it
		private FoundConfig _wizardFound;
		private bool _wizardFoundUsed;
		private bool _wizardFoundChoiceMade;
		// Step 7's "keep my settings in the same folder as Eve-O-Preview.exe" is ticked: done at Finish
		private bool _wizardPortableWanted;
		// Test seam: whether the settings window is on screen as far as the wizard is concerned. null: it is (IsSettingsWindowShowing). A test
		// never shows a window, so Visible is never true in one
		internal Func<bool> WizardWindowShowing { get; set; }

		private void InitWizard()
		{
			this.View.SetupWizardRequested = this.UserEdit(this.OpenSetupWizard);
			this.View.WizardFoundUseRequested = this.WizardUseFound;
			this.View.WizardFoundKeepRequested = this.WizardKeepFound;
			this.View.WizardFoundDeleteRequested = this.WizardDeleteFound;
			this.View.WizardLoginChosen = this.UserEdit<bool, bool>(this.WizardChooseLogin);
			this.View.WizardPortableChosen = this.UserEdit<bool>(wanted => this._wizardPortableWanted = wanted);
			this.View.WizardFinishRequested = this.WizardApplyPortable;
			this.View.WizardLanguageChosen = this.UserEdit<string>(this.WizardChooseLanguage);
			this.View.WizardThemeChosen = this.UserEdit<AppTheme>(this.WizardChooseTheme);
			this.View.WizardGameLogFeaturesDisabledChosen = this.UserEdit<bool>(this.WizardChooseGameLogFeaturesDisabled);
			this.View.WizardPreviewSizeChosen = this.UserEdit<WizardPreviewSize>(this.WizardChoosePreviewSize);
			this.View.WizardSummaryRequested = this.WizardSummaryNow;
		}

		// The first run's wizard has not run yet: this start opens it once the window shows
		private bool FirstRunWizardDue => this._configurationStorage.ProfileCreatedFromDefaultsAtStart && !this._configurationStorage.AppSettings.SetupWizardShown;

		// The first run only: the storage created the active profile from the defaults (an upgrade has profiles, and the absence of the app
		// settings file says nothing, upgraders lack it too), the wizard has not run, and the window is on screen and not minimized to the
		// tray. Called from OnViewShown, so the service is running and the window is up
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

		// Opens the wizard. The Setup page's button calls this; a second call is refused until the wizard has closed
		public void OpenSetupWizard()
		{
			this.OpenSetupWizardOn(null);
		}

		// found: a config of 9.x.x.x or newer found at the first start; the wizard opens on its found screen
		private void OpenSetupWizardOn(FoundConfig found)
		{
			if (this._wizardOpen)
			{
				return;
			}

			this._wizardOpen = true;
			this._wizardThemeChanged = false;
			this._wizardFound = found;
			this._wizardFoundUsed = false;
			this._wizardFoundChoiceMade = false;
			this._wizardPortableWanted = false;
			this._wizardPreviewSizeTouched = false;
			WizardState state = this.WizardStateOf();
			this.ShowWizardSession(state, () => this.OnSetupWizardClosed(state));
		}

		// Shows the wizard for the state; onClosed runs once, when it has closed, however it ended
		private void ShowWizardSession(WizardState state, Action onClosed)
		{
			bool closed = false;
			try
			{
				// On a shown window the view opens the wizard on the next message-loop turn, so ShowSetupWizard returns before the wizard has
				// opened: all that follows its closing runs in this continuation, once, when it has closed
				this.View.ShowSetupWizard(state, () =>
				{
					if (!closed)
					{
						closed = true;
						onClosed();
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

		// The exit while the found offer is open and nothing is chosen: it is the same as closing the wizard without a choice, but the wizard's
		// closed handler runs only when its dispose has run, which is after the main window's own close has finished (the wizard is modal, so
		// that close runs inside its loop). Called by the exit, before it saves the window's place
		private void KeepOpenFoundOfferForNextStart()
		{
			// Close calls this, every time, on the branch where the exit goes on (the tray menu's Exit, a close that does not minimize instead,
			// Windows shutting down), so it is also where the exit is known: the closed handler that follows sends no update check
			this._exitInProgress = true;
			if (this._wizardOpen && this._wizardFound != null && !this._wizardFoundChoiceMade)
			{
				this._wizardOfferSkippedThisRun = true;
				this._configurationStorage.CleanUpUntouchedFirstStartDefault();
			}
		}

		// Runs once when the wizard has closed, any way (the view calls it when the wizard is disposed); the settings window stays on the page it
		// showed when the wizard opened
		private void OnSetupWizardClosed(WizardState state)
		{
			this._wizardOpen = false;
			if (state?.WasNotShown == true)
			{
				if (!this._exitInProgress)
				{
					this.RunStartUpdateCheck();
				}

				return;
			}

			// A choice on the found screen is final; closing without a choice leaves the offer for the next start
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

			// The exit closed the wizard: the main window is closing (or gone), so nothing is pushed to it and it is never built again
			if (!this._exitInProgress)
			{
				if (this._wizardFoundUsed)
				{
					this.ApplyProfileSwitchToUi();
				}

				if (this._wizardThemeChanged)
				{
					this.View.RecreateWindow();
				}
			}

			// the start's update check, held until now when this start opened the wizard (a later wizard run finds none held)
			this.RunStartUpdateCheck();
		}

		private WizardState WizardStateOf()
		{
			AppSettings app = this._configurationStorage.AppSettings;
			return new WizardState
			{
				Language = !string.IsNullOrEmpty(this._configuration.Language) ? this._configuration.Language : "en-US",
				Theme = app.Theme,
				CheckForUpdates = app.CheckForUpdates,
				DisableGameLogFeatures = app.DisableGameLogFeatures,
				LoginScreenSupport = this.KeepCharacterShown() && app.TellLoginScreensApart,
				Storage = this._configurationStorage.StorageSource,
				ExeFolder = System.IO.Path.GetDirectoryName(Application.ExecutablePath),
				FoundPath = this._wizardFound?.Path,
				FoundAppVersion = this._wizardFound?.AppVersion,
				PreviewSizeRequested = this.WizardPreviewSizeNow,
			};
		}

		// Step 1's "Disable any log related features": the player's refusal, saved app-wide. A tick also leaves the features' boxes
		// unticked wherever they are shown: Tell login screens apart (app-wide), and the active profile's status markers' reader settings and
		// Dotlan button; the Keep the character box is shown unticked and the profile keeps the player's value (the refusal unticking it is not
		// the player doing it, KeepCharacterShown). The name lookup, which has no box of its own, stops with a tick and comes on with an untick.
		// An untick otherwise only saves the setting: the other features are the player's to tick again
		private void WizardChooseGameLogFeaturesDisabled(bool disabled)
		{
			AppSettings app = this._configurationStorage.AppSettings;
			bool launcherNamesShown = KnownCharacters.LauncherNamesWanted(this._configuration.KeepCharacterAfterLogOff, app.TellLoginScreensApart);
			bool refusalChanged = app.DisableGameLogFeatures != disabled;
			bool tellApartGoesOff = disabled && app.TellLoginScreensApart;
			if (refusalChanged)
			{
				app.DisableGameLogFeatures = disabled;
			}

			// Written here and not by the save below, which writes the box only where the player changed it. Set also where it reads off: a
			// settings file locked at the start then doesn't bring its own value back
			if (disabled)
			{
				app.TellLoginScreensApart = false;
			}

			if (refusalChanged || tellApartGoesOff)
			{
				this.SaveAppSettingsOrWarn();
			}

			if (refusalChanged)
			{
				// The name lookup has no box of its own: it follows the refusal
				this.SyncCharacterImportLookup();
				if (!disabled)
				{
					using (this.PushingToView())
					{
						this.ShowKeepCharacter();
					}
				}
			}

			if (!disabled)
			{
				return;
			}

			this.SwitchGameLogFeaturesOff();
			using (this.PushingToView())
			{
				this.ShowKeepCharacter();
				this.ShowTellLoginScreensApart();
			}

			// Writes the login screen settings from the view and saves the profile
			this.SaveApplicationSettings();

			// The Characters page listed the launcher's names while Tell login screens apart was on
			if (launcherNamesShown)
			{
				this.PushCharactersToView();
			}
		}

		// The refusal raised, by Step 1's tick or by an imported configuration's answer: the active profile's Status markers, System name, DPS meter, Wormhole class
		// and Dotlan button go off, the Dotlan hotkeys with them, and their cards show it. The caller saves the profile
		private void SwitchGameLogFeaturesOff()
		{
			ConfigurationStorage.TurnGameLogFeaturesOff(this._configuration);
			// The Dotlan button off takes its hotkeys with it
			this.SyncDotlanHotkeys();
			using (this.PushingToView())
			{
				this.PushGameLogToView();
				this.PushDotlanButtonToView();
			}
		}

		// Step 1's language: through the window's Language setting (View.Language), as a pick on the Setup page goes. It saves the profile
		// and applies the language to the window (its texts and the wizard's follow at once)
		private void WizardChooseLanguage(string language)
		{
			if (!string.IsNullOrEmpty(language))
			{
				this.View.Language = language;
			}
		}

		// Step 1's theme: the app setting the Setup page's Theme writes, without the window being recreated yet: that waits for the wizard to
		// close
		private void WizardChooseTheme(AppTheme theme)
		{
			this.SetAppTheme(theme);
			this.View.Theme = theme;
			this._wizardThemeChanged = true;
		}

		// Step 7's summary: what is set now, read back from the settings, so it says what a restart would find
		private WizardSummary WizardSummaryNow()
		{
			AppSettings app = this._configurationStorage.AppSettings;
			return new WizardSummary
			{
				Language = !string.IsNullOrEmpty(this._configuration.Language) ? this._configuration.Language : "en-US",
				Theme = app.Theme,
				Groups = this.CycleGroups.Select(group => new WizardSummaryGroup
				{
					Name = group.Name,
					Members = group.ClientsOrder?.Count ?? 0,
					Forward = this.WizardKeyText(group.ForwardHotkeys),
					Backward = this.WizardKeyText(group.BackwardHotkeys),
				}).ToList(),
				MinimizeInactive = this._configuration.MinimizeInactiveClients,
				// prewarm only has an effect with minimize (Step 4 greys its box without), so it is only on when both are
				Prewarm = this._configuration.MinimizeInactiveClients && this._configuration.UnminimizeNextInCycle,
				PreviewSize = this._configuration.ThumbnailSize,
				OpacityPercent = ThumbnailLimits.OpacityPercentOf(this._configuration.ThumbnailOpacity),
				SnapToGrid = this._configuration.ThumbnailSnapToGrid,
				ActiveClient = this._configuration.EnableActiveClientHighlight,
				KeepCharacter = this.KeepCharacterShown(),
				// tell apart needs keep character (its box is greyed without), so it is only on when both are
				TellApart = this.KeepCharacterShown() && app.TellLoginScreensApart,
				IntelEnabled = this._configuration.IntelButtonEnabled,
				IntelHidden = this._configuration.IntelButtonHidden,
				DotlanEnabled = this._configuration.DotlanButtonEnabled,
				DotlanHidden = this._configuration.DotlanButtonHidden,
				DotlanPage = this._configuration.DotlanButtonPage,
			};
		}

		// A group's first key in a direction as every key text is shown (HotkeyDisplay.Format), or null: none
		private string WizardKeyText(List<string> hotkeys)
		{
			Keys key = (hotkeys != null) ? this.FirstHotkey(hotkeys) : Keys.None;
			return (key == Keys.None) ? null : UI.Hotkeys.HotkeyDisplay.Format(key);
		}
	}
}
