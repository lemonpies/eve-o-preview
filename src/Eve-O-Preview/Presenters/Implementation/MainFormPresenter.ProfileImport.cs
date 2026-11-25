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

		public ProfileImportOutcome(ProfileImportStatus status, List<string> names = null, List<string> notSavedNames = null)
		{
			this.Status = status;
			this.Names = names ?? new List<string>();
			this.NotSavedNames = notSavedNames ?? new List<string>();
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
					: ProfileImportStatus.Unreadable);
			}

			string baseName = !string.IsNullOrEmpty(report.DefaultProfileName) ? report.DefaultProfileName : Path.GetFileNameWithoutExtension(path);
			string candidateName = this.MakeUniqueProfileName(baseName);

			ProfileImportChoice choice = this.View.PromptProfileImportPreview(report, candidateName, name => this._configurationStorage.GetProfileNames().Contains(name, StringComparer.OrdinalIgnoreCase));
			if (choice == null)
			{
				return new ProfileImportOutcome(ProfileImportStatus.Cancelled);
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

			this.ApplyImportedPermissions(report.PermissionsToApply(choice.EnabledSections));
			return new ProfileImportOutcome(ProfileImportStatus.Imported, importedNames, notSavedNames);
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

			if (permissions.TryGetValue(nameof(AppSettings.DisableGameLogFeatures), out bool disableGameLogFeatures))
			{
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
