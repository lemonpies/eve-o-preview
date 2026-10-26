using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

			if (!this.SaveAndSwitchProfile(use))
			{
				this.View.ShowMessage(MainFormPresenter.ProfileHotkeyText("SwitchFailed", "Could not switch to profile \"{0}\".", use));
				this.RefreshProfilesView();
				this.View.SetWizardBringInStatus(this.BringInKeptText(outcome.Names));
				return;
			}

			this.WizardProfileSwitched(use);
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

		// The imported profile is the active one: the window and the previews take its settings, and the wizard's screens show them
		private void WizardProfileSwitched(string name)
		{
			this._wizardImportedProfile = name;
			// The cycle group the Cycle keys screen worked on belonged to the profile that was left
			this._wizardGroupIndex = -1;
			this._wizardGroupAdded = new List<string>();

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
			this.ShowProfileHotkeysTaken(name, this._configuration);
		}
	}
}
