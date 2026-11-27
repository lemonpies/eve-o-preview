using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Import;

namespace EveOPreview.Presenters
{
	// Import cycle groups: the first column's button asks for a configuration and brings only its cycle groups in, always beside the ones
	// there are. Nothing is replaced, merged into or dropped. A name that is taken comes in as "Name (2)", as a profile name does; a key
	// another group, a character or a hotkey already holds is left off the imported group, and the player is told which groups lost which
	// keys. The members of a group stay as the file has them, as the profile import keeps them. The file is only read
	// (ProfileImportReader.ReadCycleGroups), never one in EVE's own folders
	public partial class MainFormPresenter
	{
		private void InitImportCycleGroups()
		{
			this.View.CycleGroupsImportRequested = this.UserEdit(this.ImportCycleGroups);
		}

		private async void ImportCycleGroups()
		{
			string path = this.View.PromptImportPath();
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			IReadOnlyList<CycleGroupConfiguration> imported = ProfileImportReader.ReadCycleGroups(path, out string refusalReason);
			if (imported == null)
			{
				ProfileImportLog.WriteRefusal(path, refusalReason);
				this.View.ShowMessage(MainFormPresenter.ImportFailedText(string.Equals(refusalReason, ProfileImportReader.EveFolderRefusalReason, StringComparison.Ordinal)
					? ProfileImportStatus.EveFolder
					: ProfileImportStatus.Unreadable));
				return;
			}

			if (imported.Count == 0)
			{
				this.View.ShowMessage(MainFormPresenter.CharactersText("ImportCycleGroupsNone", "That file has no cycle groups, so nothing was changed."));
				return;
			}

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			AddedCycleGroups added = ProfileImportCycleGroups.AddBeside(this.CycleGroups, imported, this.ImportedCycleGroupKeyIsTaken);
			this.NoteCycleGroups("import: cycle groups added beside the existing ones");
			// The first group that came in is the one the column picks
			this._selectedCycleGroupIndex = this.CycleGroups.Count - added.Groups.Count;
			this._configurationStorage.Save();
			// One row for the file: the groups that came in as they were (Kept), those that came in renamed (Changed), the keys left off (Dropped)
			ProfileImportLog.Write(path, this._configurationStorage.ActiveProfileName, added.Groups.Count - added.Renamed.Count, added.Renamed.Count, added.KeysLeftOff.Count, "cycle groups added beside the existing ones");
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
			this.View.ShowMessage(this.ImportedCycleGroupsText(added));
		}

		// A key of an imported group that something else holds already, as every hotkey box refuses it (RefusalOfKey: another group's key,
		// a global hotkey, a character's key, a profile's switch key). The group being added is in the list with the keys it has so far
		private bool ImportedCycleGroupKeyIsTaken(string keyText)
		{
			return this.RefusalOfKey(null, null, this._configuration.StringToKey(keyText)) != null;
		}

		// What came in, by the names the groups have now, and, when a key was left off, which group lost which keys
		private string ImportedCycleGroupsText(AddedCycleGroups added)
		{
			string text = MainFormPresenter.CharactersText("ImportCycleGroupsDone", "Brought in beside the existing cycle groups: {0}.", string.Join(", ", added.Groups.Select(group => group.Name)));
			if (added.KeysLeftOff.Count == 0)
			{
				return text;
			}

			string lost = string.Join("; ", added.KeysLeftOff
				.GroupBy(loss => loss.Group, StringComparer.Ordinal)
				.Select(losses => losses.Key + ": " + string.Join(", ", losses.Select(loss => loss.Key))));
			return text + " " + MainFormPresenter.CharactersText("ImportCycleGroupsKeysLeftOff", "Left without a key that is already in use: {0}.", lost);
		}
	}
}
