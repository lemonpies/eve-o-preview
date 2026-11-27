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
				this.View.ShowMessage(MainFormPresenter.ImportFailedText(outcome.Status));
				return;
			}

			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
			if (outcome.NotSavedNames.Count > 0)
			{
				this.View.ShowMessage(MainFormPresenter.ImportNotSavedText(outcome.NotSavedNames));
			}

			// A file with several profiles: the player says which one is used now (the others stay in the list)
			string use = (outcome.Names.Count == 1) ? outcome.Names[0] : this.View.PromptWizardProfilePick(outcome.Names);
			if ((use == null) || !outcome.Names.Contains(use, StringComparer.OrdinalIgnoreCase))
			{
				this.View.SetWizardBringInStatus(this.BringInKeptText(outcome.Names));
				return;
			}

			// the group the wizard made in the profile that is left gets its keys there first (WizardLeaveProfile); a failed switch puts the
			// group back as it was
			(string Notice, List<(CycleGroupConfiguration Group, List<string> Forward, List<string> Backward)> Given) leaving = this.WizardLeaveProfile();
			if (!this.SaveAndSwitchProfile(use, true, out bool unsavedLeft))
			{
				this.WizardStayInProfile(leaving.Given);
				this.View.ShowMessage(this.SwitchFailedText(use, unsavedLeft));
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
		// Leaving it is Skip for the groups the wizard made in this run, as closing the wizard is (GiveWizardDefaultKeysOnClose): while such a
		// group has no key, it gets the default pair now, saved in this profile while it is still the active one. Notice: what the player is
		// told once the switch has worked, naming this profile (null: nothing to tell: no group made, a key of the player's own, no pair free,
		// or the Done screen told it already). Given, with the lists each had: the groups that got a pair here, for a failed switch to put
		// back (WizardStayInProfile)
		private (string Notice, List<(CycleGroupConfiguration Group, List<string> Forward, List<string> Backward)> Given) WizardLeaveProfile()
		{
			List<(CycleGroupConfiguration Group, List<string> Forward, List<string> Backward)> before = this.CycleGroups
				.Where(this._wizardGroupsMade.Contains).Select(group => (group, group.ForwardHotkeys, group.BackwardHotkeys)).ToList();
			List<CycleGroupConfiguration> gave = this.GiveWizardGroupsDefaultKeys();
			List<(CycleGroupConfiguration Group, List<string> Forward, List<string> Backward)> given = before.Where(entry => gave.Contains(entry.Group)).ToList();

			List<(CycleGroupConfiguration Group, Keys Forward, Keys Backward)> kept = this.WizardGroupsWithDefaultKeys();
			if ((kept.Count == 0) || this._wizardDefaultKeysTold)
			{
				return (null, given);
			}

			string profile = this._configurationStorage.ActiveProfileName;
			string notice = string.Join("\n", kept.Select(entry => MainFormPresenter.WizardText("KeysNoticeLeftProfile",
				"Cycle group \"{0}\", which the wizard made in the profile \"{3}\", got {1} forward and {2} back. Most keyboards have no F13 to F24 keys: in your mouse's own software you can put these keys on mouse buttons, which then take you through the group.",
				entry.Group.Name, this._configuration.KeyToString(entry.Forward), this._configuration.KeyToString(entry.Backward), profile)));
			return (notice, given);
		}

		// The switch failed, so this profile stays the active one: the pairs WizardLeaveProfile gave go again and the groups are as they were
		// (Next with both boxes empty, or closing the wizard, gives them the pairs then, saved and registered)
		private void WizardStayInProfile(List<(CycleGroupConfiguration Group, List<string> Forward, List<string> Backward)> given)
		{
			if (given.Count == 0)
			{
				return;
			}

			foreach ((CycleGroupConfiguration Group, List<string> Forward, List<string> Backward) entry in given)
			{
				entry.Group.ForwardHotkeys = entry.Forward;
				entry.Group.BackwardHotkeys = entry.Backward;
				this._wizardGivenKeys.RemoveAll(keys => ReferenceEquals(keys.Group, entry.Group));
			}

			this._configurationStorage.Save();
		}

		// The imported profile is the active one: the window and the previews take its settings, and the wizard's screens show them.
		// leftNotice: the keys the group the wizard made in the profile that was left got there (WizardLeaveProfile), or null
		private void WizardProfileSwitched(string name, string leftNotice)
		{
			this._wizardImportedProfile = name;
			// The cycle groups the Cycle groups screen worked on belonged to the profile that was left. so did the groups the wizard made and
			// the keys they got (they stay in that profile): a group of this profile was there before the wizard, and keeps what it has. The
			// characters brought in went into the profile that was left: the wizard no longer counts them. this profile's groups are the ones
			// the Cycle groups screen offers with a tick, as it came in (WizardNoteImportedGroups)
			this.ResetWizardGroups();
			this.WizardNoteImportedGroups();
			this.View.SetWizardImported(this._wizardBroughtIn);

			// Runs up to its first wait here, so the window's pages show the new profile before the wizard writes anything
			this.ApplyProfileSwitchToUi();
			this.RefreshProfilesView();

			WizardState state = this.WizardStateOf();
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
