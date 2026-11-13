using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard's ways (wizard redesign, step 2): what the screens that came with the ways write, and what the wizard does when
	// it closes. Every write goes through what the pages write through
	public partial class MainFormPresenter
	{
		// The keys the first cycle group had in a profile made earlier (F14 and Control+F14 forward, F13 and Control+F13 back, the legacy
		// CycleGroup1 defaults). A key pressed on the Cycle keys screen is the one key of its direction, so the second of these, which the
		// screen never shows, goes with it, as it does when the box is emptied (WizardChooseCycleKey)
		private static readonly Lazy<(List<string> Forward, List<string> Backward)> ShippedCycleKeys = new Lazy<(List<string>, List<string>)>(() =>
		{
			ThumbnailConfiguration shipped = new ThumbnailConfiguration();
			return (shipped.CycleGroup1ForwardHotkeys, shipped.CycleGroup1BackwardHotkeys);
		});

		private static List<string> ShippedCycleList(bool isForward)
		{
			return isForward ? MainFormPresenter.ShippedCycleKeys.Value.Forward : MainFormPresenter.ShippedCycleKeys.Value.Backward;
		}

		// Next on the Cycle keys screen with both boxes of a group empty is Skip for that group. Each group the wizard made in this run gets
		// the lowest free default pair (GiveDefaultCycleKeys: F13 and Ctrl+F13 on a new profile), saved and registered, and the Done screen
		// says so (WizardCycleKeysNotice). A group that was there before the wizard keeps what it has, and no group is made here
		private async void WizardCycleKeysNext()
		{
			if (this.GiveWizardGroupsDefaultKeys().Count == 0)
			{
				return;
			}

			this.PushWizardCycleKeys();
			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
		}

		// The wizard closed (Skip setup, Esc or the close box) while a group it made in this run still has no key: leaving without an answer
		// is Skip too, as Next with both boxes empty is, so the group gets the default pair, saved and registered, and the message says
		// which keys (TellWizardDefaultKeysOnClose). Without it the group would cycle nothing, and nobody would say so
		private async void GiveWizardDefaultKeysOnClose()
		{
			bool given = this.GiveWizardGroupsDefaultKeys().Count > 0;
			this.TellWizardDefaultKeysOnClose();
			if (!given)
			{
				return;
			}

			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
		}

		// Each group the wizard made in this run, while it has no key either way, gets the next free default pair (GiveDefaultCycleKeys), in
		// the profile's order, saved once; the caller registers them. A group that was there before the wizard keeps what it has. Returns the
		// groups that got a pair
		private List<CycleGroupConfiguration> GiveWizardGroupsDefaultKeys()
		{
			List<CycleGroupConfiguration> given = new List<CycleGroupConfiguration>();
			foreach (CycleGroupConfiguration group in this.CycleGroups.Where(this._wizardGroupsMade.Contains).ToList())
			{
				if ((this.FirstHotkey(group.ForwardHotkeys) != Keys.None) || (this.FirstHotkey(group.BackwardHotkeys) != Keys.None))
				{
					continue;
				}

				(Keys Forward, Keys Backward)? pair = this.GiveDefaultCycleKeys(group);
				if (!pair.HasValue)
				{
					// No free pair is left: the group stays without keys, and the log says the wizard tried
					CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",note," + CycleLog.Quote($"wizard cycle group '{group.Name}' got no default keys: no free pair"));
					continue;
				}

				this._wizardGivenKeys.RemoveAll(entry => ReferenceEquals(entry.Group, group));
				this._wizardGivenKeys.Add((group, pair.Value.Forward, pair.Value.Backward));
				given.Add(group);
			}

			if (given.Count > 0)
			{
				this._wizardDefaultKeysTold = false;
				this._configurationStorage.Save();
			}

			return given;
		}

		// The Done screen's note (null: none): while the wizard's groups have the pairs they got on Next, which keys and that they can go on
		// mouse buttons, a line for each group. Asked when the Done screen is shown, so the player has been told
		private string WizardCycleKeysNotice()
		{
			List<(CycleGroupConfiguration Group, Keys Forward, Keys Backward)> kept = this.WizardGroupsWithDefaultKeys();
			if (kept.Count == 0)
			{
				return null;
			}

			this._wizardDefaultKeysTold = true;
			return string.Join("\n", kept.Select(entry => this.DefaultCycleKeysNotice(entry.Group.Name, (entry.Forward, entry.Backward))));
		}

		// The wizard closed before its Done screen said it (Skip setup, Esc or the close box after the Cycle keys screen): a message says it
		private void TellWizardDefaultKeysOnClose()
		{
			List<(CycleGroupConfiguration Group, Keys Forward, Keys Backward)> kept = this.WizardGroupsWithDefaultKeys();
			if ((kept.Count == 0) || this._wizardDefaultKeysTold)
			{
				return;
			}

			this._wizardDefaultKeysTold = true;
			this.View.ShowMessage(string.Join("\n", kept.Select(entry => this.DefaultCycleKeysNotice(entry.Group.Name, (entry.Forward, entry.Backward)))));
		}

		// The wizard's groups whose first keys are still the pair they got on Next, in the profile's order
		private List<(CycleGroupConfiguration Group, Keys Forward, Keys Backward)> WizardGroupsWithDefaultKeys()
		{
			return this.CycleGroups
				.Select(group => this._wizardGivenKeys.FirstOrDefault(entry => ReferenceEquals(entry.Group, group)))
				.Where(entry => (entry.Group != null)
					&& (this.FirstHotkey(entry.Group.ForwardHotkeys) == entry.Forward) && (this.FirstHotkey(entry.Group.BackwardHotkeys) == entry.Backward))
				.ToList();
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

		// Highlight active client, as the Overlay page's box writes it. That page's save reads its box only once the page is built, so
		// the configuration is written here and the box, when it exists, is made to show it first (under a push); then the previews
		// are told, as the page's own change tells them (ThumbnailFrameSettingsUpdated: the client in front gets its border)
		private async void WizardChooseHighlightActive(bool highlight)
		{
			this._configuration.EnableActiveClientHighlight = highlight;
			if (this.View.IsPageBuilt("OverlayTabPage"))
			{
				using (this.PushingToView())
				{
					this.View.EnableActiveClientHighlight = highlight;
				}
			}

			this.SaveApplicationSettings();
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		// The found config screen's Use these settings: the found folder's set comes in and the found profile is active. false: it did not
		// work (the player is told, and the ways follow). The choice counts as made only once the import worked: a failed one leaves the
		// offer for the next start, as a failed Keep does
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

		// The found config screen's Delete them: sends the found profile file(s) to the Recycle Bin (only the found files,
		// nothing else in the folder; where the bin can not take a file the shell asks first). On success the wizard goes on to the
		// normal screens; on failure the player is told and stays on the Found screen
		private bool WizardDeleteFound()
		{
			if (this._wizardFound == null)
			{
				return false;
			}

			bool success = this._configurationStorage.DeleteFoundConfig(this._wizardFound.Path);
			if (!success)
			{
				// The files that stayed are offered again at the next start, so the player is told they were not all deleted
				this.View.ShowMessage(MainFormPresenter.WizardText("FoundDeleteFailed", "Not all of the settings could be deleted. The ones that are left are offered again at the next start."));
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
