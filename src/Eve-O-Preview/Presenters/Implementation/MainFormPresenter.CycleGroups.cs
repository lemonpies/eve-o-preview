using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		// Ids of the cycle-group / minimize-all hotkey boxes on the Hotkeys tab.
		private int _selectedCycleGroupIndex = 0;

		private List<CycleGroupConfiguration> CycleGroups =>
			this._configuration.CycleGroups ?? (this._configuration.CycleGroups = new List<CycleGroupConfiguration>());

		// Push the group list + the selected group's detail (hotkeys + membership) into the view.
		private void PushCycleGroupsToView()
		{
			using IDisposable push = this.PushingToView();

			List<CycleGroupConfiguration> groups = this.CycleGroups;

			if (this._selectedCycleGroupIndex >= groups.Count)
			{
				this._selectedCycleGroupIndex = groups.Count - 1;
			}
			if ((this._selectedCycleGroupIndex < 0) && (groups.Count > 0))
			{
				this._selectedCycleGroupIndex = 0;
			}

			this.View.SetCycleGroups(groups.Select(group => group.Name).ToList(), this._selectedCycleGroupIndex);
			this.PushSelectedCycleGroupDetail();
			this.PushFirstHotkeysToView();
			this.View.SetHotkeysOffSettings(this._configuration.CaretDisable, this._configuration.ContextualDisable);

			// The Characters page has a column per group: its rows follow the groups (and the configuration they came from)
			this.PushCharactersToView();
		}

		private void PushSelectedCycleGroupDetail()
		{
			using IDisposable push = this.PushingToView();

			List<CycleGroupConfiguration> groups = this.CycleGroups;

			if ((this._selectedCycleGroupIndex < 0) || (this._selectedCycleGroupIndex >= groups.Count))
			{
				this.View.SetCycleGroupDetail(Keys.None, Keys.None, new List<string>(), false);
				return;
			}

			CycleGroupConfiguration group = groups[this._selectedCycleGroupIndex];
			List<string> members = (group.ClientsOrder ?? new Dictionary<string, int>())
				.OrderBy(pair => pair.Value)
				.Select(pair => pair.Key)
				.ToList();

			this.View.SetCycleGroupDetail(this.FirstHotkey(group.ForwardHotkeys), this.FirstHotkey(group.BackwardHotkeys), members, group.KeepPlace);
		}

		private Keys FirstHotkey(List<string> list)
		{
			return ((list != null) && (list.Count > 0))
				? this._configuration.StringToKey(list[0])
				: Keys.None;
		}

		// What saving a hotkey box does to its list: the box shows the first key (FirstHotkey), so it replaces the first
		// entry (Keys.None removes it) and keeps the rest, which the window doesn't show.
		private List<string> WithFirstHotkey(List<string> list, Keys hotkey)
		{
			return HotkeyListEdit.ReplaceFirst(
				list,
				(hotkey == Keys.None) ? null : this._configuration.KeyToString(hotkey),
				other => this._configuration.StringToKey(other) == hotkey);
		}

		private void SelectCycleGroup(int index)
		{
			this._selectedCycleGroupIndex = index;
			this.PushSelectedCycleGroupDetail();
		}

		private async void AddCycleGroup(string name)
		{
			string groupName = string.IsNullOrWhiteSpace(name) ? "New Group" : name.Trim();
			if (this.CycleGroupNameInUse(groupName, -1))
			{
				this.View.ShowMessage(MainFormPresenter.CycleGroupNameInUseText(groupName));
				return;
			}

			this.CycleGroups.Add(new CycleGroupConfiguration { Name = groupName });
			this._selectedCycleGroupIndex = this.CycleGroups.Count - 1;
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
		}

		// (HP-04): two groups never share a name (any case), since the Characters columns, the Keys… dialogs and the refusals
		// name a group by it. The group at exceptIndex (the one being renamed) doesn't count against itself
		private bool CycleGroupNameInUse(string name, int exceptIndex)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			for (int index = 0; index < groups.Count; index++)
			{
				if ((index != exceptIndex) && string.Equals(groups[index].Name, name, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}

			return false;
		}

		private static string CycleGroupNameInUseText(string name)
		{
			string english = "There is already a cycle group called \"{0}\". Choose another name.";
			return LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.HotkeysTabPage.CycleGroupNameInUse", english), english, name);
		}

		private async void RemoveCycleGroup(int index)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count))
			{
				return;
			}

			groups.RemoveAt(index);
			if (this._selectedCycleGroupIndex >= groups.Count)
			{
				this._selectedCycleGroupIndex = groups.Count - 1;
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
		}

		private void RenameCycleGroup(int index, string name)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count) || string.IsNullOrWhiteSpace(name))
			{
				return;
			}

			if (this.CycleGroupNameInUse(name.Trim(), index))
			{
				this.View.ShowMessage(MainFormPresenter.CycleGroupNameInUseText(name.Trim()));
				return;
			}

			groups[index].Name = name.Trim();
			this._configurationStorage.Save();
			this.PushCycleGroupsToView();
		}

		private async void SaveCycleGroupHotkey(int index, bool isForward, Keys hotkey)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count))
			{
				return;
			}

			if (this.RefuseFirstKey(isForward ? ViewHotkeyList.CycleForward : ViewHotkeyList.CycleBackward, index, hotkey))
			{
				this.PushSelectedCycleGroupDetail();
				return;
			}

			// The box shows the first key: it sets or clears that one and keeps the group's other keys
			if (isForward)
			{
				groups[index].ForwardHotkeys = this.WithFirstHotkey(groups[index].ForwardHotkeys, hotkey);
			}
			else
			{
				groups[index].BackwardHotkeys = this.WithFirstHotkey(groups[index].BackwardHotkeys, hotkey);
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}

		private async void RenumberCycleGroupMembership(int index, List<string> members)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count))
			{
				return;
			}

			CycleGroupConfiguration group = groups[index];
			if (group.ClientsOrder == null)
			{
				group.ClientsOrder = new Dictionary<string, int>();
			}

			for (int i = 0; i < members.Count; i++)
			{
				string member = members[i];
				if (group.ClientsOrder.ContainsKey(member))
				{
					group.ClientsOrder[member] = i + 1;
				}
			}

			// Saved at once, as every other cycle group edit is (it was left unsaved, so the profile counted as changed)
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCharactersToView();
		}

		// An in-cell edit of a character's cycle group position. targetPosition <= 0 removes it; > 0 places it at that
		// 1-based position (shifting others, past the end places it last), reusing the presenter's order change (one save,
		// one hotkey refresh)
		private async void SetCycleGroupMemberPosition(int index, string clientTitle, int targetPosition)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count) || string.IsNullOrEmpty(clientTitle))
			{
				return;
			}

			CycleGroupConfiguration group = groups[index];
			if (group.ClientsOrder == null)
			{
				group.ClientsOrder = new Dictionary<string, int>();
			}

			if (targetPosition <= 0)
			{
				if (!group.ClientsOrder.ContainsKey(clientTitle))
				{
					return;
				}

				group.ClientsOrder.Remove(clientTitle);
				List<string> remaining = group.ClientsOrder
					.OrderBy(kvp => kvp.Value)
					.Select(kvp => kvp.Key)
					.ToList();
				for (int i = 0; i < remaining.Count; i++)
				{
					group.ClientsOrder[remaining[i]] = i + 1;
				}

				this._configurationStorage.Save();
				await this.RefreshAllHotkeys();
				this.PushSelectedCycleGroupDetail();
				this.PushCharactersToView();
				return;
			}

			List<string> members = group.ClientsOrder
				.Where(kvp => kvp.Key != clientTitle)
				.OrderBy(kvp => kvp.Value)
				.Select(kvp => kvp.Key)
				.ToList();

			int insertIndex = Math.Min(targetPosition - 1, members.Count);
			members.Insert(insertIndex, clientTitle);

			bool changed = false;
			for (int i = 0; i < members.Count; i++)
			{
				int newPos = i + 1;
				if (!group.ClientsOrder.TryGetValue(members[i], out int oldPos) || (oldPos != newPos))
				{
					changed = true;
				}
				group.ClientsOrder[members[i]] = newPos;
			}

			if (!changed)
			{
				return;
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
			this.PushCharactersToView();
		}

		// KeepPlace on or off for a group, saved at once. The cycle keys read it from the group when pressed, but the
		// preparation before the next press works from predictions made with the old KeepPlace: the hotkey refresh, as after
		// every other cycle group edit, drops them (and a place kept for a group with KeepPlace now off), so they are made
		// again with the new one. Unchanged keys stay registered.
		private async void SaveCycleGroupKeepPlace(int index, bool keepPlace)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count))
			{
				return;
			}

			groups[index].KeepPlace = keepPlace;
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}

		// A tick of a group column on the Characters page, or the group editor's "Remove from group". The member list of the
		// group editor and the page's "#N" cells follow
		private async void SaveCycleGroupMembership(int index, string clientTitle, bool isMember)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count) || string.IsNullOrEmpty(clientTitle))
			{
				return;
			}

			CycleGroupConfiguration group = groups[index];
			if (group.ClientsOrder == null)
			{
				group.ClientsOrder = new Dictionary<string, int>();
			}

			if (isMember)
			{
				MainFormPresenter.AddCycleGroupMember(group, clientTitle);
			}
			else
			{
				group.ClientsOrder.Remove(clientTitle);
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
			this.PushCharactersToView();
		}

		// The group editor's "Add member…" (settings GUI plan decision 7): the picked titles join the group in the order
		// picked, each as a tick of its group column would add it, with one save
		private async void AddCycleGroupMembers(int index, List<string> clientTitles)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count) || (clientTitles == null))
			{
				return;
			}

			CycleGroupConfiguration group = groups[index];
			if (group.ClientsOrder == null)
			{
				group.ClientsOrder = new Dictionary<string, int>();
			}

			bool added = false;
			foreach (string clientTitle in clientTitles)
			{
				added |= MainFormPresenter.AddCycleGroupMember(group, clientTitle);
			}

			if (!added)
			{
				return;
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
			this.PushCharactersToView();
		}

		// The Characters page's "Groups" checklist: the client is to be in exactly the groups listed. A group it joins takes it
		// last, as a tick of its group column would; the others lose it. One save and one registration of the hotkeys for all
		private async void SetCharacterCycleGroups(string clientTitle, List<int> groupIndexes)
		{
			if (string.IsNullOrEmpty(clientTitle) || (groupIndexes == null))
			{
				return;
			}

			List<CycleGroupConfiguration> groups = this.CycleGroups;
			bool changed = false;
			for (int i = 0; i < groups.Count; i++)
			{
				CycleGroupConfiguration group = groups[i];
				if (group.ClientsOrder == null)
				{
					group.ClientsOrder = new Dictionary<string, int>();
				}

				changed |= groupIndexes.Contains(i) ? MainFormPresenter.AddCycleGroupMember(group, clientTitle) : group.ClientsOrder.Remove(clientTitle);
			}

			if (!changed)
			{
				return;
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
			this.PushCharactersToView();
		}

		// A new member goes last; a member already in the group keeps its place
		private static bool AddCycleGroupMember(CycleGroupConfiguration group, string clientTitle)
		{
			if (string.IsNullOrEmpty(clientTitle) || group.ClientsOrder.ContainsKey(clientTitle))
			{
				return false;
			}

			int nextOrder = (group.ClientsOrder.Count > 0) ? group.ClientsOrder.Values.Max() + 1 : 1;
			group.ClientsOrder[clientTitle] = nextOrder;
			return true;
		}

		private async void SaveMinimizeAllHotkey(Keys hotkey)
		{
			if (this.RefuseFirstKey(ViewHotkeyList.MinimizeAll, -1, hotkey))
			{
				this.View.SetMinimizeAllHotkey(this.FirstHotkey(this._configuration.MinimizeAllClientsHotkeys));
				return;
			}

			this._configuration.MinimizeAllClientsHotkeys = this.WithFirstHotkey(this._configuration.MinimizeAllClientsHotkeys, hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}
		private async void SaveRefreshAllHotkey(Keys hotkey)
		{
			if (this.RefuseFirstKey(ViewHotkeyList.RefreshAll, -1, hotkey))
			{
				this.View.SetRefreshAllHotkey(this.FirstHotkey(this._configuration.RefreshMinimizedClientsHotkeys));
				return;
			}

			this._configuration.RefreshMinimizedClientsHotkeys = this.WithFirstHotkey(this._configuration.RefreshMinimizedClientsHotkeys, hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}
		private async void SaveToggleHideAllPreviewsHotkey(Keys hotkey)
		{
			if (this.RefuseFirstKey(ViewHotkeyList.HideAllPreviews, -1, hotkey))
			{
				this.View.SetToggleHideAllPreviewsHotkey(this.FirstHotkey(this._configuration.ToggleHideAllPreviewsHotkeys));
				return;
			}

			this._configuration.ToggleHideAllPreviewsHotkeys = this.WithFirstHotkey(this._configuration.ToggleHideAllPreviewsHotkeys, hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}
		private async void SaveToggleHotkeysHotkey(Keys hotkey)
		{
			if (this.RefuseFirstKey(ViewHotkeyList.ToggleHotkeys, -1, hotkey))
			{
				this.View.SetToggleHotkeysHotkey(this.FirstHotkey(this._configuration.ToggleHotkeysHotkeys));
				return;
			}

			this._configuration.ToggleHotkeysHotkeys = this.WithFirstHotkey(this._configuration.ToggleHotkeysHotkeys, hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}
		private async void SaveHotkeysOffSettings(bool caretDisable, bool contextualDisable)
		{
			this._configuration.CaretDisable = caretDisable;
			this._configuration.ContextualDisable = contextualDisable;
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
		}

		// A cycle key had nowhere to go because the open clients of the group are left out of the cycle (see CycleExclusionNotice)
		public void ShowCycleGroupAllExcludedNotice(string group)
		{
			const string english = "Every open client of cycle group {0} is excluded from cycling (Shift+click on its preview). Shift+click a preview again to include it.";
			this.View.ShowNotice(LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.CycleGroupAllExcluded", english), english, group));
		}
	}
}
