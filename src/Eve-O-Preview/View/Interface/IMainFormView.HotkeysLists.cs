using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// The lists of the Hotkeys page that have a "Keys…" editor (settings GUI step 10): the four global lists and each cycle
	// group's forward and back lists (the group is given by its index, -1 for the global lists)
	public enum ViewHotkeyList
	{
		MinimizeAll,
		RefreshAll,
		HideAllPreviews,
		ToggleHotkeys,
		CycleForward,
		CycleBackward
	}

	public partial interface IMainFormView
	{
		// A "Keys…" button was pressed: the list, and the group index for a cycle list
		Action<ViewHotkeyList, int> HotkeyListEditRequested { get; set; }
		// The editor changed its list (an Add, Replace or Remove), with the list's keys in order
		Action<ViewHotkeyList, int, List<string>> HotkeyListChanged { get; set; }
		// Why a key can't join the list, or null: asked when a key is typed or added in the window; what holds it, as the window draws it
		Func<ViewHotkeyList, int, string, HotkeyRefusal> HotkeyListRefusalRequested { get; set; }
		// Shows the list's Keys… window until the player closes it; the keys are the list's, in order, and held those of them another
		// program holds (drawn as refused)
		void ShowHotkeyListEditor(ViewHotkeyList list, int groupIndex, IReadOnlyList<string> keys, IReadOnlyCollection<string> held);
		// The keys of the open window another program holds changed (a key it let go, or took)
		void SetHotkeyListHeld(IReadOnlyCollection<string> held);
		// Closes the list's editor when it is open (a change was refused: the profile changed while it was open); nothing is saved
		void CloseHotkeyListEditor();
	}
}
