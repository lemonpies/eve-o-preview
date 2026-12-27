using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// Global hotkey and cycle-group view wiring and state.
	// Global hotkeys live on General (MainForm.GeneralCanvas.cs);
	// Cycle groups are managed on page 04 (MainForm.CycleGroupsCanvas.cs).
	public partial class MainForm
	{
		public void SetCycleGroups(IReadOnlyList<string> groupNames, int selectedIndex)
		{
			this._selectedCycleGroupIndex = selectedIndex;
			this._cycleGroupNames = groupNames ?? Array.Empty<string>();
			this.ShowCycleGroupsPage();
		}

		public void SetCycleGroupOrder(IReadOnlyList<CharacterRow> rows, IReadOnlyList<string> groupNames, IReadOnlyList<(Keys Forward, Keys Backward, bool KeepPlace)> headers, int selectedIndex)
		{
			HashSet<string> forgettable = MainForm.Forgettable(this._characterRows);
			this._characterRows = rows ?? Array.Empty<CharacterRow>();
			this._cycleGroupNames = groupNames ?? Array.Empty<string>();
			this._cycleGroupHeaders = headers ?? Array.Empty<(Keys, Keys, bool)>();
			this._selectedCycleGroupIndex = selectedIndex;
			this.ShowCycleGroupsPage();
			// The Characters page shows no groups, only whether a row can be forgotten, which a client's first place in a group turns on
			if (!forgettable.SetEquals(MainForm.Forgettable(this._characterRows)))
			{
				this.ShowCharactersPage();
			}
		}

		private static HashSet<string> Forgettable(IReadOnlyList<CharacterRow> rows)
		{
			return new HashSet<string>((rows ?? Array.Empty<CharacterRow>()).Where(r => r.Details.CanForget).Select(r => r.Title), StringComparer.Ordinal);
		}

		public void SetCycleGroupDetail(Keys forward, Keys backward, IReadOnlyList<string> memberClients, bool keepPlace)
		{
			this._wizardGroups?.SelectGroup(this._selectedCycleGroupIndex);
			if (this.AnotherItemShown(Windowless.Pages.SettingsShell.CycleGroupsItem))
			{
				// The item's page takes the group selected with the rest when it is shown
				this._cycleGroupsStale = this._cycleGroupsView != null;
				return;
			}

			this._cycleGroupsView?.SelectGroup(this._selectedCycleGroupIndex);
		}

		// (title, hotkey): the Characters page's Hotkey column (the tab's per-client rows before it); see MainForm.CharactersGrid.cs
		public Action<string, Keys> ClientHotkeyChanged { get; set; }

		public Action<int> CycleGroupSelected { get; set; }
		public Action<int> CycleGroupRemoveRequested { get; set; }
		public Action<int, string> CycleGroupRenameRequested { get; set; }
		public Action<int, bool, Keys> CycleGroupHotkeyChanged { get; set; }
		public Action<int, string, bool> CycleGroupMembershipChanged { get; set; }
		public Action<int, List<string>> CycleGroupMembersAddRequested { get; set; }
		public Action<int, List<string>> CycleGroupMembershipRenumberRequested { get; set; }
		public Action<int, bool> CycleGroupKeepPlaceChanged { get; set; }
		public Action<Keys> MinimizeAllHotkeyChanged { get; set; }
		public Action<Keys> RefreshAllHotkeyChanged { get; set; }
		public Action<Keys> HideAllPreviewsHotkeyChanged { get; set; }
		public Action<Keys> ToggleHotkeysHotkeyChanged { get; set; }
		public Action<bool, bool> HotkeysOffSettingsChanged { get; set; }
		public Action<bool> SwitchKeysWithHeldModifiersChanged { get; set; }
	}
}
