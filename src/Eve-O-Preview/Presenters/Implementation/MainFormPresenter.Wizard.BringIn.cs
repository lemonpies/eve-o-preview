using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Import;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard's configuration import (wizard redesign, step 3: the Characters page's "Import configuration…" in the wizard, where
	// the Bring in settings screen went): the settings files found on this PC, the profile import opened from the wizard (its preview
	// dialog is owned by the wizard), the imported profile made the active one (the player picks when a file held several), and the
	// wizard's screens after it showing that profile's settings. The import itself is the Profiles page's (ImportProfilesFrom): nothing is
	// saved before the player's Import in the preview, and the source file is only read
	public partial class MainFormPresenter
	{
		// The profile the player brought in through the wizard and made active, or null
		private string _wizardImportedProfile;

		// The files the button's menu lists: what the Profiles page's Import menu lists, and the older configs the first start found and never took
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
				this.View.SetWizardBringInStatus(MainFormPresenter.WizardText("BringInCancelled", "Nothing was brought in. Pick another file, or go on without."));
				return;
			}

			if (outcome.Status != ProfileImportStatus.Imported)
			{
				this.View.SetWizardBringInStatus(MainFormPresenter.WizardText("BringInFailed", "That file could not be brought in, and nothing was changed. Pick another file, or go on without."));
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

			if (!this.SaveAndSwitchProfile(use, true, out bool unsavedLeft))
			{
				this.View.ShowMessage(this.SwitchFailedText(use, unsavedLeft));
				this.RefreshProfilesView();
				this.View.SetWizardBringInStatus(this.BringInKeptText(outcome.Names));
				return;
			}

			this.WizardProfileSwitched(use);
		}

		// The line when profiles came in and none is active (the pick was left, or the switch failed)
		private string BringInKeptText(IReadOnlyList<string> names)
		{
			return MainFormPresenter.WizardText("BringInKept",
				"Brought in as {0}. None of them is active yet: they are in the Profiles list, and the next screens show the settings you have now.", string.Join(", ", names));
		}

		// The imported profile is the active one: the window and the previews take its settings, and the wizard's screens show them
		private void WizardProfileSwitched(string name)
		{
			this._wizardImportedProfile = name;
			// The cycle groups the Characters page worked on belonged to the profile that was left, and so did the groups the wizard made
			// (they stay in that profile): a group of this profile was there before the wizard, and keeps what it has. The characters
			// brought in went into the profile that was left: the wizard no longer counts them. this profile's groups are the ones the
			// Characters page screen offers with a tick, as it came in (WizardNoteImportedGroups)
			this.ResetWizardGroups();
			this.WizardNoteImportedGroups();
			this.View.SetWizardImported(this._wizardBroughtIn);

			// Runs up to its first wait here, so the window's pages show the new profile before the wizard writes anything
			this.ApplyProfileSwitchToUi();
			this.RefreshProfilesView();
			// the import was made on the Characters page the wizard shows, which the switch above leaves for the settings window's next
			// showing: it shows this profile's groups and characters now, as the window shows them when the page is opened
			this.PushCycleGroupsToView();

			WizardState state = this.WizardStateOf();
			this.View.SetWizardImportedProfile(state, name);
			this.View.SetWizardBringInStatus(MainFormPresenter.WizardText("BringInDone",
				"Brought in as the profile \"{0}\", which is now the active profile. The next screens show its settings.", name));
			this.ShowProfileHotkeysTaken(name, this._configuration);
		}
	}
}
