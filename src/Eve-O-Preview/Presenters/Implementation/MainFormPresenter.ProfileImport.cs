using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.IO;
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
		// The file or folder lies in EVE's own folders and was not opened (ProfileImportReader.EveFolderRefusal): nothing was changed
		EveFolder,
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
			// The player's app-wide answers now, so the preview shows which of them the import's Permissions section changes
			AppSettings app = this._configurationStorage.AppSettings;
			Dictionary<string, bool> currentPermissions = new Dictionary<string, bool>(StringComparer.Ordinal)
			{
				{ nameof(AppSettings.CheckForUpdates), app.CheckForUpdates },
				{ nameof(AppSettings.DisableGameLogFeatures), app.DisableGameLogFeatures },
				{ nameof(AppSettings.LookUpCharacterNames), app.LookUpCharacterNames }
			};
			ProfileImportReport report = ProfileImportReader.Read(path, currentPermissions);
			if (!report.IsValidProfile)
			{
				ProfileImportLog.WriteRefusal(path, report.RefusalReason);
				return new ProfileImportOutcome(string.Equals(report.RefusalReason, ProfileImportReader.EveFolderRefusalReason, StringComparison.Ordinal)
					? ProfileImportStatus.EveFolder
					: ProfileImportStatus.Unreadable, null, null, report.RefusalLine, report.RefusalColumn);
			}

			string baseName = !string.IsNullOrEmpty(report.DefaultProfileName) ? report.DefaultProfileName : Path.GetFileNameWithoutExtension(path);
			string candidateName = this.MakeUniqueProfileName(baseName);

			ProfileImportChoice choice = this.View.PromptProfileImportPreview(report, candidateName, name => this._configurationStorage.GetProfileNames().Contains(name, StringComparer.OrdinalIgnoreCase));
			if (choice == null)
			{
				return new ProfileImportOutcome(ProfileImportStatus.Cancelled);
			}

			// the player refused the game log features and this configuration's answers allow them (the reader drops an allowing answer):
			// asked before anything is applied, in the words of every other door. Going back applies nothing; going on takes the imported
			// answers of the game log features (the refusal lifted, and the name lookup as the file has it) with the rest below. An import
			// that leaves the refusal alone, or that only refuses where the player allowed, asks nothing
			Dictionary<string, bool> permissions = new Dictionary<string, bool>(report.PermissionsToApply(choice.EnabledSections), StringComparer.Ordinal);
			Dictionary<string, bool> allowing = MainFormPresenter.AllowingGameLogAnswersOf(report, choice.EnabledSections);
			if (allowing.ContainsKey(nameof(AppSettings.DisableGameLogFeatures)))
			{
				if (!this.AskGameLogFeaturesBack(GameLogFeatureDoor.ImportConfiguration))
				{
					return new ProfileImportOutcome(ProfileImportStatus.Cancelled);
				}

				foreach (KeyValuePair<string, bool> answer in allowing)
				{
					permissions[answer.Key] = answer.Value;
				}
			}

			List<string> importedNames = new List<string>();
			List<string> notSavedNames = new List<string>();

			if (choice.SelectedProfiles != null)
			{
				foreach (string sourceProfileName in choice.SelectedProfiles)
				{
					ProfileImportReport profileReport = report.GetReportForProfile(sourceProfileName);
					string targetName = this.MakeUniqueProfileName(sourceProfileName);
					ThumbnailConfiguration importedConfig = profileReport.CreateConfiguration(choice.EnabledSections);
					string createdName = this._configurationStorage.ImportProfile(path, importedConfig, targetName);
					if (createdName != null)
					{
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

		// The allowing answers of the game log features the reader dropped (the refusal lifted, the name lookup on), while the Permissions
		// section is on: carried only after the player's Yes to the game log question. The update check's is not the question's, and stays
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
				bool gameLogAnswer = (entry.Key == nameof(AppSettings.DisableGameLogFeatures)) || (entry.Key == nameof(AppSettings.LookUpCharacterNames));
				if ((entry.Section == ProfileImportSection.Permissions) && gameLogAnswer && bool.TryParse(entry.NewValue, out bool value))
				{
					answers[entry.Key] = value;
				}
			}

			return answers;
		}

		// The import's Permissions section, once a profile came over: the answers of the imported EVE-O Preview configuration that differ
		// from the player's, set app-wide, saved once, with the boxes that show them and the name lookup following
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

			bool lookUpChanged = permissions.TryGetValue(nameof(AppSettings.LookUpCharacterNames), out bool lookUp);
			if (lookUpChanged)
			{
				app.LookUpCharacterNames = lookUp;
			}

			this.SaveAppSettingsOrWarn();
			using (this.PushingToView())
			{
				this.View.CheckForUpdates = app.CheckForUpdates;
				this.View.LookUpCharacterNames = app.LookUpCharacterNames;
				// A lift shows the Keep box with the profile's value at once
				if (refusalLifted)
				{
					this.ShowKeepCharacterAfterLift();
				}

				// A refusal the import turns on shows the Keep box unticked, as the other doors do
				if (refusalRaised)
				{
					this.ShowKeepCharacter();
				}
			}

			// a configuration brought in from the wizard's Characters page shows its answer on the wizard's first page too
			if (refusalLifted || refusalRaised)
			{
				this.ShowWizardGameLogFeaturesDisabled();
			}

			if (lookUpChanged && (this._characterImport != null))
			{
				this._characterImport.LookUpCharacterNames = lookUp;
				this.TickCharacterImport();
				this.ScheduleCharacterImportTick();
			}
		}

		// The message for an import that saved nothing (the Profiles page and the wizard): a pick in EVE's own folders says why, and a
		// write that failed after the player's Import blames the Profiles folder, not the file
		// The message for the profiles of a multi-profile import that were not saved while others were: names them
		private static string ImportNotSavedText(List<string> notSavedNames)
		{
			return MainFormPresenter.ProfilesTabText("ImportSomeNotSaved", "These profiles could not be saved: {0}. Check that the Profiles folder is writable and the disk is not full.", string.Join(", ", notSavedNames));
		}

		// The Profiles page's message: the text of the status, and for a file whose JSON can't be read the line and column of the error
		private static string ImportFailedText(ProfileImportOutcome outcome)
		{
			string text = MainFormPresenter.ImportFailedText(outcome.Status);
			if (outcome.Status == ProfileImportStatus.Unreadable && outcome.RefusalLine > 0)
			{
				text += Environment.NewLine + MainFormPresenter.ProfilesTabText("ImportFailedPosition", "Line {0}, column {1}.", outcome.RefusalLine, outcome.RefusalColumn);
			}

			return text;
		}

		private static string ImportFailedText(ProfileImportStatus status)
		{
			switch (status)
			{
				case ProfileImportStatus.EveFolder:
					return MainFormPresenter.ProfilesTabText("ImportEveFolder", "Importing from this EVE Online folder is not supported. Please move the configuration file to another folder before importing.");
				case ProfileImportStatus.NothingSaved:
					return MainFormPresenter.ProfilesTabText("ImportNothingSaved", "The profile could not be saved: nothing was written to the Profiles folder. Check that the folder is writable and the disk is not full.");
				default:
					return MainFormPresenter.ProfilesTabText("ImportFailed", "Could not import that file. Make sure it is a valid EVE-O Preview configuration.");
			}
		}
	}
}
