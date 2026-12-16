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
		// Index of the currently selected cycle group on the Hotkeys tab.
		private int _selectedCycleGroupIndex = 0;

		private List<CycleGroupConfiguration> CycleGroups =>
			this._configuration.CycleGroups ?? (this._configuration.CycleGroups = new List<CycleGroupConfiguration>());

		// The groups as the cycle group log last saw them, and the profile they were in (null: not seen yet)
		private List<(string Name, IReadOnlyDictionary<string, int> Order)> _cycleGroupsSeen;
		private string _cycleGroupsSeenProfile;

		// The why of a row for a change nobody here made: found when an edit starts, or when the groups are pushed to the view
		// (a group added in the Cycle groups window or on the Characters page with its keys asked for, the first-open offer, the launch groups, an import, a profile reset or reload)
		private const string CycleGroupsChangedElsewhere = "changed outside these editors, found before an edit";
		private const string CycleGroupsChangedAtPush = "changed outside the group editors, found when pushed to the view (group added with keys asked for, first-open offer, launch groups, import, profile reset or reload)";

		// One row in the cycle group log for each change since the groups were last noted, with why (the caller's reason). A
		// different profile than last time is a profile load: one row, no diff. Diagnostics only: nothing here changes a group
		private void NoteCycleGroups(string why)
		{
			string profile = this._configurationStorage?.ActiveProfileName ?? string.Empty;
			List<(string Name, IReadOnlyDictionary<string, int> Order)> now = this.CycleGroups
				.Select(group => (group.Name ?? string.Empty, (IReadOnlyDictionary<string, int>)new Dictionary<string, int>(group.ClientsOrder ?? new Dictionary<string, int>())))
				.ToList();

			if (this._cycleGroupsSeen == null)
			{
				EveOPreview.UI.Hotkeys.CycleGroupLog.Write(profile, "first seen", "groups now", string.Empty, MainFormPresenter.CycleGroupsSummary(now));
			}
			else if (!string.Equals(profile, this._cycleGroupsSeenProfile, StringComparison.OrdinalIgnoreCase))
			{
				EveOPreview.UI.Hotkeys.CycleGroupLog.Write(profile, "profile load", "groups now", string.Empty, MainFormPresenter.CycleGroupsSummary(now));
			}
			else
			{
				foreach ((string change, string group, string detail) in EveOPreview.UI.Hotkeys.CycleGroupLog.Diff(this._cycleGroupsSeen, now))
				{
					EveOPreview.UI.Hotkeys.CycleGroupLog.Write(profile, why, change, group, detail);
				}
			}

			this._cycleGroupsSeen = now;
			this._cycleGroupsSeenProfile = profile;
		}

		private static string CycleGroupsSummary(List<(string Name, IReadOnlyDictionary<string, int> Order)> groups)
		{
			return groups.Count + ((groups.Count == 1) ? " group, " : " groups, ") + groups.Sum(group => group.Order.Count) + " members";
		}

		// Push the group list + the selected group's detail (hotkeys + membership) into the view.
		private void PushCycleGroupsToView()
		{
			using IDisposable push = this.PushingToView();

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedAtPush);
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
			this.PushCycleGroupHotkeysHeld();
		}

		// Page 04's key boxes whose first key another program holds: the selected group's, as 01's are (PushGeneralHotkeysHeld)
		private void PushCycleGroupHotkeysHeld()
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((this._selectedCycleGroupIndex < 0) || (this._selectedCycleGroupIndex >= groups.Count))
			{
				this.View.SetCycleGroupHotkeysHeld(false, false);
				return;
			}

			KeysConverter converter = new KeysConverter();
			bool Held(List<string> list) => (list != null) && (list.Count > 0)
				&& this._clashedKeys.Contains(converter.ConvertToInvariantString(this._configuration.StringToKey(list[0])));
			CycleGroupConfiguration group = groups[this._selectedCycleGroupIndex];
			this.View.SetCycleGroupHotkeysHeld(Held(group.ForwardHotkeys), Held(group.BackwardHotkeys));
		}

		// Page 04's Duplicate (B29): a copy of the group below it, its members in the same order and places, no keys and not the priority
		// group, selected. A taken name was refused by the dialog; it is checked again here in case the groups changed meanwhile
		private async void DuplicateCycleGroup(int index, string name)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			string groupName = (name ?? string.Empty).Trim();
			if ((index < 0) || (index >= groups.Count) || (groupName.Length == 0) || this.CycleGroupNameInUse(groupName, -1))
			{
				return;
			}

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			CycleGroupConfiguration copy = new CycleGroupConfiguration
			{
				Name = groupName,
				ClientsOrder = new Dictionary<string, int>(groups[index].ClientsOrder ?? new Dictionary<string, int>()),
			};
			groups.Insert(index + 1, copy);
			this.NoteCycleGroups("group duplicated");
			this._selectedCycleGroupIndex = index + 1;
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
		}

		// The Characters page's section headers and first column show each group's keys, and the first column and the Settings column
		// whether it resumes where it left off
		private void PushCycleGroupHeadersToView()
		{
			this.View.CycleGroupHeaders = this.CycleGroups
				.Select(group => (this.FirstHotkey(group.ForwardHotkeys), this.FirstHotkey(group.BackwardHotkeys), group.KeepPlace))
				.ToList();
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

		// A group with a name and no keys: the setup wizard's (WizardGroupIndex). Page 04's + New and the Characters page's New group ask one
		// question for the name and the keys (CreateCycleGroupAsking); the old Cycle groups window's Add, which asked them in two steps, went
		// with it (B62)
		private async void AddCycleGroup(string name)
		{
			string groupName = this.NewCycleGroupName(name);
			if (groupName == null)
			{
				return;
			}

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			this.CycleGroups.Add(new CycleGroupConfiguration { Name = groupName });
			this.NoteCycleGroups("wizard: group added");
			this._selectedCycleGroupIndex = this.CycleGroups.Count - 1;
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
		}

		// The name a new group takes (blank: "New Group"), or null when another group has it: the player is told (HP-04)
		private string NewCycleGroupName(string name)
		{
			string groupName = string.IsNullOrWhiteSpace(name) ? "New Group" : name.Trim();
			if (this.CycleGroupNameInUse(groupName, -1))
			{
				this.View.ShowMessage(MainFormPresenter.CycleGroupNameInUseText(groupName));
				return null;
			}

			return groupName;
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
			return LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.CharactersTabPage.CycleGroupNameInUse", english), english, name);
		}

		private async void RemoveCycleGroup(int index)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count))
			{
				return;
			}

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			groups.RemoveAt(index);
			this.NoteCycleGroups("group removed");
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

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			groups[index].Name = name.Trim();
			this.NoteCycleGroups("group renamed");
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

			// B39: on page 04 the reason in the approved rows, the line under its box (DrawnRefusalOfKey, as 01 and 05 say it); the old
			// Characters page's group panel keeps its message until page 03 is rebuilt
			ViewHotkeyList list = isForward ? ViewHotkeyList.CycleForward : ViewHotkeyList.CycleBackward;
			if (this.View.CycleGroupsPageShown)
			{
				HotkeyRefusal refusal = this.DrawnRefusalOfKey(hotkey, this.HotkeyListOf(list, index));
				if (refusal != null)
				{
					this.View.ShowCycleGroupHotkeyRefusal(isForward, refusal);
					this.PushSelectedCycleGroupDetail();
					return;
				}
			}
			else if (this.RefuseFirstKey(list, index, hotkey))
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
			this.PushCycleGroupHeadersToView();

			// A box never shows "no key" while its list holds one: clearing the first key of a two-key list leaves the second in the box
			this.PushSelectedCycleGroupDetail();
		}

		// The Characters page's Move group up and Move group down (the Settings column's by design, the group's menu before): the group moves one place earlier (-1) or later
		// (+1) in the groups' order, which is the order of the first column's rows. The group editor's selection stays on the same group
		private async void MoveCycleGroup(int index, int offset)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			int target = index + offset;
			if ((index < 0) || (index >= groups.Count) || (target < 0) || (target >= groups.Count) || (offset == 0))
			{
				return;
			}

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			// the selected group stays selected where it went: the one moved, or one the move shifted (a groups row dragged over several,
			// B33; review F4)
			CycleGroupConfiguration selected = (this._selectedCycleGroupIndex >= 0) && (this._selectedCycleGroupIndex < groups.Count) ? groups[this._selectedCycleGroupIndex] : null;
			CycleGroupConfiguration group = groups[index];
			groups.RemoveAt(index);
			groups.Insert(target, group);
			this.NoteCycleGroups("group moved");
			if (selected != null)
			{
				this._selectedCycleGroupIndex = groups.IndexOf(selected);
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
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

			// The members take the group's positions in the new order, so typed gaps stay (CycleGroupPositions.Reorder)
			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			CycleGroupPositions.Reorder(group.ClientsOrder, members);
			this.NoteCycleGroups("member order edit");

			// Saved at once, as every other cycle group edit is (it was left unsaved, so the profile counted as changed)
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCharactersToView();
		}

		// An in-cell edit of a character's cycle group position. targetPosition <= 0 removes it and leaves the others where
		// they are; 1 to CycleGroupPositions.MaxPosition puts it at that position as typed (gaps stay), and a member that held
		// it leaves the group (the design rule, CycleGroupPositions.Place). One save, one hotkey refresh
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

				this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
				group.ClientsOrder.Remove(clientTitle);
				this.NoteCycleGroups("position edit (cleared)");
				this._configurationStorage.Save();
				await this.RefreshAllHotkeys();
				this.PushSelectedCycleGroupDetail();
				this.PushCharactersToView();
				return;
			}

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			bool placed = CycleGroupPositions.Place(group.ClientsOrder, clientTitle, targetPosition);
			this.NoteCycleGroups("position edit");
			if (!placed)
			{
				return;
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
			this.PushCharactersToView();
		}

		// KeepPlace on or off for a group, saved at once. On makes it the one priority group: every other group loses it in the same save
		// (CycleGroupPriority). The cycle keys read it from the group when pressed, but the preparation before the next press works from
		// predictions made with the old KeepPlace: the hotkey refresh, as after every other cycle group edit, drops them (a place kept
		// for a group with KeepPlace now off), so they are made again with the new one. Unchanged keys stay registered.
		private async void SaveCycleGroupKeepPlace(int index, bool keepPlace)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((index < 0) || (index >= groups.Count))
			{
				return;
			}

			CycleGroupPriority.Set(groups, groups[index], keepPlace);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCycleGroupHeadersToView();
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

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			if (isMember)
			{
				MainFormPresenter.AddCycleGroupMember(group, clientTitle);
			}
			else
			{
				group.ClientsOrder.Remove(clientTitle);
			}
			this.NoteCycleGroups(isMember ? "membership ticked" : "membership removed");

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

			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			bool added = false;
			foreach (string clientTitle in clientTitles)
			{
				added |= MainFormPresenter.AddCycleGroupMember(group, clientTitle);
			}
			this.NoteCycleGroups("members added");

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
			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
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

			this.NoteCycleGroups("character's groups checklist");
			if (!changed)
			{
				return;
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushSelectedCycleGroupDetail();
			this.PushCharactersToView();
		}

		// A new member goes last (CycleGroupPositions.NextFree: the lowest free position when the last is at 999); a member
		// already in the group keeps its place. false: nothing added (already a member, or positions 1 to 999 are all taken)
		private static bool AddCycleGroupMember(CycleGroupConfiguration group, string clientTitle)
		{
			if (string.IsNullOrEmpty(clientTitle) || group.ClientsOrder.ContainsKey(clientTitle))
			{
				return false;
			}

			int nextOrder = CycleGroupPositions.NextFree(group.ClientsOrder);
			if (nextOrder < 1)
			{
				return false;
			}

			group.ClientsOrder[clientTitle] = nextOrder;
			return true;
		}

		private async void SaveMinimizeAllHotkey(Keys hotkey)
		{
			if (this.RefuseGeneralKey(ViewHotkeyList.MinimizeAll, hotkey))
			{
				this.View.SetMinimizeAllHotkey(this.FirstHotkey(this._configuration.MinimizeAllClientsHotkeys));
				return;
			}

			this._configuration.MinimizeAllClientsHotkeys = this.WithFirstHotkey(this._configuration.MinimizeAllClientsHotkeys, hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushFirstHotkeysToView();
		}
		private async void SaveRefreshAllHotkey(Keys hotkey)
		{
			if (this.RefuseGeneralKey(ViewHotkeyList.RefreshAll, hotkey))
			{
				this.View.SetRefreshAllHotkey(this.FirstHotkey(this._configuration.RefreshMinimizedClientsHotkeys));
				return;
			}

			this._configuration.RefreshMinimizedClientsHotkeys = this.WithFirstHotkey(this._configuration.RefreshMinimizedClientsHotkeys, hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushFirstHotkeysToView();
		}
		private async void SaveToggleHideAllPreviewsHotkey(Keys hotkey)
		{
			if (this.RefuseGeneralKey(ViewHotkeyList.HideAllPreviews, hotkey))
			{
				this.View.SetToggleHideAllPreviewsHotkey(this.FirstHotkey(this._configuration.ToggleHideAllPreviewsHotkeys));
				return;
			}

			this._configuration.ToggleHideAllPreviewsHotkeys = this.WithFirstHotkey(this._configuration.ToggleHideAllPreviewsHotkeys, hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushFirstHotkeysToView();
		}
		private async void SaveToggleHotkeysHotkey(Keys hotkey)
		{
			if (this.RefuseGeneralKey(ViewHotkeyList.ToggleHotkeys, hotkey))
			{
				this.View.SetToggleHotkeysHotkey(this.FirstHotkey(this._configuration.ToggleHotkeysHotkeys));
				return;
			}

			this._configuration.ToggleHotkeysHotkeys = this.WithFirstHotkey(this._configuration.ToggleHotkeysHotkeys, hotkey);
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushFirstHotkeysToView();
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
