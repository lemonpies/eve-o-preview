using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Presenters
{
	// Forget on the Characters page (settings GUI plan 4.1, 4.8 item 7): the selected row, or every example row, leaves all 17
	// per-client settings of the active profile (ThumbnailConfiguration.ForgetClient), the rows added with "+ Add character…",
	// and the imported rows of the app-wide list (those leave every profile). Settings the title has in other profiles stay;
	// the launcher identity store is not touched. Refused for an open client, whose settings would be written again as it is
	// used. The view confirms first and names what goes.
	public partial class MainFormPresenter
	{
		// How many times a profile was loaded (LoadApplicationSettings: a switch, a reloaded file). A Forget question that was open
		// while one happened was asked about the profile that was left
		private int _profileLoads;

		// The imported rows (AppSettings.ImportedCharacters) that are this title: their name, which the launcher identity store
		// holds, made into a title the way the launcher route does, compared in any case as the launcher names are
		private List<ImportedCharacterEntry> ImportedEntriesOf(string title)
		{
			AppSettings app = this._configurationStorage.AppSettings;
			string name = KnownCharacters.NameOfTitle(title);
			if ((app == null) || (name == null))
			{
				return new List<ImportedCharacterEntry>();
			}

			return app.ImportedCharacters.Where(entry => app.LauncherIdentity.TryGetCharacterName(entry.Tenant, entry.Id, out string known)
				&& string.Equals((known ?? string.Empty).Trim(), name, StringComparison.OrdinalIgnoreCase)).ToList();
		}

		// A row is offered for Forget when its client is not open and there is something to forget
		private bool CanForgetTitle(string title, bool isOpen, bool hasSettings, bool added)
		{
			return !isOpen && (hasSettings || added || (this.ImportedEntriesOf(title).Count > 0));
		}

		private void ForgetCharacter(string title)
		{
			if (!(this._configuration is ThumbnailConfiguration profile) || string.IsNullOrEmpty(title))
			{
				return;
			}

			if (this.OpenClientTitles().Contains(title, StringComparer.Ordinal))
			{
				// The panel offers no Forget for an open client; the client opened since the rows were pushed
				this.PushCharactersToView();
				return;
			}

			ClientRemoval counted = profile.CountClientSettings(title);
			int importedRows = this.ImportedEntriesOf(title).Count;
			if (!counted.Any && (importedRows == 0))
			{
				// Nothing is saved, so nothing is lost and nothing is asked: a row added with "+ Add character…" just goes
				if (this.AddedCharacterTitles().RemoveAll(added => string.Equals(added, title, StringComparison.Ordinal)) > 0)
				{
					this.PushCharactersToView();
				}

				return;
			}

			int loads = this._profileLoads;
			if (!this.View.PromptForgetCharacter(this.ClientLabelOf(title), counted.Removed, importedRows)
				|| (loads != this._profileLoads))
			{
				// No, or a profile was loaded while the box was up (a profile hotkey): the answer was for the counts of the profile
				// that was left, so nothing is forgotten in this one. The load pushed its rows
				return;
			}

			// The client may have opened while the question was open
			ClientRemoval forgotten = profile.ForgetClient(title, this.OpenClientTitles().Contains(title, StringComparer.Ordinal));
			if (forgotten.Refused)
			{
				this.PushCharactersToView();
				return;
			}

			this.FinishForget(new[] { title });
		}

		private void ForgetExampleCharacters()
		{
			if (!(this._configuration is ThumbnailConfiguration profile))
			{
				return;
			}

			List<string> open = this.OpenClientTitles();
			List<string> titles = profile.GetClientSettingTitles().Concat(this.AddedCharacterTitles())
				.Where(title => KnownCharacters.IsExample(title) && !open.Contains(title, StringComparer.Ordinal))
				.Distinct(StringComparer.Ordinal).ToList();
			if (titles.Count == 0)
			{
				return;
			}

			// What goes, by setting, over all of them (in the table's order, as the first title found has it)
			List<KeyValuePair<string, int>> totals = titles.Select(profile.CountClientSettings).SelectMany(counted => counted.Removed)
				.GroupBy(setting => setting.Key).Select(group => new KeyValuePair<string, int>(group.Key, group.Sum(setting => setting.Value))).ToList();

			int importedRows = titles.Sum(title => this.ImportedEntriesOf(title).Count);
			int loads = this._profileLoads;
			if (!this.View.PromptForgetExamples(titles.Count, totals, importedRows)
				|| (loads != this._profileLoads))
			{
				// No, or a profile was loaded while the box was up: see ForgetCharacter
				return;
			}

			// A client that opened while the question was open is refused by ForgetExamples and keeps its settings
			profile.ForgetExamples(this.OpenClientTitles());
			List<string> stillOpen = this.OpenClientTitles();
			this.FinishForget(titles.Where(title => !stillOpen.Contains(title, StringComparer.Ordinal)).ToList());
		}

		// The rest of a Forget, after the profile's settings are out: the imported rows and the added rows of the titles, the
		// save, the hotkeys (a removed hotkey or cycle group member), the group editor, the Advanced hint and the rows
		private async void FinishForget(IReadOnlyList<string> titles)
		{
			AppSettings app = this._configurationStorage.AppSettings;
			bool importedRemoved = false;
			foreach (string title in titles)
			{
				foreach (ImportedCharacterEntry entry in this.ImportedEntriesOf(title))
				{
					importedRemoved |= app.RemoveImportedCharacter(entry.Id, entry.Tenant);
				}

				this.AddedCharacterTitles().RemoveAll(added => string.Equals(added, title, StringComparison.Ordinal));
			}

			if (importedRemoved)
			{
				// The imported rows are app-wide: one save of the app settings file for all
				this.SaveAppSettingsOrWarn();
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
			this.UpdateAdvancedOptionsDifferenceCount();
			this.PushCharactersToView();
		}
	}
}
