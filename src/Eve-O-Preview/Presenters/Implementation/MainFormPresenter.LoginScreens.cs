using EveOPreview.Services.Implementation;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Presenters
{
	// The Login screens dialog (General tab, stage B): which character a login screen started for an account goes as, and
	// forgetting an account. What the dialog answers is applied to the identity store, which lives in the app settings
	// (AppSettings.LauncherIdentity), and the app settings are saved at once.
	public partial class MainFormPresenter
	{
		private void EditLoginScreens()
		{
			LauncherIdentityStore store = this._configurationStorage.AppSettings.LauncherIdentity;
			List<LoginScreenAccount> accounts = store.Accounts()
				.Select(account => new LoginScreenAccount(account.Tenant, account.UserId, account.AccountName, account.Characters, account.LoginScreenAs))
				.ToList();

			IReadOnlyList<LoginScreenChoice> choices = this.View.PromptLoginScreens(accounts);
			if (choices == null)
			{
				return;
			}

			foreach (LoginScreenChoice choice in choices)
			{
				if (choice.Forget)
				{
					store.ForgetAccount(choice.Tenant, choice.UserId);
				}
				else if (!string.Equals(store.GetLoginScreenAs(choice.Tenant, choice.UserId), choice.LoginScreenAs, StringComparison.Ordinal))
				{
					store.SetLoginScreenAs(choice.Tenant, choice.UserId, choice.LoginScreenAs);
				}
			}

			// A save that is already to be tried again writes everything the store knows
			if (store.TakeChanged() && !this._configurationStorage.AppSettingsSavePending)
			{
				this.SaveAppSettingsOrWarn();
			}
		}

		// Writes the app settings file. Not written (a locked or read-only folder, or a file that can't be read): the change holds
		// for this session, and the thumbnail manager tries to write it again at its refresh (AppSettingsSavePending)
		private void SaveAppSettingsOrWarn()
		{
			if (!this._configurationStorage.SaveAppSettings())
			{
				this.View.ShowMessage(MainFormPresenter.ProfileHotkeyText("AppSettingsNotSaved", "The setting could not be saved (the file EVE-O-Preview.app-settings in the Profiles folder is locked or can't be written). It applies until EVE-O closes."));
			}
		}
	}
}
