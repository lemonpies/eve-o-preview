using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		// --- Profiles ---
		private void RefreshProfilesView()
		{
			this.View.SetProfiles(this._configurationStorage.GetProfileNames(), this._configurationStorage.ActiveProfileName);
			this.SelectProfile(this._configurationStorage.ActiveProfileName);
			this.View.SetStorageDetails(
				this._configurationStorage.ProfilesDirectory,
				this._configurationStorage.AppSettingsDirectory,
				this._configurationStorage.StorageSource);
		}

		private void OpenProfilesFolder()
		{
			string folder = this._configurationStorage.ProfilesDirectory;
			this.View.OpenFolder(folder);
		}

		private void OpenLogFolder()
		{
			string folder = AppContext.BaseDirectory;
			this.View.OpenFolder(folder);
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

		// The Profiles tab's messages, the same way (the tab's own texts are in MainForm.TabText)
		private static string ProfilesTabText(string name, string english, params object[] args)
		{
			return LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfilesTabPage." + name, english), english, args);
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
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("CreateFailed", "Could not create profile. The name may be invalid or already in use."));
				return;
			}

			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
		}

		private void DeleteProfile(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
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

			this.CancelPendingSizeSave();
			this.CancelPendingCoalescedSave();
			this._configurationStorage.ResetActiveProfileToDefaults();
			await this.ApplyConfigurationToUi();
			this.RefreshProfilesView();
			this.ShowProfileHotkeysTaken(this._configurationStorage.ActiveProfileName, this._configuration);
		}

		private void ChangeTheme(AppTheme theme)
		{
			this._configurationStorage.AppSettings.Theme = theme;
			this._configurationStorage.SaveAppSettings();
			Program.ApplyColorMode(theme);
			this.View.RecreateWindow();
		}

		private void ExportConfiguration()
		{
			string path = this.View.PromptExportPath();
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			this.View.ShowMessage(this._configurationStorage.ExportProfile(path)
				? MainFormPresenter.ProfilesTabText("ExportDone", "Configuration exported.")
				: MainFormPresenter.ProfilesTabText("ExportFailed", "Could not export the configuration."));
		}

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

			ProfileImportReport report = ProfileImportReader.Read(path);
			if (!report.IsValidProfile)
			{
				ProfileImportLog.WriteRefusal(path, report.RefusalReason);
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("ImportFailed", "Could not import that file. Make sure it is a valid EVE-O Preview configuration."));
				return;
			}

			string baseName = !string.IsNullOrEmpty(report.DefaultProfileName) ? report.DefaultProfileName : Path.GetFileNameWithoutExtension(path);
			string candidateName = this.MakeUniqueProfileName(baseName);

			ProfileImportChoice choice = this.View.PromptProfileImportPreview(report, candidateName, name => this._configurationStorage.GetProfileNames().Contains(name, StringComparer.OrdinalIgnoreCase));
			if (choice == null)
			{
				// User cancelled: changes nothing
				return;
			}

			List<string> importedNames = new List<string>();

			if (choice.SelectedProfiles != null)
			{
				foreach (string sourceProfileName in choice.SelectedProfiles)
				{
					ProfileImportReport profileReport = report.GetReportForProfile(sourceProfileName);
					string targetName = this.MakeUniqueProfileName(sourceProfileName);
					ThumbnailConfiguration importedConfig = profileReport.CreateConfiguration(choice.EnabledSections);
					string createdName = this._configurationStorage.ImportProfile(path, importedConfig, targetName);
					if (createdName != null)
					{
						importedNames.Add(createdName);
						ProfileImportLog.Write(path, createdName, profileReport.KeptCount, profileReport.ChangedCount, profileReport.DroppedCount, "imported");
					}
				}
			}
			else
			{
				ThumbnailConfiguration importedConfig = report.CreateConfiguration(choice.EnabledSections);
				string targetName = !string.IsNullOrWhiteSpace(choice.TargetProfileName)
					? choice.TargetProfileName
					: candidateName;

				string createdName = this._configurationStorage.ImportProfile(path, importedConfig, targetName);
				if (createdName != null)
				{
					importedNames.Add(createdName);
					ProfileImportLog.Write(path, createdName, report.KeptCount, report.ChangedCount, report.DroppedCount, "imported");
				}
			}

			if (importedNames.Count > 0)
			{
				this.SyncProfileHotkeys();
				this.RefreshProfilesView();

				if (importedNames.Count == 1)
				{
					string name = importedNames[0];
					this.View.ShowMessage(MainFormPresenter.ProfilesTabText("ImportDone", "Imported as profile \"{0}\". Select it in the list and click Activate to use it.", name));
					this.ShowProfileHotkeysTaken(name, this._configurationStorage.GetProfileConfigurations()
						.Where(profile => string.Equals(profile.Key, name, StringComparison.OrdinalIgnoreCase)).Select(profile => profile.Value).FirstOrDefault());
				}
				else
				{
					this.View.ShowMessage(MainFormPresenter.ProfilesTabText("ImportMultipleDone", "Imported {0} profiles: {1}. Select a profile in the list and click Activate to use it.", importedNames.Count, string.Join(", ", importedNames)));
				}
			}
			else
			{
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("ImportFailed", "Could not import that file. Make sure it is a valid EVE-O Preview configuration."));
			}
		}

		private string MakeUniqueProfileName(string rawName)
		{
			string baseName = ConfigurationStorage.IsValidProfileName(rawName) ? rawName : "Imported";
			string candidateName = baseName;
			int suffix = 2;
			while (this._configurationStorage.GetProfileNames().Contains(candidateName, StringComparer.OrdinalIgnoreCase))
			{
				candidateName = baseName + " (" + suffix + ")";
				suffix++;
			}
			return candidateName;
		}

		private void OnConfigurationSaved()
		{
			string timeStr = DateTime.Now.ToString("HH:mm:ss");
			string text = string.Format(LocalizationExtensions.GetString("MainForm.SavedAt", "Saved {0}"), timeStr);
			this.View.SetSaveStatus(text);
		}

		// An edit of the profile file that can't be read: until it is fixed no save is made, so the user is told (the
		// storage raises this on the window thread)
		private void OnConfigurationReloadRejected(string error)
		{
			this.View.SetSaveStatus(LocalizationExtensions.GetString("MainForm.SavingPaused", "Saving paused"));
			this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("ReloadRejected", "Profile \"{0}\" was edited but can't be read ({1}). The edit isn't applied, and nothing is saved until it is fixed.", this._configurationStorage.ActiveProfileName, error));
		}

		// The file watcher reloaded the active profile after an edit outside EVE-O. Without a push the window would keep
		// the old values, and the next settings edit would save them over the edit. Raised on the window thread, as the
		// storage applies the reload: the view follows after it.
		private void OnConfigurationReloaded()
		{
			if (!this._configurationStorage.HasUnappliedEdit())
			{
				string timeStr = DateTime.Now.ToString("HH:mm:ss");
				string text = string.Format(LocalizationExtensions.GetString("MainForm.ReloadedAt", "Reloaded {0}"), timeStr);
				this.View.SetSaveStatus(text);
			}

			this._dispatcher.BeginInvoke(new Action(this.ApplyReloadedConfigurationToUi));
		}
	}
}
