using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.View;
using EveOPreview.View.Windowless.Pages;
using Newtonsoft.Json;

namespace EveOPreview.Presenters
{
	// Add character's Import from config file (A4): a configuration file read for its characters, the titles its per-client settings hold,
	// each with what the file keeps for it and whether it is on the page. Import puts the ticked titles on the page, where they stay after a
	// restart (AppSettings.ImportedCharacterNames), with the file's settings for each in the place of the active profile's, and changes
	// nothing else of the profile; with "Also import the rest of my profile besides my characters" ticked the whole file comes into the active
	// profile, as Profiles, Import reads and builds one (MainFormPresenter.ProfileImport.cs). Both ask the overwrite question first for the
	// characters already on the page (O1). The dialog stays open (A6): the rows brought in show "on the page" at the next read
	public partial class MainFormPresenter
	{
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
			List<ThumbnailConfiguration.ClientSettingEntry> settings = file.GetOwnClientSettings();
			this.View.ShowCharacterFile(this._characterFilePath, MainFormPresenter.CharacterFileTitles(file).Select(title => new CharacterFileEntry(title,
				settings.Where(setting => setting.Has(title)).Select(setting => setting.Name).ToList(), file.GetClientHotkey(title), onPage.Contains(title))).ToList(),
				this._characterFileReport);
		}

		// The characters the file has settings of their own for (GetOwnClientSettings, which KeepClientsOf goes by too)
		private static List<string> CharacterFileTitles(ThumbnailConfiguration file)
		{
			return MainFormPresenter.OwnTitles(file).Where(title => KnownCharacters.KindOf(title) == KnownCharacterKind.Character).ToList();
		}

		// Every title the file has settings of its own for, an application's and the login screens' too
		private static List<string> OwnTitles(ThumbnailConfiguration file)
		{
			return file.GetOwnClientSettings().SelectMany(setting => setting.Keys()).Distinct(StringComparer.Ordinal).ToList();
		}

		private async void BringInCharacterFile(IReadOnlyList<string> titles, bool wholeProfile)
		{
			if (wholeProfile)
			{
				await this.BringInWholeCharacterFile();
				return;
			}

			await this.BringInCharacters(titles);
		}

		// The ticked characters into the active profile, each as the file has it (ReplaceClientSettingsFrom), put together on a copy before the
		// one save: while saving is held nothing changes, and the status says so. No setting that a refusal of the game log features turns
		// off is a character's own, so the refusal stands as it is
		private async Task BringInCharacters(IReadOnlyList<string> titles)
		{
			ThumbnailConfiguration file = this._characterFile;
			if ((file == null) || (titles == null) || (titles.Count == 0) || !(this._configuration is ThumbnailConfiguration profile))
			{
				return;
			}

			HashSet<string> replaced = this.TitlesAFileReplaces(profile);
			List<string> overwritten = titles.Where(replaced.Contains).ToList();
			int loads = this._profileLoads;
			if ((overwritten.Count > 0) && (!this.View.PromptOverwriteCharacters(overwritten) || (loads != this._profileLoads)))
			{
				// Cancel, or the profile was loaded again while the question was open (its file edited outside EVE-O): the answer was for the
				// characters it had before
				return;
			}

			Size size = profile.ThumbnailSize;
			Dictionary<string, Size> perClientSizes = new Dictionary<string, Size>(profile.PerClientThumbnailSize);
			ThumbnailConfiguration imported = ConfigurationStorage.ParseProfile(JsonConvert.SerializeObject(profile));
			imported.ReplaceClientSettingsFrom(file, titles);
			if (!this._configurationStorage.ReplaceActiveProfile(imported))
			{
				ProfileImportLog.WriteFailure(this._characterFilePath, this._configurationStorage.ActiveProfileName, "saving the profile is held");
				this.ShowSavingHeld();
				return;
			}

			this.CancelPendingSizeSave();
			this.CancelPendingCoalescedSave();

			// Every ticked one is kept by name in the app settings, one on the page now too: an open client's row goes when it closes
			AppSettings app = this._configurationStorage.AppSettings;
			bool changed = false;
			foreach (string title in titles)
			{
				changed |= app.AddImportedCharacterName(KnownCharacters.NameOfTitle(title));
			}

			if (changed)
			{
				this.SaveAppSettingsOrWarn();
			}

			await this.ShowBroughtIn(titles, size, perClientSizes);
		}

		// Every title of the profile whose settings a file's would replace: those the page shows, and any other with settings of its own
		private HashSet<string> TitlesAFileReplaces(ThumbnailConfiguration profile)
		{
			return new HashSet<string>(this.CurrentCharacterTitlesOrder().Concat(MainFormPresenter.OwnTitles(profile)), StringComparer.Ordinal);
		}

		// The active profile was replaced by a file's settings (size, perClientSizes: the preview sizes before): everything that shows the profile
		// is pushed again, the setup wizard's next steps with it, as after a profile switch, and the titles brought in are on the page
		private async Task ShowBroughtIn(IReadOnlyList<string> titles, Size size, Dictionary<string, Size> perClientSizes)
		{
			this.NoteSizesBefore(size, perClientSizes);
			await this.ApplyConfigurationToUi();
			this.RefreshProfilesView();
			this.View.ShowCharactersImported(titles.Count, titles.FirstOrDefault());
			this.PushCharactersToView();
			this.ShowCharacterFileRows();
			this.ShowProfilesPageHotkeysTaken(this._configurationStorage.ActiveProfileName, this._configuration);
		}

		// The whole file into the active profile: every section the tab's preview lists, as the profile import builds it (a setting the file
		// does not hold has its default). What the page has and the file has nothing for stays: a character's or an application's settings
		// (KeepClientsOf), and its cycle groups (KeepCycleGroups), all put together before the one save. While saving is held nothing changes,
		// and the status says so
		private async Task BringInWholeCharacterFile()
		{
			ProfileImportReport report = this._characterFileReport;
			if ((report == null) || !(this._configuration is ThumbnailConfiguration profile))
			{
				return;
			}

			List<string> titles = MainFormPresenter.CharacterFileTitles(this._characterFile);
			// Every title whose settings the file's replace, not only the characters the tab lists or the page shows
			HashSet<string> replaced = this.TitlesAFileReplaces(profile);
			List<string> overwritten = MainFormPresenter.OwnTitles(this._characterFile).Where(replaced.Contains).ToList();
			if ((overwritten.Count > 0) && !this.View.PromptOverwriteCharacters(overwritten))
			{
				return;
			}

			Dictionary<string, bool> permissions = this.PermissionsToImport(report, null);
			if (permissions == null)
			{
				return;
			}

			Size size = profile.ThumbnailSize;
			Dictionary<string, Size> perClientSizes = new Dictionary<string, Size>(profile.PerClientThumbnailSize);
			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);

			ThumbnailConfiguration imported = report.CreateConfiguration(null);
			// The profile keeps its colour where the file names none
			if (ProfilesPage.ImportedIcon(imported.IconName, Array.Empty<string>()) != imported.IconName)
			{
				imported.IconName = profile.IconName;
			}

			imported.KeepClientsOf(profile);
			this.KeepCycleGroups(imported, this.CycleGroups);
			// The player's refusal of the game log features stands over what the file has on, unless the import's own question lifted it; settings that
			// could not be read are no refusal, and switch nothing off
			AppSettings app = this._configurationStorage.AppSettings;
			if (permissions.TryGetValue(nameof(AppSettings.DisableGameLogFeatures), out bool refused) ? refused : app.GameLogRefusalGiven)
			{
				ConfigurationStorage.TurnGameLogFeaturesOff(imported);
			}

			if (!this._configurationStorage.ReplaceActiveProfile(imported))
			{
				ProfileImportLog.WriteFailure(this._characterFilePath, this._configurationStorage.ActiveProfileName, "saving the profile is held");
				this.ShowSavingHeld();
				return;
			}

			this.CancelPendingSizeSave();
			this.CancelPendingCoalescedSave();
			this.NoteCycleGroups("import: a whole configuration file brought into the profile");
			this._wholeFileBroughtIn = true;
			ProfileImportLog.Write(this._characterFilePath, this._configurationStorage.ActiveProfileName, report.KeptCount, report.ChangedCount, report.DroppedCount,
				"imported into the active profile");

			this.ApplyImportedPermissions(permissions);
			if (app.GameLogRefusalGiven)
			{
				// The settings are off already: the Dotlan hotkeys and the cards follow
				this.SwitchGameLogFeaturesOff();
			}

			await this.ShowBroughtIn(titles, size, perClientSizes);
		}

		// The profile's groups beside the file's, as the cycle groups' own import adds groups: one whose name the file has too is renamed, a key
		// the file's settings hold is left off, and the file's priority group stays the one. A group the file has just as it is (its own export
		// brought back) is that group, not a second one
		private void KeepCycleGroups(ThumbnailConfiguration imported, IReadOnlyList<CycleGroupConfiguration> before)
		{
			List<CycleGroupConfiguration> groups = imported.CycleGroups ??= new List<CycleGroupConfiguration>();
			bool filesPriority = groups.Any(group => group.KeepPlace);
			List<CycleGroupConfiguration> kept = before.Where(group => !groups.Any(other => MainFormPresenter.IsSameGroup(other, group)))
				.Select(group => new CycleGroupConfiguration
				{
					Name = group.Name,
					ClientsOrder = group.ClientsOrder,
					ForwardHotkeys = group.ForwardHotkeys,
					BackwardHotkeys = group.BackwardHotkeys,
					KeepPlace = group.KeepPlace && !filesPriority
				}).ToList();
			ProfileImportCycleGroups.AddBeside(groups, kept, keyText =>
			{
				Keys key = imported.StringToKey(keyText);
				return (key != Keys.None) && ((this.ProfileHotkeyHolder(key) != null) || MainFormPresenter.HotkeySlotsOf(imported).Any(slot => slot.Key == key));
			});
		}

		private static bool IsSameGroup(CycleGroupConfiguration one, CycleGroupConfiguration other)
		{
			Dictionary<string, int> members = one.ClientsOrder ?? new Dictionary<string, int>(), others = other.ClientsOrder ?? new Dictionary<string, int>();
			return string.Equals(one.Name, other.Name, StringComparison.OrdinalIgnoreCase)
				&& (members.Count == others.Count) && members.All(member => others.TryGetValue(member.Key, out int place) && (place == member.Value))
				&& (one.ForwardHotkeys ?? new List<string>()).SequenceEqual(other.ForwardHotkeys ?? new List<string>(), StringComparer.OrdinalIgnoreCase)
				&& (one.BackwardHotkeys ?? new List<string>()).SequenceEqual(other.BackwardHotkeys ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
		}
	}
}
