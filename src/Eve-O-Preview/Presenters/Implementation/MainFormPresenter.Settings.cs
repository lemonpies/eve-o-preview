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

			// The tray menu asks as it opens: a switch with the window hidden refreshes no view
			this.View.TrayProfilesRequested = () => (this._configurationStorage.GetProfileNames(), this._configurationStorage.ActiveProfileName);

			if (loadFile)
			{
				this._configurationStorage.Load();
			}

			string language = !string.IsNullOrEmpty(this._configuration.Language) ? this._configuration.Language : "en-US";
			if (!string.Equals(language, this._lastLoadedLanguage, StringComparison.OrdinalIgnoreCase))
			{
				LocalizationExtensions.SetLanguage(language);
				this.View.InitializeLanguageControls();
				this._lastLoadedLanguage = language;
			}

			// After the language is set, so the notice is in the profile's language
			if (loadFile)
			{
				if (this._configurationStorage.ActiveProfileCorruptedAtStart)
				{
					this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("ProfileCorrupted", "Could not load profile \"{0}\". Moved to .bad and started with defaults.", this._configurationStorage.ActiveProfileName));
				}
				else if (this._configurationStorage.ActiveProfileUnreadableAtStart)
				{
					this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("ProfileUnreadable", "Profile \"{0}\" couldn't be read; using defaults until restart.", this._configurationStorage.ActiveProfileName));
				}
			}

			this.View.Language = this._configuration.Language;
			this.View.MinimizeToTray = this._configuration.MinimizeToTray;
			this.View.StartMinimized = this._configuration.StartMinimized;
			this.View.MinimizeInsteadOfClosing = this._configuration.MinimizeInsteadOfClosing;
			// The Setup page's two lists: the profile's caption bar style, and the animation style in effect
			this.View.CaptionOnClientsStyle = ViewCaptionBarStyleConverter.Convert(this._configuration.CaptionOnClientsStyle);
			this.ShowWindowsAnimationStyle();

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


			this.PushPreviewsToView();
			this.PushOverlayToView();
			this.PushProfileGeneralToView();
			// The windows of the Characters page hold no state of their own: their values are pushed whether or not one is open
			this.PushPopupsToView();
			this.PushGameLogToView();
			// The card's box is kept whether or not the Intel page is built, and the button's window follows the profile
			this.PushIntelFocusToView();
			this.PushIntelButtonToView();
			this.PushDotlanButtonToView();
			// The drawn Cycle groups and Characters pages keep the rows pushed last and show them when they are built
			this.PushCycleGroupsToView();
			this.PushCharactersToView();
		}

		// The animation style the Setup page's Animation bar shows: the one in effect (EffectiveWindowsAnimationStyle), remembered as shown so a save
		// tells a pick from what was shown
		private AnimationStyle _shownAnimationStyle;

		private void ShowWindowsAnimationStyle()
		{
			this._shownAnimationStyle = this._configuration.EffectiveWindowsAnimationStyle;
			this.View.WindowsAnimationStyle = ViewAnimationStyleConverter.Convert(this._shownAnimationStyle);
		}

		// The Login screens… window's Tell login screens apart box, ticked by the player while the game log features are refused, asks first. No
		// unticks it again and saves nothing; a coalesced edit still waiting is left to its own timer. The box is compared with what it was last
		// shown with (_tellLoginScreensApartShown, unticked while the features are refused); a window whose values are stale shows no tick of the
		// player's. The wizard's box asks before it writes through this save (WizardChooseLogin), so nothing is asked twice
		private bool ConfirmTellLoginScreensApartBack()
		{
			bool switchedOn = !this._uiSettingsStale && this.View.TellLoginScreensApart && !this._tellLoginScreensApartShown;
			if (!switchedOn || this.ConfirmGameLogFeaturesBack())
			{
				return true;
			}

			using (this.PushingToView())
			{
				this.ShowTellLoginScreensApart();
			}

			return false;
		}

		private async void SaveApplicationSettings()
		{
			if (!this.ConfirmTellLoginScreensApartBack())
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
			this._configuration.StartMinimized = this.View.StartMinimized;
			this._configuration.MinimizeInsteadOfClosing = this.View.MinimizeInsteadOfClosing;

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

			// --- The Setup page's Caption bar and Animation (the profile's) ---
			// A style picked other than the one shown is stored and counts as chosen; the bar then shows the style in effect, which Minimize
			// inactive clients may have switched
			AnimationStyle pickedAnimationStyle = ViewAnimationStyleConverter.Convert(this.View.WindowsAnimationStyle);
			if (pickedAnimationStyle != this._shownAnimationStyle)
			{
				this._configuration.WindowsAnimationStyle = pickedAnimationStyle;
				this._configuration.WindowsAnimationStyleChosen = true;
			}

			using (this.PushingToView())
			{
				this.ShowWindowsAnimationStyle();
			}

			CaptionBarStyle pickedCaptionStyle = ViewCaptionBarStyleConverter.Convert(this.View.CaptionOnClientsStyle);
			if (this._configuration.CaptionOnClientsStyle != pickedCaptionStyle)
			{
				this._configuration.CaptionOnClientsStyle = pickedCaptionStyle;
				frameSettingsChanged = true;
			}

			this._configuration.HideThumbnailsOnLostFocus = this.View.HideThumbnailsOnLostFocus;
			this._configuration.LockThumbnailLocation = this.View.LockThumbnailLocation;
			this._configuration.EnablePerClientThumbnailLayouts = this.View.EnablePerClientThumbnailLayouts;

			// --- ThumbnailTabPage (Previews) ---
			this._configuration.ThumbnailOpacity = (float)this.View.ThumbnailOpacity;
			bool previewSizeEdited = this.PreviewSizeDiffersFromView();
			this._configuration.ThumbnailSize = this.View.ThumbnailSize;
			this._configuration.ThumbnailSizeMonitor = this.View.ThumbnailSizeMonitor;
				this._configuration.LockThumbnailSizeRatio = this.View.LockThumbnailSizeRatio;
			this._configuration.ThumbnailZoomEnabled = this.View.EnableThumbnailZoom;
			this._configuration.ThumbnailZoomFactor = this.View.ThumbnailZoomFactor;
			this._configuration.ThumbnailZoomAnchor = ViewZoomAnchorConverter.Convert(this.View.ThumbnailZoomAnchor);
			this._configuration.ThumbnailSnapToGrid = this.View.ThumbnailSnapToGrid;

			// The page's values are the window's own, pushed at every load (PushPreviewsToView, PushOverlayToView), so a save reads them
			// whether or not the page was ever shown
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

			// --- The Previews page's Overlay components ---
			OutlineStyle dashStyle = ViewOutlineStyleConverter.Convert(this.View.ActiveClientOutlineStyle);
			if (this._configuration.ActiveClientHighlightDashStyle != dashStyle)
			{
				this._configuration.ActiveClientHighlightDashStyle = dashStyle;
				frameSettingsChanged = true;
			}

			// A component's place: one of the nine anchors in its anchor key, any other in its place key (ThumbnailConfiguration.Stored)
			(ZoomAnchor anchor, PartPlace? place) = ThumbnailConfiguration.Stored(this.View.OverlayLabelPlace, this._configuration.OverlayLabelAnchor);
			if (this._configuration.OverlayLabelAnchor != anchor || !Nullable.Equals(this._configuration.OverlayLabelPlace, place))
			{
				this._configuration.OverlayLabelAnchor = anchor;
				this._configuration.OverlayLabelPlace = place;
				frameSettingsChanged = true;
			}

			if (this._configuration.ShowThumbnailOverlays != this.View.ShowThumbnailOverlays)
			{
				this._configuration.ShowThumbnailOverlays = this.View.ShowThumbnailOverlays;
				frameSettingsChanged = true;
			}

			bool highlightChanged = (this._configuration.EnableActiveClientHighlight != this.View.EnableActiveClientHighlight) ||
									(this._configuration.ActiveClientHighlightColor != this.View.ActiveClientHighlightColor);
			this._configuration.EnableActiveClientHighlight = this.View.EnableActiveClientHighlight;
			this._configuration.ActiveClientHighlightColor = this.View.ActiveClientHighlightColor;

			if (highlightChanged)
			{
				frameSettingsChanged = true;
			}

			// The label's font and its two colours, as the character name's look
			if (!object.Equals(this._configuration.OverlayLabelFont, this.View.OverlayLabelFont)
				|| this._configuration.OverlayLabelColor != this.View.OverlayLabelColor
				|| this._configuration.OverlayLabelOutlineColor != this.View.OverlayLabelOutlineColor)
			{
				frameSettingsChanged = true;
			}

			this._configuration.OverlayLabelColor = this.View.OverlayLabelColor;
			this._configuration.OverlayLabelFont = this.View.OverlayLabelFont;
			this._configuration.OverlayLabelOutlineColor = this.View.OverlayLabelOutlineColor;
			this._configuration.OverlayLabelOutlineSize = this.View.OverlayLabelOutlineSize;

			// --- The Login screens… window of the Characters page (the view holds its values whether or not it is open) ---
			bool launcherNamesShown = KnownCharacters.LauncherNamesWanted(this._configuration.KeepCharacterAfterLogOff, this._configurationStorage.AppSettings.TellLoginScreensApart);

			if (this._configuration.ExcludeLoginScreensTogether != this.View.ExcludeLoginScreensTogether)
			{
				this._configuration.ExcludeLoginScreensTogether = this.View.ExcludeLoginScreensTogether;
				await this._mediator.Publish(new ThumbnailCycleGroupIndicatorUpdated());
			}

			// The thumbnail manager takes it up at its next refresh (see ThumbnailManager.SyncKeepCharacters)
			this._configuration.KeepCharacterAfterLogOff = this.View.KeepCharacterAfterLogOff;

			// App-wide, so not in the profile but in the app settings file; written only when the player changed the box from what it was last
			// shown with (the thumbnail manager takes it up at its next refresh, see ThumbnailManager.SyncLaunchRoute). A settings file locked
			// at the start gives its value after the box was shown (AppSettings.Save): a box left alone never writes over that value, it shows it
			if (this.View.TellLoginScreensApart != this._tellLoginScreensApartShown)
			{
				this._tellLoginScreensApartShown = this.View.TellLoginScreensApart;
				this._configurationStorage.AppSettings.TellLoginScreensApart = this.View.TellLoginScreensApart;
				this.SaveAppSettingsOrWarn();
			}
			else if (this.TellLoginScreensApartValue() != this.View.TellLoginScreensApart)
			{
				using (this.PushingToView())
				{
					this.ShowTellLoginScreensApart();
				}
			}

			// The active profile's icon, from the drawn Profiles page, which is always there
			this._configuration.IconName = this.View.IconName;

			this._configurationStorage.Save();

			// The Characters page lists the launcher's names (KnownCharacters.List) from the moment both settings are on, and
			// stops at once when one goes off
			if (launcherNamesShown != KnownCharacters.LauncherNamesWanted(this._configuration.KeepCharacterAfterLogOff, this._configurationStorage.AppSettings.TellLoginScreensApart))
			{
				this.PushCharactersToView();
			}

			this.View.RefreshZoomSettings();

			await this.NotePreviewSizeChosen(previewSizeEdited);

			if (frameSettingsChanged)
			{
				await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			}

			await this._mediator.Send(new SaveConfiguration());
		}

		private async void ScheduleCoalescedApplicationSettingsSave()
		{
			this.View.CommitActiveNumericUpDown();

			// The previews read the opacity, the zoom factor and the outline's size themselves; only the font is told
			bool frameSettingsChanged = !object.Equals(this._configuration.OverlayLabelFont, this.View.OverlayLabelFont);
			this._configuration.ThumbnailOpacity = (float)this.View.ThumbnailOpacity;
			this._configuration.ThumbnailZoomFactor = this.View.ThumbnailZoomFactor;
			// The Character name's Size slider and the Shape list's monitor and ratio lock rest here too, as SaveApplicationSettings writes them
			this._configuration.OverlayLabelFont = this.View.OverlayLabelFont;
			this._configuration.OverlayLabelOutlineSize = this.View.OverlayLabelOutlineSize;
			bool previewShapeEdited = this.PreviewShapeDiffersFromView();
			this._configuration.ThumbnailSizeMonitor = this.View.ThumbnailSizeMonitor;
			this._configuration.LockThumbnailSizeRatio = this.View.LockThumbnailSizeRatio;
			this.View.RefreshZoomSettings();
			await this.NotePreviewSizeChosen(previewShapeEdited);
			if (frameSettingsChanged)
			{
				await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			}

			this.ScheduleCoalescedConfigurationSave();
		}
	}
}
