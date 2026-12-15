using System;
using System.Collections.Generic;
using System.Linq;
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
		private const string StaleListEnglish = "The active profile changed while this list was open, so nothing was saved. Open the list again to change it.";

		// Counts the loads of the configuration (startup, a profile switch, a reset, a reload of the file). An editor opened before a
		// load holds a list that the configuration no longer holds (MainFormPresenter.Settings.cs counts)
		private int _configurationLoads;

		// The profile and the load an editor was opened in (OpenHotkeyList)
		private string _hotkeyListProfile;
		private int _hotkeyListLoad;

		// The list the open Keys… window edits (the keys another program holds are pushed to it as they change), or null while none is open
		private (ViewHotkeyList List, int GroupIndex)? _openHotkeyList;

		// The player was told that the open editor went stale and it was asked to close: one message, not one per key typed into it
		private bool _hotkeyListStaleTold;

		private void InitHotkeyLists()
		{
			this.View.HotkeyListEditRequested = this.OpenHotkeyList;
			this.View.HotkeyListChanged = this.UserEdit<ViewHotkeyList, int, List<string>>(this.SaveHotkeyList);
			this.View.HotkeyListRefusalRequested = this.HotkeyListRefusal;
			this.View.HotkeyListResetRequested = this.UserEdit<ViewHotkeyList, List<string>>(this.ResetHotkeyList);
			this.InitHotkeyClashNotice();
		}

		// "Reset to default" on a global hotkey row: the whole list becomes the default list (keys the player added are dropped), not
		// only its first key. The view sends the default list, as the settings table holds it. Each default key is checked as a box
		// checks its key; one key held elsewhere refuses the whole reset, so the list stays as it was and the message names the holder.
		// Not SaveHotkeyList: its stale check belongs to an open editor, and no editor is open here
		private async void ResetHotkeyList(ViewHotkeyList list, List<string> defaults)
		{
			// Kept as the configuration writes a key (Ctrl+F22), as a box save writes it, not as the defaults table spells it
			List<string> keys = new List<string>();
			foreach (string keyText in defaults ?? new List<string>())
			{
				Keys key = this._configuration.StringToKey(keyText);
				if (this.RefuseFirstKey(list, -1, key))
				{
					this.PushFirstHotkeysToView();
					return;
				}

				keys.Add(this._configuration.KeyToString(key));
			}

			if (!this.SetHotkeyListOf(list, -1, keys))
			{
				return;
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushFirstHotkeysToView();
		}

		// A "Keys…" button: the editor shows the list's keys (a cycle list of a group that is gone has no editor). The profile and
		// the load are noted: a change made after either has moved on is refused (HotkeyListIsStale)
		private void OpenHotkeyList(ViewHotkeyList list, int groupIndex)
		{
			if (MainFormPresenter.IsCycleList(list) && (this.CycleGroupAt(groupIndex) == null))
			{
				return;
			}

			this._hotkeyListProfile = this._configurationStorage.ActiveProfileName;
			this._hotkeyListLoad = this._configurationLoads;
			this._hotkeyListStaleTold = false;
			this._openHotkeyList = (list, groupIndex);
			try
			{
				this.View.ShowHotkeyListEditor(list, groupIndex, this.HotkeyListOf(list, groupIndex) ?? new List<string>(), this.HeldKeysOf(list, groupIndex));
			}
			finally
			{
				this._openHotkeyList = null;
			}
		}

		// The keys of a list another program holds (the tray notice names them; the Keys… window draws their rows, D13)
		private List<string> HeldKeysOf(ViewHotkeyList list, int groupIndex)
		{
			KeysConverter converter = new KeysConverter();
			return (this.HotkeyListOf(list, groupIndex) ?? new List<string>())
				.Where(key => this._clashedKeys.Contains(converter.ConvertToInvariantString(this._configuration.StringToKey(key)))).ToList();
		}

		// The open Keys… window learns of the keys another program took or let go
		private void PushHotkeyListHeld()
		{
			if (this._openHotkeyList is (ViewHotkeyList list, int groupIndex))
			{
				this.View.SetHotkeyListHeld(this.HeldKeysOf(list, groupIndex));
			}
		}

		// The editor's list after a change: it replaces the configuration's list, saved at once, and the hotkeys are registered
		// anew (RefreshAllHotkeys), as after every cycle group edit; the boxes then show the new first keys
		private async void SaveHotkeyList(ViewHotkeyList list, int groupIndex, List<string> keys)
		{
			if (this.HotkeyListIsStale())
			{
				this.CloseStaleHotkeyList();
				return;
			}

			if (!this.SetHotkeyListOf(list, groupIndex, keys ?? new List<string>()))
			{
				return;
			}

			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushFirstHotkeysToView();
			this.PushSelectedCycleGroupDetail();
		}

		// The window's check of a key typed or added in its list: null if the key may join it, else what holds it, as the window draws it
		// (the list's own keys left out). A window that has gone stale closes (see CloseStaleHotkeyList) and refuses nothing
		private HotkeyRefusal HotkeyListRefusal(ViewHotkeyList list, int groupIndex, string keyText)
		{
			if (this.HotkeyListIsStale())
			{
				this.CloseStaleHotkeyList();
				return null;
			}

			return this.DrawnRefusalOfKey(this._configuration.StringToKey(keyText), this.HotkeyListOf(list, groupIndex));
		}

		// A first-key box's new key (MainFormPresenter.CycleGroups.cs), refused as an editor refuses it: the message names what holds
		// the key. The box keeps its old key, which the caller pushes back; nothing is saved
		private bool RefuseFirstKey(ViewHotkeyList list, int groupIndex, Keys key)
		{
			string holder = this.HotkeyRefusalOf(list, groupIndex, key);
			if (holder == null)
			{
				return false;
			}

			this.View.ShowMessage(holder);
			return true;
		}

		// A key box of the General page refused (G32): the reason shows as the line under the box, drawn as 01 draws it (DrawnRefusalOfKey);
		// the caller pushes the old key back and nothing is saved
		private bool RefuseGeneralKey(ViewHotkeyList list, Keys key)
		{
			HotkeyRefusal refusal = this.DrawnRefusalOfKey(key, this.HotkeyListOf(list, -1));
			if (refusal == null)
			{
				return false;
			}

			this.View.ShowGeneralHotkeyRefusal(list, refusal);
			return true;
		}

		// The General page's boxes whose first key another program holds (G30)
		private void PushGeneralHotkeysHeld()
		{
			KeysConverter converter = new KeysConverter();
			List<ViewHotkeyList> held = new List<ViewHotkeyList>();
			foreach (ViewHotkeyList list in new[] { ViewHotkeyList.MinimizeAll, ViewHotkeyList.RefreshAll, ViewHotkeyList.HideAllPreviews, ViewHotkeyList.ToggleHotkeys })
			{
				string first = this.HotkeyListOf(list, -1)?.FirstOrDefault();
				if (first != null && this._clashedKeys.Contains(converter.ConvertToInvariantString(this._configuration.StringToKey(first))))
				{
					held.Add(list);
				}
			}

			this.View.SetGeneralHotkeysHeld(held);
		}

		// Why a key can't be in a list, or be a first key of its box: null if it may, else what holds it. A profile's switch key is
		// refused as the boxes refuse it; a key another list or a client holds is refused by name. The list's own keys don't count
		// (HotkeyListEdit refuses a key twice in one list; a box's ReplaceFirst drops a repeat in its own list)
		private string HotkeyRefusalOf(ViewHotkeyList list, int groupIndex, Keys key)
		{
			return this.RefusalOfKey(null, this.HotkeyListOf(list, groupIndex), key);
		}

		// A client's key typed on the Characters page (SaveClientHotkey), refused as a list's key is: a profile's switch key, a key
		// a hotkey list holds, or another client's key, with the holder named. The client's own key is no conflict
		private bool RefuseClientHotkey(string title, Keys key)
		{
			string holder = this.RefusalOfKey(title, null, key);
			if (holder == null)
			{
				return false;
			}

			this.View.ShowMessage(holder);
			return true;
		}

		// The check behind both: the profile holders first, then the keys of the lists (own, the list being edited, is left out),
		// and the clients' keys (ownClient, the client being edited, is left out). Null if the key may be taken, else what holds it, as a message
		private string RefusalOfKey(string ownClient, List<string> ownList, Keys key)
		{
			if (key == Keys.None)
			{
				return null;
			}

			string profile = this.ProfileHotkeyHolder(key);
			if (profile != null)
			{
				return profile;
			}

			foreach ((Keys slotKey, string use, List<string> owner, string clientTitle) in MainFormPresenter.HotkeySlotsOf(this._configuration))
			{
				bool isOwnClient = (ownClient != null) && string.Equals(clientTitle, ownClient, StringComparison.OrdinalIgnoreCase);
				bool isOwnList = (ownList != null) && ReferenceEquals(owner, ownList);
				if ((slotKey == key) && !isOwnList && !isOwnClient)
				{
					return MainFormPresenter.ProfileHotkeyText("InUseAs", "{0} is already used for {1}.", this._configuration.KeyToString(key), use);
				}
			}

			return null;
		}

		// Whether the editor's list is no longer the one the window shows: the profile was switched, or the configuration was loaded
		// again (a reload of the file, a reset)
		private bool HotkeyListIsStale()
		{
			return (this._hotkeyListLoad != this._configurationLoads)
				|| !string.Equals(this._hotkeyListProfile, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase);
		}

		// A change in a stale editor: the message says so, the editor closes, and nothing is written. The configuration then holds
		// another profile's list, or the reloaded one, which the editor's copy would overwrite. Said once per opening: the editor
		// asks again for every key typed before it has closed
		private void CloseStaleHotkeyList()
		{
			if (this._hotkeyListStaleTold)
			{
				return;
			}

			this._hotkeyListStaleTold = true;
			this.View.ShowMessage(MainFormPresenter.ProfileHotkeyText("ListChanged", MainFormPresenter.StaleListEnglish));
			this.View.CloseHotkeyListEditor();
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
