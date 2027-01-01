using EveOPreview.Configuration;
using EveOPreview.Services.Implementation;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Presenters
{
	// The Login screens dialog (General tab, stage B): which character a login screen started for an account goes as, in the
	// active profile (each profile is a preset: the list of character names is in the profile file, and profile switching
	// changes it), and forgetting an account, which takes the account and its characters' ids, names and imported rows out of the
	// app settings (AppSettings.ForgetAccount).
	// The profile is saved through the normal profile save, the app settings at once.
	public partial class MainFormPresenter
	{
		// The first name of the profile's list that is one of the account's characters, or null
		internal static string ListedFor(IReadOnlyList<string> listed, IReadOnlyList<string> accountCharacters)
		{
			foreach (string name in listed ?? new List<string>())
			{
				string character = accountCharacters.FirstOrDefault(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase));
				if (character != null)
				{
					return character;
				}
			}

			return null;
		}

		// The profile's list after the account's pick is applied: the account's other characters leave it, the pick is added
		internal static List<string> WithPick(IReadOnlyList<string> listed, IReadOnlyList<string> accountCharacters, string pick)
		{
			List<string> result = (listed ?? new List<string>()).Where(name => !accountCharacters.Any(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase))).ToList();
			if (!string.IsNullOrEmpty(pick))
			{
				result.Add(pick);
			}

			return result;
		}

		private void EditLoginScreens()
		{
			int loads = this._profileLoads;
			AppSettings app = this._configurationStorage.AppSettings;
			LauncherIdentityStore store = app.LauncherIdentity;
			List<string> preset = (this._configuration.LoginScreenCharacters ?? new List<string>()).ToList();
			List<LoginScreenAccount> accounts = store.Accounts()
				.Select(account => new LoginScreenAccount(account.Tenant, account.UserId, account.AccountName, account.Characters, MainFormPresenter.ListedFor(preset, account.Characters), account.UnnamedCharacters))
				.ToList();

			IReadOnlyList<LoginScreenChoice> choices = this.View.PromptLoginScreens(this._configurationStorage.ActiveProfileName, accounts);
			if ((choices == null) || (loads != this._profileLoads))
			{
				return;
			}

			List<string> updated = preset.ToList();
			bool forgot = false;
			foreach (LoginScreenChoice choice in choices)
			{
				LoginScreenAccount account = accounts.FirstOrDefault(known => (known.Tenant == choice.Tenant) && (known.UserId == choice.UserId));
				if (account == null)
				{
					continue;
				}

				if (choice.Forget)
				{
					forgot |= app.ForgetAccount(choice.Tenant, choice.UserId);
				}
				else if (!string.Equals(account.LoginScreenAs, choice.LoginScreenAs, StringComparison.OrdinalIgnoreCase))
				{
					updated = MainFormPresenter.WithPick(updated, account.Characters, choice.LoginScreenAs);
				}
			}

			if (!updated.SequenceEqual(preset, StringComparer.Ordinal))
			{
				this._configuration.LoginScreenCharacters = updated;
				this._configurationStorage.Save();
			}

			// A save that is already to be tried again writes everything the store knows. A Forget doesn't wait for that try
			if ((store.TakeChanged() && !this._configurationStorage.AppSettingsSavePending) || forgot)
			{
				this.SaveAppSettingsOrWarn();
			}

			if (forgot)
			{
				// The Characters page lists the launcher's and the imported characters: the forgotten ones leave it
				this.PushCharactersToView();
			}
		}

		// Writes the app settings file. Not written (a locked or read-only folder, or a file that can't be read): the change holds
		// for this session, and the thumbnail manager tries to write it again at its refresh (AppSettingsSavePending)
		private void SaveAppSettingsOrWarn()
		{
			if (!this._configurationStorage.SaveAppSettings())
			{
				this.View.ShowMessage(MainFormPresenter.ProfileHotkeyText("AppSettingsNotSaved", "The setting could not be saved (the file EVE-O-Preview.app-settings in the folder %APPDATA%\\EVE-BridgeView is locked or can't be written). It applies until EVE-BridgeView closes."));
			}
		}
	}
}
