using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Cycle groups…" window of the Characters page (CycleGroupsDialog), seen from the main window:
	// creates and manages the dialog, routes group updates, handles column header context menus,
	// and provides the first-open prompt for cycle groups and the question of a new group's keys.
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

		internal void UpdateCycleGroupDetailDialog(Keys forward, Keys backward, bool keepPlace)
		{
			this._cycleGroupsDialog?.SetGroupDetail(forward, backward, keepPlace);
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

		// the Cycle groups window's "Add from launcher…"
		public Action LaunchGroupsAddRequested { get; set; }

		// which of the launcher's launch groups become cycle groups. A tick box per group with its characters; OK gives the ticked ones,
		// Cancel null. Modal over the Cycle groups window when it is open; a test runs it through ModalDialogSeam and never shows it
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

		internal ContextMenuStrip BuildCycleGroupHeaderMenu(int groupIndex)
		{
			ContextMenuStrip menu = new ContextMenuStrip { Name = "CycleGroupHeaderContextMenu" };
			// The group index belongs to the profile loaded now: a profile hotkey does not close the menu, and after a load the index
			// names another profile's group, so Rename and Remove do nothing then
			int menuLoads = this._charactersProfileLoads;

			ToolStripMenuItem configItem = new ToolStripMenuItem
			{
				Name = "ConfigureHotkeysMenuItem",
				Text = this.CharactersText("CycleGroupMenuConfigureHotkeys", "Configure hotkeys…")
			};
			configItem.Click += (s, e) => this.ShowCycleGroupsWindow(groupIndex);

			ToolStripMenuItem renameItem = new ToolStripMenuItem
			{
				Name = "RenameGroupMenuItem",
				Text = this.CharactersText("CycleGroupMenuRename", "Rename group…")
			};
			renameItem.Click += (s, e) =>
			{
				if (menuLoads != this._charactersProfileLoads)
				{
					return;
				}

				int loads = menuLoads;
				string currentName = (groupIndex >= 0 && groupIndex < this._cycleGroupNames.Count) ? this._cycleGroupNames[groupIndex] : string.Empty;
				string name = this.ShowTextInputDialog(
					this.TabText("CharactersTabPage", "RenameCycleGroupPrompt", "New name:"),
					this.TabText("CharactersTabPage", "RenameCycleGroupTitle", "Rename Cycle Group"),
					currentName);
				if (!string.IsNullOrWhiteSpace(name) && (loads == this._charactersProfileLoads))
				{
					this.CycleGroupRenameRequested?.Invoke(groupIndex, name);
				}
			};

			ToolStripMenuItem removeItem = new ToolStripMenuItem
			{
				Name = "RemoveGroupMenuItem",
				Text = this.CharactersText("CycleGroupMenuRemove", "Remove group")
			};
			removeItem.Click += (s, e) =>
			{
				if (menuLoads != this._charactersProfileLoads)
				{
					return;
				}

				// A profile loaded while the box is up has other groups at that index: the answer is dropped, as Rename's
				int loads = menuLoads;
				string currentName = (groupIndex >= 0 && groupIndex < this._cycleGroupNames.Count) ? this._cycleGroupNames[groupIndex] : string.Empty;
				string prompt = LocalizationExtensions.Format(
					this.TabText("CharactersTabPage", "RemoveCycleGroupPrompt", "Remove cycle group \"{0}\"?"),
					"Remove cycle group \"{0}\"?",
					currentName);
				string title = this.TabText("CharactersTabPage", "RemoveCycleGroupTitle", "Remove Cycle Group");
				if (this.ShowConfirmDialog(prompt, title) && (loads == this._charactersProfileLoads))
				{
					this.CycleGroupRemoveRequested?.Invoke(groupIndex);
				}
			};

			ToolStripMenuItem addItem = new ToolStripMenuItem
			{
				Name = "AddNewGroupMenuItem",
				Text = this.CharactersText("CycleGroupMenuAddNew", "Add new group…")
			};
			addItem.Click += (s, e) =>
			{
				int loads = this._charactersProfileLoads;
				string name = this.ShowTextInputDialog(
					this.TabText("CharactersTabPage", "AddCycleGroupPrompt", "Cycle group name:"),
					this.TabText("CharactersTabPage", "AddCycleGroupTitle", "Add Cycle Group"),
					"");
				if (!string.IsNullOrWhiteSpace(name) && (loads == this._charactersProfileLoads))
				{
					this.CycleGroupAddRequested?.Invoke(name);
				}
			};

			menu.Items.Add(configItem);
			menu.Items.Add(renameItem);
			menu.Items.Add(removeItem);
			menu.Items.Add(new ToolStripSeparator());
			menu.Items.Add(addItem);

			return menu;
		}

		// CA2000 cannot follow the Closed and Click handlers ShowHeaderMenu adds, which dispose each header menu built here
		[SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Task 566: ShowHeaderMenu disposes the menu once it has been used (its Closed event, or after the clicked item's Click)")]
		internal void CharactersGrid_ColumnHeaderMouseClick(object sender, DataGridViewCellMouseEventArgs e)
		{
			if (e.Button != MouseButtons.Right || e.ColumnIndex < 0 || this._charactersGrid == null)
			{
				return;
			}

			DataGridViewColumn column = this._charactersGrid.Columns[e.ColumnIndex];
			if (column.Tag is int groupIndex && groupIndex >= 0 && groupIndex < this._cycleGroupNames.Count)
			{
				this.ShowHeaderMenu(this.BuildCycleGroupHeaderMenu(groupIndex));
			}
			else if (column.Name == MainForm.CharacterCycleGroupsColumn || (column.Tag is int tag && tag < 0))
			{
				ContextMenuStrip menu = new ContextMenuStrip { Name = "CycleGroupsSummaryHeaderContextMenu" };
				ToolStripMenuItem openItem = new ToolStripMenuItem
				{
					Name = "ConfigureGroupsMenuItem",
					Text = this.CharactersText("CycleGroupsWindowButton", "Cycle groups…")
				};
				openItem.Click += (s, ev) => this.ShowCycleGroupsWindow();

				ToolStripMenuItem addItem = new ToolStripMenuItem
				{
					Name = "AddNewGroupMenuItem",
					Text = this.CharactersText("CycleGroupMenuAddNew", "Add new group…")
				};
				addItem.Click += (s, ev) =>
				{
					int loads = this._charactersProfileLoads;
					string name = this.ShowTextInputDialog(
						this.TabText("CharactersTabPage", "AddCycleGroupPrompt", "Cycle group name:"),
						this.TabText("CharactersTabPage", "AddCycleGroupTitle", "Add Cycle Group"),
						"");
					if (!string.IsNullOrWhiteSpace(name) && (loads == this._charactersProfileLoads))
					{
						this.CycleGroupAddRequested?.Invoke(name);
					}
				};

				menu.Items.Add(openItem);
				menu.Items.Add(addItem);
				this.ShowHeaderMenu(menu);
			}
		}

		// test seam in the place of Show, with the menu, the grid and the point it was to open at, so a test
		// never shows a menu. null: the menu is shown
		internal Action<ContextMenuStrip, Control, Point> HeaderMenuShowSeam = null;

		// A header menu is built for one right click and shown here. It is disposed once it has been used: when it closed without a
		// click (Escape, a click elsewhere), or when the clicked item's handlers have run. It is never disposed while a handler of
		// its item may still run: the menu closes before the item's Click is raised, and a handler may open a dialog and run a
		// message loop of its own
		private void ShowHeaderMenu(ContextMenuStrip menu)
		{
			menu.Closed += (s, e) =>
			{
				if (e.CloseReason != ToolStripDropDownCloseReason.ItemClicked)
				{
					this.DisposeMenuLater(menu);
				}
			};
			foreach (ToolStripItem item in menu.Items)
			{
				if (item is ToolStripMenuItem)
				{
					// Subscribed after the handler the item was built with, so it runs after it
					item.Click += (s, e) => this.DisposeMenuLater(menu);
				}
			}

			Point pt = this._charactersGrid.PointToClient(Cursor.Position);
			if (this.HeaderMenuShowSeam != null)
			{
				this.HeaderMenuShowSeam(menu, this._charactersGrid, pt);
			}
			else
			{
				menu.Show(this._charactersGrid, pt);
			}
		}

		// Disposed in a message of its own, so the click that closed the menu has finished with it. Without a window handle there is
		// no message loop to wait for
		private void DisposeMenuLater(ContextMenuStrip menu)
		{
			if (this.IsHandleCreated && !this.IsDisposed)
			{
				this.BeginInvoke((Action)menu.Dispose);
			}
			else
			{
				menu.Dispose();
			}
		}
	}
}
