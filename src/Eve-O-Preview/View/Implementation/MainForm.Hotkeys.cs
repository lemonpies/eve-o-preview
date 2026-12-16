using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// Global hotkey and cycle-group view wiring and state.
	// Global hotkeys live on General (MainForm.GeneralCanvas.cs);
	// Cycle groups are managed from the Characters page (CycleGroupsDialog.cs).
	public partial class MainForm
	{
		internal const string CycleKeepPlaceToolTipText = "When this group's key is pressed while a client outside the group is in front, it goes on after the group's client that was last in front (the next one, or the one before for the back key) instead of starting again at the first one. If that client is gone, it starts at the first one. Default: Off";

		public void SetCycleGroups(IReadOnlyList<string> groupNames, int selectedIndex)
		{
			this._selectedCycleGroupIndex = selectedIndex;
			this._cycleGroupNames = groupNames ?? Array.Empty<string>();
			this.UpdateCycleGroupsDialog(groupNames, selectedIndex);
			this.ShowCycleGroupsPage();
		}

		public void SetCycleGroupDetail(Keys forward, Keys backward, IReadOnlyList<string> memberClients, bool keepPlace)
		{
			this.UpdateCycleGroupDetailDialog(forward, backward, keepPlace);
			this._cycleGroupsView?.SelectGroup(this._selectedCycleGroupIndex);
		}

		// (title, hotkey): the Characters page's Hotkey column (the tab's per-client rows before it); see MainForm.CharactersGrid.cs
		public Action<string, Keys> ClientHotkeyChanged { get; set; }

		public Action<int> CycleGroupSelected { get; set; }
		public Action<string> CycleGroupAddRequested { get; set; }
		public Action<int> CycleGroupRemoveRequested { get; set; }
		public Action<int, string> CycleGroupRenameRequested { get; set; }
		public Action<int, bool, Keys> CycleGroupHotkeyChanged { get; set; }
		public Action<int, string, bool> CycleGroupMembershipChanged { get; set; }
		public Action<int, List<string>> CycleGroupMembershipRenumberRequested { get; set; }
		public Action<int, bool> CycleGroupKeepPlaceChanged { get; set; }
		public Action<Keys> MinimizeAllHotkeyChanged { get; set; }
		public Action<Keys> RefreshAllHotkeyChanged { get; set; }
		public Action<Keys> HideAllPreviewsHotkeyChanged { get; set; }
		public Action<Keys> ToggleHotkeysHotkeyChanged { get; set; }
		public Action<bool, bool> HotkeysOffSettingsChanged { get; set; }
		public Action PushSelectedCycleGroupDetailRequested { get; set; }
	}
}
