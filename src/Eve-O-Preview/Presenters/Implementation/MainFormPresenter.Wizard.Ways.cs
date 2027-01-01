using System.Collections.Generic;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard's own writes besides Step 1's: Step 6's login screen support, the found offer and Step 7's storage. Every write goes
	// through what the pages write through
	public partial class MainFormPresenter
	{
		// Step 6's "Character Selection Screen support": the Login screens window's two settings, written as that window writes them. A tick
		// while the game log features are refused asks first, as every door does; No writes nothing (the view shows the box as the settings are)
		private void WizardChooseLogin(bool keepCharacter, bool tellLoginScreensApart)
		{
			if (tellLoginScreensApart && !this.ConfirmGameLogFeaturesBack())
			{
				return;
			}

			using (this.PushingToView())
			{
				this.View.KeepCharacterAfterLogOff = keepCharacter;
				this.View.TellLoginScreensApart = tellLoginScreensApart;
			}

			this.SaveApplicationSettings();
		}

		// The found screen's Use these settings: the found folder's set comes in and the found profile is active. false: it did not work (the
		// player is told, and the found screen stays)
		private bool WizardUseFound()
		{
			if (this._wizardFound == null)
			{
				return false;
			}

			string name = this._configurationStorage.UseFoundConfig(this._wizardFound.Path);
			if (name == null)
			{
				// nothing came in, so nothing is chosen: the offer stays for the next start, as a close without a choice leaves it
				this.View.ShowWizardFoundNotLoaded();
				return false;
			}

			this._wizardFoundChoiceMade = true;
			this._wizardFoundUsed = true;
			this._configurationStorage.AppSettings.SetupWizardShown = true;
			this.SaveAppSettingsOrWarn();
			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
			return true;
		}

		// The found screen's Keep them, set up anew: the found profile is copied so it stays available in the profile list without making it
		// active (Default stays active). Step 1 follows
		private bool WizardKeepFound()
		{
			if (this._wizardFound == null)
			{
				return false;
			}

			string name = this._configurationStorage.KeepFoundConfig(this._wizardFound.Path);
			if (name == null)
			{
				this.View.ShowWizardFoundNotLoaded();
				return false;
			}

			this._wizardFoundChoiceMade = true;
			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
			return true;
		}

		// The found screen's Delete them, once its question was answered: sends the found profile file(s) to the Recycle Bin (only the found
		// files, nothing else in the folder). On success Step 1 follows; on failure the player is told and stays on the found screen
		private bool WizardDeleteFound()
		{
			if (this._wizardFound == null)
			{
				return false;
			}

			if (!this._configurationStorage.DeleteFoundConfig(this._wizardFound.Path))
			{
				// The files that stayed are offered again at the next start
				this.View.ShowWizardFoundNotDeleted();
				return false;
			}

			this._wizardFoundChoiceMade = true;
			return true;
		}

		// After the found config became the active profile: its settings are applied to the window and to the running previews, as after
		// Activate on the Profiles page
		private async void ApplyProfileSwitchToUi()
		{
			await this.ApplyConfigurationToUi();
		}

		// Step 7's Finish with "keep my settings in the same folder as EVE-BridgeView.exe" ticked: the storage does it now (replace: the profiles
		// already there go, after the wizard's question), and the wizard says what came of it. The storage refuses when it can't do it safely
		private (WizardPortableOutcome Outcome, IReadOnlyList<string> Profiles) WizardApplyPortable(bool replace)
		{
			if (!this._wizardPortableWanted)
			{
				return (WizardPortableOutcome.Done, null);
			}

			switch (this._configurationStorage.EnablePortable(replace))
			{
				case PortableResult.Done:
					this._wizardPortableWanted = false;
					// EnablePortable has switched the running EVE-O to the exe folder: the Setup page's EVE-BridgeView files and logs window shows
					// the new place
					this.View.SetStorageDetails(this._configurationStorage.ProfilesDirectory, this._configurationStorage.AppSettingsDirectory, this._configurationStorage.StorageSource);
					return (WizardPortableOutcome.Done, null);
				case PortableResult.ExeFolderHasProfiles:
					return (WizardPortableOutcome.HasProfiles, this._configurationStorage.PortableProfileNames());
				case PortableResult.CopyFailed:
					return (WizardPortableOutcome.CopyFailed, null);
				default:
					return (WizardPortableOutcome.NotWritable, null);
			}
		}
	}
}
