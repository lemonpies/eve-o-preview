using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The route into page 04 (no window since B62 made the Cycle groups window the page; the route keeps the window's name), the selected
	// group, the first-open prompt for cycle groups and the question of a new group's keys (the Characters page and the wizard ask them)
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
				this._cycleGroupsCanvas.FocusElement(target);
			}
		}

		// The selected group's detail, pushed by the presenter: the Characters page's settings column shows it while it shows that group
		internal void UpdateCycleGroupDetailDialog(Keys forward, Keys backward, bool keepPlace)
		{
			this.ShowGroupDetailInSettingsPanel(forward, backward, keepPlace);
		}

		public string PromptCycleGroupSetup()
		{
			string prompt = this.CharactersText("CycleGroupSetupPrompt", "Set up a cycle group?");
			string title = this.CharactersText("CycleGroupsPromptTitle", "Cycle Groups");
			if (!this.ShowConfirmDialog(prompt, title))
			{
				return null;
			}

			string namePrompt = this.TabText("CharactersTabPage", "AddCycleGroupPrompt", "Cycle group name:");
			string nameTitle = this.TabText("CharactersTabPage", "AddCycleGroupTitle", "Add Cycle Group");
			string defaultName = this.CharactersText("CycleGroupDefaultName", "Group 1");
			string input = this.ShowTextInputDialog(namePrompt, nameTitle, defaultName);
			if (string.IsNullOrWhiteSpace(input))
			{
				return null;
			}

			return input.Trim();
		}

		// the keys of a new cycle group, asked right after its name (CycleGroupKeysDialog), modal. A test runs the window through
		// ModalDialogSeam and never shows it. A window that is not shown at all (the settings window is closing) answers Skip
		public CycleGroupKeysChoice PromptCycleGroupKeys(string groupName, Func<bool, Keys, Keys, bool> refuse)
		{
			using (CycleGroupKeysDialog dialog = new CycleGroupKeysDialog(this, groupName, refuse))
			{
				this.ThemeSettingsPopup(dialog);
				return dialog.ChoiceFor(this.ShowModalDialog(dialog));
			}
		}

		// the Characters page's first column's Import launch groups: by design the Import cycle groups window on its launcher tab
		// (MainForm.CycleGroupsImport.cs)
		public Action LaunchGroupsAddRequested { get; set; }
	}
}
