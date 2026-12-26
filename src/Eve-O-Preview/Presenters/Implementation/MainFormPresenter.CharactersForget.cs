using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Presenters
{
	// Forget on the Characters page (settings GUI plan 4.1, 4.8 item 7): the selected row leaves all 21 per-client settings of the active
	// profile (ThumbnailConfiguration.ForgetClient), the rows added with "+ Add character…", and everything the app settings hold of the
	// character: its imported rows, and its ids and name in the launcher identity store (AppSettings.ForgetCharacter; app-wide, so those
	// leave every profile). Settings the title has in other profiles stay. Refused for an open client, whose settings
	// would be written again as it is used. The view confirms first and names what goes, the cycle groups that still hold the character
	// among it. The row of another program's entry is no character's: its Forget takes the entry away, as the Other programs tab's
	// untick does.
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

		// Whether the launcher identity store names the character (its title or its account taught it), whatever else is known of it
		private bool IsLauncherCharacter(string title)
		{
			return this._configurationStorage.AppSettings?.LauncherIdentity.IsNameKnown(KnownCharacters.NameOfTitle(title)) ?? false;
		}

		// Whether a client of this title is open. In any case, as a known name joins an open client's row (KnownCharacters.List)
		private bool IsClientOpen(string title)
		{
			return this.OpenClientTitles().Contains(title, StringComparer.OrdinalIgnoreCase);
		}

		// How many imported rows are this title: those by id, and the one a configuration file brought in by name
		private int ImportedRowsOf(string title)
		{
			bool byName = this._configurationStorage.AppSettings?.IsImportedCharacterName(KnownCharacters.NameOfTitle(title)) ?? false;
			return this.ImportedEntriesOf(title).Count + (byName ? 1 : 0);
		}

		// A row is offered for Forget when its client is not open and there is something to forget. An entry of another program's window
		// is offered open or not: its Forget takes the entry away, as the Other programs tab's untick does for an open window
		private bool CanForgetTitle(string title, bool isOpen, bool hasSettings, bool added)
		{
			return (this.ApplicationEntryOf(title).Entry != null)
				|| (!isOpen && !this.IsClientOpen(title) && (hasSettings || added || (this.ImportedRowsOf(title) > 0) || this.IsLauncherCharacter(title)));
		}

		private void ForgetCharacter(string title)
		{
			if (!(this._configuration is ThumbnailConfiguration profile) || string.IsNullOrEmpty(title))
			{
				return;
			}

			if (this.ApplicationEntryOf(title).Entry != null)
			{
				// An entry of another program's window: it goes as the Other programs tab's untick takes it (TickOpenWindow), with the same
				// question, which names the cycle groups that hold it; what is saved under its name stays
				List<string> holding = this.CycleGroups.Where(group => MainFormPresenter.CyclePositionOf(group, title) > 0).Select(group => group.Name).ToList();
				this.RemoveApplicationEntry(title, holding);
				return;
			}

			if (this.IsClientOpen(title))
			{
				// The panel offers no Forget for an open client; the client opened since the rows were pushed
				this.PushCharactersToView();
				return;
			}

			ClientRemoval counted = profile.CountClientSettings(title);
			int importedRows = this.ImportedRowsOf(title);
			if (!counted.Any && (importedRows == 0))
			{
				// No setting is saved, so nothing is lost and nothing is asked: a row added with "+ Add character…", or one only the
				// launcher's log named, just goes, and with it the ids and the name the identity store may have of the character
				bool wasAdded = this.AddedCharacterTitles().RemoveAll(added => string.Equals(added, title, StringComparison.Ordinal)) > 0;
				if (wasAdded || this.IsLauncherCharacter(title))
				{
					this.ForgetInAppSettings(new[] { title });
					this.PushCharactersToView();
				}

				return;
			}

			// The cycle groups that still hold the character, named in the question: with none, the question is as it was
			List<string> stillIn = this.CycleGroups
				.Where(group => (group.ClientsOrder != null) && group.ClientsOrder.ContainsKey(title))
				.Select(group => group.Name ?? string.Empty)
				.ToList();
			int loads = this._profileLoads;
			if (!this.View.PromptForgetCharacter(this.ClientLabelOf(title), counted.Removed, importedRows, stillIn)
				|| (loads != this._profileLoads))
			{
				// No, or a profile was loaded while the box was up (a profile hotkey): the answer was for the counts of the profile
				// that was left, so nothing is forgotten in this one. The load pushed its rows
				return;
			}

			// The client may have opened while the question was open
			ClientRemoval forgotten = profile.ForgetClient(title, this.IsClientOpen(title));
			if (forgotten.Refused)
			{
				this.PushCharactersToView();
				return;
			}

			this.FinishForget(new[] { title });
		}

		// The titles' characters leave the app settings, ids and names: app-wide, so one save of the file for all, at once
		private void ForgetInAppSettings(IReadOnlyList<string> titles)
		{
			AppSettings app = this._configurationStorage.AppSettings;
			bool changed = false;
			foreach (string title in titles)
			{
				changed |= (app != null) && app.ForgetCharacter(KnownCharacters.NameOfTitle(title));
			}

			if (changed)
			{
				// This save writes everything the store knows
				app.LauncherIdentity.TakeChanged();
				this.SaveAppSettingsOrWarn();
			}
		}

		// The rest of a Forget, after the profile's settings are out: the added rows of the titles, what the app settings hold of them, the
		// save, the hotkeys (a removed hotkey or cycle group member), the group editor, the Advanced hint and the rows
		private async void FinishForget(IReadOnlyList<string> titles)
		{
			foreach (string title in titles)
			{
				this.AddedCharacterTitles().RemoveAll(added => string.Equals(added, title, StringComparison.Ordinal));
				this.Previews()?.ForgetCachedThumbnailLocations(title);
			}

			this.ForgetInAppSettings(titles);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
			this.PushCharactersToView();
		}
	}
}
