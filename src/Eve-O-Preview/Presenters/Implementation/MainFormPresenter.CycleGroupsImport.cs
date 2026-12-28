using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.Services.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The Import cycle groups window: the first column's Import cycle groups opens it on its config file tab, Import launch groups and the
	// Cycle groups window's "Add from launcher…" on its launcher tab. The launcher tab reads the launcher's logs only on Scan Launcher (B13),
	// asking the game-log question first while the features are refused (B14); every launch group is listed, one a cycle group has the name of
	// as "already exists" (B15), and a character EVE-O knows no name of by its id (B16, B18). The config file tab reads the file it is given,
	// read only (ProfileImportReader.ReadCycleGroups), and lists its cycle groups (B25). Import adds the ticked rows beside the groups there
	// are and the window stays open (B19): a taken name comes in as "Name (2)" (B20, 16), a file group's key something else holds is left off
	// and the window says by whom (B28), a launch group comes in with no keys, and the first group that came in is the one the page selects
	// (B71). No closing message (B21, C11)
	public partial class MainFormPresenter
	{
		// The file the config file tab read last, by its rows' FileIndex
		private IReadOnlyList<CycleGroupConfiguration> _importFileGroups = Array.Empty<CycleGroupConfiguration>();
		// Its records of other programs, for the titles of their windows that its groups hold
		private IReadOnlyList<OtherProgramConfiguration> _importFilePrograms = Array.Empty<OtherProgramConfiguration>();
		private string _importFilePath;

		private void InitImportCycleGroups()
		{
			this.View.CycleGroupsImportRequested = this.UserEdit(() => this.ShowCycleGroupsImport(CycleGroupsImportTab.ConfigFile));
		}

		// The profile loads counted when the window opened (_profileLoads): another profile loaded while it is open (a switch hotkey, the
		// configuration file reloaded) makes Scan Launcher, the path and Import do nothing, as the question this window replaces did (EVE-O's
		// MainFormPresenter.LaunchGroups.cs:360-363)
		private int _importProfileLoads;

		private bool ImportProfileChanged() => this._importProfileLoads != this._profileLoads;

		private void ShowCycleGroupsImport(CycleGroupsImportTab tab)
		{
			this._importProfileLoads = this._profileLoads;
			IReadOnlyList<DiscoveredConfigFile> found = this._configurationStorage.DiscoverImportableFiles() ?? Array.Empty<DiscoveredConfigFile>();
			CycleGroupsImportSource source = new CycleGroupsImportSource
			{
				Scan = this.ScanLaunchGroups,
				Read = this.ReadImportFile,
				BringIn = this.BringInCycleGroups,
				NameInUse = name => this.CycleGroupNameInUse(name, -1),
				ProfileChanged = this.ImportProfileChanged,
				NewestPath = found.OrderByDescending(file => file.LastModified).FirstOrDefault()?.Path
			};
			try
			{
				this.View.ShowCycleGroupsImport(tab, source);
			}
			finally
			{
				this._importFileGroups = Array.Empty<CycleGroupConfiguration>();
				this._importFilePrograms = Array.Empty<OtherProgramConfiguration>();
				this._importFilePath = null;
			}
		}

		// Scan Launcher: the launcher's logs are among the game log features the wizard's first page refuses, so while they are refused it asks
		// first (the drawn opt-in dialog); no reads nothing, and so does a profile loaded since the window opened. Every launch group with a
		// character EVE-O knows by name in it, in the launcher's order: one whose characters it knows by their id only is not listed, as before
		// (EVE-O's MainFormPresenter.LaunchGroups.cs:117-120; .4)
		private IReadOnlyList<CycleGroupImportRow> ScanLaunchGroups()
		{
			if (this.ImportProfileChanged() || !this.ConfirmGameLogFeaturesBack() || this.ImportProfileChanged())
			{
				return null;
			}

			LauncherIdentityStore store = this._configurationStorage.AppSettings?.LauncherIdentity;
			List<string> tenants = this.LaunchGroupTenants(store);
			return this.ReadLaunchGroups()
				.Where(group => group.CharacterIds.Count > 0)
				.Select(group => CycleGroupImportRow.Launch(group.Name,
					group.CharacterIds.Distinct().Select(id => new CycleGroupImportCharacter(id, MainFormPresenter.LaunchCharacterName(store, tenants, id))).ToList(),
					this.CycleGroupNameInUse(group.Name, -1)))
				.Where(row => row.Characters.Any(MainFormPresenter.NamedLaunchCharacter))
				.ToList();
		}

		// A path's cycle groups, read only; a file that can't be read is logged and answered with the line of its error where the reader knows it
		private CycleGroupsFileRead ReadImportFile(string path)
		{
			if (this.ImportProfileChanged())
			{
				return null;
			}

			IReadOnlyList<CycleGroupConfiguration> groups = ProfileImportReader.ReadCycleGroups(path, out string refusalReason, out int refusalLine, out this._importFilePrograms);
			if (groups == null)
			{
				ProfileImportLog.WriteRefusal(path, refusalReason);
				this._importFileGroups = Array.Empty<CycleGroupConfiguration>();
				this._importFilePath = null;
				return new CycleGroupsFileRead(null, refusalLine);
			}

			this._importFileGroups = groups;
			this._importFilePath = path;
			return new CycleGroupsFileRead(groups.Select((group, index) => CycleGroupImportRow.FromFile(index, group.Name, group.ClientsOrder?.Count ?? 0,
				this.FirstKeyOf(group.ForwardHotkeys), this.FirstKeyOf(group.BackwardHotkeys), group.KeepPlace, this.CycleGroupNameInUse(group.Name, -1))).ToList());
		}

		// A direction's first key, as the group's row shows each direction's first key (LK s4-cycle-groups-m03)
		private System.Windows.Forms.Keys FirstKeyOf(List<string> keys)
		{
			string first = keys?.FirstOrDefault(key => !string.IsNullOrWhiteSpace(key));
			return first == null ? System.Windows.Forms.Keys.None : this._configuration.StringToKey(first);
		}

		private IReadOnlyList<CycleGroupKeyLeftOff> BringInCycleGroups(CycleGroupsImportTab tab, IReadOnlyList<CycleGroupImportRow> rows)
		{
			if (rows == null || rows.Count == 0 || this.ImportProfileChanged())
			{
				return Array.Empty<CycleGroupKeyLeftOff>();
			}

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			int first = this.CycleGroups.Count;
			List<CycleGroupKeyLeftOff> leftOff = new List<CycleGroupKeyLeftOff>();
			if (tab == CycleGroupsImportTab.ConfigFile)
			{
				List<CycleGroupConfiguration> picked = rows.Where(row => row.FileIndex >= 0 && row.FileIndex < this._importFileGroups.Count)
					.Select(row => this._importFileGroups[row.FileIndex]).ToList();
				AddedCycleGroups added = ProfileImportCycleGroups.AddBeside(this.CycleGroups, picked, this.ImportedCycleGroupKeyIsTaken);
				LegacyWindowTitles.TakeMembers(this._configuration.OtherPrograms, this._importFilePrograms, added.Groups.SelectMany(group => group.ClientsOrder.Keys));
				foreach ((string group, string key) in added.KeysLeftOff)
				{
					(string row, string name) = this.ImportedKeyHolder(key, group);
					leftOff.Add(new CycleGroupKeyLeftOff(UI.Hotkeys.HotkeyDisplay.Format(this._configuration.StringToKey(key)), row, name));
				}

				this.NoteCycleGroups("import: cycle groups added beside the existing ones");
				// One row for the file: the groups that came in as they were (Kept), those that came in renamed (Changed), the keys left off (Dropped)
				ProfileImportLog.Write(this._importFilePath ?? string.Empty, this._configurationStorage.ActiveProfileName, added.Groups.Count - added.Renamed.Count,
					added.Renamed.Count, added.KeysLeftOff.Count, "cycle groups added beside the existing ones");
			}
			else
			{
				// Never an empty group: a launch group with no character known by name comes in later, by the id task (.4)
				foreach (CycleGroupImportRow row in rows.Where(row => row.Characters != null && row.Characters.Any(MainFormPresenter.NamedLaunchCharacter)))
				{
					this.AddLaunchGroup(row);
				}

				this.NoteCycleGroups("import: launch groups added");
			}

			if (this.CycleGroups.Count == first)
			{
				return leftOff;
			}

			// The first group that came in is the one the page picks (B71)
			this._selectedCycleGroupIndex = first;
			this._configurationStorage.Save();
			this.RefreshHotkeysAndPushCycleGroups();
			return leftOff;
		}

		// The groups that came in: their keys registered first, then the page pushed with them, as after every other cycle group edit
		// (DuplicateCycleGroup); the window has its answer (the keys left off) at once
		private async void RefreshHotkeysAndPushCycleGroups()
		{
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
		}

		// A launch group as a cycle group: its name, "Name (2)" where a group has it (16), its characters with a known name in the launcher's
		// order, and no keys
		private void AddLaunchGroup(CycleGroupImportRow row)
		{
			string name = ProfileImportSections.UniqueName((row.Name ?? string.Empty).Trim(), candidate => this.CycleGroupNameInUse(candidate, -1));
			CycleGroupConfiguration group = new CycleGroupConfiguration { Name = name };
			group.ClientsOrder ??= new Dictionary<string, int>();
			foreach (CycleGroupImportCharacter character in row.Characters.Where(MainFormPresenter.NamedLaunchCharacter))
			{
				MainFormPresenter.AddCycleGroupMember(group, KnownCharacters.TitleOfName(character.Name.Trim()));
			}

			this.CycleGroups.Add(group);
		}

		// A launch group's character EVE-O knows the name of
		private static bool NamedLaunchCharacter(CycleGroupImportCharacter character) => !string.IsNullOrWhiteSpace(character.Name);

		// A key of an imported group that something else holds already, as every hotkey box refuses it (RefusalOfKey: another group's key,
		// a global hotkey, a character's key, a profile's switch key). The group being added is in the list with the keys it has so far
		private bool ImportedCycleGroupKeyIsTaken(string keyText)
		{
			return this.RefusalOfKey(null, null, this._configuration.StringToKey(keyText)) != null;
		}

		// Who holds a key an imported group was left without, in the drawn words of the line under the table (B28): a profile's switch key
		// (Profile “{0}”), else the first use of the profile's own hotkeys (Character, App, Cycle group forward or backward: an earlier group of
		// the import, or the group itself where it held the key twice; or a hotkey's drawn name)
		private (string Row, string Name) ImportedKeyHolder(string keyText, string lostBy)
		{
			System.Windows.Forms.Keys key = this._configuration.StringToKey(keyText);
			string profile = this.ProfileSwitchedToBy(key, null);
			if (profile != null)
			{
				return ("4339bc0f35", profile);
			}

			foreach ((System.Windows.Forms.Keys use, string row, string arg) in MainFormPresenter.DrawnHotkeyUsesOf(this._configuration))
			{
				if (use == key)
				{
					return (row, arg);
				}
			}

			return ("15bcc7687a", lostBy);
		}
	}
}
