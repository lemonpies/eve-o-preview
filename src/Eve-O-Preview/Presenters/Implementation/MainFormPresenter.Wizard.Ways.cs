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
		// The keys EVE-O comes with (F14 and Control+F14 forward, F13 and Control+F13 back): those of the first cycle group in a profile
		// made earlier, and of the group the wizard makes (WizardGiveShippedKeys). The Cycle keys screen shows them as an empty box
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

		// the group the wizard has just made (WizardGroupIndex) gets the keys EVE-O comes with, so a box the player leaves empty means them, as the
		// screen's note says. A direction with a shipped key that something else holds (a global hotkey, a character's key, a profile's switch key:
		// what a hotkey box refuses, RefusalOfKey) gets none, and the player is told what holds it, in the words of that refusal. A group added on
		// the Characters page or in the Cycle groups window starts without keys. true: a direction got its keys
		private bool WizardGiveShippedKeys(CycleGroupConfiguration group)
		{
			bool given = false;
			foreach (bool isForward in new[] { true, false })
			{
				List<string> shipped = MainFormPresenter.ShippedCycleList(isForward);
				string holder = null;
				foreach (string text in shipped)
				{
					holder = this.RefusalOfKey(null, null, this._configuration.StringToKey(text));
					if (holder != null)
					{
						break;
					}
				}

				if (holder != null)
				{
					this.View.ShowMessage(holder);
					continue;
				}

				this.SetWizardCycleList(group, isForward, new List<string>(shipped));
				given = true;
			}

			return given;
		}

		// AddCycleGroup registered the hotkeys and pushed the new group before it had the keys WizardGiveShippedKeys gave it
		private async void RefreshWizardGroupKeys()
		{
			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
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
			this._wizardFoundChoiceMade = true;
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
			this._wizardFoundChoiceMade = true;
			this._configurationStorage.AppSettings.SetupWizardShown = true;
			this.SaveAppSettingsOrWarn();
			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
			return true;
		}

		// The found config screen's Keep them, set up anew: the found profile is copied so it stays available in the profile
		// list without making it active (Default stays active). The wizard goes on to the normal screens
		private bool WizardKeepFound()
		{
			if (this._wizardFound == null)
			{
				return false;
			}

			string name = this._configurationStorage.KeepFoundConfig(this._wizardFound.Path);
			if (name == null)
			{
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("ImportFailed", "Could not import that file. Make sure it is a valid EVE-O Preview configuration."));
				return false;
			}

			this._wizardFoundChoiceMade = true;
			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
			return true;
		}

		// The found config screen's Delete them: sends the found profile file(s) to the Recycle Bin (never a hard delete; only
		// the found files, nothing else in the folder). The wizard goes on to the normal screens
		private bool WizardDeleteFound()
		{
			if (this._wizardFound == null)
			{
				return false;
			}

			bool success = this._configurationStorage.DeleteFoundConfig(this._wizardFound.Path);
			if (!success)
			{
				return false;
			}

			this._wizardFoundChoiceMade = true;
			return true;
		}

		// After a profile became the active one (the found config used, or a profile brought in): its settings are applied to the window and
		// to the running previews, as after Activate on the Profiles page
		private async void ApplyProfileSwitchToUi()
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
			// Keys.None is KeysConverter's "(none)", English in every language: a key that isn't set says the translated "none"
			string forward = this.WizardKeyText(first?.ForwardHotkeys, none);
			string back = this.WizardKeyText(first?.BackwardHotkeys, none);
			lines.Add(MainFormPresenter.WizardText("SummaryKeys", "Cycle keys: forward {0}, back {1}", forward, back));
		}

		private string WizardKeyText(List<string> hotkeys, string none)
		{
			Keys key = (hotkeys != null) ? this.FirstHotkey(hotkeys) : Keys.None;
			return (key == Keys.None) ? none : this._configuration.KeyToString(key);
		}

		private string WizardOnOff(bool on)
		{
			return on ? MainFormPresenter.WizardText("SummaryOn", "on") : MainFormPresenter.WizardText("SummaryOff", "off");
		}
	}
}
