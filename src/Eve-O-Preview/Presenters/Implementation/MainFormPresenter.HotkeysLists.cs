using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The Hotkeys page's "Keys…" editors (settings GUI step 10): each one edits one list (the four global lists, a cycle
	// group's forward or back list). Every Add, Replace or Remove in it is saved at once, as the boxes are, and a key that
	// another list, a client or a profile holds is refused with what holds it. The first key of each list stays the box's
	// (MainFormPresenter.CycleGroups.cs), so the boxes work as they did.
	public partial class MainFormPresenter
	{
		private void InitHotkeyLists()
		{
			this.View.HotkeyListEditRequested = this.OpenHotkeyList;
			this.View.HotkeyListChanged = this.UserEdit<ViewHotkeyList, int, List<string>>(this.SaveHotkeyList);
			this.View.HotkeyListRefusalRequested = this.HotkeyListRefusal;
		}

		// A "Keys…" button: the editor shows the list's keys (a cycle list of a group that is gone has no editor)
		private void OpenHotkeyList(ViewHotkeyList list, int groupIndex)
		{
			if (MainFormPresenter.IsCycleList(list) && (this.CycleGroupAt(groupIndex) == null))
			{
				return;
			}

			this.View.ShowHotkeyListEditor(list, groupIndex, this.HotkeyListOf(list, groupIndex) ?? new List<string>());
		}

		// The editor's list after a change: it replaces the configuration's list, saved at once, and the hotkeys are registered
		// anew (RefreshAllHotkeys), as after every cycle group edit; the boxes then show the new first keys
		private async void SaveHotkeyList(ViewHotkeyList list, int groupIndex, List<string> keys)
		{
			if (!this.SetHotkeyListOf(list, groupIndex, keys ?? new List<string>()))
			{
				return;
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushFirstHotkeysToView();
			this.PushSelectedCycleGroupDetail();
		}

		// The editor's check of a key typed or added in a list: null if the key may join it, else what holds it. A profile's
		// switch key is refused as the boxes refuse it; a key another list or a client holds is refused by name. The list's own
		// keys don't count here (HotkeyListEdit refuses a key twice in one list)
		private string HotkeyListRefusal(ViewHotkeyList list, int groupIndex, string keyText)
		{
			Keys key = this._configuration.StringToKey(keyText);
			if (key == Keys.None)
			{
				return null;
			}

			string profile = this.ProfileHotkeyHolder(key);
			if (profile != null)
			{
				return profile;
			}

			List<string> own = this.HotkeyListOf(list, groupIndex);
			foreach ((Keys slotKey, string use, List<string> owner) in MainFormPresenter.HotkeySlotsOf(this._configuration))
			{
				bool isOwnList = (own != null) && ReferenceEquals(owner, own);
				if ((slotKey == key) && !isOwnList)
				{
					return MainFormPresenter.ProfileHotkeyText("InUseAs", "{0} is already used for {1}.", this._configuration.KeyToString(key), use);
				}
			}

			return null;
		}

		// The four global boxes show each list's first key (the rest are in the list editors); the boxes of a group are
		// pushed with the group's detail
		private void PushFirstHotkeysToView()
		{
			using IDisposable push = this.PushingToView();

			this.View.SetMinimizeAllHotkey(this.FirstHotkey(this._configuration.MinimizeAllClientsHotkeys));
			this.View.SetRefreshAllHotkey(this.FirstHotkey(this._configuration.RefreshMinimizedClientsHotkeys));
			this.View.SetToggleHideAllPreviewsHotkey(this.FirstHotkey(this._configuration.ToggleHideAllPreviewsHotkeys));
			this.View.SetToggleHotkeysHotkey(this.FirstHotkey(this._configuration.ToggleHotkeysHotkeys));
		}

		// The list as the configuration holds it, or null when it holds none or the group is gone
		private List<string> HotkeyListOf(ViewHotkeyList list, int groupIndex)
		{
			switch (list)
			{
				case ViewHotkeyList.MinimizeAll:
					return this._configuration.MinimizeAllClientsHotkeys;
				case ViewHotkeyList.RefreshAll:
					return this._configuration.RefreshMinimizedClientsHotkeys;
				case ViewHotkeyList.HideAllPreviews:
					return this._configuration.ToggleHideAllPreviewsHotkeys;
				case ViewHotkeyList.ToggleHotkeys:
					return this._configuration.ToggleHotkeysHotkeys;
				case ViewHotkeyList.CycleForward:
					return this.CycleGroupAt(groupIndex)?.ForwardHotkeys;
				case ViewHotkeyList.CycleBackward:
					return this.CycleGroupAt(groupIndex)?.BackwardHotkeys;
				default:
					return null;
			}
		}

		// Puts keys in the list the configuration holds; false when there is no such list (its group is gone)
		private bool SetHotkeyListOf(ViewHotkeyList list, int groupIndex, List<string> keys)
		{
			switch (list)
			{
				case ViewHotkeyList.MinimizeAll:
					this._configuration.MinimizeAllClientsHotkeys = keys;
					return true;
				case ViewHotkeyList.RefreshAll:
					this._configuration.RefreshMinimizedClientsHotkeys = keys;
					return true;
				case ViewHotkeyList.HideAllPreviews:
					this._configuration.ToggleHideAllPreviewsHotkeys = keys;
					return true;
				case ViewHotkeyList.ToggleHotkeys:
					this._configuration.ToggleHotkeysHotkeys = keys;
					return true;
				case ViewHotkeyList.CycleForward:
				case ViewHotkeyList.CycleBackward:
					CycleGroupConfiguration group = this.CycleGroupAt(groupIndex);
					if (group == null)
					{
						return false;
					}

					if (list == ViewHotkeyList.CycleForward)
					{
						group.ForwardHotkeys = keys;
					}
					else
					{
						group.BackwardHotkeys = keys;
					}

					return true;
				default:
					return false;
			}
		}

		private CycleGroupConfiguration CycleGroupAt(int index)
		{
			return ((index >= 0) && (index < this.CycleGroups.Count)) ? this.CycleGroups[index] : null;
		}

		private static bool IsCycleList(ViewHotkeyList list)
		{
			return (list == ViewHotkeyList.CycleForward) || (list == ViewHotkeyList.CycleBackward);
		}
	}
}
