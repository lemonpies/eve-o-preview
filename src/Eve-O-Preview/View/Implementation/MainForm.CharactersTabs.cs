using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Characters" page, the middle column's tabs: "Cycle groups" shows the members of the group the first column has picked, "Available characters" every
	// character EVE-O knows, once each in the character order (CharacterOrder, which a drag of a row changes, MainForm.CharactersDrag.cs), with a tick box that leaves
	// out the picked group's members. The two tabs choose which rows the one grid shows (the Groups layout of MainForm.CharactersGroupView.cs narrowed to one group,
	// or the list), not which columns: the grid under them is the same, so the tab pages hold nothing and the strip is what the player sees. The tab picked is saved
	// with the app settings (CharactersGroupsView; previously omitted), and the page opens on it at every start. A third tab, Other programs
	// (MainForm.CharactersOtherPrograms.cs), shows a list of the open windows in the grid's place; it is not saved, the page opens on one of the two
	public partial class MainForm
	{
		private TabControl _charactersTabs;
		private TabPage _cycleGroupsTabPage;
		private TabPage _availableCharactersTabPage;
		private CheckBox _excludeSelectedGroupCheckBox;
		// The tab in this run (true: Cycle groups); null until the player chose one, then the tab follows the groups the profile has. The presenter
		// pushes the saved choice here (CharactersGroupsView)
		private bool? _charactersGroupsChoice;

		public TabControl CharactersTabs
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersTabs;
			}
		}

		public TabPage CycleGroupsTabPage
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._cycleGroupsTabPage;
			}
		}

		public TabPage AvailableCharactersTabPage
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._availableCharactersTabPage;
			}
		}

		public CheckBox ExcludeSelectedGroupCheckBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._excludeSelectedGroupCheckBox;
			}
		}

		// The player's choice of tab (true: Cycle groups), null while they made none. The presenter pushes the saved choice before the rows, and
		// the page's own pick goes back to it through CharactersGroupsViewChanged. While the page is lent to the setup wizard the push is not
		// taken: the wizard opens the page with no choice made (LendCharactersPage), and the choice the window had comes back on return
		public bool? CharactersGroupsView
		{
			get => this._charactersGroupsChoice;
			set
			{
				if (this._charactersLentTo == null)
				{
					this._charactersGroupsChoice = value;
				}
			}
		}

		// The player picked a tab (true: Cycle groups): the presenter saves it with the app settings
		public Action<bool> CharactersGroupsViewChanged { get; set; }

		// How the grid lists now: Groups (the Cycle groups tab) by the player's choice, else while the profile has a cycle group; Available
		// (the Available characters tab) by their choice, else while it has none
		public CharactersView CharactersViewMode => (this._charactersGroupsChoice ?? (this._cycleGroupNames.Count > 0)) ? CharactersView.Groups : CharactersView.Available;

		// The Cycle groups tab lists a group's section only when there is a group to pick
		private bool GroupsLayout => (this.CharactersViewMode == CharactersView.Groups) && (this._cycleGroupNames.Count > 0);

		// The strip of the two tabs: as high as the tabs, with no page area of its own (the grid under it is both tabs' content)
		private TabControl BuildCharactersTabs()
		{
			this._cycleGroupsTabPage = new TabPage { Name = "CycleGroupsTabPage", UseVisualStyleBackColor = false, BackColor = Ui.CurrentPalette.CardBack };
			this._availableCharactersTabPage = new TabPage { Name = "AvailableCharactersTabPage", UseVisualStyleBackColor = false, BackColor = Ui.CurrentPalette.CardBack };
			this._charactersTabs = new TabControl
			{
				Name = "CharactersTabs",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(26),
				Multiline = false,
				SizeMode = TabSizeMode.Normal,
				Padding = new Point(this.LogicalToDeviceUnits(10), this.LogicalToDeviceUnits(3)),
				Margin = new Padding(0)
			};
			this._charactersTabs.TabPages.Add(this._cycleGroupsTabPage);
			this._charactersTabs.TabPages.Add(this._availableCharactersTabPage);
			// The third tab (MainForm.CharactersOtherPrograms.cs) is no view of the grid: it takes the grid's place, and the choice of the two
			// tabs before it is the one that is kept
			this._charactersTabs.TabPages.Add(this.BuildOtherProgramsTabPage());
			// Every tab page takes the strip's page area, not only the one in front: the strip sizes the others only when its handle is made,
			// so a theme change (RecreateWindow, which makes every handle again) left them another size than before
			this._charactersTabs.Layout += (sender, e) =>
			{
				foreach (TabPage page in this._charactersTabs.TabPages)
				{
					page.Bounds = this._charactersTabs.DisplayRectangle;
				}
			};
			this._charactersTabs.MouseMove += (sender, e) => this.ShowCharactersTabToolTipAt(e.Location);
			this._charactersTabs.MouseLeave += (sender, e) => this.ShowCharactersTabToolTipAt(new Point(-1, -1));
			this._charactersTabs.SelectedIndexChanged += (sender, e) =>
			{
				if (this._suppressCharacterEvents)
				{
					return;
				}

				if (this._charactersTabs.SelectedTab == this._otherProgramsTabPage)
				{
					this.ChooseOtherProgramsTab();
					return;
				}

				this.LeaveOtherProgramsTab();
				this.ChooseCharactersView(this._charactersTabs.SelectedIndex == 0);
			};
			return this._charactersTabs;
		}

		// The Available characters tab's filter: the characters already in the picked group are left out
		private CheckBox BuildExcludeSelectedGroupCheckBox()
		{
			this._excludeSelectedGroupCheckBox = new CheckBox
			{
				Name = "ExcludeSelectedGroupCheckBox",
				Text = this.CharactersText("ExcludeSelectedGroupCheckBox", "Exclude already in selected cycle group"),
				AutoSize = true,
				Margin = new Padding(0, 4, 4, 0),
				Visible = false
			};
			this._excludeSelectedGroupCheckBox.CheckedChanged += (sender, e) => this.RefreshShownCharacterRows();
			return this._excludeSelectedGroupCheckBox;
		}

		// Whether the Available characters tab leaves this row out: its box is ticked, the tab is in front and the row is in the picked group
		private bool ExcludedFromAvailable(CharacterRow row)
		{
			int picked = this.PickedCycleGroupIndex;
			return (this._excludeSelectedGroupCheckBox != null) && this._excludeSelectedGroupCheckBox.Checked && !this.GroupsLayout
				&& (picked >= 0) && (MainForm.CyclePositionOf(row, picked) > 0);
		}

		// The player picked a tab: saved (CharactersGroupsViewChanged), and the rows are listed again. A pick made in the setup wizard, on the page
		// lent to it, is not saved: the window shows the choice it had when the wizard came back
		internal void ChooseCharactersView(bool groups)
		{
			this._charactersGroupsChoice = groups;
			if (this._charactersLentTo == null)
			{
				this.CharactersGroupsViewChanged?.Invoke(groups);
			}

			this.RefreshShownCharacterRows();
			// The Settings column offers Forget… on the Available characters tab only (FillCharacterActions)
			this.RefreshCharactersSettingsPanel();
		}

		// Brings a tab of the strip to the front for the search, as a click on it does. The strip tells of the change only once it has a
		// handle, which a page the search has just built may not have yet: then the tab's choice is made here
		private void BringCharactersTabToFront(TabPage tab)
		{
			if (this._charactersTabs.SelectedTab != tab)
			{
				this._charactersTabs.SelectedTab = tab;
				if (this._charactersTabs.IsHandleCreated)
				{
					// The strip's SelectedIndexChanged made the choice
					return;
				}
			}

			if (tab == this._otherProgramsTabPage)
			{
				if (!this._otherProgramsTabShown)
				{
					this.ChooseOtherProgramsTab();
				}

				return;
			}

			this.LeaveOtherProgramsTab();
			this.ChooseCharactersView(tab == this._cycleGroupsTabPage);
		}

		// The strip shows the tab the grid lists for; the Other programs tab stays in front while the player has it there
		private void SyncCharactersTabs()
		{
			if ((this._charactersTabs == null) || this._otherProgramsTabShown)
			{
				return;
			}

			int index = (this.CharactersViewMode == CharactersView.Groups) ? 0 : 1;
			if (this._charactersTabs.SelectedIndex != index)
			{
				bool suppress = this._suppressCharacterEvents;
				this._suppressCharacterEvents = true;
				this._charactersTabs.SelectedIndex = index;
				this._suppressCharacterEvents = suppress;
			}
		}

		private void RefreshCharactersTabsTexts()
		{
			if (this._charactersTabs == null)
			{
				return;
			}

			this._cycleGroupsTabPage.Text = this.CharactersText("CharactersTabs.CycleGroupsTabPage", "Cycle groups");
			this._availableCharactersTabPage.Text = this.CharactersText("CharactersTabs.AvailableCharactersTabPage", "Available characters");
			this._excludeSelectedGroupCheckBox.Text = this.CharactersText("ExcludeSelectedGroupCheckBox", "Exclude already in selected cycle group");
			this.RefreshOtherProgramsTexts();
		}

		// The text a tab of the strip shows as its tooltip, empty for none
		internal string CharactersTabToolTip(TabPage tab)
		{
			return this._charactersToolTip?.GetToolTip(tab) ?? string.Empty;
		}

		// The text the strip shows now (the tooltip of the tab last under the mouse)
		internal string CharactersTabsShownToolTip => this._charactersToolTip?.GetToolTip(this._charactersTabs) ?? string.Empty;

		// The tooltip of the tab under the mouse, on the strip; none off the tabs (a point outside the strip). A tab's text is its page's in
		// the page's ToolTip (InitCharactersTabsToolTips): the tab page's own ToolTipText, which the strip shows with ShowToolTips, was lost
		// when a theme change made the strip's handle again (RecreateWindow)
		internal void ShowCharactersTabToolTipAt(Point location)
		{
			if (this._charactersToolTip == null)
			{
				return;
			}

			string text = string.Empty;
			for (int i = 0; i < this._charactersTabs.TabCount; i++)
			{
				if (this._charactersTabs.GetTabRect(i).Contains(location))
				{
					text = this._charactersToolTip.GetToolTip(this._charactersTabs.TabPages[i]);
					break;
				}
			}

			if (this._charactersToolTip.GetToolTip(this._charactersTabs) != text)
			{
				this._charactersToolTip.SetToolTip(this._charactersTabs, text);
			}
		}

		private void InitCharactersTabsToolTips()
		{
			// The Available characters tab says how its order is changed (shown over its tab: ShowCharactersTabToolTipAt)
			this._charactersToolTip.SetToolTip(this._availableCharactersTabPage, this.CharactersText("CharactersTabs.AvailableCharactersTabPage.ToolTip",
				"Every character EVE-O knows, once each. Drag a row up or down to change their order (Alt+Up and Alt+Down move the selected one). Default: alphabetical order"));
			this.InitOtherProgramsToolTips();
			this._charactersToolTip.SetToolTip(this._excludeSelectedGroupCheckBox, this.CharactersText("ExcludeSelectedGroupCheckBox.ToolTip",
				"Leaves out the characters that are in the cycle group picked on the left, so the list shows who could still join it. Default: Off"));
		}
	}
}
