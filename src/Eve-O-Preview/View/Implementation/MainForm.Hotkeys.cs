using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// Global hotkey and cycle-group view wiring and state.
	// Global hotkeys live on General (MainForm.ProfileGeneral.Hotkeys.cs);
	// Cycle groups are managed from the Characters page (CycleGroupsDialog.cs).
	public partial class MainForm
	{
		private HotkeyInputControl _minimizeAllControl;
		private HotkeyInputControl _refreshAllControl;
		private HotkeyInputControl _hideAllPreviewsControl;
		private HotkeyInputControl _toggleHotkeysControl;
		private CheckBox _contextualDisableCheckBox;
		private CheckBox _caretDisableCheckBox;
		private bool _suppressCycleEvents;

		public GroupBox GlobalHotkeysGroupBox { get; private set; }

		internal const string CycleKeepPlaceToolTipText = "When this group's key is pressed while a client outside the group is in front, it goes on after the group's client that was last in front (the next one, or the one before for the back key) instead of starting again at the first one. If that client is gone, it starts at the first one. Default: Off";
		private const string ToggleHotkeysToolTipText = "Turns all other hotkeys off and on again (they are on at launch)";
		private const string ContextualDisableToolTipText = "In other applications the keys of EVE-O Preview's hotkeys work as normal keys";
		private const string CaretDisableToolTipText = "While a text box with a blinking cursor has the focus in another application or in these settings, its keys are typed. EVE draws its own text cursor, so EVE's chat and other in-game text boxes can't be detected";

		public void SetCycleGroups(IReadOnlyList<string> groupNames, int selectedIndex)
		{
			this._selectedCycleGroupIndex = selectedIndex;
			this._cycleGroupNames = groupNames ?? Array.Empty<string>();
			this.UpdateCycleGroupsDialog(groupNames, selectedIndex);
		}

		public void SetCycleGroupDetail(Keys forward, Keys backward, IReadOnlyList<string> memberClients, bool keepPlace)
		{
			this.UpdateCycleGroupDetailDialog(forward, backward, keepPlace);
		}

		public void SetMinimizeAllHotkey(Keys hotkey)
		{
			this._minimizeAllControl?.SetHotkeySilently(hotkey);
		}

		public void SetRefreshAllHotkey(Keys hotkey)
		{
			this._refreshAllControl?.SetHotkeySilently(hotkey);
		}

		public void SetToggleHideAllPreviewsHotkey(Keys hotkey)
		{
			this._hideAllPreviewsControl?.SetHotkeySilently(hotkey);
		}

		public void SetToggleHotkeysHotkey(Keys hotkey)
		{
			this._toggleHotkeysControl?.SetHotkeySilently(hotkey);
		}

		public void SetHotkeysOffSettings(bool caretDisable, bool contextualDisable)
		{
			if (this._caretDisableCheckBox == null)
			{
				return;
			}

			this._suppressCycleEvents = true;
			this._caretDisableCheckBox.Checked = caretDisable;
			this._contextualDisableCheckBox.Checked = contextualDisable;
			this._suppressCycleEvents = false;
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
