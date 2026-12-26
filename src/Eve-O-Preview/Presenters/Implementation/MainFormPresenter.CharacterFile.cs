using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.Mediator.Messages;
using EveOPreview.View;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.Presenters
{
	// Add character's Import from config file (A4): a configuration file read for its characters, the titles its per-client settings hold,
	// each with what the file keeps for it and whether it is on the page. Bring in puts the ticked titles on the page and changes nothing else;
	// with "Also import the rest of my profile besides my characters" ticked the whole file comes into the active profile, as Profiles, Import
	// reads and builds one (MainFormPresenter.ProfileImport.cs), after the overwrite question for its characters already on the page (O1). The
	// dialog stays open (A6): the rows brought in show "on the page" at the next read
	public partial class MainFormPresenter
	{
		// The per-client settings the tab lists a character by: every one of the profile's but the cycle groups', the cycle exclusions, the
		// login-screen preset and the client window places
		private static readonly HashSet<string> NotFromCharacterFile = new HashSet<string>(StringComparer.Ordinal)
			{ "CycleGroups", "CycleGroupExclusions", "LoginScreenCharacters", "ClientLayout" };

		// The file read last: its profile's report (the default profile's, for a file that holds several), and the characters it holds
		private string _characterFilePath;
		private ProfileImportReport _characterFileReport;
		private ThumbnailConfiguration _characterFile;

		// A whole file came into the active profile: a profile made from the defaults at this start is no longer fresh, so the wizard's preview
		// size is shown as imported, never the suggested one (WizardPreviewSizeNow)
		private bool _wholeFileBroughtIn;

		private void InitCharacterFile()
		{
			this.View.CharacterFileChosen = this.UserEdit<string>(this.ReadCharacterFile);
			this.View.CharacterFileBringInRequested = this.UserEdit<IReadOnlyList<string>, bool>(this.BringInCharacterFile);
		}

		private void ReadCharacterFile(string path)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return;
			}

			ProfileImportReport report = this.ReadImport(path);
			if (!report.IsValidProfile)
			{
				ProfileImportLog.WriteRefusal(path, report.RefusalReason);
				this._characterFile = null;
				this._characterFileReport = null;
				this._characterFilePath = null;
				this.View.ShowCharacterFile(path, Array.Empty<CharacterFileEntry>(), null);
				this.View.ShowCharacterFileUnreadable(report.RefusalLine > 0 ? report.RefusalLine : (int?)null);
				return;
			}

			this._characterFileReport = report.GetReportForProfile(report.DefaultProfileName);
			this._characterFile = ProfileImportReader.PerClientOf(this._characterFileReport);
			this._characterFilePath = path;
			this.ShowCharacterFileRows();
		}

		// The file's characters as the tab lists them, in the order the file names them first
		private void ShowCharacterFileRows()
		{
			ThumbnailConfiguration file = this._characterFile;
			if (file == null)
			{
				return;
			}

			HashSet<string> onPage = new HashSet<string>(this.CurrentCharacterTitlesOrder(), StringComparer.Ordinal);
			List<ThumbnailConfiguration.ClientSettingEntry> settings = MainFormPresenter.CharacterFileSettings(file);
			this.View.ShowCharacterFile(this._characterFilePath, MainFormPresenter.CharacterFileTitles(file).Select(title => new CharacterFileEntry(title,
				settings.Where(setting => setting.Has(title)).Select(setting => setting.Name).ToList(), file.GetClientHotkey(title), onPage.Contains(title))).ToList(),
				this._characterFileReport);
		}

		private static List<string> CharacterFileTitles(ThumbnailConfiguration file)
		{
			return MainFormPresenter.CharacterFileSettings(file).SelectMany(setting => setting.Keys())
				.Where(title => KnownCharacters.KindOf(title) == KnownCharacterKind.Character)
				.Distinct(StringComparer.Ordinal).ToList();
		}

		private static List<ThumbnailConfiguration.ClientSettingEntry> CharacterFileSettings(ThumbnailConfiguration configuration)
		{
			return configuration.GetAllClientSettings().Where(setting => !MainFormPresenter.NotFromCharacterFile.Contains(setting.Name)).ToList();
		}

		private async void BringInCharacterFile(IReadOnlyList<string> titles, bool wholeProfile)
		{
			if (wholeProfile)
			{
				await this.BringInWholeCharacterFile();
				return;
			}

			if ((this._characterFile == null) || (titles == null) || (titles.Count == 0))
			{
				return;
			}

			HashSet<string> onPage = new HashSet<string>(this.CurrentCharacterTitlesOrder(), StringComparer.Ordinal);
			List<string> added = this.AddedCharacterTitles();
			foreach (string title in titles.Where(title => !onPage.Contains(title) && !added.Contains(title, StringComparer.Ordinal)))
			{
				added.Add(title);
			}

			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			this.View.ShowCharactersImported(titles.Count, titles[0]);
			this.PushCharactersToView();
			this.ShowCharacterFileRows();
		}

		// The whole file into the active profile: every section the tab's preview lists, as the profile import builds it (a setting the file
		// does not hold has its default). What the page has and the file has nothing for stays: a character's or an application's settings
		// (KeepClientsOf), and a cycle group whose name the file has none of. Everything that shows the profile is pushed again, the setup
		// wizard's next steps with it, as after a profile switch
		private async Task BringInWholeCharacterFile()
		{
			ProfileImportReport report = this._characterFileReport;
			if ((report == null) || !(this._configuration is ThumbnailConfiguration profile))
			{
				return;
			}

			List<string> titles = MainFormPresenter.CharacterFileTitles(this._characterFile);
			HashSet<string> onPage = new HashSet<string>(this.CurrentCharacterTitlesOrder(), StringComparer.Ordinal);
			List<string> overwritten = titles.Where(onPage.Contains).ToList();
			if ((overwritten.Count > 0) && !this.View.PromptOverwriteCharacters(overwritten))
			{
				return;
			}

			Dictionary<string, bool> permissions = this.PermissionsToImport(report, null);
			if (permissions == null)
			{
				return;
			}

			this.CancelPendingSizeSave();
			this.CancelPendingCoalescedSave();
			Size size = profile.ThumbnailSize;
			Dictionary<string, Size> perClientSizes = new Dictionary<string, Size>(profile.PerClientThumbnailSize);
			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			List<CycleGroupConfiguration> groups = this.CycleGroups;

			ThumbnailConfiguration imported = report.CreateConfiguration(null);
			// The profile keeps its colour where the file names none
			if (ProfilesPage.ImportedIcon(imported.IconName, Array.Empty<string>()) != imported.IconName)
			{
				imported.IconName = profile.IconName;
			}

			imported.KeepClientsOf(profile);
			this._configurationStorage.ReplaceActiveProfile(imported);
			this.KeepCycleGroups(groups);
			this.NoteCycleGroups("import: a whole configuration file brought into the profile");
			this._configurationStorage.Save();
			this._wholeFileBroughtIn = true;
			ProfileImportLog.Write(this._characterFilePath, this._configurationStorage.ActiveProfileName, report.KeptCount, report.ChangedCount, report.DroppedCount,
				"imported into the active profile");

			this.ApplyImportedPermissions(permissions);
			this.NoteSizesBefore(size, perClientSizes);
			await this.ApplyConfigurationToUi();
			this.RefreshProfilesView();
			this.View.ShowCharactersImported(titles.Count, titles.FirstOrDefault());
			this.PushCharactersToView();
			this.ShowCharacterFileRows();
			this.ShowProfilesPageHotkeysTaken(this._configurationStorage.ActiveProfileName, this._configuration);
		}

		// The groups the profile had whose names the file has none of, beside the file's, as the cycle groups' own import adds groups: a key the
		// file's settings hold is left off, and the file's priority group stays the one
		private void KeepCycleGroups(IReadOnlyList<CycleGroupConfiguration> before)
		{
			List<CycleGroupConfiguration> now = this.CycleGroups;
			List<CycleGroupConfiguration> kept = before.Where(group => !now.Any(other => string.Equals(other.Name, group.Name, StringComparison.OrdinalIgnoreCase))).ToList();
			if (now.Any(group => group.KeepPlace))
			{
				foreach (CycleGroupConfiguration group in kept)
				{
					group.KeepPlace = false;
				}
			}

			ProfileImportCycleGroups.AddBeside(now, kept, this.ImportedCycleGroupKeyIsTaken);
		}
	}
}
