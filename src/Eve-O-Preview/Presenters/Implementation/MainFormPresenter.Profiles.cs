using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.View;
using System;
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
			this._lastLoadedDarkMode = dark;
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

			string baseName = Path.GetFileNameWithoutExtension(path);
			if (!ConfigurationStorage.IsValidProfileName(baseName))
			{
				baseName = "Imported";
			}

			string candidateName = baseName;
			int suffix = 2;
			while (this._configurationStorage.GetProfileNames().Contains(candidateName, StringComparer.OrdinalIgnoreCase))
			{
				candidateName = baseName + " (" + suffix + ")";
				suffix++;
			}

			ProfileImportChoice choice = this.View.PromptProfileImportPreview(report, candidateName, name => this._configurationStorage.GetProfileNames().Contains(name, StringComparer.OrdinalIgnoreCase));
			if (choice == null)
			{
				// User cancelled: changes nothing
				return;
			}

			ThumbnailConfiguration importedConfig = report.CreateConfiguration(choice.EnabledSections);
			string name = this._configurationStorage.ImportProfile(path, importedConfig, choice.TargetProfileName);
			if (name != null)
			{
				this.SyncProfileHotkeys();
				this.RefreshProfilesView();
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("ImportDone", "Imported as profile \"{0}\". Select it in the list and click Activate to use it.", name));
				this.ShowProfileHotkeysTaken(name, this._configurationStorage.GetProfileConfigurations()
					.Where(profile => string.Equals(profile.Key, name, StringComparison.OrdinalIgnoreCase)).Select(profile => profile.Value).FirstOrDefault());
				ProfileImportLog.Write(path, name, report.KeptCount, report.ChangedCount, report.DroppedCount, "imported");
			}
			else
			{
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("ImportFailed", "Could not import that file. Make sure it is a valid EVE-O Preview configuration."));
			}
		}

		// An edit of the profile file that can't be read: until it is fixed no save is made, so the user is told (the
		// storage raises this on the window thread)
		private void OnConfigurationReloadRejected(string error)
		{
			this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("ReloadRejected", "Profile \"{0}\" was edited but can't be read ({1}). The edit isn't applied, and nothing is saved until it is fixed.", this._configurationStorage.ActiveProfileName, error));
		}

		// The file watcher reloaded the active profile after an edit outside EVE-O. Without a push the window would keep
		// the old values, and the next settings edit would save them over the edit. Raised on the window thread, as the
		// storage applies the reload: the view follows after it.
		private void OnConfigurationReloaded()
		{
			this._dispatcher.BeginInvoke(new Action(this.ApplyReloadedConfigurationToUi));
		}
	}
}
