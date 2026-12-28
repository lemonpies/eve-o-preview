using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.View;
using EveOPreview.View.Windowless.Pages;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Presenters
{
	// How far a profile import got (ImportProfilesFrom)
	internal enum ProfileImportStatus
	{
		// The player closed the preview without importing: nothing was changed
		Cancelled,
		// The file could not be read as a configuration: nothing was changed
		Unreadable,
		// The player confirmed, but the storage saved no profile: nothing was changed
		NothingSaved,
		// One profile or more were saved as new profiles (none of them is active)
		Imported
	}

	// What ImportProfilesFrom did: the status, the names of the profiles it created (only for Imported), and the names of the
	// profiles the player chose that the storage did not save
	internal sealed class ProfileImportOutcome
	{
		public ProfileImportStatus Status { get; }
		public List<string> Names { get; }
		public List<string> NotSavedNames { get; }

		// Where the syntax error of an unreadable file is, both 0 when the refusal has no position
		public int RefusalLine { get; }
		public int RefusalColumn { get; }

		public ProfileImportOutcome(ProfileImportStatus status, List<string> names = null, List<string> notSavedNames = null, int refusalLine = 0, int refusalColumn = 0)
		{
			this.Status = status;
			this.Names = names ?? new List<string>();
			this.NotSavedNames = notSavedNames ?? new List<string>();
			this.RefusalLine = refusalLine;
			this.RefusalColumn = refusalColumn;
		}
	}

	public partial class MainFormPresenter
	{
		// The profile import without its messages, for the Profiles page and for the setup wizard: reads the file (it is only read), shows
		// the preview of what comes over, and after the player's Import saves the chosen profiles as new profiles. Nothing is saved
		// before that, and no profile is made active here. The callers tell the player what happened
		private ProfileImportOutcome ImportProfilesFrom(string path)
		{
			ProfileImportReport report = this.ReadImport(path);
			if (!report.IsValidProfile)
			{
				ProfileImportLog.WriteRefusal(path, report.RefusalReason);
				return new ProfileImportOutcome(ProfileImportStatus.Unreadable, null, null, report.RefusalLine, report.RefusalColumn);
			}

			string baseName = !string.IsNullOrEmpty(report.DefaultProfileName) ? report.DefaultProfileName : ProfileImportReader.ProfileNameOf(path);
			string candidateName = this.MakeUniqueProfileName(baseName);

			ProfileImportChoice choice = this.View.PromptProfileImportPreview(report, candidateName, name => this._configurationStorage.GetProfileNames().Contains(name, StringComparer.OrdinalIgnoreCase));
			if (choice == null)
			{
				return new ProfileImportOutcome(ProfileImportStatus.Cancelled);
			}

			Dictionary<string, bool> permissions = this.PermissionsToImport(report, choice.EnabledSections);
			if (permissions == null)
			{
				return new ProfileImportOutcome(ProfileImportStatus.Cancelled);
			}

			List<string> importedNames = new List<string>();
			List<string> notSavedNames = new List<string>();
			// The icons the profiles there show, then each saved import's: a profile that names no colour takes one they show least
			// (ProfilesPage.ImportedIcon), so two profiles imported without one never both come in grey
			List<string> usedIcons = this._configurationStorage.GetProfileNames().Select(name => this._configurationStorage.GetProfileIcon(name)).ToList();

			if (choice.SelectedProfiles != null)
			{
				foreach (string sourceProfileName in choice.SelectedProfiles)
				{
					ProfileImportReport profileReport = report.GetReportForProfile(sourceProfileName);
					string targetName = this.MakeUniqueProfileName(sourceProfileName);
					ThumbnailConfiguration importedConfig = profileReport.CreateConfiguration(choice.EnabledSections);
					importedConfig.IconName = ProfilesPage.ImportedIcon(importedConfig.IconName, usedIcons);
					string createdName = this._configurationStorage.ImportProfile(path, importedConfig, targetName);
					if (createdName != null)
					{
						usedIcons.Add(importedConfig.IconName);
						importedNames.Add(createdName);
						ProfileImportLog.Write(path, createdName, profileReport.KeptCount, profileReport.ChangedCount, profileReport.DroppedCount, "imported");
					}
					else
					{
						notSavedNames.Add(sourceProfileName);
					}
				}
			}
			else
			{
				ThumbnailConfiguration importedConfig = report.CreateConfiguration(choice.EnabledSections);
				importedConfig.IconName = ProfilesPage.ImportedIcon(importedConfig.IconName, usedIcons);
				string targetName = !string.IsNullOrWhiteSpace(choice.TargetProfileName)
					? choice.TargetProfileName
					: candidateName;

				string createdName = this._configurationStorage.ImportProfile(path, importedConfig, targetName);
				if (createdName != null)
				{
					importedNames.Add(createdName);
					ProfileImportLog.Write(path, createdName, report.KeptCount, report.ChangedCount, report.DroppedCount, "imported");
				}
				else
				{
					notSavedNames.Add(targetName);
				}
			}

			if (importedNames.Count == 0)
			{
				return new ProfileImportOutcome(ProfileImportStatus.NothingSaved, null, notSavedNames);
			}

			this.ApplyImportedPermissions(permissions);
			return new ProfileImportOutcome(ProfileImportStatus.Imported, importedNames, notSavedNames);
		}

		// A file read for an import with the player's app-wide answers now, so its preview shows which of them the Permissions section changes
		private ProfileImportReport ReadImport(string path)
		{
			AppSettings app = this._configurationStorage.AppSettings;
			return ProfileImportReader.Read(path, new Dictionary<string, bool>(StringComparer.Ordinal)
			{
				{ nameof(AppSettings.CheckForUpdates), app.CheckForUpdates },
				{ nameof(AppSettings.DisableGameLogFeatures), app.DisableGameLogFeatures }
			});
		}

		// The app-wide answers an import brings, or null where the player goes back.
		// the player refused the game log features and this configuration's answers allow them (the reader drops an allowing answer):
		// asked before anything is applied, in the words of every other door. Going back applies nothing; going on takes the imported
		// answer of the game log features (the refusal lifted, the name lookup with them) with the rest. An import that leaves
		// the refusal alone, or that only refuses where the player allowed, asks nothing
		private Dictionary<string, bool> PermissionsToImport(ProfileImportReport report, ISet<ProfileImportSection> enabledSections)
		{
			Dictionary<string, bool> permissions = new Dictionary<string, bool>(report.PermissionsToApply(enabledSections), StringComparer.Ordinal);
			Dictionary<string, bool> allowing = MainFormPresenter.AllowingGameLogAnswersOf(report, enabledSections);
			if (allowing.ContainsKey(nameof(AppSettings.DisableGameLogFeatures)))
			{
				if (!this.AskGameLogFeaturesBack())
				{
					return null;
				}

				foreach (KeyValuePair<string, bool> answer in allowing)
				{
					permissions[answer.Key] = answer.Value;
				}
			}

			return permissions;
		}

		// The allowing answer of the game log features the reader dropped (the refusal lifted), while the Permissions section is
		// on: carried only after the player's Yes to the game log question. The update check's is not the question's, and stays
		// dropped
		private static Dictionary<string, bool> AllowingGameLogAnswersOf(ProfileImportReport report, ISet<ProfileImportSection> enabledSections)
		{
			Dictionary<string, bool> answers = new Dictionary<string, bool>(StringComparer.Ordinal);
			if ((enabledSections != null) && !enabledSections.Contains(ProfileImportSection.Permissions))
			{
				return answers;
			}

			foreach (ProfileImportEntry entry in report.Dropped)
			{
				bool gameLogAnswer = entry.Key == nameof(AppSettings.DisableGameLogFeatures);
				if ((entry.Section == ProfileImportSection.Permissions) && gameLogAnswer && bool.TryParse(entry.NewValue, out bool value))
				{
					answers[entry.Key] = value;
				}
			}

			return answers;
		}

		// The import's Permissions section, once a profile came over: the answers of the imported EVE-O Preview configuration that differ
		// from the player's, set app-wide, saved once, with the boxes that show them and the name lookup following the refusal; a refusal
		// raised also switches Tell login screens apart and the active profile's game log features off (SwitchGameLogFeaturesOff), as the
		// wizard's tick does
		private void ApplyImportedPermissions(IReadOnlyDictionary<string, bool> permissions)
		{
			if (permissions.Count == 0)
			{
				return;
			}

			AppSettings app = this._configurationStorage.AppSettings;
			if (permissions.TryGetValue(nameof(AppSettings.CheckForUpdates), out bool checkForUpdates))
			{
				app.CheckForUpdates = checkForUpdates;
			}

			bool refusalLifted = false;
			bool refusalRaised = false;
			if (permissions.TryGetValue(nameof(AppSettings.DisableGameLogFeatures), out bool disableGameLogFeatures))
			{
				refusalLifted = app.DisableGameLogFeatures && !disableGameLogFeatures;
				refusalRaised = !app.DisableGameLogFeatures && disableGameLogFeatures;
				app.DisableGameLogFeatures = disableGameLogFeatures;
			}

			bool launcherNamesShown = KnownCharacters.LauncherNamesWanted(this._configuration.KeepCharacterAfterLogOff, app.TellLoginScreensApart);
			if (refusalRaised)
			{
				app.TellLoginScreensApart = false;
			}

			this.SaveAppSettingsOrWarn();
			using (this.PushingToView())
			{
				this.View.CheckForUpdates = app.CheckForUpdates;
				// A lift shows the Tell login screens apart box with the app-wide setting at once
				if (refusalLifted)
				{
					this.ShowTellLoginScreensApartAfterLift();
				}

				// A refusal the import turns on shows the Tell login screens apart box unticked, as the wizard's tick does
				if (refusalRaised)
				{
					this.ShowTellLoginScreensApart();
				}
			}

			// A refusal the import turns on switches the active profile's game log features off, the Dotlan hotkeys with them, as the wizard's
			// tick does, and the profile is saved
			if (refusalRaised)
			{
				this.SwitchGameLogFeaturesOff();
				this._configurationStorage.Save();
				// The Characters page listed the launcher's names while Tell login screens apart was on
				if (launcherNamesShown)
				{
					this.PushCharactersToView();
				}
			}

			// a configuration brought in from the wizard's Characters page shows its answer on the wizard's first page too
			if (refusalLifted || refusalRaised)
			{
				this.FollowGameLogRefusalChange();
			}
		}
	}
}
