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

            // The presenter is created on the UI thread; the file watcher's reload arrives on another one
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
            this.View.ThemeChanged = this.UserEdit<bool>(this.ChangeTheme);

            this.RegisterAllProfileHotkeys();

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

            this.View.AddThumbnails(descriptions);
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
            this._configuration.SetClientHotkey(title, hotkey);
            this._configurationStorage.Save();
            await this._mediator.Send(new RefreshHotkeys());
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
                this.View.SetCycleGroupDetail(Keys.None, Keys.None, new List<string>());
                return;
            }

            CycleGroupConfiguration group = groups[this._selectedCycleGroupIndex];
            List<string> members = (group.ClientsOrder ?? new Dictionary<string, int>())
                .OrderBy(pair => pair.Value)
                .Select(pair => pair.Key)
                .ToList();

            this.View.SetCycleGroupDetail(this.FirstHotkey(group.ForwardHotkeys), this.FirstHotkey(group.BackwardHotkeys), members);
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
            await this._mediator.Send(new RefreshHotkeys());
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
            await this._mediator.Send(new RefreshHotkeys());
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
            await this._mediator.Send(new RefreshHotkeys());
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
            await this._mediator.Send(new RefreshHotkeys());
        }

		private async void SaveMinimizeAllHotkey(Keys hotkey)
		{
			this._configuration.MinimizeAllClientsHotkeys = (hotkey == Keys.None)
				? new List<string>()
				: new List<string> { this._configuration.KeyToString(hotkey) };
			this._configurationStorage.Save();
			await this._mediator.Send(new RefreshHotkeys());
		}
		private async void SaveRefreshAllHotkey(Keys hotkey)
		{
			this._configuration.RefreshMinimizedClientsHotkeys = (hotkey == Keys.None)
				? new List<string>()
				: new List<string> { this._configuration.KeyToString(hotkey) };
			this._configurationStorage.Save();
			await this._mediator.Send(new RefreshHotkeys());
		}
		private async void SaveToggleHideAllPreviewsHotkey(Keys hotkey)
		{
			this._configuration.ToggleHideAllPreviewsHotkeys = (hotkey == Keys.None)
				? new List<string>()
				: new List<string> { this._configuration.KeyToString(hotkey) };
			this._configurationStorage.Save();
			await this._mediator.Send(new RefreshHotkeys());
		}
		private async void SaveToggleHotkeysHotkey(Keys hotkey)
		{
			this._configuration.ToggleHotkeysHotkeys = (hotkey == Keys.None)
				? new List<string>()
				: new List<string> { this._configuration.KeyToString(hotkey) };
			this._configurationStorage.Save();
			await this._mediator.Send(new RefreshHotkeys());
		}
		private async void SaveHotkeysOffSettings(bool caretDisable, bool contextualDisable)
		{
			this._configuration.CaretDisable = caretDisable;
			this._configuration.ContextualDisable = contextualDisable;
			this._configurationStorage.Save();
			await this._mediator.Send(new RefreshHotkeys());
		}

		// --- Profiles ---
		private void RefreshProfilesView()
        {
            this.View.SetProfiles(this._configurationStorage.GetProfileNames(), this._configurationStorage.ActiveProfileName);
            if (!string.IsNullOrEmpty(this._configurationStorage.ActiveProfileName))
            {
                this.View.SetProfileHotkey(this._configurationStorage.ActiveProfileName, this._configurationStorage.GetProfileHotkey(this._configurationStorage.ActiveProfileName));
            }
        }

        private void SelectProfile(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            Keys hotkey = this._configurationStorage.GetProfileHotkey(name);
            this.View.SetProfileHotkey(name, hotkey);
        }

        private void SaveProfileHotkey(string profileName, Keys hotkey)
        {
            if (string.IsNullOrEmpty(profileName))
            {
                return;
            }

            Keys previousKey = this._configurationStorage.GetProfileHotkey(profileName);
            if (hotkey == previousKey)
            {
                return;
            }

            if (hotkey == Keys.None)
            {
                this._configurationStorage.SetProfileHotkey(profileName, Keys.None);
                this.RegisterProfileHotkey(profileName, Keys.None);
                return;
            }

            // 1. Conflict with another profile's switch key
            foreach (var kvp in this._configurationStorage.GetProfileHotkeys())
            {
                if (!string.Equals(kvp.Key, profileName, StringComparison.OrdinalIgnoreCase) && kvp.Value == hotkey)
                {
                    string keyStr = this._configuration.KeyToString(hotkey);
                    this.View.ShowMessage($"The hotkey '{keyStr}' is already assigned to profile \"{kvp.Key}\".");
                    this.View.SetProfileHotkey(profileName, previousKey);
                    return;
                }
            }

            // 2. Conflict with active profile's hotkeys
            if (this.TryGetActiveProfileHotkeyConflict(hotkey, out string conflictReason))
            {
                string keyStr = this._configuration.KeyToString(hotkey);
                this.View.ShowMessage($"The hotkey '{keyStr}' is already used in the active profile ({conflictReason}).");
                this.View.SetProfileHotkey(profileName, previousKey);
                return;
            }

            this._configurationStorage.SetProfileHotkey(profileName, hotkey);
            this.RegisterProfileHotkey(profileName, hotkey);
        }

        private bool TryGetActiveProfileHotkeyConflict(Keys hotkey, out string conflictReason)
        {
            if (this._configuration.TryFindClientByHotkey(hotkey, out string clientTitle))
            {
                conflictReason = $"client \"{clientTitle}\"";
                return true;
            }

            if (this._configuration.CycleGroups != null)
            {
                foreach (var group in this._configuration.CycleGroups)
                {
                    if (group.ForwardHotkeys != null && group.ForwardHotkeys.Any(k => this._configuration.StringToKey(k) == hotkey))
                    {
                        conflictReason = $"cycle group \"{group.Name}\" forward";
                        return true;
                    }
                    if (group.BackwardHotkeys != null && group.BackwardHotkeys.Any(k => this._configuration.StringToKey(k) == hotkey))
                    {
                        conflictReason = $"cycle group \"{group.Name}\" backward";
                        return true;
                    }
                }
            }

            if (this._configuration.MinimizeAllClientsHotkeys != null && this._configuration.MinimizeAllClientsHotkeys.Any(k => this._configuration.StringToKey(k) == hotkey))
            {
                conflictReason = "Minimize all clients";
                return true;
            }
            if (this._configuration.RefreshMinimizedClientsHotkeys != null && this._configuration.RefreshMinimizedClientsHotkeys.Any(k => this._configuration.StringToKey(k) == hotkey))
            {
                conflictReason = "Refresh minimized clients";
                return true;
            }
            if (this._configuration.ToggleHideAllPreviewsHotkeys != null && this._configuration.ToggleHideAllPreviewsHotkeys.Any(k => this._configuration.StringToKey(k) == hotkey))
            {
                conflictReason = "Hide all previews";
                return true;
            }
            if (this._configuration.ToggleHotkeysHotkeys != null && this._configuration.ToggleHotkeysHotkeys.Any(k => this._configuration.StringToKey(k) == hotkey))
            {
                conflictReason = "Toggle hotkeys";
                return true;
            }

            conflictReason = null;
            return false;
        }

        private void RegisterAllProfileHotkeys()
        {
            foreach (var kvp in this._configurationStorage.GetProfileHotkeys())
            {
                if (kvp.Value != Keys.None)
                {
                    this.RegisterProfileHotkey(kvp.Key, kvp.Value);
                }
            }
        }

        private void RegisterProfileHotkey(string profileName, Keys hotkey)
        {
            if (this._profileHotkeyHandlers.TryGetValue(profileName, out HotkeyHandler existing))
            {
                try
                {
                    existing.Unregister();
                    existing.Dispose();
                }
                catch { }
                this._profileHotkeyHandlers.Remove(profileName);
            }

            if (hotkey == Keys.None)
            {
                return;
            }

            HotkeyHandler handler = new HotkeyHandler(default(IntPtr), hotkey);
            string capturedName = profileName;
            handler.Pressed += (sender, e) =>
            {
                this.OnProfileHotkeyPressed(capturedName);
                e.Handled = true;
            };

            if (!handler.Register())
            {
                HotkeyHold.LogRegistrationFailure(this._configuration.KeyToString(hotkey), "profile: " + profileName);
            }

            this._profileHotkeyHandlers[profileName] = handler;
        }

        private void OnProfileHotkeyPressed(string profileName)
        {
            this._dispatcher.BeginInvoke(new Action(async () =>
            {
                if (string.IsNullOrEmpty(profileName)
                    || string.Equals(profileName, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (this._configurationStorage.IsDirty())
                {
                    this.View.ShowNotice($"Unsaved changes in profile \"{this._configurationStorage.ActiveProfileName}\": save or discard them in EVE-O first.");
                    return;
                }

                if (!this._configurationStorage.SwitchProfile(profileName))
                {
                    this.View.ShowNotice("Could not switch to profile \"" + profileName + "\".");
                    this.RefreshProfilesView();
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

            if (this._configurationStorage.IsDirty())
            {
                ProfileSwitchChoice choice = this.View.PromptSaveBeforeSwitch(this._configurationStorage.ActiveProfileName);
                if (choice == ProfileSwitchChoice.Cancel)
                {
                    this.RefreshProfilesView(); // revert the list selection
                    return;
                }

                if (choice == ProfileSwitchChoice.Save)
                {
                    this._configurationStorage.Save();
                }
            }
            if (!this._configurationStorage.SwitchProfile(name))
            {
                this.View.ShowMessage("Could not switch to profile \"" + name + "\".");
                this.RefreshProfilesView();
                return;
            }

            await this.ApplyConfigurationToUi();
            this.RefreshProfilesView();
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

            if (this._profileHotkeyHandlers.TryGetValue(name, out HotkeyHandler handler))
            {
                try
                {
                    handler.Unregister();
                    handler.Dispose();
                }
                catch { }
                this._profileHotkeyHandlers.Remove(name);
            }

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
                this.RefreshProfilesView();
                this.View.ShowMessage("Imported as profile \"" + name + "\". Select it in the list and click Activate to use it.");
            }
            else
            {
                this.View.ShowMessage("Could not import that file. Make sure it is a valid EVE-O Preview configuration.");
            }
        }

        // The file watcher reloaded the active profile after an edit outside EVE-O. Without a push the window would keep
        // the old values, and the next settings edit would save them over the edit. Raised on the watcher's thread.
        private void OnConfigurationReloaded()
        {
            this._dispatcher.BeginInvoke(new Action(this.ApplyReloadedConfigurationToUi));
        }

        // Like ApplyConfigurationToUi, without loading the file again (the storage has applied it) and without moving,
        // restoring or activating the clients (ThumbnailApplyAllClientsLayouts): the user is editing a file, not
        // switching profiles. The thumbnails get the configured size only when the edit changed it, as after an edit of
        // the size in the window. Hotkeys and the priority boost are refreshed by ThumbnailManager's own reaction.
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
        }

        // Re-applies the whole live configuration to the UI after a profile switch.
        private async System.Threading.Tasks.Task ApplyConfigurationToUi()
        {
            this.LoadApplicationSettings();
            this.View.RefreshZoomSettings();
			await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
            await this._mediator.Publish(new ThumbnailCycleGroupIndicatorUpdated());
			await this._mediator.Publish(new ThumbnailApplyAllClientsLayouts());
			await this._mediator.Send(new RefreshHotkeys());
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
            foreach (HotkeyHandler handler in this._profileHotkeyHandlers.Values)
            {
                try
                {
                    handler.Unregister();
                    handler.Dispose();
                }
                catch { }
            }
            this._profileHotkeyHandlers.Clear();
            this.View.Close();
        }
    }
}