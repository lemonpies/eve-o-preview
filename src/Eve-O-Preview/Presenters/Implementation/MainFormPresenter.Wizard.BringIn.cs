using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Import;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard's Bring in settings screen (wizard redesign, step 3): the settings files found on this PC, the profile import
	// opened from the wizard (its preview dialog is owned by the wizard), the imported profile made the active one (the player picks
	// when a file held several), and the wizard's screens after it showing that profile's settings. The import itself is the Profiles
	// page's (ImportProfilesFrom): nothing is saved before the player's Import in the preview, and the source file is only read
	public partial class MainFormPresenter
	{
		// The profile the player brought in through the wizard and made active, or null
		private string _wizardImportedProfile;

		// The list on the screen: what the Profiles page's Import menu lists, and the older configs the first start found and never took
		// over (FirstStartDecision.OlderConfigs) that the list does not have yet
		private IReadOnlyList<DiscoveredConfigFile> WizardImportFiles()
		{
			List<DiscoveredConfigFile> files = this._configurationStorage.DiscoverImportableFiles().ToList();
			foreach (string older in this._configurationStorage.FirstStart.OlderConfigs)
			{
				if (files.Any(file => string.Equals(file.Path, older, StringComparison.OrdinalIgnoreCase)))
				{
					continue;
				}

				try
				{
					if (File.Exists(older))
					{
						files.Add(new DiscoveredConfigFile(older, File.GetLastWriteTime(older), older));
					}
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					// An older config the first start named is no longer readable: the list just does not offer it
				}
			}

			return files;
		}

		// A file of the list (its path), or "Other file" (null): the player picks the file
		private void WizardBringIn(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				path = this.View.PromptImportPath();
			}

			if (!string.IsNullOrEmpty(path))
			{
				this.WizardImportFrom(path);
			}
		}

		private void WizardBringInFolder()
		{
			string folder = this.View.PromptImportFolder();
			if (!string.IsNullOrEmpty(folder))
			{
				this.WizardImportFrom(folder);
			}
		}

		// The preview, the saving, and then the active profile. A cancelled or failed try changes nothing, says so on the screen, and the
		// player goes on from there (picks another file, or leaves the screen)
		private void WizardImportFrom(string path)
		{
			ProfileImportOutcome outcome = this.ImportProfilesFrom(path);
			if (outcome.Status == ProfileImportStatus.Cancelled)
			{
				this.View.SetWizardBringInStatus(this._bringCharactersIn
					? MainFormPresenter.WizardText("StandaloneBringInCancelled", "Nothing was brought in. Pick another file, or cancel.")
					: MainFormPresenter.WizardText("BringInCancelled", "Nothing was brought in. Pick another file, or go on without."));
				return;
			}

			if (outcome.Status != ProfileImportStatus.Imported)
			{
				this.View.SetWizardBringInStatus(this._bringCharactersIn
					? MainFormPresenter.WizardText("StandaloneBringInFailed", "That file could not be brought in, and nothing was changed. Pick another file, or cancel.")
					: MainFormPresenter.WizardText("BringInFailed", "That file could not be brought in, and nothing was changed. Pick another file, or go on without."));
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("ImportFailed", "Could not import that file. Make sure it is a valid EVE-O Preview configuration."));
				return;
			}

			this.SyncProfileHotkeys();
			this.RefreshProfilesView();

			// A file with several profiles: the player says which one is used now (the others stay in the list)
			string use = (outcome.Names.Count == 1) ? outcome.Names[0] : this.View.PromptWizardProfilePick(outcome.Names);
			if ((use == null) || !outcome.Names.Contains(use, StringComparer.OrdinalIgnoreCase))
			{
				this.View.SetWizardBringInStatus(this.BringInKeptText(outcome.Names));
				return;
			}

			// the group the wizard made in the profile that is left gets its keys there first (WizardLeaveProfile); a failed switch puts the
			// group back as it was
			(string Notice, CycleGroupConfiguration Given, List<string> Forward, List<string> Backward) leaving = this.WizardLeaveProfile();
			if (!this.SaveAndSwitchProfile(use))
			{
				this.WizardStayInProfile(leaving.Given, leaving.Forward, leaving.Backward);
				this.View.ShowMessage(MainFormPresenter.ProfileHotkeyText("SwitchFailed", "Could not switch to profile \"{0}\".", use));
				this.RefreshProfilesView();
				this.View.SetWizardBringInStatus(this.BringInKeptText(outcome.Names));
				return;
			}

			this.WizardProfileSwitched(use, leaving.Notice);
			// The standalone screen has nothing after the import: it ends here, on the Characters page
			this.CompleteBringCharactersIn();
		}

		// The line when profiles came in and none is active (the pick was left, or the switch failed). The standalone screen has no next
		// screens to show the settings of the profile that is active
		private string BringInKeptText(IReadOnlyList<string> names)
		{
			return this._bringCharactersIn
				? MainFormPresenter.WizardText("StandaloneBringInKept", "Brought in as {0}. None of them is active: they are in the Profiles list.", string.Join(", ", names))
				: MainFormPresenter.WizardText("BringInKept",
					"Brought in as {0}. None of them is active yet: they are in the Profiles list, and the next screens show the settings you have now.", string.Join(", ", names));
		}

		// the active profile is about to be left for the one brought in, and every screen after the switch works on the new profile's groups.
		// Leaving it is Skip for the group the wizard made in this run, as closing the wizard is (GiveWizardDefaultKeysOnClose): while that
		// group has no key, it gets the default pair now, saved in this profile while it is still the active one. Notice: what the player is
		// told once the switch has worked, naming this profile (null: nothing to tell: no group made, a key of the player's own, no pair free,
		// or the Done screen told it already). Given, with the lists it had: the group when the pair was given here, for a failed switch to
		// put back (WizardStayInProfile)
		private (string Notice, CycleGroupConfiguration Given, List<string> Forward, List<string> Backward) WizardLeaveProfile()
		{
			int index = this._wizardGroupIndex;
			CycleGroupConfiguration made = (this._wizardGroupMade && (index >= 0) && (index < this.CycleGroups.Count)) ? this.CycleGroups[index] : null;
			List<string> forward = made?.ForwardHotkeys;
			List<string> backward = made?.BackwardHotkeys;
			CycleGroupConfiguration given = this.GiveWizardGroupDefaultKeys() ? made : null;

			CycleGroupConfiguration group = this.WizardGroupWithDefaultKeys();
			if ((group == null) || this._wizardDefaultKeysTold)
			{
				return (null, given, forward, backward);
			}

			(Keys Forward, Keys Backward) keys = this._wizardDefaultKeys.Value;
			string notice = MainFormPresenter.WizardText("KeysNoticeLeftProfile",
				"Cycle group \"{0}\", which the wizard made in the profile \"{3}\", got {1} forward and {2} back. Most keyboards have no F13 to F24 keys: in your mouse's own software you can put these keys on mouse buttons, which then take you through the group.",
				group.Name, this._configuration.KeyToString(keys.Forward), this._configuration.KeyToString(keys.Backward), this._configurationStorage.ActiveProfileName);
			return (notice, given, forward, backward);
		}

		// The switch failed, so this profile stays the active one: the pair WizardLeaveProfile gave goes again and the group is as it was
		// (Next with both boxes empty, or closing the wizard, gives it the pair then, saved and registered)
		private void WizardStayInProfile(CycleGroupConfiguration given, List<string> forward, List<string> backward)
		{
			if (given == null)
			{
				return;
			}

			given.ForwardHotkeys = forward;
			given.BackwardHotkeys = backward;
			this._wizardDefaultKeys = null;
			this._configurationStorage.Save();
		}

		// The imported profile is the active one: the window and the previews take its settings, and the wizard's screens show them.
		// leftNotice: the keys the group the wizard made in the profile that was left got there (WizardLeaveProfile), or null
		private void WizardProfileSwitched(string name, string leftNotice)
		{
			this._wizardImportedProfile = name;
			// The cycle group the Cycle keys screen worked on belonged to the profile that was left
			this._wizardGroupIndex = -1;
			this._wizardGroupAdded = new List<string>();
			// so did the group the wizard made and the keys it got (they stay in that profile): a group of this profile was there before
			// the wizard, and keeps what it has, unless the Cycle keys screen makes one here
			this._wizardGroupMade = false;
			this._wizardDefaultKeys = null;
			this._wizardDefaultKeysTold = false;

			// Runs up to its first wait here, so the window's pages show the new profile before the wizard writes anything
			this.ApplyProfileSwitchToUi();
			this.RefreshProfilesView();

			WizardState state = this.WizardStateOf();
			bool minimize = this._configuration.MinimizeInactiveClients;
			bool prepare = this._configuration.UnminimizeNextInCycle;
			// Switching shows what the profile has; a mix of the two is no choice of the screen's, so it ticks Decide later (Next writes nothing)
			state.Switching = (minimize && prepare) ? WizardSwitchingChoice.MinimizeAndPrepare : (!minimize && !prepare) ? WizardSwitchingChoice.KeepOpen : WizardSwitchingChoice.DecideLater;
			this.View.SetWizardImportedProfile(state, name);
			this.View.SetWizardBringInStatus(MainFormPresenter.WizardText("BringInDone",
				"Brought in as the profile \"{0}\", which is now the active profile. The next screens show its settings.", name));
			if (leftNotice != null)
			{
				this.View.ShowMessage(leftNotice);
			}

			this.ShowProfileHotkeysTaken(name, this._configuration);
		}
	}
}
