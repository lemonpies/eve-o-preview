using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.Services.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		// --- Profiles ---
		private void RefreshProfilesView()
		{
			IReadOnlyList<string> names = this._configurationStorage.GetProfileNames();
			this.View.SetProfiles(names, this._configurationStorage.ActiveProfileName);
			this.View.IconName = this._configuration.IconName;
			this.PushProfileDetails(names);
			// the icon picked for a profile that is not the active one is saved in its file, the active one's with the configuration. Wired where
			// the page's data is pushed (Activate, and each time the page is opened), before the page can be used
			this.View.ProfileIconChanged = this.UserEdit<string, string>(this.SaveProfileIcon);
			this.SelectProfile(this.View.SelectedProfileName ?? this._configurationStorage.ActiveProfileName);
			this.View.SetStorageDetails(
				this._configurationStorage.ProfilesDirectory,
				this._configurationStorage.AppSettingsDirectory,
				this._configurationStorage.StorageSource);
			// Debug mode is app-wide, so a switch leaves it as it was; the card is shown again for the folder's size
			this.ShowDebugMode();
		}

		private void OpenProfilesFolder()
		{
			string folder = this._configurationStorage.ProfilesDirectory;
			this.View.OpenFolder(folder);
		}

		// The logs folder, or while debug mode has not made it the folder it would be in (the crash dump's): opening it never makes it
		private void OpenLogFolder()
		{
			string folder = CsvLog.Folder;
			this.View.OpenFolder(Directory.Exists(folder) ? folder : Path.GetDirectoryName(folder));
		}

		// --- Debug mode --- The card in the Setup page's EVE-BridgeView files and logs window and the start's reminder. Null with a view that has no
		// card (IDebugModeView)
		private IDebugModeView _debugModeView;

		// The reminder's clock (test seam)
		internal Func<DateTime> DebugModeClock { get; set; } = () => DateTime.UtcNow;

		private void WireDebugMode(IDebugModeView view)
		{
			this._debugModeView = view;
			if (view == null)
			{
				return;
			}

			view.DebugModeChanged = this.UserEdit<bool>(this.SaveDebugMode);
			view.DeleteLogsRequested = this.DeleteDebugLogs;
			view.DebugModeCardShown = this.ShowDebugMode;
			view.DiagnosticsClientTitles = this.ClientTitlesForDiagnostics;
			this.ShowDebugMode();
		}

		// The clients the active profile has settings for, the ones open now and the titles of the other programs' windows EVE-O shows now, asked
		// for when Collect diagnostics is to leave names and window titles out. A configuration that is not EVE-O's own has no settings to give
		private IReadOnlyList<string> ClientTitlesForDiagnostics()
		{
			List<string> open = this.OpenClientTitles();
			Services.IThumbnailManager previews = this.Previews();
			return ((this._configuration as ThumbnailConfiguration)?.GetClientSettingTitles() ?? Enumerable.Empty<string>())
				.Concat(open)
				.Concat(open.Where(title => KnownCharacters.KindOf(title) == KnownCharacterKind.OtherProgram).Select(title => previews?.GetClientByTitle(title)?.WindowTitle))
				.Where(title => !string.IsNullOrEmpty(title)).Distinct(StringComparer.Ordinal).ToList();
		}

		private void ShowDebugMode()
		{
			if (this._debugModeView == null)
			{
				return;
			}

			string folder = CsvLog.Folder;
			using (this.PushingToView())
			{
				this._debugModeView.SetDebugMode(this._configuration.DebugMode, folder, DiagnosticLogs.LogCount(folder), DiagnosticLogs.FolderBytes(folder));
			}
		}

		// The card's box: on starts the reminder's counts, off clears them. No restart: CsvLog reads the setting at every line. The setting
		// and the counts are app-wide: they are saved with the app settings, not with the profile
		private void SaveDebugMode(bool on)
		{
			if (on != this._configuration.DebugMode)
			{
				if (on)
				{
					DebugModeReminder.TurnOn(this._configuration, this.DebugModeClock());
				}
				else
				{
					DebugModeReminder.TurnOff(this._configuration);
				}

				this._configurationStorage.SaveAppSettings();
			}

			this.ShowDebugMode();
		}

		// Delete the logs (the view asked first): the CSV files of the logs folder, never the crash dump, the priority ledger or the animation
		// marker (none of them is in it). A log still on writes its header again at its next line
		private void DeleteDebugLogs()
		{
			int left = DiagnosticLogs.DeleteLogs(CsvLog.Folder);
			if (left > 0)
			{
				this._debugModeView?.ShowLogsNotDeleted(left);
			}

			this.ShowDebugMode();
		}

		// A start (the update notice's moment, OnRunStarting): with debug mode on one more session is counted, and the reminder asks
		// once both of its counts have passed
		private void OnDebugModeStart()
		{
			DateTime now = this.DebugModeClock();
			if (!DebugModeReminder.CountSession(this._configuration, now))
			{
				return;
			}

			this._configurationStorage.SaveAppSettings();
			if (DebugModeReminder.IsDue(this._configuration, now))
			{
				this._debugModeView?.ShowDebugModeReminder(DebugModeReminder.Days(this._configuration, now), this._configuration.DebugModeSessions,
					DiagnosticLogs.FolderBytes(CsvLog.Folder), this.OnDebugModeReminderChosen);
			}
		}

		private void OnDebugModeReminderChosen(DebugModeReminderChoice choice)
		{
			DebugModeReminder.Answer(this._configuration, choice, this.DebugModeClock());
			this._configurationStorage.SaveAppSettings();
			this.ShowDebugMode();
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

		// the icon and the hotkey of every profile, for the Profiles page's list and its settings card
		private void PushProfileDetails(IReadOnlyList<string> names)
		{
			Dictionary<string, string> icons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			foreach (string name in names)
			{
				string icon = this._configurationStorage.GetProfileIcon(name);
				if (!string.IsNullOrEmpty(icon))
				{
					icons[name] = icon;
				}
			}

			Dictionary<string, Keys> hotkeys = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase);
			foreach (KeyValuePair<string, string> pair in this._configurationStorage.GetProfileHotkeys())
			{
				Keys key = this._configuration.StringToKey(pair.Value);
				if (key != Keys.None)
				{
					hotkeys[pair.Key] = key;
				}
			}

			this.View.SetProfileDetails(icons, hotkeys);
		}

		// the icon the settings card picked for a profile that is not the active one goes into that profile's file. The active one's is the live
		// IconName setting: saved with the configuration alone, as a box of the page saves its own setting, not by the save of the whole window's
		// settings (which could ask the login screen question first, or push the window's values back). The list shows what the files hold
		// afterwards, whether it was saved or not
		private async void SaveProfileIcon(string profileName, string iconName)
		{
			if (string.IsNullOrEmpty(profileName) || string.IsNullOrEmpty(iconName))
			{
				return;
			}

			if (string.Equals(profileName, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
			{
				this._configuration.IconName = iconName;
				await this._mediator.Send(new EveOPreview.Mediator.Messages.SaveConfiguration());
				return;
			}

			if (!this._configurationStorage.SetProfileIcon(profileName, iconName))
			{
				this.View.ShowProfilesMessage(ProfilesMessage.IconNotSaved, profileName);
			}

			this.PushProfileDetails(this._configurationStorage.GetProfileNames());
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

			// 06-15: another profile's switch key (06-15a), or a key a profile uses itself (06-15b) named by its drawn use (the three 05-intel
			// keys by their drawn labels by design, A)
			string switchesTo = (hotkey == Keys.None) ? null : this.ProfileSwitchedToBy(hotkey, profileName);
			(string Profile, string UseRow, string UseArg)? used = ((hotkey == Keys.None) || (switchesTo != null)) ? null : this.FindProfileHotkeyUse(hotkey);
			if ((switchesTo != null) || (used != null))
			{
				string keyText = this._configuration.KeyToString(hotkey);
				if (switchesTo != null)
				{
					this.View.ShowProfilesMessage(ProfilesMessage.HotkeySwitchesToProfile, keyText, switchesTo);
				}
				else
				{
					this.View.ShowProfilesMessage(ProfilesMessage.HotkeyUsedInProfile,
						new[] { keyText, used.Value.Profile, used.Value.UseRow }.Concat((used.Value.UseArg != null) ? new[] { used.Value.UseArg } : Array.Empty<string>()).ToArray());
				}

				this.View.SetProfileHotkey(profileName, current);
				this.PushProfileDetails(this._configurationStorage.GetProfileNames());
				return;
			}

			if (!this._configurationStorage.SetProfileHotkey(profileName, (hotkey == Keys.None) ? null : this._configuration.KeyToString(hotkey)))
			{
				// Its file is gone
				this.RefreshProfilesView();
				return;
			}

			this.SyncProfileHotkeys();
			// The list's second line of the profile shows its key
			this.PushProfileDetails(this._configurationStorage.GetProfileNames());
		}

		// The Profiles tab's messages, the same way (the tab's own texts are in MainForm.TabText)
		private static string ProfilesTabText(string name, string english, params object[] args)
		{
			return LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage." + name, english), english, args);
		}

		private const string GenericProfileNameEnglish = "Profile {0}";

		// A name left empty is the next free generic one, as a new cycle group's (CreateCycleGroupAsking); Cancel (null) makes no profile
		private async void CreateProfile()
		{
			int loads = this._profileLoads;
			string name = this.View.PromptForProfileName();
			if ((name == null) || (loads != this._profileLoads))
			{
				return;
			}

			if (string.IsNullOrWhiteSpace(name))
			{
				name = this.NextFreeGenericProfileName();
			}

			if (!this._configurationStorage.CreateProfile(name))
			{
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("CreateFailed", "Could not create profile. The name may be invalid or already in use."));
				return;
			}

			await this.FinalizeNewProfileSwitch(name);
		}

		// "Profile N" by the lowest N no profile is called, in any case (a profile is a file, and Windows' file names ignore case)
		private string NextFreeGenericProfileName()
		{
			HashSet<string> taken = new HashSet<string>(this._configurationStorage.GetProfileNames(), StringComparer.OrdinalIgnoreCase);
			int number = 1;
			string name;
			do
			{
				name = MainFormPresenter.ProfilesTabText("GenericProfileName", MainFormPresenter.GenericProfileNameEnglish, number);
				number++;
			}
			while (taken.Contains(name));

			return name;
		}

		// The copy is added to the list and selected there; the active profile stays the active one, and Activate switches when the player wants to
		private void DuplicateProfile()
		{
			int loads = this._profileLoads;
			// the copy is of the profile selected on the page (the active one when none is)
			string sourceName = this.View.SelectedProfileName;
			if (string.IsNullOrEmpty(sourceName))
			{
				sourceName = this._configurationStorage.ActiveProfileName;
			}

			string name = this.View.PromptForProfileDuplicate(sourceName);
			if (string.IsNullOrWhiteSpace(name) || (loads != this._profileLoads))
			{
				return;
			}

			if (!this._configurationStorage.DuplicateProfile(sourceName, name))
			{
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("DuplicateFailed", "Could not duplicate profile. The name may be invalid or already in use."));
				return;
			}

			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
			this.View.SelectProfileInList(name);
		}

		private async Task FinalizeNewProfileSwitch(string name)
		{
			this.SyncProfileHotkeys();
			if (!this.SaveAndSwitchProfile(name))
			{
				// the page's drawn message of a switch that failed (06-12), as Activate's
				this.View.ShowProfilesMessage(ProfilesMessage.NotActivated, name);
				this.RefreshProfilesView();
				this.View.SelectProfileInList(name);
				return;
			}

			this.RefreshProfilesView();

			await this.ApplyConfigurationToUi();
			if (string.Equals(name, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
			{
				this.RefreshProfilesView();
			}
			// the new profile is the one selected on the page
			this.View.SelectProfileInList(name);
			this.View.ShowFooter(FooterLine.SwitchedToNewProfile, default, name);
		}

		private void RenameProfile(string oldName)
		{
			if (string.IsNullOrEmpty(oldName))
			{
				return;
			}

			int loads = this._profileLoads;
			string newName = this.View.PromptForProfileRename(oldName);
			if (string.IsNullOrWhiteSpace(newName) || (loads != this._profileLoads))
			{
				return;
			}

			if (string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			bool wasActive = string.Equals(oldName, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase);
			if (wasActive)
			{
				this.View.CommitActiveNumericUpDown();
				bool pendingSizeSave = this._sizeSaveCts != null;
				this.CancelPendingSizeSave();
				if ((pendingSizeSave || this._configurationStorage.IsDirty()) && !this._configurationStorage.HasUnappliedEdit())
				{
					this._configurationStorage.Save();
				}
			}

			if (!this._configurationStorage.RenameProfile(oldName, newName))
			{
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("RenameFailed", "Could not rename profile. The name may be invalid or already in use."));
				return;
			}

			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
			this.View.SelectProfileInList(newName);
			this.SelectProfile(newName);
		}

		private void DeleteProfile(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return;
			}

			if (string.Equals(name, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
			{
				// The page offers Delete only for a profile that is not the active one; this one became active while its question was open
				this.View.ShowProfilesMessage(ProfilesMessage.DeleteRefused, name);
				this.RefreshProfilesView();
				return;
			}

			if (!this._configurationStorage.DeleteProfile(name))
			{
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("DeleteFailed", "Could not delete profile \"{0}\". The active profile and the last remaining profile cannot be deleted.", name));
				return;
			}

			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
		}

		private async void ResetProfileToDefaults()
		{
			int loads = this._profileLoads;
			if (!this.View.PromptResetToDefaults() || (loads != this._profileLoads))
			{
				return;
			}

			if (!this._configurationStorage.ResetActiveProfileToDefaults())
			{
				this.ShowSavingHeld();
				return;
			}

			// The characters added by hand go with the settings they were added to
			this._addedCharacterTitles.Remove(this._configurationStorage.ActiveProfileName ?? string.Empty);
			this.CancelPendingSizeSave();
			this.CancelPendingCoalescedSave();
			await this.ApplyConfigurationToUi();
			this.RefreshProfilesView();
			this.ShowProfilesPageHotkeysTaken(this._configurationStorage.ActiveProfileName, this._configuration);
		}

		// The profile could not be replaced because saving it is held: the status says which, as it does for a held or failed save. A file
		// another program holds at this moment is not saved; an edit not applied, or a profile unreadable at the start, pauses saving
		private void ShowSavingHeld()
		{
			bool locked = !this._configurationStorage.ActiveProfileUnreadableAtStart && (this._configurationStorage.CheckProfileFile() == ProfileFileState.Unreadable);
			this.View.ShowFooter(locked ? FooterLine.NotSaved : FooterLine.SavingPaused);
		}

		private void ChangeTheme(AppTheme theme)
		{
			this.SetAppTheme(theme);
			this.View.RecreateWindow();
		}

		// The theme set app-wide and saved, and the colour mode the window's controls are drawn in following it (the Setup page's Theme,
		// the wizard's first page); the window is made again by the caller, now or when the wizard closes. Not saved, the player is told as
		// for any other app setting: the theme holds for this session
		private void SetAppTheme(AppTheme theme)
		{
			this._configurationStorage.AppSettings.Theme = theme;
			this.SaveAppSettingsOrWarn();
			Program.ApplyColorMode(theme);
		}

		// The Setup page's Always on top: the window follows it already (MainForm.AlwaysOnTopEdited); kept app-wide, whatever profile is active
		private void SaveSettingsWindowAlwaysOnTop(bool on)
		{
			if (this._configurationStorage.AppSettings.SettingsWindowAlwaysOnTop != on)
			{
				this._configurationStorage.AppSettings.SettingsWindowAlwaysOnTop = on;
				this.SaveAppSettingsOrWarn();
			}
		}

		private void ExportConfiguration()
		{
			string path = this.View.PromptExportPath();
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			string name = this._configurationStorage.ActiveProfileName;
			this.View.ShowProfilesMessage(this._configurationStorage.ExportProfile(path) ? ProfilesMessage.Exported : ProfilesMessage.NotExported, name, path);
		}

		// The Profiles page's import: the file pick, the preview of what comes over, the new profile(s), and the messages. The reading,
		// the preview and the saving are ImportProfilesFrom (MainFormPresenter.ProfileImport.cs), which the setup wizard calls too
		private void ImportConfiguration(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				path = this.View.PromptImportPath();
				if (string.IsNullOrEmpty(path))
				{
					return;
				}
			}

			ProfileImportOutcome outcome = this.ImportProfilesFrom(path);
			if (outcome.Status == ProfileImportStatus.Cancelled)
			{
				// User cancelled: changes nothing
				return;
			}

			if (outcome.Status == ProfileImportStatus.NothingSaved)
			{
				// 06-5c (06 B24)
				this.View.ShowProfilesMessage(ProfilesMessage.ImportNothingSaved);
				return;
			}

			if (outcome.Status != ProfileImportStatus.Imported)
			{
				// B25's File Not Read, with the line of the error where the reader knows it
				if (outcome.RefusalLine > 0)
				{
					this.View.ShowProfilesMessage(ProfilesMessage.FileNotReadAtLine, outcome.RefusalLine.ToString(CultureInfo.CurrentCulture));
				}
				else
				{
					this.View.ShowProfilesMessage(ProfilesMessage.FileNotRead);
				}

				return;
			}

			List<string> importedNames = outcome.Names;
			this.SyncProfileHotkeys();
			this.RefreshProfilesView();

			if (importedNames.Count == 1)
			{
				string name = importedNames[0];
				// One profile came over: Yes makes it the active one as the Activate button does, No leaves it in the list (06-1, then 06-2)
				if (this.View.PromptUseImportedProfile(name))
				{
					this.ActivateProfile(name);
				}
				else
				{
					this.View.ShowProfilesMessage(ProfilesMessage.Imported, name);
				}

				this.ShowProfilesPageHotkeysTaken(name, this._configurationStorage.GetProfileConfigurations()
					.Where(profile => string.Equals(profile.Key, name, StringComparison.OrdinalIgnoreCase)).Select(profile => profile.Value).FirstOrDefault());
			}
			else
			{
				this.View.ShowProfilesMessage(ProfilesMessage.ImportedSeveral, importedNames.Count.ToString(CultureInfo.CurrentCulture), string.Join(", ", importedNames));
			}

			if (outcome.NotSavedNames.Count > 0)
			{
				this.View.ShowProfilesMessage(ProfilesMessage.ImportNotSaved, string.Join(", ", outcome.NotSavedNames));
			}
		}

		private string MakeUniqueProfileName(string rawName)
		{
			string baseName = ConfigurationStorage.IsValidProfileName(rawName) ? rawName : "Imported";
			return ProfileImportSections.UniqueName(baseName, name => this._configurationStorage.GetProfileNames().Contains(name, StringComparer.OrdinalIgnoreCase));
		}

		// The failure streak's tray notice has been shown
		private bool _saveFailureNoticed;

		// The write of the profile file failed (raised on the window thread): the status says so each time, and one tray notice is
		// shown for a streak of failures, until a save goes through. Never a box, and the exit is never held
		private void OnConfigurationSaveFailed()
		{
			this.View.ShowFooter(FooterLine.NotSaved);
			if (!this._saveFailureNoticed)
			{
				this._saveFailureNoticed = true;
				this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("ExitNotSaved", "The latest changes to profile \"{0}\" could not be saved: its file was locked or can't be written.", this._configurationStorage.ActiveProfileName));
			}
		}

		// The write of the profile hotkeys file failed (the change just made is lost, though the key works until EVE-BridgeView restarts): the
		// same as for the profile file, the status says so each time and one tray notice is shown for a streak, which the storage
		// marks (it ends with a write that goes through). Never a box
		private void OnProfileHotkeysSaveFailed(bool startsStreak)
		{
			this.View.ShowFooter(FooterLine.HotkeyNotSaved);
			if (startsStreak)
			{
				this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("HotkeysNotSavedNotice", "The profile hotkey you just set could not be saved: its file (EVE-O-Preview.profile-hotkeys) is locked or can't be written. It works until EVE-BridgeView restarts. Close whatever holds the file, then set the hotkey again."));
			}
		}

		private void OnConfigurationSaved()
		{
			this._saveFailureNoticed = false;
			// The time in the language's long time format
			this.View.ShowFooter(FooterLine.Saved, DateTime.Now);
		}

		// An edit of the profile file that can't be read: until it is fixed no save is made, so the user is told (the
		// storage raises this on the window thread)
		private void OnConfigurationReloadRejected(string error)
		{
			this.View.ShowFooter(FooterLine.SavingPaused);
			this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("ReloadRejected", "Profile \"{0}\" was edited but can't be read ({1}). The edit isn't applied, and nothing is saved until it is fixed.", this._configurationStorage.ActiveProfileName, error));
		}

		// The file watcher reloaded the active profile after an edit outside EVE-O. Without a push the window would keep
		// the old values, and the next settings edit would save them over the edit. Raised on the window thread, as the
		// storage applies the reload: the view follows after it.
		private void OnConfigurationReloaded()
		{
			if (!this._configurationStorage.HasUnappliedEdit())
			{
				this.View.ShowFooter(FooterLine.Reloaded, DateTime.Now);
			}

			this._uiThread.Post(this.ApplyReloadedConfigurationToUi);
		}
	}
}
