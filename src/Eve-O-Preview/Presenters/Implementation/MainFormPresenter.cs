using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters.Implementation;
using EveOPreview.Properties;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using MediatR;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Threading;

namespace EveOPreview.Presenters
{
    public class MainFormPresenter : Presenter<IMainFormView>, IMainFormPresenter
    {
        #region Private constants
        private const string FORUM_URL = @"https://forums.eveonline.com/t/eve-o-preview-v8-0-2-0";
        #endregion

        #region Private fields
        private readonly IMediator _mediator;
        private readonly IThumbnailConfiguration _configuration;
        private readonly IConfigurationStorage _configurationStorage;
        private readonly IDictionary<string, IThumbnailDescription> _descriptionsCache;
        // The profile hotkeys registered, by profile (see SyncProfileHotkeys)
        private readonly Dictionary<string, HotkeyHandler> _profileHotkeyHandlers = new Dictionary<string, HotkeyHandler>(StringComparer.OrdinalIgnoreCase);
        private bool _suppressSizeNotifications;
        private int _viewPushDepth;
        // The animation style the window's list was last set to (see SaveApplicationSettings)
        private AnimationStyle _shownAnimationStyle;
        private readonly Dispatcher _dispatcher;

        private bool _exitApplication;
        #endregion

        public MainFormPresenter(IApplicationController controller, IMainFormView view, IMediator mediator, IThumbnailConfiguration configuration, IConfigurationStorage configurationStorage)
            : base(controller, view)
        {
            this._mediator = mediator;
            this._configuration = configuration;
            this._configurationStorage = configurationStorage;

            this._descriptionsCache = new Dictionary<string, IThumbnailDescription>();

            this._suppressSizeNotifications = false;
            this._exitApplication = false;

            // The presenter is created on the UI thread, as the storage is: the storage raises its reload there too
            this._dispatcher = Dispatcher.CurrentDispatcher;
            this._configurationStorage.ConfigurationReloaded += this.OnConfigurationReloaded;

            this.View.FormActivated = this.Activate;
            this.View.FormMinimized = this.Minimize;
            this.View.FormCloseRequested = this.Close;
            this.View.ApplicationSettingsChanged = this.UserEdit(this.SaveApplicationSettings);
            this.View.ThumbnailsSizeChanged = this.UserEdit(this.UpdateThumbnailsSize);
            this.View.ThumbnailStateChanged = this.UserEdit<string>(this.UpdateThumbnailState);
            this.View.DocumentationLinkActivated = this.OpenDocumentationLink;
            this.View.ApplicationExitRequested = this.ExitApplication;
            this.View.ClientHotkeyChanged = this.UserEdit<string, Keys>(this.SaveClientHotkey);
            this.View.CycleGroupSelected = this.UserEdit<int>(this.SelectCycleGroup);
            this.View.CycleGroupAddRequested = this.AddCycleGroup;
            this.View.CycleGroupRemoveRequested = this.RemoveCycleGroup;
            this.View.CycleGroupRenameRequested = this.RenameCycleGroup;
            this.View.CycleGroupHotkeyChanged = this.UserEdit<int, bool, Keys>(this.SaveCycleGroupHotkey);
            this.View.CycleGroupMembershipChanged = this.UserEdit<int, string, bool>(this.SaveCycleGroupMembership);
            this.View.CycleGroupMembershipRenumberRequested = this.UserEdit<int, List<string>>(this.RenumberCycleGroupMembership);
            this.View.CycleGroupKeepPlaceChanged = this.UserEdit<int, bool>(this.SaveCycleGroupKeepPlace);
            this.View.PushSelectedCycleGroupDetailRequested = this.PushSelectedCycleGroupDetail;
			this.View.MinimizeAllHotkeyChanged = this.UserEdit<Keys>(this.SaveMinimizeAllHotkey);
			this.View.RefreshAllHotkeyChanged = this.UserEdit<Keys>(this.SaveRefreshAllHotkey);
			this.View.HideAllPreviewsHotkeyChanged = this.UserEdit<Keys>(this.SaveToggleHideAllPreviewsHotkey);
			this.View.ToggleHotkeysHotkeyChanged = this.UserEdit<Keys>(this.SaveToggleHotkeysHotkey);
			this.View.HotkeysOffSettingsChanged = this.UserEdit<bool, bool>(this.SaveHotkeysOffSettings);
			this.View.ProfileActivateRequested = this.ActivateProfile;
            this.View.ProfileNewRequested = this.CreateProfile;
            this.View.ProfileSaveRequested = this.SaveCurrentProfile;
            this.View.ProfileDeleteRequested = this.DeleteProfile;
            this.View.ProfileResetRequested = this.ResetProfileToDefaults;
            this.View.ProfileExportRequested = this.ExportConfiguration;
            this.View.ProfileImportRequested = this.ImportConfiguration;
            this.View.ProfileSelected = this.SelectProfile;
            this.View.ProfileHotkeyChanged = this.UserEdit<string, Keys>(this.SaveProfileHotkey);
            this.View.ProfileCleanupRequested = this.CleanupSavedWindowNames;
            this.View.ThemeChanged = this.UserEdit<bool>(this.ChangeTheme);

            using (this.PushingToView())
            {
                this.View.IconName = this._configuration.IconName;
            }
        }

        // Pushing configuration into the view makes its controls raise their change events, the same
        // events a user edit raises. The handlers of those events copy the view into the configuration
        // and save it, so one running in the middle of a push would save a mix of the new values and the
        // ones the view still shows, e.g. over the profile just switched to. They are therefore wired
        // through UserEdit and do nothing while a push runs; a push starts with PushingToView.
        private IDisposable PushingToView()
        {
            this._viewPushDepth++;
            return new ViewPush(this);
        }

        private sealed class ViewPush : IDisposable
        {
            private MainFormPresenter _presenter;

            public ViewPush(MainFormPresenter presenter)
            {
                this._presenter = presenter;
            }

            public void Dispose()
            {
                if (this._presenter != null)
                {
                    this._presenter._viewPushDepth--;
                    this._presenter = null;
                }
            }
        }

        private Action UserEdit(Action handler) =>
            () => { if (this._viewPushDepth == 0) handler(); };

        private Action<T> UserEdit<T>(Action<T> handler) =>
            (a) => { if (this._viewPushDepth == 0) handler(a); };

        private Action<T1, T2> UserEdit<T1, T2>(Action<T1, T2> handler) =>
            (a, b) => { if (this._viewPushDepth == 0) handler(a, b); };

        private Action<T1, T2, T3> UserEdit<T1, T2, T3>(Action<T1, T2, T3> handler) =>
            (a, b, c) => { if (this._viewPushDepth == 0) handler(a, b, c); };

        private void Activate()
        {
            this._suppressSizeNotifications = true;
            this.LoadApplicationSettings();
            // Before StartService registers the active profile's own hotkeys
            this.SyncProfileHotkeys();

            this.RefreshProfilesView();

            // Restore the window position/state saved on last exit (startup only — not on profile switch).
            this.View.RestoreWindowPlacement(this._configuration.MainWindowLocation, this._configuration.MainWindowMinimized);

            this.View.SetDocumentationUrl(MainFormPresenter.FORUM_URL);
            this.View.SetVersionInfo(this.GetApplicationVersion());
            if (this._configuration.MinimizeToTray)
            {
                this.View.Minimize();
            }

            this._mediator.Send(new StartService());
            this._suppressSizeNotifications = false;
        }

        private void Minimize()
        {
            if (!this._configuration.MinimizeToTray)
            {
                return;
            }

            this.View.Hide();
        }

        private void Close(ViewCloseRequest request)
        {
            if (this._exitApplication || !this.View.MinimizeToTray)
            {
                this._mediator.Send(new StopService()).Wait();

                // Remember where/how the window was when closed so we can reopen there.
                // (The live config already reflects any external edits via hot-reload, so this
                // targeted save does not clobber hand edits.)
                this._configuration.MainWindowLocation = this.View.CurrentWindowLocation;
                this._configuration.MainWindowMinimized = this.View.IsCurrentlyMinimized;
                this._configurationStorage.Save();

                request.Allow = true;
                return;
            }

            request.Allow = false;
            this.View.Minimize();
        }

        private async void UpdateThumbnailsSize()
        {
            if (!this._suppressSizeNotifications)
            {
                this.SaveApplicationSettings();
                await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
            }
        }

        // loadFile: false when the storage has applied the profile file already (the file watcher's reload)
        private void LoadApplicationSettings(bool loadFile = true)
        {
            using IDisposable push = this.PushingToView();

            if (loadFile)
            {
                this._configurationStorage.Load();
            }


			if (!string.IsNullOrEmpty(this._configuration.Language) && this._configuration.Language != "en-US")
			{
				LocalizationExtensions.SetLanguage(this._configuration.Language);
			}
			this.View.InitializeLanguageControls();

			this.View.Language = this._configuration.Language;	
            // Before the theme, so the rows it rebuilds get the theme too
            this.RefreshThumbnailDescriptions();
            this.View.ApplyTheme(this._configuration.DarkMode);
            this.View.MinimizeToTray = this._configuration.MinimizeToTray;

			this.View.ThumbnailOpacity = this._configuration.ThumbnailOpacity;

			this.View.EnableClientLayoutTracking = this._configuration.EnableClientLayoutTracking;
			this.View.HideActiveClientThumbnail = this._configuration.HideActiveClientThumbnail;
			this.View.MinimizeInactiveClients = this._configuration.MinimizeInactiveClients;
			this.View.UnminimizeNextInCycle = this._configuration.UnminimizeNextInCycle;
			this.View.UnminimizeNextInCycleDepth = this._configuration.UnminimizeNextInCycleDepth;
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

			if (this._configuration.Language != this.View.Language) {
				this._configuration.Language = this.View.Language;
			}

			this._configuration.EnableClientLayoutTracking = this.View.EnableClientLayoutTracking;
			this._configuration.HideActiveClientThumbnail = this.View.HideActiveClientThumbnail;
			this._configuration.MinimizeInactiveClients = this.View.MinimizeInactiveClients;
			this._configuration.UnminimizeNextInCycle = this.View.UnminimizeNextInCycle;
			this._configuration.UnminimizeNextInCycleDepth = this.View.UnminimizeNextInCycleDepth;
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

            this._configuration.EnableActiveClientHighlight = this.View.EnableActiveClientHighlight;
            this._configuration.ActiveClientHighlightColor = this.View.ActiveClientHighlightColor;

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


        public void AddThumbnails(IList<string> thumbnailTitles)
        {
            IList<IThumbnailDescription> descriptions = new List<IThumbnailDescription>(thumbnailTitles.Count);

            lock (this._descriptionsCache)
            {
                foreach (string title in thumbnailTitles)
                {
                    IThumbnailDescription description = this.CreateThumbnailDescription(title);
                    this._descriptionsCache[title] = description;

                    descriptions.Add(description);
                }
            }

            // A push: the list ticks the row of a title whose preview is hidden, which raises its check event, and that
            // saved the profile again each time such a window appeared or showed that title again
            using (this.PushingToView())
            {
                this.View.AddThumbnails(descriptions);
            }
        }

        public void RemoveThumbnails(IList<string> thumbnailTitles)
        {
            IList<IThumbnailDescription> descriptions = new List<IThumbnailDescription>(thumbnailTitles.Count);

            lock (this._descriptionsCache)
            {
                foreach (string title in thumbnailTitles)
                {
                    if (!this._descriptionsCache.TryGetValue(title, out IThumbnailDescription description))
                    {
                        continue;
                    }

                    this._descriptionsCache.Remove(title);
                    descriptions.Add(description);
                }
            }

            this.View.RemoveThumbnails(descriptions);
        }

        // The client list (thumbnail on/off) and the per-client hotkey rows are built when a client appears, from the
        // configuration of that moment. After a profile switch, Reset to Defaults or a reload of the profile file they
        // are rebuilt from the configuration loaded. Runs within a push: the list's check event, which also changes the
        // description it shows, saves nothing then.
        private void RefreshThumbnailDescriptions()
        {
            IList<IThumbnailDescription> shown;
            IList<IThumbnailDescription> loaded;

            lock (this._descriptionsCache)
            {
                shown = this._descriptionsCache.Values.ToList();
                if (shown.All(description => (description.IsDisabled == this._configuration.IsThumbnailDisabled(description.Title))
                                             && (description.ClientHotkey == this._configuration.GetClientHotkey(description.Title))))
                {
                    return;
                }

                // All of them, so the list keeps its order
                loaded = new List<IThumbnailDescription>(shown.Count);
                foreach (IThumbnailDescription description in shown)
                {
                    IThumbnailDescription reloaded = this.CreateThumbnailDescription(description.Title);
                    this._descriptionsCache[description.Title] = reloaded;
                    loaded.Add(reloaded);
                }
            }

            this.View.RemoveThumbnails(shown);
            this.View.AddThumbnails(loaded);
        }

        private IThumbnailDescription CreateThumbnailDescription(string title)
        {
            bool isDisabled = this._configuration.IsThumbnailDisabled(title);
            Keys hotkey = this._configuration.GetClientHotkey(title);
            return new ThumbnailDescription(title, isDisabled, hotkey);
        }

        // Apply a per-client hotkey change from the GUI live, without a restart (issue #13).
        private async void SaveClientHotkey(string title, Keys hotkey)
        {
            if (this.RefuseProfileHotkey(hotkey))
            {
                this.View.SetClientHotkey(title, this._configuration.GetClientHotkey(title));
                return;
            }

            this._configuration.SetClientHotkey(title, hotkey);
            this._configurationStorage.Save();
            await this.RefreshAllHotkeys();
        }

        // Ids of the cycle-group / minimize-all hotkey boxes on the Hotkeys tab.
        private int _selectedCycleGroupIndex = 0;

        private List<CycleGroupConfiguration> CycleGroups =>
            this._configuration.CycleGroups ?? (this._configuration.CycleGroups = new List<CycleGroupConfiguration>());

        // Push the group list + the selected group's detail (hotkeys + membership) into the view.
        private void PushCycleGroupsToView()
        {
            using IDisposable push = this.PushingToView();

            List<CycleGroupConfiguration> groups = this.CycleGroups;

            if (this._selectedCycleGroupIndex >= groups.Count)
            {
                this._selectedCycleGroupIndex = groups.Count - 1;
            }
            if ((this._selectedCycleGroupIndex < 0) && (groups.Count > 0))
            {
                this._selectedCycleGroupIndex = 0;
            }

            this.View.SetCycleGroups(groups.Select(group => group.Name).ToList(), this._selectedCycleGroupIndex);
            this.PushSelectedCycleGroupDetail();
			this.View.SetMinimizeAllHotkey(this.FirstHotkey(this._configuration.MinimizeAllClientsHotkeys));
			this.View.SetRefreshAllHotkey(this.FirstHotkey(this._configuration.RefreshMinimizedClientsHotkeys));
			this.View.SetToggleHideAllPreviewsHotkey(this.FirstHotkey(this._configuration.ToggleHideAllPreviewsHotkeys));
			this.View.SetToggleHotkeysHotkey(this.FirstHotkey(this._configuration.ToggleHotkeysHotkeys));
			this.View.SetHotkeysOffSettings(this._configuration.CaretDisable, this._configuration.ContextualDisable);
		}

		private void PushSelectedCycleGroupDetail()
        {
            using IDisposable push = this.PushingToView();

            List<CycleGroupConfiguration> groups = this.CycleGroups;

            if ((this._selectedCycleGroupIndex < 0) || (this._selectedCycleGroupIndex >= groups.Count))
            {
                this.View.SetCycleGroupDetail(Keys.None, Keys.None, new List<string>(), false);
                return;
            }

            CycleGroupConfiguration group = groups[this._selectedCycleGroupIndex];
            List<string> members = (group.ClientsOrder ?? new Dictionary<string, int>())
                .OrderBy(pair => pair.Value)
                .Select(pair => pair.Key)
                .ToList();

            this.View.SetCycleGroupDetail(this.FirstHotkey(group.ForwardHotkeys), this.FirstHotkey(group.BackwardHotkeys), members, group.KeepPlace);
        }

        private Keys FirstHotkey(List<string> list)
        {
            return ((list != null) && (list.Count > 0))
                ? this._configuration.StringToKey(list[0])
                : Keys.None;
        }

        private void SelectCycleGroup(int index)
        {
            this._selectedCycleGroupIndex = index;
            this.PushSelectedCycleGroupDetail();
        }

        private async void AddCycleGroup(string name)
        {
            string groupName = string.IsNullOrWhiteSpace(name) ? "New Group" : name.Trim();
            this.CycleGroups.Add(new CycleGroupConfiguration { Name = groupName });
            this._selectedCycleGroupIndex = this.CycleGroups.Count - 1;
            this._configurationStorage.Save();
            await this.RefreshAllHotkeys();
            this.PushCycleGroupsToView();
        }

        private async void RemoveCycleGroup(int index)
        {
            List<CycleGroupConfiguration> groups = this.CycleGroups;
            if ((index < 0) || (index >= groups.Count))
            {
                return;
            }

            groups.RemoveAt(index);
            if (this._selectedCycleGroupIndex >= groups.Count)
            {
                this._selectedCycleGroupIndex = groups.Count - 1;
            }

            this._configurationStorage.Save();
            await this.RefreshAllHotkeys();
            this.PushCycleGroupsToView();
        }

        private void RenameCycleGroup(int index, string name)
        {
            List<CycleGroupConfiguration> groups = this.CycleGroups;
            if ((index < 0) || (index >= groups.Count) || string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            groups[index].Name = name.Trim();
            this._configurationStorage.Save();
            this.PushCycleGroupsToView();
        }

        private async void SaveCycleGroupHotkey(int index, bool isForward, Keys hotkey)
        {
            List<CycleGroupConfiguration> groups = this.CycleGroups;
            if ((index < 0) || (index >= groups.Count))
            {
                return;
            }

            if (this.RefuseProfileHotkey(hotkey))
            {
                this.PushSelectedCycleGroupDetail();
                return;
            }

            List<string> list = (hotkey == Keys.None)
                ? new List<string>()
                : new List<string> { this._configuration.KeyToString(hotkey) };

            if (isForward)
            {
                groups[index].ForwardHotkeys = list;
            }
            else
            {
                groups[index].BackwardHotkeys = list;
            }

            this._configurationStorage.Save();
            await this.RefreshAllHotkeys();
        }

        private async void RenumberCycleGroupMembership(int index, List<string> members)
        {
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count) )
			{
				return;
			}

			CycleGroupConfiguration group = groups[index];
			if (group.ClientsOrder == null)
			{
				group.ClientsOrder = new Dictionary<string, int>();
			}

			for (int i = 0; i < members.Count; i++)
			{
				string member = members[i];
				if (group.ClientsOrder.ContainsKey(member))
				{
					group.ClientsOrder[member] = i + 1;
				}
			}

			// Saved at once, as every other cycle group edit is (it was left unsaved, so the profile counted as changed)
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}

		// KeepPlace on or off for a group, saved at once. The cycle keys read it from the group when pressed, so the hotkeys
		// don't need registering again.
		private void SaveCycleGroupKeepPlace(int index, bool keepPlace)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count))
			{
				return;
			}

			groups[index].KeepPlace = keepPlace;
			this._configurationStorage.Save();
		}

		private async void SaveCycleGroupMembership(int index, string clientTitle, bool isMember)
        {
            List<CycleGroupConfiguration> groups = this.CycleGroups;
            if ((index < 0) || (index >= groups.Count) || string.IsNullOrEmpty(clientTitle))
            {
                return;
            }

            CycleGroupConfiguration group = groups[index];
            if (group.ClientsOrder == null)
            {
                group.ClientsOrder = new Dictionary<string, int>();
            }

            if (isMember)
            {
                if (!group.ClientsOrder.ContainsKey(clientTitle))
                {
                    int nextOrder = (group.ClientsOrder.Count > 0) ? group.ClientsOrder.Values.Max() + 1 : 1;
                    group.ClientsOrder[clientTitle] = nextOrder;
                }
            }
            else
            {
                group.ClientsOrder.Remove(clientTitle);
            }

            this._configurationStorage.Save();
            await this.RefreshAllHotkeys();
        }

		private async void SaveMinimizeAllHotkey(Keys hotkey)
		{
			if (this.RefuseProfileHotkey(hotkey))
			{
				this.View.SetMinimizeAllHotkey(this.FirstHotkey(this._configuration.MinimizeAllClientsHotkeys));
				return;
			}

			this._configuration.MinimizeAllClientsHotkeys = (hotkey == Keys.None)
				? new List<string>()
				: new List<string> { this._configuration.KeyToString(hotkey) };
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}
		private async void SaveRefreshAllHotkey(Keys hotkey)
		{
			if (this.RefuseProfileHotkey(hotkey))
			{
				this.View.SetRefreshAllHotkey(this.FirstHotkey(this._configuration.RefreshMinimizedClientsHotkeys));
				return;
			}

			this._configuration.RefreshMinimizedClientsHotkeys = (hotkey == Keys.None)
				? new List<string>()
				: new List<string> { this._configuration.KeyToString(hotkey) };
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}
		private async void SaveToggleHideAllPreviewsHotkey(Keys hotkey)
		{
			if (this.RefuseProfileHotkey(hotkey))
			{
				this.View.SetToggleHideAllPreviewsHotkey(this.FirstHotkey(this._configuration.ToggleHideAllPreviewsHotkeys));
				return;
			}

			this._configuration.ToggleHideAllPreviewsHotkeys = (hotkey == Keys.None)
				? new List<string>()
				: new List<string> { this._configuration.KeyToString(hotkey) };
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}
		private async void SaveToggleHotkeysHotkey(Keys hotkey)
		{
			if (this.RefuseProfileHotkey(hotkey))
			{
				this.View.SetToggleHotkeysHotkey(this.FirstHotkey(this._configuration.ToggleHotkeysHotkeys));
				return;
			}

			this._configuration.ToggleHotkeysHotkeys = (hotkey == Keys.None)
				? new List<string>()
				: new List<string> { this._configuration.KeyToString(hotkey) };
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}
		private async void SaveHotkeysOffSettings(bool caretDisable, bool contextualDisable)
		{
			this._configuration.CaretDisable = caretDisable;
			this._configuration.ContextualDisable = contextualDisable;
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}

		// --- Profiles ---
		private void RefreshProfilesView()
        {
            this.View.SetProfiles(this._configurationStorage.GetProfileNames(), this._configurationStorage.ActiveProfileName);
            this.SelectProfile(this._configurationStorage.ActiveProfileName);
        }

        // --- Profile hotkeys ---
        // A key per profile, set in the Profiles tab, that switches to that profile whichever one is active. They live in
        // one mapping for all profiles (ConfigurationStorage), so every profile's own hotkeys are checked against them:
        // a key can do only one thing in any profile.

        // Shows the selected profile's key in the Profiles tab
        private void SelectProfile(string name)
        {
            if (!string.IsNullOrEmpty(name))
            {
                this.View.SetProfileHotkey(name, this.GetProfileHotkey(name));
            }
        }

        private Keys GetProfileHotkey(string profileName)
        {
            return this._configurationStorage.GetProfileHotkeys().TryGetValue(profileName, out string hotkey)
                ? this._configuration.StringToKey(hotkey)
                : Keys.None;
        }

        private void SaveProfileHotkey(string profileName, Keys hotkey)
        {
            if (string.IsNullOrEmpty(profileName))
            {
                return;
            }

            Keys current = this.GetProfileHotkey(profileName);
            if (hotkey == current)
            {
                return;
            }

            string conflict = (hotkey == Keys.None) ? null : this.FindProfileHotkeyConflict(hotkey, profileName);
            if (conflict != null)
            {
                this.View.ShowMessage(conflict);
                this.View.SetProfileHotkey(profileName, current);
                return;
            }

            if (!this._configurationStorage.SetProfileHotkey(profileName, (hotkey == Keys.None) ? null : this._configuration.KeyToString(hotkey)))
            {
                // Its file is gone
                this.RefreshProfilesView();
                return;
            }

            this.SyncProfileHotkeys();
        }

        // Tells the player which profile hotkeys a profile's own keys take after an import or Reset to Defaults: while that
        // profile is active, those keys do its own work, and those profile hotkeys are left out (see SyncProfileHotkeys)
        private void ShowProfileHotkeysTaken(string profileName, IThumbnailConfiguration configuration)
        {
            if (configuration == null)
            {
                return;
            }

            List<(Keys Key, string Use)> own = MainFormPresenter.HotkeysOf(configuration).ToList();
            List<string> taken = new List<string>();
            foreach (KeyValuePair<string, string> entry in this._configurationStorage.GetProfileHotkeys())
            {
                Keys hotkey = this._configuration.StringToKey(entry.Value);
                if ((hotkey != Keys.None) && !string.Equals(entry.Key, profileName, StringComparison.OrdinalIgnoreCase) && own.Any(used => used.Key == hotkey))
                {
                    taken.Add(MainFormPresenter.ProfileHotkeyText("TakenItem", "{0} (switches to \"{1}\")", this._configuration.KeyToString(hotkey), entry.Key));
                }
            }

            if (taken.Count > 0)
            {
                this.View.ShowMessage(MainFormPresenter.ProfileHotkeyText("TakenByProfile",
                    "Profile \"{0}\" uses keys that switch to other profiles: {1}. While it is active, those keys do its own work, and those profile hotkeys don't work.",
                    profileName, string.Join(", ", taken)));
            }
        }

        // Why a key can't be a profile's key, or null: another profile's key, or a key any profile uses itself
        private string FindProfileHotkeyConflict(Keys hotkey, string profileName)
        {
            string keyText = this._configuration.KeyToString(hotkey);
            foreach (KeyValuePair<string, string> entry in this._configurationStorage.GetProfileHotkeys())
            {
                if (!string.Equals(entry.Key, profileName, StringComparison.OrdinalIgnoreCase) && (this._configuration.StringToKey(entry.Value) == hotkey))
                {
                    return MainFormPresenter.ProfileHotkeyText("InUseByProfile", "{0} already switches to profile \"{1}\".", keyText, entry.Key);
                }
            }

            foreach (KeyValuePair<string, IThumbnailConfiguration> profile in this._configurationStorage.GetProfileConfigurations())
            {
                string use = MainFormPresenter.HotkeysOf(profile.Value).Where(used => used.Key == hotkey).Select(used => used.Use).FirstOrDefault();
                if (use != null)
                {
                    return MainFormPresenter.ProfileHotkeyText("InUseInProfile", "{0} is already used in profile \"{1}\": {2}.", keyText, profile.Key, use);
                }
            }

            return null;
        }

        // A key set in the active profile that switches to a profile: refused with a message, true then
        private bool RefuseProfileHotkey(Keys hotkey)
        {
            if (hotkey == Keys.None)
            {
                return false;
            }

            foreach (KeyValuePair<string, string> entry in this._configurationStorage.GetProfileHotkeys())
            {
                if (this._configuration.StringToKey(entry.Value) == hotkey)
                {
                    this.View.ShowMessage(MainFormPresenter.ProfileHotkeyText("InUseByProfile", "{0} already switches to profile \"{1}\".",
                        this._configuration.KeyToString(hotkey), entry.Key));
                    return true;
                }
            }

            return false;
        }

        // Every hotkey a profile's settings use, with what it does
        private static IEnumerable<(Keys Key, string Use)> HotkeysOf(IThumbnailConfiguration configuration)
        {
            foreach (KeyValuePair<string, Keys> client in configuration.GetClientHotkeys())
            {
                yield return (client.Value, MainFormPresenter.ProfileHotkeyText("UseClient", "the hotkey of client \"{0}\"", client.Key));
            }

            foreach (CycleGroupConfiguration group in (configuration.CycleGroups ?? new List<CycleGroupConfiguration>()).Where(group => group != null))
            {
                foreach (string key in group.ForwardHotkeys ?? new List<string>())
                {
                    yield return (configuration.StringToKey(key), MainFormPresenter.ProfileHotkeyText("UseCycleForward", "cycle group \"{0}\", forward", group.Name));
                }

                foreach (string key in group.BackwardHotkeys ?? new List<string>())
                {
                    yield return (configuration.StringToKey(key), MainFormPresenter.ProfileHotkeyText("UseCycleBackward", "cycle group \"{0}\", backward", group.Name));
                }
            }

            foreach ((List<string> keys, string name, string english) in new[] {
                (configuration.MinimizeAllClientsHotkeys, "UseMinimizeAll", "Minimize all clients"),
                (configuration.RefreshMinimizedClientsHotkeys, "UseRefreshAll", "Refresh all clients"),
                (configuration.ToggleHideAllPreviewsHotkeys, "UseHideAllPreviews", "Hide all clients toggle"),
                (configuration.ToggleHotkeysHotkeys, "UseToggleHotkeys", "Toggle hotkeys") })
            {
                foreach (string key in keys ?? new List<string>())
                {
                    yield return (configuration.StringToKey(key), MainFormPresenter.ProfileHotkeyText(name, english));
                }
            }
        }

        // "Clean up saved window names…" (Active Clients tab): lists the active profile's per-title entries that are likely
        // left over (see ProfileCleanup), and removes the ones the player leaves ticked. A dated copy of the profile file
        // is written next to it first; then the removal is saved like any edit, but never over an edit of the file that
        // EVE-O hasn't applied yet (build A's rule): then nothing is changed.
        // The list is modal, but a profile hotkey can switch profiles and a hand edit be reloaded while it is open: then
        // nothing is removed. Otherwise the list is worked out again when the player confirms, and only what is still
        // listed is removed (see ProfileCleanup.StillChosen): a window may have opened with a listed name meanwhile
        private async void CleanupSavedWindowNames()
        {
            if (this._configurationStorage.HasUnappliedEdit())
            {
                this.View.ShowMessage(MainFormPresenter.CleanupText("UnappliedEdit",
                    "The profile file was changed outside EVE-O and the change isn't applied yet. Nothing was changed; try again in a moment."));
                return;
            }

            List<ProfileCleanupEntry> entries = ProfileCleanup.Find(this.GetProfileCleanupInput());
            if (entries.Count == 0)
            {
                this.View.ShowMessage(MainFormPresenter.CleanupText("NothingFound", "Profile \"{0}\" has no saved window names to clean up.",
                    this._configurationStorage.ActiveProfileName));
                return;
            }

            string profile = this._configurationStorage.ActiveProfileName;
            int generation = this._configurationStorage.LoadGeneration;
            IList<ProfileCleanupEntry> chosen = this.View.PromptProfileCleanup(profile, entries);
            if ((chosen == null) || (chosen.Count == 0))
            {
                return;
            }

            // Another profile, or this one loaded again (a switch back, a reset, a reloaded hand edit), while the list was open
            if (!string.Equals(profile, this._configurationStorage.ActiveProfileName, StringComparison.Ordinal)
                || (generation != this._configurationStorage.LoadGeneration))
            {
                this.View.ShowMessage(MainFormPresenter.CleanupText("ProfileChanged",
                    "The profile changed while the list was open; nothing was removed. Open the list again."));
                return;
            }

            // The file may have been edited while the list was open
            if (this._configurationStorage.HasUnappliedEdit())
            {
                this.View.ShowMessage(MainFormPresenter.CleanupText("UnappliedEdit",
                    "The profile file was changed outside EVE-O and the change isn't applied yet. Nothing was changed; try again in a moment."));
                return;
            }

            // Only what is still listed, and of the entries ticked at first only the ones still safe
            List<ProfileCleanupEntry> stillChosen = ProfileCleanup.StillChosen(chosen, ProfileCleanup.Find(this.GetProfileCleanupInput()));
            int leftOut = chosen.Count - stillChosen.Count;
            if (stillChosen.Count == 0)
            {
                this.View.ShowMessage(MainFormPresenter.CleanupText("NoneLeft",
                    "Nothing was removed: the chosen entries are gone or in use now (a window may have opened with that name)."));
                return;
            }

            string backup = this._configurationStorage.BackupActiveProfile();
            if (backup == null)
            {
                this.View.ShowMessage(MainFormPresenter.CleanupText("BackupFailed",
                    "Could not write a backup copy of the profile file, so nothing was changed."));
                return;
            }

            List<ProfileCleanupEntry> removed = stillChosen.Where(entry => this._configuration.RemoveSavedTitle(entry.Place, entry.Title, entry.Inner)).ToList();
            this._configurationStorage.Save();
            // A save that couldn't write the file leaves it different from what EVE-O wrote last
            bool saved = !this._configurationStorage.HasUnappliedEdit();

            // The Active Clients and Hotkeys tabs' rows, and the hotkeys, from what is left
            using (this.PushingToView())
            {
                this.RefreshThumbnailDescriptions();
            }
            await this.RefreshAllHotkeys();

            const int SHOWN = 15;
            List<string> lines = removed.Take(SHOWN).Select(MainFormPresenter.DescribeCleanupEntry).ToList();
            if (removed.Count > SHOWN)
            {
                lines.Add(MainFormPresenter.CleanupText("More", "... and {0} more", removed.Count - SHOWN));
            }

            this.View.ShowMessage(MainFormPresenter.CleanupText("Removed", "Removed {0} saved entries:", removed.Count)
                + Environment.NewLine + string.Join(Environment.NewLine, lines) + Environment.NewLine + Environment.NewLine
                + ((leftOut > 0) ? MainFormPresenter.CleanupText("LeftOut",
                    "{0} chosen entries were kept: gone or in use now (a window may have opened with that name).", leftOut)
                    + Environment.NewLine + Environment.NewLine : "")
                + MainFormPresenter.CleanupText("Backup", "Backup of the profile as it was: {0}", backup)
                + (saved ? "" : Environment.NewLine + Environment.NewLine + MainFormPresenter.CleanupText("NotSaved",
                    "The profile file could not be written now; the entries are removed in EVE-O and are saved with the next change.")));
        }

        // What the cleanup looks at: the active profile's per-title entries, the titles windows have now (the Active
        // Clients list), and the titles cycle groups, hotkeys and the priority lists use
        private ProfileCleanupInput GetProfileCleanupInput()
        {
            ProfileCleanupInput input = new ProfileCleanupInput();
            var titles = new HashSet<string>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, IReadOnlyList<string>> place in this._configuration.GetSavedTitles())
            {
                titles.UnionWith(place.Value);
                if (place.Key == ProfileCleanup.DISABLE_THUMBNAIL)
                {
                    foreach (string title in place.Value)
                    {
                        input.DisableThumbnail[title] = this._configuration.IsThumbnailDisabled(title);
                    }
                }
                else if (place.Key == ProfileCleanup.CLIENT_HOTKEY)
                {
                    // Only "None" or empty text is no key; text this build can't read as a key (another build's key, a
                    // typo) is kept
                    foreach (string title in place.Value)
                    {
                        input.ClientHotkey[title] = ProfileCleanup.ClassifyHotkey(this._configuration.GetClientHotkeyText(title),
                            this._configuration.GetClientHotkey(title) != Keys.None);
                    }
                }
                else
                {
                    input.Titles[place.Key] = place.Value.ToList();
                }
            }

            foreach (KeyValuePair<string, IReadOnlyList<string>> layout in this._configuration.GetPerClientLayoutTitles())
            {
                titles.Add(layout.Key);
                titles.UnionWith(layout.Value);
                input.PerClientLayout[layout.Key] = layout.Value.ToList();
            }

            lock (this._descriptionsCache)
            {
                input.OpenTitles.UnionWith(this._descriptionsCache.Keys);
            }

            foreach (CycleGroupConfiguration group in this.CycleGroups)
            {
                foreach (string member in group.ClientsOrder?.Keys ?? Enumerable.Empty<string>())
                {
                    input.CycleGroupMembers.TryAdd(member, group.Name);
                }
            }

            input.PriorityTitles.UnionWith(titles.Where(title => this._configuration.IsPriorityClient(title)));
            input.PriorityTitles.UnionWith(this._configuration.PriorityBoostAlwaysCpu ?? new List<string>());

            return input;
        }

        private static string DescribeCleanupEntry(ProfileCleanupEntry entry)
        {
            return entry.Place + ": " + entry.Title + ((entry.Inner != null) ? " / " + entry.Inner : "");
        }

        // The cleanup's texts, in the window's language when EVE-O-Preview.locale has them
        private static string CleanupText(string name, string english, params object[] args)
        {
            return string.Format(LocalizationExtensions.GetString("MainForm.ProfileCleanup." + name, english), args);
        }

        // The profile hotkeys' texts, in the window's language when EVE-O-Preview.locale has them
        private static string ProfileHotkeyText(string name, string english, params object[] args)
        {
            return string.Format(LocalizationExtensions.GetString("MainForm.ProfileHotkey." + name, english), args);
        }

        // Registers every hotkey anew, whenever the active profile's own keys may have changed (an edit in the Hotkeys tab,
        // a profile switch, Reset to Defaults, a reload of the edited file), in an order where neither kind finds its key
        // taken by the other: the profile hotkeys are let go, the active profile's own are registered (ThumbnailManager),
        // then the profile hotkeys again, leaving out the keys the active profile uses. A key freed is picked up at once.
        private async System.Threading.Tasks.Task RefreshAllHotkeys()
        {
            this.UnregisterProfileHotkeys();
            await this._mediator.Send(new RefreshHotkeys());
            this.SyncProfileHotkeys();
        }

        // Registers one handler per profile key, from the mapping as loaded. On its own when only the mapping changed, and
        // at the start before StartService registers the active profile's own; otherwise through RefreshAllHotkeys. A key
        // the active profile uses itself is left to that profile. The Profiles and Hotkeys tabs refuse such a key, so it
        // comes from a hand edit, an import or Reset to Defaults (the last two say so); it's logged, as is a key another
        // application holds.
        private void SyncProfileHotkeys()
        {
            this.UnregisterProfileHotkeys();

            List<(Keys Key, string Use)> ownHotkeys = MainFormPresenter.HotkeysOf(this._configuration).ToList();
            foreach (KeyValuePair<string, string> entry in this._configurationStorage.GetProfileHotkeys())
            {
                Keys hotkey = this._configuration.StringToKey(entry.Value);
                if (hotkey == Keys.None)
                {
                    continue;
                }

                string profileName = entry.Key;
                string use = ownHotkeys.Where(own => own.Key == hotkey).Select(own => own.Use).FirstOrDefault();
                if (use != null)
                {
                    HotkeyHold.LogNotRegistered(entry.Value, "profile " + profileName, "the active profile uses it: " + use);
                    continue;
                }

                HotkeyHandler handler = new HotkeyHandler(default(IntPtr), hotkey);
                handler.Pressed += (sender, e) =>
                {
                    this.OnProfileHotkeyPressed(profileName);
                    e.Handled = true;
                };

                if (!handler.Register())
                {
                    HotkeyHold.LogNotRegistered(entry.Value, "profile " + profileName, "another application holds it");
                    handler.Dispose();
                    continue;
                }

                this._profileHotkeyHandlers[profileName] = handler;
            }
        }

        private void UnregisterProfileHotkeys()
        {
            foreach (HotkeyHandler handler in this._profileHotkeyHandlers.Values)
            {
                handler.Dispose();
            }

            this._profileHotkeyHandlers.Clear();
        }

        // A profile hotkey: switches like Activate. A failure is told by a notice from the tray icon, never a dialog, since
        // the player is in EVE. After the hotkey's message has been handled: the switch registers the profile hotkeys anew.
        private void OnProfileHotkeyPressed(string profileName)
        {
            this._dispatcher.BeginInvoke(new Action(async () =>
            {
                if (string.Equals(profileName, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (!this.SaveAndSwitchProfile(profileName))
                {
                    this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("SwitchFailed", "Could not switch to profile \"{0}\".", profileName));
                    return;
                }

                await this.ApplyConfigurationToUi();
                this.RefreshProfilesView();
            }));
        }

        private async void ActivateProfile(string name)
        {
            if (string.IsNullOrEmpty(name)
                || string.Equals(name, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!this.SaveAndSwitchProfile(name))
            {
                this.View.ShowMessage("Could not switch to profile \"" + name + "\".");
                this.RefreshProfilesView();
                return;
            }

            await this.ApplyConfigurationToUi();
            this.RefreshProfilesView();
        }

        // Saves what the active profile hasn't saved yet, then switches, without asking: every edit in the window is saved
        // at once, so what's left is what EVE-O tracks by itself (the clients' window positions with layout tracking on, a
        // thumbnail just dragged), which it would save at its next save or at exit anyway. Discarding it would lose it,
        // and a question about it would ask about something the player didn't edit. Nothing is written when nothing changed,
        // or over an edit of the file that isn't applied (still waiting for quiet, or unreadable): the edit wins
        private bool SaveAndSwitchProfile(string name)
        {
            if (this._configurationStorage.IsDirty() && !this._configurationStorage.HasUnappliedEdit())
            {
                this._configurationStorage.Save();
            }

            return this._configurationStorage.SwitchProfile(name);
        }

        private void CreateProfile()
        {
            string name = this.View.PromptForProfileName();
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            if (!this._configurationStorage.CreateProfile(name))
            {
                this.View.ShowMessage("Could not create profile. The name may be invalid or already in use.");
                return;
            }

            this.SyncProfileHotkeys();
            this.RefreshProfilesView();
        }

        private void SaveCurrentProfile()
        {
            this._configurationStorage.Save();
            this.View.ShowMessage("Profile \"" + this._configurationStorage.ActiveProfileName + "\" saved.");
        }

        private void DeleteProfile(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            if (!this._configurationStorage.DeleteProfile(name))
            {
                this.View.ShowMessage("Could not delete profile \"" + name + "\". The active profile and the last remaining profile cannot be deleted.");
                return;
            }

            this.SyncProfileHotkeys();
            this.RefreshProfilesView();
        }

        private async void ResetProfileToDefaults()
        {
            if (!this.View.PromptResetToDefaults())
            {
                return;
            }

            this._configurationStorage.ResetActiveProfileToDefaults();
            await this.ApplyConfigurationToUi();
            this.RefreshProfilesView();
            this.ShowProfileHotkeysTaken(this._configurationStorage.ActiveProfileName, this._configuration);
        }

        private void ChangeTheme(bool dark)
        {
            this._configuration.DarkMode = dark;
            this._configurationStorage.Save();
            this.View.ApplyTheme(dark);
        }

        private void ExportConfiguration()
        {
            string path = this.View.PromptExportPath();
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            this.View.ShowMessage(this._configurationStorage.ExportProfile(path)
                ? "Configuration exported."
                : "Could not export the configuration.");
        }

        private void ImportConfiguration()
        {
            string path = this.View.PromptImportPath();
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            string name = this._configurationStorage.ImportProfile(path);
            if (name != null)
            {
                this.SyncProfileHotkeys();
                this.RefreshProfilesView();
                this.View.ShowMessage("Imported as profile \"" + name + "\". Select it in the list and click Activate to use it.");
                this.ShowProfileHotkeysTaken(name, this._configurationStorage.GetProfileConfigurations()
                    .Where(profile => string.Equals(profile.Key, name, StringComparison.OrdinalIgnoreCase)).Select(profile => profile.Value).FirstOrDefault());
            }
            else
            {
                this.View.ShowMessage("Could not import that file. Make sure it is a valid EVE-O Preview configuration.");
            }
        }

        // The file watcher reloaded the active profile after an edit outside EVE-O. Without a push the window would keep
        // the old values, and the next settings edit would save them over the edit. Raised on the window thread, as the
        // storage applies the reload: the view follows after it.
        private void OnConfigurationReloaded()
        {
            this._dispatcher.BeginInvoke(new Action(this.ApplyReloadedConfigurationToUi));
        }

        // Like ApplyConfigurationToUi, without loading the file again (the storage has applied it) and without moving,
        // restoring or activating the clients (ThumbnailApplyAllClientsLayouts): the user is editing a file, not
        // switching profiles. The thumbnails get the configured size only when the edit changed it, as after an edit of
        // the size in the window. The priority boost is refreshed by ThumbnailManager's own reaction.
        private async void ApplyReloadedConfigurationToUi()
        {
            bool sizeChanged = this.View.ThumbnailSize != this._configuration.ThumbnailSize;
            this.LoadApplicationSettings(loadFile: false);
            this.View.RefreshZoomSettings();
            if (sizeChanged)
            {
                await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
            }
            await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
            await this._mediator.Publish(new ThumbnailCycleGroupIndicatorUpdated());

            // The edit may have given the active profile a profile hotkey's key, or freed one. ThumbnailManager registers
            // the profile's own hotkeys on the reload too, after this (it subscribed later), which changes nothing then
            await this.RefreshAllHotkeys();
        }

        // Re-applies the whole live configuration to the UI after a profile switch or a reset. The storage has applied the
        // profile already (SwitchProfile, ResetActiveProfileToDefaults): loading the files again would read the pointer
        // again, and one that couldn't be written would undo the switch without a word
        private async System.Threading.Tasks.Task ApplyConfigurationToUi()
        {
            this.LoadApplicationSettings(loadFile: false);
            this.View.RefreshZoomSettings();
			await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
            await this._mediator.Publish(new ThumbnailCycleGroupIndicatorUpdated());
			await this._mediator.Publish(new ThumbnailApplyAllClientsLayouts());
			await this.RefreshAllHotkeys();
		}

		private async void UpdateThumbnailState(String title)
        {
            if (this._descriptionsCache.TryGetValue(title, out IThumbnailDescription description))
            {
                this._configuration.ToggleThumbnail(title, description.IsDisabled);
            }

            await this._mediator.Send(new SaveConfiguration());
        }

        public void UpdateThumbnailSize(Size size)
        {
            this._suppressSizeNotifications = true;
            this.View.ThumbnailSize = size;
            this._suppressSizeNotifications = false;
        }

        private void OpenDocumentationLink()
        {
            // funtimes
            // https://brockallen.com/2016/09/24/process-start-for-urls-on-net-core/
            // https://github.com/dotnet/runtime/issues/17938

            // TODO Move out to a separate service / presenter / message handler
#if LINUX
			Process.Start("xdg-open", new Uri(MainFormPresenter.FORUM_URL).AbsoluteUri);
#else
            ProcessStartInfo processStartInfo = new ProcessStartInfo(new Uri(MainFormPresenter.FORUM_URL).AbsoluteUri);
            processStartInfo.UseShellExecute = true;
            Process.Start(processStartInfo);
#endif
        }

        private string GetApplicationVersion()
        {
            Version version = System.Reflection.Assembly.GetEntryAssembly().GetName().Version;
            string target = "Windows";
#if LINUX
  target = "Linux";
#endif
            return $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision} {target}";
        }

        private void ExitApplication()
        {
            this._exitApplication = true;
            this.UnregisterProfileHotkeys();
            this.View.Close();
        }
    }
}