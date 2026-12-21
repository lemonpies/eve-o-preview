using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The route into page 04 (no window since B62 made the Cycle groups window the page; the route keeps the window's name), the selected
	// group
	public partial class MainForm
	{
		private int _selectedCycleGroupIndex = -1;

		// Page 04 shown (B62): a new group from the Characters page or a settings-search hit shows the Cycle groups item with the group
		// selected (MainForm.CycleGroupsCanvas.cs); a search hit's control is focused on the page (review F10: the key boxes, the priority
		// check box; CycleGroupsPage.SearchTarget)
		public void ShowCycleGroupsWindow(int selectedIndex = -1)
		{
			this.ShowCycleGroupsWindow(selectedIndex, null);
		}

		public void ShowCycleGroupsWindow(int selectedIndex, string focusControl)
		{
			this.ShowCycleGroupsItem(selectedIndex >= 0 ? selectedIndex : this._selectedCycleGroupIndex);
			if (focusControl != null && this._cycleGroupsView?.SearchTarget(focusControl) is Windowless.Element target)
			{
				// the hit's mark shows, as a focus the keyboard moved (MainForm.Search.cs)
				this._cycleGroupsCanvas.KeyboardUsed();
				this._cycleGroupsCanvas.FocusElement(target);
			}
		}
	}
}
