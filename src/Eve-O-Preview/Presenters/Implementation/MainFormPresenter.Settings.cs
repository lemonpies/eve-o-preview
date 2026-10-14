using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters.Implementation;
using EveOPreview.View;
using System;
using System.Drawing;

namespace EveOPreview.Presenters
{
    public partial class MainFormPresenter
    {
        // loadFile: false when the storage has applied the profile file already (the file watcher's reload)
        private void LoadApplicationSettings(bool loadFile = true)
        {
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
            }


			string language = !string.IsNullOrEmpty(this._configuration.Language) ? this._configuration.Language : "en-US";
			if (!string.Equals(language, this._lastLoadedLanguage, StringComparison.OrdinalIgnoreCase))
			{
				LocalizationExtensions.SetLanguage(language);
				this.View.InitializeLanguageControls();
				this._lastLoadedLanguage = language;
			}

			this.View.Language = this._configuration.Language;	
            // Before the rows: they show another program's entry by its label
            this.PushOtherProgramsToView();
            // Before the theme, so the rows it rebuilds get the theme too
            this.RefreshThumbnailDescriptions();
			if (!this._lastLoadedDarkMode.HasValue || this._lastLoadedDarkMode.Value != this._configuration.DarkMode)
			{
				this.View.ApplyTheme(this._configuration.DarkMode);
				this._lastLoadedDarkMode = this._configuration.DarkMode;
			}
            this.View.MinimizeToTray = this._configuration.MinimizeToTray;

			this.View.ThumbnailOpacity = this._configuration.ThumbnailOpacity;

			this.View.EnableClientLayoutTracking = this._configuration.EnableClientLayoutTracking;
			this.View.HideActiveClientThumbnail = this._configuration.HideActiveClientThumbnail;
			this.View.MinimizeInactiveClients = this._configuration.MinimizeInactiveClients;
			this.View.UnminimizeNextInCycle = this._configuration.UnminimizeNextInCycle;
			this.View.UnminimizeNextInCycleDepth = this._configuration.UnminimizeNextInCycleDepth;
			this.View.PriorityBoostFrontGpu = this._configuration.PriorityBoostFrontGpu;
			this.View.CoreAffinity = this._configuration.CoreAffinity;
			this.View.CaptionOnClientsStyle = ViewCaptionBarStyleConverter.Convert(this._configuration.CaptionOnClientsStyle);
			this.ShowWindowsAnimationStyle();
			this.View.ActiveClientOutlineStyle = ViewOutlineStyleConverter.Convert(this._configuration.ActiveClientHighlightDashStyle);
			this.View.ShowThumbnailsAlwaysOnTop = this._configuration.ShowThumbnailsAlwaysOnTop;
            this.View.UseLazyMinimize = this._configuration.UseLazyMinimize;
			this.View.PreventPreviews = this._configuration.PreventPreviews;
			this.View.HideThumbnailsOnLostFocus = this._configuration.HideThumbnailsOnLostFocus;
			this.View.EnablePerClientThumbnailLayouts = this._configuration.EnablePerClientThumbnailLayouts;

            this.View.SetThumbnailSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
            this.View.ThumbnailSize = this._configuration.ThumbnailSize;

            this.View.EnableThumbnailZoom = this._configuration.ThumbnailZoomEnabled;
            this.View.ThumbnailZoomFactor = this._configuration.ThumbnailZoomFactor;
            this.View.ThumbnailZoomAnchor = ViewZoomAnchorConverter.Convert(this._configuration.ThumbnailZoomAnchor);
            this.View.OverlayLabelAnchor = ViewZoomAnchorConverter.Convert(this._configuration.OverlayLabelAnchor);
            this.View.CycleGroupIndicatorAnchor = ViewZoomAnchorConverter.Convert(this._configuration.CycleGroupIndicatorAnchor);
            this.View.ExcludeLoginScreensTogether = this._configuration.ExcludeLoginScreensTogether;
            this.View.KeepCharacterAfterLogOff = this._configuration.KeepCharacterAfterLogOff;
            this.View.TellLoginScreensApart = this._configurationStorage.AppSettings.TellLoginScreensApart;
            this.View.LookUpCharacterNames = this._configurationStorage.AppSettings.LookUpCharacterNames;

            this.View.ShowThumbnailOverlays = this._configuration.ShowThumbnailOverlays;
            this.View.ShowThumbnailFrames = this._configuration.ShowThumbnailFrames;
            this.View.LockThumbnailLocation = this._configuration.LockThumbnailLocation;
            this.View.ThumbnailSnapToGrid = this._configuration.ThumbnailSnapToGrid;
            this.View.ThumbnailSnapToGridSizeX = this._configuration.ThumbnailSnapToGridSizeX;
            this.View.ThumbnailSnapToGridSizeY = this._configuration.ThumbnailSnapToGridSizeY;
            this.View.EnableActiveClientHighlight = this._configuration.EnableActiveClientHighlight;
            this.View.ActiveClientHighlightColor = this._configuration.ActiveClientHighlightColor;
            this.View.PreventPreviewColor = this._configuration.PreventPreviewColor;

			this.View.OverlayLabelColor = this._configuration.OverlayLabelColor;
			this.View.OverlayLabelFont = this._configuration.OverlayLabelFont;
			this.View.OverlayLabelOutlineColor = this._configuration.OverlayLabelOutlineColor;
			this.View.OverlayLabelOutlineSize = this._configuration.OverlayLabelOutlineSize;

			this.View.IconName = this._configuration.IconName;

            this.PushCycleGroupsToView();
		}

        // Sets the window's animation style list to the style in effect, and remembers it as shown
        private void ShowWindowsAnimationStyle()
        {
            this._shownAnimationStyle = this._configuration.EffectiveWindowsAnimationStyle;
            this.View.WindowsAnimationStyle = ViewAnimationStyleConverter.Convert(this._shownAnimationStyle);
        }

        // The style in effect changed by itself (the refresh-minimized or minimize-all hotkey was used for the first
        // time, see EffectiveWindowsAnimationStyle): show it. May be called on any thread.
        public void UpdateWindowsAnimationStyle()
        {
            this._dispatcher.BeginInvoke(new Action(() =>
            {
                using IDisposable push = this.PushingToView();
                this.ShowWindowsAnimationStyle();
            }));
        }

        private async void SaveApplicationSettings()
        {
            if (this._uiSettingsStale)
            {
                this.PushDeferredConfigurationToUi();
            }

            // The list shows the style in effect; one the user picks there is kept as their choice from then on. Compared
            // with the style the list was set to, not the one in effect now: that one can change by itself (the
            // refresh-minimized or minimize-all hotkey), and the list showing the old one isn't a pick.
            AnimationStyle pickedAnimationStyle = ViewAnimationStyleConverter.Convert(this.View.WindowsAnimationStyle);
            if (pickedAnimationStyle != this._shownAnimationStyle)
            {
                this._configuration.WindowsAnimationStyle = pickedAnimationStyle;
                this._configuration.WindowsAnimationStyleChosen = true;
            }

            this._configuration.MinimizeToTray = this.View.MinimizeToTray;

			this._configuration.ThumbnailOpacity = (float)this.View.ThumbnailOpacity;

			// Nothing is selected when the locale file has no such language (it is missing or can't be read): the saved language stays
			if (!string.IsNullOrEmpty(this.View.Language) && this._configuration.Language != this.View.Language) {
				this._configuration.Language = this.View.Language;
				this._lastLoadedLanguage = this.View.Language;
			}

			this._configuration.EnableClientLayoutTracking = this.View.EnableClientLayoutTracking;
			this._configuration.HideActiveClientThumbnail = this.View.HideActiveClientThumbnail;
			this._configuration.MinimizeInactiveClients = this.View.MinimizeInactiveClients;
			this._configuration.UnminimizeNextInCycle = this.View.UnminimizeNextInCycle;
			this._configuration.UnminimizeNextInCycleDepth = this.View.UnminimizeNextInCycleDepth;
			this._configuration.PriorityBoostFrontGpu = this.View.PriorityBoostFrontGpu;
			this._configuration.CoreAffinity = this.View.CoreAffinity;

			// Minimize inactive clients may have switched the default style on or off
			if (this._configuration.EffectiveWindowsAnimationStyle != pickedAnimationStyle)
			{
				this.ShowWindowsAnimationStyle();
			}
			else
			{
				this._shownAnimationStyle = pickedAnimationStyle;
			}
			this._configuration.CaptionOnClientsStyle = ViewCaptionBarStyleConverter.Convert(this.View.CaptionOnClientsStyle);
			this._configuration.ActiveClientHighlightDashStyle = ViewOutlineStyleConverter.Convert(this.View.ActiveClientOutlineStyle);
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());

			this._configuration.ShowThumbnailsAlwaysOnTop = this.View.ShowThumbnailsAlwaysOnTop;
            this._configuration.UseLazyMinimize = this.View.UseLazyMinimize;

            if (this._configuration.PreventPreviews != this.View.PreventPreviews)
            {
                this._configuration.PreventPreviews = this.View.PreventPreviews;
                await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
            }

            this._configuration.HideThumbnailsOnLostFocus = this.View.HideThumbnailsOnLostFocus;
            this._configuration.EnablePerClientThumbnailLayouts = this.View.EnablePerClientThumbnailLayouts;

            this._configuration.ThumbnailSize = this.View.ThumbnailSize;

            this._configuration.ThumbnailZoomEnabled = this.View.EnableThumbnailZoom;
            this._configuration.ThumbnailZoomFactor = this.View.ThumbnailZoomFactor;
            this._configuration.ThumbnailZoomAnchor = ViewZoomAnchorConverter.Convert(this.View.ThumbnailZoomAnchor);
            this._configuration.OverlayLabelAnchor = ViewZoomAnchorConverter.Convert(this.View.OverlayLabelAnchor);

            if (this._configuration.CycleGroupIndicatorAnchor != ViewZoomAnchorConverter.Convert(this.View.CycleGroupIndicatorAnchor))
            {
                this._configuration.CycleGroupIndicatorAnchor = ViewZoomAnchorConverter.Convert(this.View.CycleGroupIndicatorAnchor);
                await this._mediator.Publish(new ThumbnailCycleGroupIndicatorUpdated());
            }

            if (this._configuration.ExcludeLoginScreensTogether != this.View.ExcludeLoginScreensTogether)
            {
                this._configuration.ExcludeLoginScreensTogether = this.View.ExcludeLoginScreensTogether;
                await this._mediator.Publish(new ThumbnailCycleGroupIndicatorUpdated());
            }

            // The thumbnail manager takes it up at its next refresh (see ThumbnailManager.SyncKeepCharacters)
            this._configuration.KeepCharacterAfterLogOff = this.View.KeepCharacterAfterLogOff;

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

            this._configuration.ShowThumbnailOverlays = this.View.ShowThumbnailOverlays;
            if (this._configuration.ShowThumbnailFrames != this.View.ShowThumbnailFrames)
            {
                this._configuration.ShowThumbnailFrames = this.View.ShowThumbnailFrames;
                await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
            }

            this._configuration.LockThumbnailLocation = this.View.LockThumbnailLocation;
            this._configuration.ThumbnailSnapToGrid = this.View.ThumbnailSnapToGrid;
            this._configuration.ThumbnailSnapToGridSizeX = this.View.ThumbnailSnapToGridSizeX;
            this._configuration.ThumbnailSnapToGridSizeY = this.View.ThumbnailSnapToGridSizeY;

            bool highlightChanged = (this._configuration.EnableActiveClientHighlight != this.View.EnableActiveClientHighlight) ||
                                    (this._configuration.ActiveClientHighlightColor != this.View.ActiveClientHighlightColor);
            this._configuration.EnableActiveClientHighlight = this.View.EnableActiveClientHighlight;
            this._configuration.ActiveClientHighlightColor = this.View.ActiveClientHighlightColor;

            if (highlightChanged)
            {
                await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
            }

            if (this._configuration.PreventPreviewColor != this.View.PreventPreviewColor)
            {
                this._configuration.PreventPreviewColor = this.View.PreventPreviewColor;
                await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
            }

			this._configuration.OverlayLabelColor = this.View.OverlayLabelColor;
			this._configuration.OverlayLabelFont = this.View.OverlayLabelFont;
			this._configuration.OverlayLabelOutlineColor = this.View.OverlayLabelOutlineColor;
			this._configuration.OverlayLabelOutlineSize = this.View.OverlayLabelOutlineSize;

            this._configuration.IconName = this.View.IconName;

            this._configurationStorage.Save();

            this.View.RefreshZoomSettings();

            await this._mediator.Send(new SaveConfiguration());
        }
    }
}
