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
using System.Threading;
using System.Windows.Forms;
using System.Windows.Threading;

namespace EveOPreview.Presenters
{
    public partial class MainFormPresenter : Presenter<IMainFormView>, IMainFormPresenter
    {
        #region Private constants
        private const string FORUM_URL = @"https://forums.eveonline.com/t/eve-o-preview-v8-0-2-0";
        #endregion

        #region Private fields
        private readonly IMediator _mediator;
        private readonly IThumbnailConfiguration _configuration;
        private readonly IConfigurationStorage _configurationStorage;
        // The Other programs tab's lists of running programs and a program's windows
        private readonly Services.IProcessMonitor _processMonitor;
        private readonly IDictionary<string, IThumbnailDescription> _descriptionsCache;
        // The profile hotkeys registered, by profile (see SyncProfileHotkeys)
        private readonly Dictionary<string, HotkeyHandler> _profileHotkeyHandlers = new Dictionary<string, HotkeyHandler>(StringComparer.OrdinalIgnoreCase);
        private bool _suppressSizeNotifications;
        private CancellationTokenSource _sizeSaveCts;
        private int _viewPushDepth;
        // The animation style the window's list was last set to (see SaveApplicationSettings)
        private AnimationStyle _shownAnimationStyle;
        private readonly Dispatcher _dispatcher;

        private bool _exitApplication;
        #endregion

        public MainFormPresenter(IApplicationController controller, IMainFormView view, IMediator mediator, IThumbnailConfiguration configuration, IConfigurationStorage configurationStorage,
            Services.IProcessMonitor processMonitor)
            : base(controller, view)
        {
            this._mediator = mediator;
            this._configuration = configuration;
            this._configurationStorage = configurationStorage;
            this._processMonitor = processMonitor;

            this._descriptionsCache = new Dictionary<string, IThumbnailDescription>();

            this._suppressSizeNotifications = false;
            this._exitApplication = false;

            // The presenter is created on the UI thread, as the storage is: the storage raises its reload there too
            this._dispatcher = Dispatcher.CurrentDispatcher;
            this._configurationStorage.ConfigurationReloaded += this.OnConfigurationReloaded;
            this._configurationStorage.ConfigurationReloadRejected += this.OnConfigurationReloadRejected;

            this.View.FormActivated = this.Activate;
            this.View.FormMinimized = this.Minimize;
            this.View.FormCloseRequested = this.Close;
            this.View.ViewShown = this.OnViewShown;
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
            this.View.ProfileDeleteRequested = this.DeleteProfile;
            this.View.ProfileResetRequested = this.ResetProfileToDefaults;
            this.View.ProfileExportRequested = this.ExportConfiguration;
            this.View.ProfileImportRequested = this.ImportConfiguration;
            this.View.ProfileSelected = this.SelectProfile;
            this.View.ProfileHotkeyChanged = this.UserEdit<string, Keys>(this.SaveProfileHotkey);
            this.View.ThemeChanged = this.UserEdit<bool>(this.ChangeTheme);
            this.View.LoginScreensRequested = this.UserEdit(this.EditLoginScreens);
            this.WireOtherProgramsTab();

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
            this._lastConfiguredThumbnailSize = this._configuration.ThumbnailSize;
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
            if (this._exitApplication || !this.View.MinimizeToTray || (request != null && request.CloseReason == CloseReason.WindowsShutDown))
            {
                this._mediator.Send(new StopService()).Wait();

                // Remember where/how the window was when closed so we can reopen there.
                // (The live config already reflects any external edits via hot-reload, so this
                // targeted save does not clobber hand edits.)
                this._configuration.MainWindowLocation = this.View.CurrentWindowLocation;
                this._configuration.MainWindowMinimized = this.View.IsCurrentlyMinimized;
                this._configurationStorage.Save();

                // The last save: a file another program holds for a moment (a virus scanner) gets a few more tries
                for (int attempt = 0; attempt < 4 && this._configurationStorage.IsDirty()
                    && !this._configurationStorage.HasUnappliedEdit() && !this._configurationStorage.ActiveProfileUnreadableAtStart; attempt++)
                {
                    Thread.Sleep(150);
                    this._configurationStorage.Save();
                }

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
                this._lastConfiguredThumbnailSize = this.View.ThumbnailSize;
                this.SaveApplicationSettings();
                await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
            }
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
                                             && (description.ClientHotkey == this._configuration.GetClientHotkey(description.Title))
                                             && (description.Label == this.ClientLabelOf(description.Title))))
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
            return new ThumbnailDescription(title, isDisabled, hotkey, this.ClientLabelOf(title));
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
            this._configuration.ThumbnailSize = size;
            this._lastConfiguredThumbnailSize = size;

            this._sizeSaveCts?.Cancel();
            this._sizeSaveCts = new CancellationTokenSource();
            CancellationToken token = this._sizeSaveCts.Token;
            _ = System.Threading.Tasks.Task.Delay(500, token).ContinueWith(t =>
            {
                if (!t.IsCanceled)
                {
                    this.SaveApplicationSettings();
                }
            }, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }

        public void CommitThumbnailSize(Size size)
        {
            this._sizeSaveCts?.Cancel();
            this._sizeSaveCts = null;
            this._suppressSizeNotifications = true;
            this.View.ThumbnailSize = size;
            this._suppressSizeNotifications = false;
            this._configuration.ThumbnailSize = size;
            this._lastConfiguredThumbnailSize = size;
            this.SaveApplicationSettings();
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
