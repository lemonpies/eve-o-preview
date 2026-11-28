using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The Cycle groups window of the Characters page (CycleGroupsDialog; the search and the presenter open it, the page's "Cycle groups…"
	// button did previously and a group's menu previously), seen from the main window: creates and manages the dialog, routes group
	// updates, and provides the first-open prompt for cycle groups and the question of a new group's keys.
	public partial class MainForm
	{
		private CycleGroupsDialog _cycleGroupsDialog;
		private int _selectedCycleGroupIndex = -1;

		public int SelectedCycleGroupIndex => this._selectedCycleGroupIndex;

		// Test seam: runs the dialog in place of ShowDialog (null: shown modally). Field seam, never a property.
		internal Action<DialogBase> CycleGroupsDialogRun = null;

		internal CycleGroupsDialog CycleGroupsDialog => this._cycleGroupsDialog;

		public void ShowCycleGroupsWindow(int selectedIndex = -1)
		{
			this.ShowCycleGroupsWindow(selectedIndex, null);
		}

		public void ShowCycleGroupsWindow(int selectedIndex, string focusControl)
		{
			if (this._cycleGroupsDialog != null)
			{
				if (selectedIndex >= 0)
				{
					this._cycleGroupsDialog.SelectGroup(selectedIndex);
				}
				return;
			}

			CycleGroupsDialog window = new CycleGroupsDialog(this);
			this._cycleGroupsDialog = window;
			window.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._cycleGroupsDialog, window))
				{
					this._cycleGroupsDialog = null;
				}
			};

			int targetIndex = selectedIndex >= 0 ? selectedIndex : this._selectedCycleGroupIndex;
			window.SetGroups(this._cycleGroupNames, targetIndex);
			if (targetIndex >= 0 && targetIndex < this._cycleGroupNames.Count)
			{
				this.CycleGroupSelected?.Invoke(targetIndex);
			}

			this.RunPopup(window, this.CycleGroupsDialogRun, focusControl);
		}

		internal void UpdateCycleGroupsDialog(IReadOnlyList<string> groups, int selectedIndex)
		{
			this._cycleGroupsDialog?.SetGroups(groups, selectedIndex);
		}

		// The selected group's detail, pushed by the presenter: the window shows it, and so does the page's settings column while it shows
		// that group
		internal void UpdateCycleGroupDetailDialog(Keys forward, Keys backward, bool keepPlace)
		{
			this._cycleGroupsDialog?.SetGroupDetail(forward, backward, keepPlace);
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
		public CycleGroupKeysChoice PromptCycleGroupKeys(string groupName, string skipHint, Func<bool, Keys, Keys, bool> refuse)
		{
			using (CycleGroupKeysDialog dialog = new CycleGroupKeysDialog(this, groupName, skipHint, refuse))
			{
				this.ThemeSettingsPopup(dialog);
				return dialog.ChoiceFor(this.ShowModalDialog(dialog));
			}
		}

		// the Cycle groups window's "Add from launcher…", and the first column's Import launch groups
		public Action LaunchGroupsAddRequested { get; set; }

		// which of the launcher's launch groups become cycle groups. A tick box per group with its characters; OK gives the ticked ones,
		// Cancel null. Modal over the Cycle groups window when it is open, else over this window (Import launch groups); a test runs it
		// through ModalDialogSeam and never shows it
		public IReadOnlyList<LaunchGroupOffer> PromptLaunchGroups(IReadOnlyList<LaunchGroupOffer> offers)
		{
			using (DialogBase dialog = this.BuildLaunchGroupsDialog(offers, out CheckedListBox list))
			{
				Form over = ((this._cycleGroupsDialog != null) && !this._cycleGroupsDialog.IsDisposed) ? this._cycleGroupsDialog : null;
				if (this.ShowModalDialog(dialog, over) != DialogResult.OK)
				{
					return null;
				}

				return list.CheckedItems.OfType<LaunchGroupOffer>().ToList();
			}
		}

		internal DialogBase BuildLaunchGroupsDialog(IReadOnlyList<LaunchGroupOffer> offers, out CheckedListBox list)
		{
			DialogBase dialog = this.CreateDialog(this.CharactersText("LaunchGroupsTitle", "Add from launcher"), new Size(440, 250));
			Label label = new Label
			{
				Name = "LaunchGroupsPromptLabel",
				Text = this.CharactersText("LaunchGroupsPrompt", "Tick the launch groups of the EVE launcher that are to become cycle groups, with the same characters in the launcher's order:"),
				AutoSize = false
			};
			label.SetBounds(12, 10, 416, 60);
			list = new CheckedListBox
			{
				Name = "LaunchGroupsList",
				CheckOnClick = true,
				IntegralHeight = false,
				HorizontalScrollbar = true
			};
			list.SetBounds(12, 74, 416, 128);
			foreach (LaunchGroupOffer offer in offers ?? Array.Empty<LaunchGroupOffer>())
			{
				list.Items.Add(offer, false);
			}

			dialog.Controls.Add(label);
			dialog.Controls.Add(list);
			dialog.AddDialogButtons(212);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();
			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);
			return dialog;
		}
	}
}
