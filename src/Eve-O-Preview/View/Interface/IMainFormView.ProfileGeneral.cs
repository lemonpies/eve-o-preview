using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// The "General" page: what it holds that is built with the page (the drawn page 01). The settings it shows that the window keeps are
	// read in SaveApplicationSettings with the rest
	public partial interface IMainFormView
	{
		bool PriorityBoostEnabled { get; set; }
		bool PriorityBoostNextInCycle { get; set; }
		// Raise the priority class of EVE-O itself (AboveNormal while on, Normal while off)
		bool EveOPriorityHigh { get; set; }
		// Keep the clients stacked in cycle order; greyed while Minimize inactive clients is on
		bool CycleKeepStackOrder { get; set; }

		Action<bool> PriorityBoostEnabledChanged { get; set; }
		Action<bool> PriorityBoostNextInCycleChanged { get; set; }
		Action<bool> EveOPriorityHighChanged { get; set; }
		Action<bool> CycleKeepStackOrderChanged { get; set; }

		// A key box of the page refused a key another EVE-O hotkey holds (G32): the reason line under it, in the approved rows
		void ShowGeneralHotkeyRefusal(ViewHotkeyList list, HotkeyRefusal refusal);
		// The lists whose first key another program holds (G30): their boxes take the refused look and a reason line
		void SetGeneralHotkeysHeld(IReadOnlyCollection<ViewHotkeyList> held);
	}
}
