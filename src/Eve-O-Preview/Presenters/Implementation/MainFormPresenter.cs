using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Properties;
#if LINUX
using EveOPreview.Services;
#endif
using EveOPreview.Services.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using MediatR;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter : Presenter<IMainFormView>
	{
		#region Private fields
		private readonly IMediator _mediator;
		private readonly IThumbnailConfiguration _configuration;
		private readonly IConfigurationStorage _configurationStorage;
		// The running programs and a program's windows, for Application… of "+ Add…" and an application row's Other… window
		private readonly Services.IProcessMonitor _processMonitor;
		// The titles of the clients open now (other programs' windows included): the open rows of the Characters page
		private readonly HashSet<string> _openClients;
		// The profile hotkeys registered, by profile (see SyncProfileHotkeys)
		private readonly Dictionary<string, HotkeyHandler> _profileHotkeyHandlers = new Dictionary<string, HotkeyHandler>(StringComparer.OrdinalIgnoreCase);
		private bool _suppressSizeNotifications;
		private CancellationTokenSource _sizeSaveCts;
		private const int COALESCED_SAVE_DELAY_MS = 300;
		private CancellationTokenSource _coalescedSaveCts;
		private int _viewPushDepth;
		// The animation style the window's list was last set to (see SaveApplicationSettings)
		private readonly UiThread _uiThread;

		private bool _exitApplication;
		#endregion

		// The previews' service (one per container); none without a controller
		private Services.IThumbnailManager Previews() => this.Controller?.Create<Services.IThumbnailManager>();

		public MainFormPresenter(IApplicationController controller, IMainFormView view, IMediator mediator, IThumbnailConfiguration configuration, IConfigurationStorage configurationStorage,
			Services.IProcessMonitor processMonitor)
			: base(controller, view)
		{
			this._mediator = mediator;
			this._configuration = configuration;
			this._configurationStorage = configurationStorage;
			this._processMonitor = processMonitor;

			this._openClients = new HashSet<string>(StringComparer.Ordinal);

			this._suppressSizeNotifications = false;
			this._exitApplication = false;

			// The presenter is created on the UI thread, as the storage is: the storage raises its reload there too
			this._uiThread = new UiThread();
			this._configurationStorage.ConfigurationSaved += this.OnConfigurationSaved;
			this._configurationStorage.ConfigurationSaveFailed += this.OnConfigurationSaveFailed;
			this._configurationStorage.ProfileHotkeysSaveFailed += this.OnProfileHotkeysSaveFailed;
			this._configurationStorage.ConfigurationReloaded += this.OnConfigurationReloaded;
			this._configurationStorage.ConfigurationReloadRejected += this.OnConfigurationReloadRejected;

			this.View.FormActivated = this.Activate;
			this.View.FormMinimized = this.Minimize;
			this.View.FormCloseRequested = this.Close;
			this.View.ShutdownConfirmed = this.EndForShutdown;
			this.View.ViewShown = this.OnViewShown;
			this.View.ApplicationSettingsChanged = this.UserEdit(this.SaveApplicationSettings);
			this.View.ApplicationSettingsCoalescedChanged = this.UserEdit(this.ScheduleCoalescedApplicationSettingsSave);
			this.View.ThumbnailsSizeChanged = this.UserEdit(this.UpdateThumbnailsSize);
			this.View.AboutLinkActivated = url => this.OpenLink(url, "GitHub link");
			this.View.ApplicationExitRequested = this.ExitApplication;
			// The previews' service holds both of the tray menu's ticked rows
			this.View.TrayPreviewsHiddenRequested = () => this.Previews()?.AllPreviewsHidden ?? false;
			this.View.TrayHotkeysOnRequested = () => this.Previews()?.HotkeysOn ?? true;
			this.View.TrayHideAllPreviewsToggled = () => this.Previews()?.ToggleHideAllPreviews();
			this.View.TrayHotkeysToggled = () => this.Previews()?.ToggleHotkeys();
			this.View.ClientHotkeyChanged = this.UserEdit<string, Keys>(this.SaveClientHotkey);
			this.View.CycleGroupSelected = this.UserEdit<int>(this.SelectCycleGroup);
			this.View.CycleGroupRemoveRequested = this.UserEdit<int>(this.RemoveCycleGroup);
			this.View.CycleGroupRenameRequested = this.UserEdit<int, string>(this.RenameCycleGroup);
			this.View.CycleGroupDuplicateRequested = this.UserEdit<int, string>(this.DuplicateCycleGroup);
			this.View.CycleGroupHotkeyChanged = this.UserEdit<int, bool, Keys>(this.SaveCycleGroupHotkey);
			this.View.CycleGroupMembershipChanged = this.UserEdit<int, string, bool>(this.SaveCycleGroupMembership);
			this.View.CycleGroupMembersAddRequested = this.UserEdit<int, List<string>>(this.AddCycleGroupMembers);
			this.View.CycleGroupMembershipRenumberRequested = this.UserEdit<int, List<string>>(this.RenumberCycleGroupMembership);
			this.View.CycleGroupKeepPlaceChanged = this.UserEdit<int, bool>(this.SaveCycleGroupKeepPlace);
			this.View.MinimizeAllHotkeyChanged = this.UserEdit<Keys>(this.SaveMinimizeAllHotkey);
			this.View.RefreshAllHotkeyChanged = this.UserEdit<Keys>(this.SaveRefreshAllHotkey);
			this.View.HideAllPreviewsHotkeyChanged = this.UserEdit<Keys>(this.SaveToggleHideAllPreviewsHotkey);
			this.View.ToggleHotkeysHotkeyChanged = this.UserEdit<Keys>(this.SaveToggleHotkeysHotkey);
			this.View.HotkeysOffSettingsChanged = this.UserEdit<bool, bool>(this.SaveHotkeysOffSettings);
			this.View.SwitchKeysWithHeldModifiersChanged = this.UserEdit<bool>(this.SaveSwitchKeysWithHeldModifiers);
			this.View.ProfileActivateRequested = this.ActivateProfile;
			this.View.ProfileNewRequested = this.CreateProfile;
			this.View.ProfileDuplicateRequested = this.DuplicateProfile;
			this.View.ProfileRenameRequested = this.RenameProfile;
			this.View.ProfileDeleteRequested = this.DeleteProfile;
			this.View.ProfileResetRequested = this.ResetProfileToDefaults;
			this.View.ProfileExportRequested = this.ExportConfiguration;
			this.View.ProfileImportRequested = this.ImportConfiguration;
			this.View.DiscoveredImportFilesRequested = () => this._configurationStorage.DiscoverImportableFiles();
			this.View.ProfileSelected = this.SelectProfile;
			this.View.ProfileHotkeyChanged = this.UserEdit<string, Keys>(this.SaveProfileHotkey);
			this.View.OpenProfilesFolderRequested = this.OpenProfilesFolder;
			this.View.OpenLogFolderRequested = this.OpenLogFolder;
			this.View.ThemeChanged = this.UserEdit<AppTheme>(this.ChangeTheme);
			this.View.LoginScreensRequested = this.UserEdit(this.EditLoginScreens);
			this.InitPreviews();
			this.InitOverlay();
			this.InitProfileGeneral();
			this.InitPopups();
			this.InitGameLog();
			this.InitCharacters();
			this.InitCharacterImport();
			this.InitWizard();
			this.InitHotkeyLists();
			this.InitUpdateCheck();
			this.InitIntelButton();
			this.InitDotlanButton();
			this.InitIntelFocus();
#if LINUX
			// Before Activate's StartService, which makes the WindowManager and its wmctrl lookup
			this.InitWmctrlMissingNotice(Services.Implementation.WindowManager.WmctrlMissing);
#endif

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

			// An exit that left edits unsaved left a note: said once, at the start (taking the note removes it)
			string unsavedProfile = this._configurationStorage.TakeUnsavedExitNote();
			if (unsavedProfile != null)
			{
				this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("ExitNotSaved", "The latest changes to profile \"{0}\" could not be saved: its file was locked or can't be written.", unsavedProfile));
			}

			// Before StartService registers the active profile's own hotkeys
			this.SyncProfileHotkeys();

			this.RefreshProfilesView();

			this.View.Theme = this._configurationStorage.AppSettings.Theme;

			// Restore the window position/size/state saved on last exit (startup only — not on profile switch). With Minimize to system tray or
			// Minimize instead of closing on, EVE-O usually exits from the tray menu with the window minimized, so the state saved there says
			// nothing about the next start: Start minimized alone decides it
			bool exitsMinimized = this._configuration.MinimizeToTray || this._configuration.MinimizeInsteadOfClosing;
			this.View.RestoreWindowPlacement(this._configuration.MainWindowLocation, this._configuration.MainWindowSize,
				this._configuration.MainWindowMinimized && !exitsMinimized);

			if (this._configurationStorage.HasUnappliedEdit())
			{
				this.View.ShowFooter(FooterLine.SavingPaused);
			}
			else
			{
				this.View.ShowFooter(FooterLine.None);
			}

			// To the system tray or the taskbar, as Minimize decides; never on the start whose setup wizard opens over the window
			if (this._configuration.StartMinimized && !this.FirstRunWizardDue)
			{
				this.View.Minimize();
			}

			this._mediator.Send(new StartService());
			this._lastConfiguredThumbnailSize = this._configuration.ThumbnailSize;
			this._suppressSizeNotifications = false;
		}

		private void Minimize()
		{
			this.FlushPendingCoalescedSave();

			// Minimize to system tray off: the window stays on the taskbar
			if (!this._configuration.MinimizeToTray)
			{
				return;
			}

			this.View.Hide();
		}

		private void Close(ViewCloseRequest request)
		{
			this.View.CommitActiveNumericUpDown();

			bool pendingCoalescedSave = this._coalescedSaveCts != null;
			this.CancelPendingCoalescedSave();

			// Windows only asks at this point whether it may shut down, and the player may cancel: EVE-O saves and goes on
			// running. EndForShutdown stops it when the session really ends
			bool shutdownAsked = (request != null) && (request.CloseReason == CloseReason.WindowsShutDown);
			if (this._exitApplication || !this._configuration.MinimizeInsteadOfClosing || shutdownAsked)
			{
				if (!shutdownAsked)
				{
					this.StopForExit();
				}

				// Asked before the window's fields are set, which make the profile dirty. The offer of a found config was closed, or
				// is still open, without a choice (the cleanup removes the untouched Default) and nothing was changed since: saving
				// the window's place would write Default.json again, and the next start would find a profile and offer nothing
				bool offerUnanswered = this._wizardOfferSkippedThisRun || (this._wizardOpen && this._wizardFound != null && !this._wizardFoundChoiceMade);
				bool offerKeptForNextStart = offerUnanswered && this._configurationStorage.IsFirstStartDefaultUntouched();
				if (!offerKeptForNextStart)
				{
					// Remember where/how the window was when closed so we can reopen there.
					// (The live config already reflects any external edits via hot-reload, so this
					// targeted save does not clobber hand edits.)
					this._configuration.MainWindowLocation = this.View.CurrentWindowLocation;
					this._configuration.MainWindowSize = this.View.CurrentWindowSize;
					this._configuration.MainWindowMinimized = this.View.IsCurrentlyMinimized;
					this._configurationStorage.Save();
				}

				this.SaveOrNoteAtExit();

				request.Allow = true;
				return;
			}

			if (pendingCoalescedSave && this._configurationStorage.CheckProfileFile() != ProfileFileState.Edited)
			{
				this._configurationStorage.Save();
			}

			request.Allow = false;
			this.View.Minimize();
		}

		private void StopForExit()
		{
			this._mediator.Send(new StopService()).Wait();
			this.KeepOpenFoundOfferForNextStart();
		}

		// Windows is ending the session for real
		private void EndForShutdown()
		{
			this.StopForExit();
			this.SaveOrNoteAtExit();
		}

		// Still not on disk after the last tries: the session's edits since the last save are lost. The exit goes on, with no
		// box: a note is left, and the next start tells the player. A note a cancelled shutdown left is taken back once all is saved
		private void SaveOrNoteAtExit()
		{
			if (this.TryLastSave())
			{
				this._configurationStorage.NoteUnsavedExit();
			}
			else if (!this._configurationStorage.IsDirty())
			{
				this._configurationStorage.TakeUnsavedExitNote();
			}
		}

		// The last save: a file another program holds for a moment (a virus scanner, a sync client) gets a few more tries.
		// true: it was tried again and the edits are still not on disk
		private bool TryLastSave()
		{
			bool tried = false;
			for (int attempt = 0; attempt < 4 && this._configurationStorage.IsDirty()
				&& this._configurationStorage.CheckProfileFile() != ProfileFileState.Edited && !this._configurationStorage.ActiveProfileUnreadableAtStart; attempt++)
			{
				tried = true;
				Thread.Sleep(150);
				this._configurationStorage.Save();
			}

			return tried && this._configurationStorage.IsDirty();
		}

		private async void UpdateThumbnailsSize()
		{
			if (!this._suppressSizeNotifications)
			{
				this._lastConfiguredThumbnailSize = this.View.ThumbnailSize;
				this._configuration.ThumbnailSize = this.View.ThumbnailSize;
				// the Shape list's monitor goes with the size it was chosen for
				this._configuration.ThumbnailSizeMonitor = this.View.ThumbnailSizeMonitor;
				await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
				this.ScheduleCoalescedConfigurationSave();
			}
		}


		// Clients that appeared (ThumbnailListUpdated): their rows on the Characters page become open rows. The rows are
		// pushed, never edited by the view, so a hidden preview shown again saves nothing (the Active Clients list's check
		// event once saved the profile each time such a window appeared)
		public void AddThumbnails(IList<string> thumbnailTitles)
		{
			lock (this._openClients)
			{
				foreach (string title in thumbnailTitles)
				{
					this._openClients.Add(title);
				}
			}

			this.PushCharactersToView();
		}

		// Clients that closed: their rows stay while a setting holds the title, as "not open"
		public void RemoveThumbnails(IList<string> thumbnailTitles)
		{
			lock (this._openClients)
			{
				foreach (string title in thumbnailTitles)
				{
					this._openClients.Remove(title);
				}
			}

			this.PushCharactersToView();
		}

		// Apply a per-client hotkey change from the GUI live, without a restart (issue #13). The Characters page's Hotkey
		// column reports here, as the Hotkeys tab's per-client rows did
		private async void SaveClientHotkey(string title, Keys hotkey)
		{
			// A key something else holds is refused as 01, 04 and 05 refuse it: the reason in the approved rows, the line under the table, and
			// the cell keeps its old key (the row's own key does not refuse itself)
			HotkeyRefusal refusal = this.DrawnRefusalOfKey(hotkey, null, title);
			this.View.ShowClientHotkeyRefusal(refusal);
			if (refusal != null)
			{
				this.View.SetClientHotkey(title, this._configuration.GetClientHotkey(title));
				return;
			}

			this._configuration.SetClientHotkey(title, hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCharactersToView();
			this.PushClientHotkeysHeld();
		}

		// The characters whose key another program holds (the Hotkey cells' refused look), as 04's boxes are told theirs
		private void PushClientHotkeysHeld()
		{
			KeysConverter converter = new KeysConverter();
			this.View.SetClientHotkeysHeld(this._configuration.GetClientHotkeys()
				.Where(client => (client.Value != Keys.None) && this._clashedKeys.Contains(converter.ConvertToInvariantString(client.Value)))
				.Select(client => client.Key).ToList());
		}

		// The Characters page's Hide preview column (the Active Clients tab's tick before it): the flag goes into the
		// profile and is saved; the previews read it at their next refresh (ThumbnailManager.RefreshThumbnails)
		private async void UpdateThumbnailState(string title, bool isDisabled)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			this._configuration.ToggleThumbnail(title, isDisabled);
			await this._mediator.Send(new SaveConfiguration());
			this.PushCharactersToView();
		}

		private void CancelPendingSizeSave()
		{
			if (this._sizeSaveCts == null)
			{
				return;
			}

			CancellationTokenSource cts = this._sizeSaveCts;
			this._sizeSaveCts = null;
			cts.Cancel();
			cts.Dispose();
		}

		private void ScheduleCoalescedConfigurationSave()
		{
			this.CancelPendingCoalescedSave();

			CancellationTokenSource cts = new CancellationTokenSource();
			this._coalescedSaveCts = cts;
			CancellationToken token = cts.Token;

			TaskScheduler scheduler = SynchronizationContext.Current != null
				? TaskScheduler.FromCurrentSynchronizationContext()
				: TaskScheduler.Current;

			_ = Task.Delay(COALESCED_SAVE_DELAY_MS, token).ContinueWith(t =>
			{
				if (!t.IsCanceled && ReferenceEquals(this._coalescedSaveCts, cts))
				{
					this._coalescedSaveCts = null;
					cts.Dispose();
					this.PerformCoalescedSave();
				}
			}, scheduler);
		}

		private async void PerformCoalescedSave()
		{
			// A file that can't be read now is left to Save, which holds the write and tries again
			if (this._configurationStorage.CheckProfileFile() == ProfileFileState.Edited)
			{
				return;
			}

			this._configurationStorage.Save();
			await this._mediator.Send(new SaveConfiguration());
		}

		private void FlushPendingCoalescedSave()
		{
			if (this._coalescedSaveCts == null)
			{
				return;
			}

			this.CancelPendingCoalescedSave();
			if (this._configurationStorage.CheckProfileFile() != ProfileFileState.Edited)
			{
				this._configurationStorage.Save();
			}
		}

		private void CancelPendingCoalescedSave()
		{
			if (this._coalescedSaveCts == null)
			{
				return;
			}

			CancellationTokenSource cts = this._coalescedSaveCts;
			this._coalescedSaveCts = null;
			cts.Cancel();
			cts.Dispose();
		}

		// A preview resize on screen saves the new ThumbnailSize to the active profile. When the settings window is hidden and
		// a profile switch or reload is still deferred (_uiSettingsStale), saving the size directly keeps the UI push deferred
		// until the window is actually shown (review P7-01 /)
		private async void SaveCommittedThumbnailSize()
		{
			if (this._uiSettingsStale)
			{
				this._configurationStorage.Save();
				await this._mediator.Send(new SaveConfiguration());
				return;
			}

			this.SaveApplicationSettings();
		}

		public void UpdateThumbnailSize(Size size)
		{
			if (!this._uiSettingsStale)
			{
				this._suppressSizeNotifications = true;
				this.View.ThumbnailSize = size;
				this._suppressSizeNotifications = false;
			}

			this._configuration.ThumbnailSize = size;
			this._lastConfiguredThumbnailSize = size;

			this.CancelPendingSizeSave();
			CancellationTokenSource cts = new CancellationTokenSource();
			this._sizeSaveCts = cts;
			CancellationToken token = cts.Token;
			_ = System.Threading.Tasks.Task.Delay(500, token).ContinueWith(t =>
			{
				if (!t.IsCanceled && ReferenceEquals(this._sizeSaveCts, cts))
				{
					this._sizeSaveCts = null;
					cts.Dispose();
					this.SaveCommittedThumbnailSize();
				}
			}, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
		}

		public void CommitThumbnailSize(Size size)
		{
			this.CancelPendingSizeSave();
			if (!this._uiSettingsStale)
			{
				this._suppressSizeNotifications = true;
				this.View.ThumbnailSize = size;
				this._suppressSizeNotifications = false;
			}

			this._configuration.ThumbnailSize = size;
			this._lastConfiguredThumbnailSize = size;
			this.SaveCommittedThumbnailSize();
		}

		// Starts the program that opens the forum link (the update page); a test sets one that starts nothing
		internal Action<ProcessStartInfo> DocumentationLinkStart { get; set; } = info => Process.Start(info);

		// An https address in the default browser; what names the link in the log line when it can't be opened. drawn: a page the intel or
		// Dotlan button opens, whose failure the drawn message says (05 D52); else today's message
		private void OpenLink(string url, string what, bool drawn = false)
		{
			// https://brockallen.com/2016/09/24/process-start-for-urls-on-net-core/
			// https://github.com/dotnet/runtime/issues/17938
#if LINUX
			string xdgOpen = WmctrlCommand.XdgOpenPath(Environment.GetEnvironmentVariable("PATH"), System.IO.File.Exists);
			ProcessStartInfo processStartInfo = new ProcessStartInfo(xdgOpen, new Uri(url).AbsoluteUri);
#else
			ProcessStartInfo processStartInfo = new ProcessStartInfo(new Uri(url).AbsoluteUri);
			processStartInfo.UseShellExecute = true;
#endif
			try
			{
				this.DocumentationLinkStart(processStartInfo);
			}
			// No program for https links, a policy that blocks the link, or no xdg-open under Wine: the click's throw would reach
			// Application.ThreadException, and ExceptionHandler would end EVE-O (and every preview and hotkey) over a link.
			// Logged to the cycle log, and EVE-O goes on, as MainForm.OpenFolder does for its own Process.Start. A drawn page's address may
			// hold the text the player copied, and Process.Start's message quotes the address: only the kind of failure is logged for one
			catch (Exception ex) when ((ex is System.ComponentModel.Win32Exception) || (ex is InvalidOperationException) || (ex is System.IO.FileNotFoundException))
			{
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"{what} not opened: {(drawn ? MainFormPresenter.LinkFailureKind(ex) : ex.Message)}"));
				// The player can still reach the page: the message names the address
				if (drawn)
				{
					this.View.ShowLinkNotOpened(url);
					return;
				}

				this.View.ShowMessage(MainFormPresenter.ProfileHotkeyText("DocumentationLinkFailed", "The link could not be opened. Open this address in your browser: {0}", url));
			}
		}

		// The kind of failure to open a page, without the exception's text: its type, and Windows' error code when it has one
		private static string LinkFailureKind(Exception ex)
		{
			string kind = ex.GetType().Name;
			return (ex is System.ComponentModel.Win32Exception windows) ? FormattableString.Invariant($"{kind} {windows.NativeErrorCode}") : kind;
		}

		// The Linux build's notice that wmctrl is missing (WindowManager.WmctrlMissingNotice), in the words of the README's
		// Linux requirement
		internal const string WmctrlMissingKey = "MainForm.WmctrlMissing";
		internal const string WmctrlMissingEnglish = "wmctrl was not found, so client switching doesn't work in Wine compatibility mode. Install the package wmctrl on the host (or set EVEO_WMCTRL to its path) and restart EVE-O.";

		// The notice is posted, as the hotkey clash notice is: the lookup runs inside Activate's StartService and a dropped switch
		// may run on a pool thread, and the notice tells itself once, so this posts once per session
		internal void InitWmctrlMissingNotice(Services.Implementation.WindowManager.WmctrlMissingNotice notice)
		{
			notice.SetShow(() => this._uiThread.Post(() => MainFormPresenter.ShowWmctrlMissingNotice(this.View)));
		}

		internal static void ShowWmctrlMissingNotice(IMainFormView view)
		{
			view.ShowNotice(LocalizationExtensions.GetString(MainFormPresenter.WmctrlMissingKey, MainFormPresenter.WmctrlMissingEnglish));
		}

		private void ExitApplication()
		{
			this._exitApplication = true;
			this.UnregisterProfileHotkeys();
			this.View.Close();
		}
	}
}
