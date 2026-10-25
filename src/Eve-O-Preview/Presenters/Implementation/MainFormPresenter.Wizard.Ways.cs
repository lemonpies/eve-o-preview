using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard's ways (wizard redesign, step 2): what the screens that came with the ways write, and what the wizard does when
	// it closes. Every write goes through what the pages write through
	public partial class MainFormPresenter
	{
		// The keys the first cycle group has when a profile is made, which the Cycle keys screen shows as an empty box
		private static readonly Lazy<(List<string> Forward, List<string> Backward)> ShippedCycleKeys = new Lazy<(List<string>, List<string>)>(() =>
		{
			ThumbnailConfiguration shipped = new ThumbnailConfiguration();
			return (shipped.CycleGroup1ForwardHotkeys, shipped.CycleGroup1BackwardHotkeys);
		});

		// The Cycle keys screen starts empty where the group still has the key EVE-O comes with (it stays until a key is pressed)
		private Keys WizardShownKey(List<string> list, bool isForward)
		{
			string first = ((list != null) && (list.Count > 0)) ? list[0] : null;
			string shipped = MainFormPresenter.ShippedCycleList(isForward)[0];
			return string.Equals(first, shipped, StringComparison.OrdinalIgnoreCase) ? Keys.None : this.FirstHotkey(list);
		}

		private static List<string> ShippedCycleList(bool isForward)
		{
			return isForward ? MainFormPresenter.ShippedCycleKeys.Value.Forward : MainFormPresenter.ShippedCycleKeys.Value.Backward;
		}

		// Bring in my settings: the profile import as the Profiles page has it (the file pick, the preview of what comes over, the new
		// profile). The seam for step 3, which opens the import from the wizard, lists the found files, and makes the imported profile active
		private void WizardBringIn()
		{
			this.ImportConfiguration(null);
		}

		// The Login screens screen: the Login screens window's two settings, written as the Characters page writes them. The ESI name
		// lookup is not touched here: it is the Characters screen's own box and stays off unless the player ticks it
		private void WizardChooseLogin(bool keepCharacter, bool tellLoginScreensApart)
		{
			using (this.PushingToView())
			{
				this.View.KeepCharacterAfterLogOff = keepCharacter;
				this.View.TellLoginScreensApart = tellLoginScreensApart;
			}

			this.SaveApplicationSettings();
		}

		private void WizardChooseHideActive(bool hide)
		{
			using (this.PushingToView())
			{
				this.View.HideActiveClientThumbnail = hide;
			}

			this.SaveApplicationSettings();
		}

		// The found config screen's Use these settings: the found folder's set comes in and the found profile is active. false: it did not
		// work (the player is told, and the ways follow)
		private bool WizardUseFound()
		{
			if (this._wizardFound == null)
			{
				return false;
			}

			string name = this._configurationStorage.UseFoundConfig(this._wizardFound.Path);
			if (name == null)
			{
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("ImportFailed", "Could not import that file. Make sure it is a valid EVE-O Preview configuration."));
				return false;
			}

			this._wizardFoundUsed = true;
			this._configurationStorage.AppSettings.SetupWizardShown = true;
			this.SaveAppSettingsOrWarn();
			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
			return true;
		}

		// After the wizard has closed on the found config: the profile's settings are applied to the running previews
		private async void ApplyUsedFoundConfig()
		{
			await this.ApplyConfigurationToUi();
		}

		// The Done screen's "keep my settings next to EVE-O": done once the wizard has closed, so the copy holds the settings as they ended.
		// The storage refuses when it can't do it safely, and the player is told why
		private void WizardApplyPortable()
		{
			if (!this._wizardPortableWanted)
			{
				return;
			}

			this._wizardPortableWanted = false;
			switch (this._configurationStorage.EnablePortable())
			{
				case PortableResult.Done:
					// EnablePortable has switched the running EVE-O to the exe folder: the Profiles page shows the new place
					this.View.SetStorageDetails(
						this._configurationStorage.ProfilesDirectory,
						this._configurationStorage.AppSettingsDirectory,
						this._configurationStorage.StorageSource);
					this.View.ShowMessage(MainFormPresenter.WizardText("PortableDone",
						"Your settings were copied next to EVE-O.exe, and EVE-O uses them from now on. The copy in %APPDATA%\\EVE-O Preview is left as it was."));
					break;
				case PortableResult.ExeFolderHasProfiles:
					this.View.ShowMessage(MainFormPresenter.WizardText("PortableHasFiles",
						"Not changed: the Profiles folder next to EVE-O.exe already holds EVE-O files, and the next start would use those and leave your current settings behind. Move or delete them first. Your settings stay in %APPDATA%\\EVE-O Preview."));
					break;
				case PortableResult.CopyFailed:
					this.View.ShowMessage(MainFormPresenter.WizardText("PortableCopyFailed",
						"Not changed: a settings file could not be copied next to EVE-O.exe (it may be open in another program). Nothing was left there, and your settings stay in %APPDATA%\\EVE-O Preview."));
					break;
				default:
					this.View.ShowMessage(MainFormPresenter.WizardText("PortableNotWritable",
						"Not changed: EVE-O cannot write to the folder next to EVE-O.exe (it may be read-only, like Program Files). Your settings stay in %APPDATA%\\EVE-O Preview."));
					break;
			}
		}

		private void AddWizardKeysSummary(List<string> lines)
		{
			CycleGroupConfiguration first = (this.CycleGroups.Count > 0) ? this.CycleGroups[0] : null;
			string none = MainFormPresenter.WizardText("SummaryNone", "none");
			string forward = (first != null) ? this._configuration.KeyToString(this.FirstHotkey(first.ForwardHotkeys)) : string.Empty;
			string back = (first != null) ? this._configuration.KeyToString(this.FirstHotkey(first.BackwardHotkeys)) : string.Empty;
			lines.Add(MainFormPresenter.WizardText("SummaryKeys", "Cycle keys: forward {0}, back {1}",
				string.IsNullOrEmpty(forward) ? none : forward, string.IsNullOrEmpty(back) ? none : back));
		}

		private string WizardOnOff(bool on)
		{
			return on ? MainFormPresenter.WizardText("SummaryOn", "on") : MainFormPresenter.WizardText("SummaryOff", "off");
		}
	}
}
