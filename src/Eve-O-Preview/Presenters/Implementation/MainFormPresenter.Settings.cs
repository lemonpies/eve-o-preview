using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters.Implementation;
using EveOPreview.View;
using System;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		// loadFile: false when the storage has applied the profile file already (the file watcher's reload)
		private void LoadApplicationSettings(bool loadFile = true)
		{
			this.CancelPendingSizeSave();

			// Every load (a profile switch, a reset, a reload of the file, the start) makes a Hotkeys list editor opened before it stale
			// (MainFormPresenter.HotkeysLists.cs)
			this._configurationLoads++;

			// A label typed on the Characters page belongs to a row of the profile being left: it is dropped, not saved into
			// the profile loaded now
			this.View.CancelCharactersEdit();
			this._profileLoads++;
			using IDisposable push = this.PushingToView();

			if (loadFile)
			{
				this._configurationStorage.Load();
				if (this._configurationStorage.ActiveProfileCorruptedAtStart)
				{
					this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("ProfileCorrupted", "Could not load profile \"{0}\". Moved to .bad and started with defaults.", this._configurationStorage.ActiveProfileName));
				}
				else if (this._configurationStorage.ActiveProfileUnreadableAtStart)
				{
					this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("ProfileUnreadable", "Profile \"{0}\" couldn't be read; using defaults until restart.", this._configurationStorage.ActiveProfileName));
				}
				else if (this._configurationStorage.PortableProfilesGoneAtStart)
				{
					this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("PortableProfilesGone", "The Profiles folder next to the executable is gone; using profiles in %APPDATA%\\EVE-O Preview. Create EVE-O-Preview.portable next to the executable to go back."));
				}
			}


			string language = !string.IsNullOrEmpty(this._configuration.Language) ? this._configuration.Language : "en-US";
			if (!string.Equals(language, this._lastLoadedLanguage, StringComparison.OrdinalIgnoreCase))
			{
				LocalizationExtensions.SetLanguage(language);
				this.View.InitializeLanguageControls();
				this._lastLoadedLanguage = language;
			}

			this.View.Language = this._configuration.Language;
			this.View.MinimizeToTray = this._configuration.MinimizeToTray;

			this.View.EnableClientLayoutTracking = this._configuration.EnableClientLayoutTracking;
			this.View.HideActiveClientThumbnail = this._configuration.HideActiveClientThumbnail;
			this.View.MinimizeInactiveClients = this._configuration.MinimizeInactiveClients;
			this.View.UnminimizeNextInCycle = this._configuration.UnminimizeNextInCycle;
			this.View.ShowThumbnailsAlwaysOnTop = this._configuration.ShowThumbnailsAlwaysOnTop;
			this.View.UseLazyMinimize = this._configuration.UseLazyMinimize;
			this.View.PreventPreviews = this._configuration.PreventPreviews;
			this.View.HideThumbnailsOnLostFocus = this._configuration.HideThumbnailsOnLostFocus;
			// On the General page (a Designer control, pushed and read whether or not that page is built)
			this.View.LockThumbnailLocation = this._configuration.LockThumbnailLocation;
			this.View.EnablePerClientThumbnailLayouts = this._configuration.EnablePerClientThumbnailLayouts;

			this.PushAdvancedOptionsToView();

			if (this.View.IsPageBuilt("ThumbnailTabPage"))
			{
				this.PushPreviewsToView();
			}
			if (this.View.IsPageBuilt("OverlayTabPage"))
			{
				this.PushOverlayToView();
			}
			if (this.View.IsPageBuilt(MainForm.ProfileGeneralTab))
			{
				this.PushProfileGeneralToView();
			}
			// The windows of the Characters page hold no state of their own: their values are pushed whether or not one is open
			this.PushPopupsToView();
			this.PushGameLogToView();
			// The card's box is kept whether or not the Intel page is built, and the button's window follows the profile
			this.PushIntelButtonToView();
			this.PushDotlanButtonToView();
			if (this.View.IsPageBuilt("CharactersTabPage"))
			{
				this.PushCycleGroupsToView();
			}
			if (this.View.IsPageBuilt("ProfilesTabPage"))
			{
				this.RefreshProfilesView();
			}
			if (this.View.IsPageBuilt("CharactersTabPage"))
			{
				this.PushCharactersToView();
			}
		}

		// Sets the window's animation style list to the style in effect, and remembers it as shown
		private void ShowWindowsAnimationStyle()
		{
			this._shownAnimationStyle = this._configuration.EffectiveWindowsAnimationStyle;
			this.View.WindowsAnimationStyle = ViewAnimationStyleConverter.Convert(this._shownAnimationStyle);
			this.View.AnimationStyleAutoSwitchHintVisible = !this._configuration.WindowsAnimationStyleChosen
				&& this._configuration.EffectiveWindowsAnimationStyle != this._configuration.WindowsAnimationStyle;
		}

		// The style in effect changed by itself (the refresh-minimized or minimize-all hotkey was used for the first
		// time, see EffectiveWindowsAnimationStyle): show it. May be called on any thread.
		public void UpdateWindowsAnimationStyle()
		{
			this._dispatcher.BeginInvoke(new Action(() =>
			{
				if (!this.View.IsPageBuilt(MainForm.ProfileGeneralTab))
				{
					return;
				}
				using IDisposable push = this.PushingToView();
				this.ShowWindowsAnimationStyle();
			}));
		}

		// The Login screens… window's boxes of login-screen support (Clients keep their character, Tell login screens apart, and the name
		// lookup), ticked by the player while the game log features are refused, ask first. No unticks them again and saves nothing; a
		// coalesced edit still waiting is left to its own timer. The wizard writes them through this save as well and asks nothing (its boxes
		// are not asked about), and a window whose values are stale shows none the player ticked
		private bool ConfirmLoginScreenSupportBack()
		{
			AppSettings app = this._configurationStorage.AppSettings;
			if (!app.DisableGameLogFeatures || this._wizardOpen || this._uiSettingsStale)
			{
				return true;
			}

			// the Keep box is compared with what it was last shown with (_keepCharacterShown), unticked while the features are refused. A
			// Yes lifts the refusal, and the save shows a Keep box the player left unticked with their own value again
			bool switchedOn = (this.View.KeepCharacterAfterLogOff && !this._keepCharacterShown)
				|| (this.View.TellLoginScreensApart && !app.TellLoginScreensApart)
				|| (this.View.LookUpCharacterNames && !app.LookUpCharacterNames);
			if (!switchedOn || this.ConfirmGameLogFeaturesBack(GameLogFeatureDoor.LoginScreens))
			{
				return true;
			}

			using (this.PushingToView())
			{
				this.ShowKeepCharacter();
				this.View.TellLoginScreensApart = app.TellLoginScreensApart;
				this.View.LookUpCharacterNames = app.LookUpCharacterNames;
			}

			return false;
		}

		private async void SaveApplicationSettings()
		{
			if (!this.ConfirmLoginScreenSupportBack())
			{
				return;
			}

			this.CancelPendingCoalescedSave();
			this.View.CommitActiveNumericUpDown();

			if (this._uiSettingsStale)
			{
				this.PushDeferredConfigurationToUi();
			}

			// --- Setup page settings and the General page's Designer controls (always read) ---
			this._configuration.MinimizeToTray = this.View.MinimizeToTray;

			// Nothing is selected when the locale file has no such language (it is missing or can't be read): the saved language stays
			if (!string.IsNullOrEmpty(this.View.Language) && this._configuration.Language != this.View.Language) {
				this._configuration.Language = this.View.Language;
				this._lastLoadedLanguage = this.View.Language;
			}

			this._configuration.EnableClientLayoutTracking = this.View.EnableClientLayoutTracking;
			this._configuration.HideActiveClientThumbnail = this.View.HideActiveClientThumbnail;
			this._configuration.MinimizeInactiveClients = this.View.MinimizeInactiveClients;
			this._configuration.UnminimizeNextInCycle = this.View.UnminimizeNextInCycle;
			this._configuration.ShowThumbnailsAlwaysOnTop = this.View.ShowThumbnailsAlwaysOnTop;
			this._configuration.UseLazyMinimize = this.View.UseLazyMinimize;

			// The open previews and clients are told once, after the save below (ThumbnailFrameSettingsUpdated)
			bool frameSettingsChanged = false;
			if (this._configuration.PreventPreviews != this.View.PreventPreviews)
			{
				this._configuration.PreventPreviews = this.View.PreventPreviews;
				frameSettingsChanged = true;
			}

			this._configuration.HideThumbnailsOnLostFocus = this.View.HideThumbnailsOnLostFocus;
			this._configuration.LockThumbnailLocation = this.View.LockThumbnailLocation;
			this._configuration.EnablePerClientThumbnailLayouts = this.View.EnablePerClientThumbnailLayouts;

			// --- The Cores… window of the Characters page (the view holds its values whether or not it is open) ---
			this._configuration.CoreAffinity = this.View.CoreAffinity;

			// --- ProfileGeneralTabPage ---
			if (this.View.IsPageBuilt(MainForm.ProfileGeneralTab))
			{
				AnimationStyle pickedAnimationStyle = ViewAnimationStyleConverter.Convert(this.View.WindowsAnimationStyle);
				if (pickedAnimationStyle != this._shownAnimationStyle)
				{
					this._configuration.WindowsAnimationStyle = pickedAnimationStyle;
					this._configuration.WindowsAnimationStyleChosen = true;
				}

				// Minimize inactive clients may have switched the default style on or off
				if (this._configuration.EffectiveWindowsAnimationStyle != pickedAnimationStyle)
				{
					this.ShowWindowsAnimationStyle();
				}
				else
				{
					this._shownAnimationStyle = pickedAnimationStyle;
					this.View.AnimationStyleAutoSwitchHintVisible = !this._configuration.WindowsAnimationStyleChosen
						&& this._configuration.EffectiveWindowsAnimationStyle != this._configuration.WindowsAnimationStyle;
				}
				CaptionBarStyle pickedCaptionStyle = ViewCaptionBarStyleConverter.Convert(this.View.CaptionOnClientsStyle);
				if (this._configuration.CaptionOnClientsStyle != pickedCaptionStyle)
				{
					this._configuration.CaptionOnClientsStyle = pickedCaptionStyle;
					frameSettingsChanged = true;
				}
			}

			// --- ThumbnailTabPage (Previews) ---
			if (this.View.IsPageBuilt("ThumbnailTabPage"))
			{
				this._configuration.ThumbnailOpacity = (float)this.View.ThumbnailOpacity;
				this._configuration.ThumbnailSize = this.View.ThumbnailSize;
				this._configuration.ThumbnailSizeMonitor = this.View.ThumbnailSizeMonitor;
				// The lock is the Previews page's own toggle: read only once the page exists. A page not built yet holds none, and reading it
				// would write "off" over the profile's lock at every other save (the wizard writes the lock before the page is built)
				this._configuration.LockThumbnailSizeRatio = this.View.LockThumbnailSizeRatio;
				this._configuration.ThumbnailZoomEnabled = this.View.EnableThumbnailZoom;
				this._configuration.ThumbnailZoomFactor = this.View.ThumbnailZoomFactor;
				this._configuration.ThumbnailZoomAnchor = ViewZoomAnchorConverter.Convert(this.View.ThumbnailZoomAnchor);
				this._configuration.ThumbnailSnapToGrid = this.View.ThumbnailSnapToGrid;
				this._configuration.ThumbnailSnapToGridSizeX = this.View.ThumbnailSnapToGridSizeX;
				this._configuration.ThumbnailSnapToGridSizeY = this.View.ThumbnailSnapToGridSizeY;
				if (this._configuration.ShowThumbnailFrames != this.View.ShowThumbnailFrames)
				{
					this._configuration.ShowThumbnailFrames = this.View.ShowThumbnailFrames;
					frameSettingsChanged = true;
				}

				// The plain-preview color is this page's swatch, filled only by this page's push (PushPreviewsToView). it was read in
				// the Overlay page's save, which wrote the unfilled swatch over the saved color while this page was never opened
				if (this._configuration.PreventPreviewColor != this.View.PreventPreviewColor)
				{
					this._configuration.PreventPreviewColor = this.View.PreventPreviewColor;
					frameSettingsChanged = true;
				}

				// The overwrite's image, the same way: this page's own, and the previews take it as they take the colour
				if (!string.Equals(this._configuration.PreventPreviewImage ?? string.Empty, this.View.PreventPreviewImage, StringComparison.Ordinal))
				{
					this._configuration.PreventPreviewImage = this.View.PreventPreviewImage;
					frameSettingsChanged = true;
				}
			}

			// --- OverlayTabPage ---
			if (this.View.IsPageBuilt("OverlayTabPage"))
			{
				this._configuration.ActiveClientHighlightDashStyle = ViewOutlineStyleConverter.Convert(this.View.ActiveClientOutlineStyle);
				frameSettingsChanged = true;

				this._configuration.OverlayLabelAnchor = ViewZoomAnchorConverter.Convert(this.View.OverlayLabelAnchor);

				if (this._configuration.CycleGroupIndicatorAnchor != ViewZoomAnchorConverter.Convert(this.View.CycleGroupIndicatorAnchor))
				{
					this._configuration.CycleGroupIndicatorAnchor = ViewZoomAnchorConverter.Convert(this.View.CycleGroupIndicatorAnchor);
					await this._mediator.Publish(new ThumbnailCycleGroupIndicatorUpdated());
				}

				this._configuration.ShowThumbnailOverlays = this.View.ShowThumbnailOverlays;

				bool highlightChanged = (this._configuration.EnableActiveClientHighlight != this.View.EnableActiveClientHighlight) ||
										(this._configuration.ActiveClientHighlightColor != this.View.ActiveClientHighlightColor);
				this._configuration.EnableActiveClientHighlight = this.View.EnableActiveClientHighlight;
				this._configuration.ActiveClientHighlightColor = this.View.ActiveClientHighlightColor;

				if (highlightChanged)
				{
					frameSettingsChanged = true;
				}

				this._configuration.OverlayLabelColor = this.View.OverlayLabelColor;
				this._configuration.OverlayLabelFont = this.View.OverlayLabelFont;
				this._configuration.OverlayLabelOutlineColor = this.View.OverlayLabelOutlineColor;
				this._configuration.OverlayLabelOutlineSize = this.View.OverlayLabelOutlineSize;
			}

			// --- The Login screens… window of the Characters page (the view holds its values whether or not it is open) ---
			bool launcherNamesShown = KnownCharacters.LauncherNamesWanted(this._configuration.KeepCharacterAfterLogOff, this._configurationStorage.AppSettings.TellLoginScreensApart);

			if (this._configuration.ExcludeLoginScreensTogether != this.View.ExcludeLoginScreensTogether)
			{
				this._configuration.ExcludeLoginScreensTogether = this.View.ExcludeLoginScreensTogether;
				await this._mediator.Publish(new ThumbnailCycleGroupIndicatorUpdated());
			}

			// The thumbnail manager takes it up at its next refresh (see ThumbnailManager.SyncKeepCharacters). Written only where the box
			// differs from what it shows: while the game log features are refused it shows unticked, and that is not the player unticking
			// it, so the profile keeps their value. A box EVE-O showed unticked and the player left alone is never written off: if the
			// profile's value shows ticked now, the refusal was lifted since by whichever door (the wizard's box, a Yes at the Game log,
			// Dotlan, Import characters or Login screens door, or a profile import's permissions), and the box shows that value again
			bool keepLeftUnticked = !this.View.KeepCharacterAfterLogOff && !this._keepCharacterShown;
			if (keepLeftUnticked)
			{
				if (this.KeepCharacterShown())
				{
					using (this.PushingToView())
					{
						this.ShowKeepCharacter();
					}
				}
			}
			else
			{
				if (this.View.KeepCharacterAfterLogOff != this.KeepCharacterShown())
				{
					this._configuration.KeepCharacterAfterLogOff = this.View.KeepCharacterAfterLogOff;
				}

				// The box shows the player's value, so their own untick from here is read as one
				this._keepCharacterShown = this.View.KeepCharacterAfterLogOff;
			}

			// App-wide, so not in the profile but in the app settings file; written only when the player changed it
			// (the thumbnail manager takes it up at its next refresh, see ThumbnailManager.SyncLaunchRoute)
			if (this._configurationStorage.AppSettings.TellLoginScreensApart != this.View.TellLoginScreensApart)
			{
				this._configurationStorage.AppSettings.TellLoginScreensApart = this.View.TellLoginScreensApart;
				this.SaveAppSettingsOrWarn();
			}

			// Likewise app-wide (the thumbnail manager takes it up at its next refresh, see CharacterNameLookupScheduler)
			if (this._configurationStorage.AppSettings.LookUpCharacterNames != this.View.LookUpCharacterNames)
			{
				this._configurationStorage.AppSettings.LookUpCharacterNames = this.View.LookUpCharacterNames;
				this.SaveAppSettingsOrWarn();
			}

			// --- ProfilesTabPage ---
			if (this.View.IsPageBuilt("ProfilesTabPage"))
			{
				this._configuration.IconName = this.View.IconName;
			}

			this._configurationStorage.Save();

			// The Characters page lists the launcher's names (KnownCharacters.List) from the moment both settings are on, and
			// stops at once when one goes off
			if (this.View.IsPageBuilt("CharactersTabPage") && launcherNamesShown != KnownCharacters.LauncherNamesWanted(this._configuration.KeepCharacterAfterLogOff, this._configurationStorage.AppSettings.TellLoginScreensApart))
			{
				this.PushCharactersToView();
			}

			if (this.View.IsPageBuilt("ThumbnailTabPage"))
			{
				this.View.RefreshZoomSettings();
			}

			this.UpdateAdvancedOptionsDifferenceCount();

			if (frameSettingsChanged)
			{
				await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			}

			await this._mediator.Send(new SaveConfiguration());
		}

		private async void ScheduleCoalescedApplicationSettingsSave()
		{
			this.View.CommitActiveNumericUpDown();

			if (this.View.IsPageBuilt("ThumbnailTabPage"))
			{
				this._configuration.ThumbnailOpacity = (float)this.View.ThumbnailOpacity;
				this._configuration.ThumbnailZoomFactor = this.View.ThumbnailZoomFactor;
				this._configuration.ThumbnailSnapToGridSizeX = this.View.ThumbnailSnapToGridSizeX;
				this._configuration.ThumbnailSnapToGridSizeY = this.View.ThumbnailSnapToGridSizeY;
				this._configuration.ShowThumbnailFrames = this.View.ShowThumbnailFrames;
				// One publish for the frames, whether or not that setting changed (ThumbnailManager.UpdateThumbnailFrames reads them all)
				this.View.RefreshZoomSettings();
				await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			}

			if (this.View.IsPageBuilt("OverlayTabPage"))
			{
				this._configuration.OverlayLabelOutlineSize = this.View.OverlayLabelOutlineSize;
			}

			this.UpdateAdvancedOptionsDifferenceCount();
			this.ScheduleCoalescedConfigurationSave();
		}
	}
}
