using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Characters page screen (groups screen): the screen is the settings window's own Characters page, its three columns (the groups with
	// New group, the tabs and the grid, the settings of the group or character picked) lent to the screen while it is shown and given back
	// when it is left or the wizard closes (MainForm.CharactersLend.cs), so what a player does here is what the page does in the settings
	// window, by the same code. (the GUI walk, item 6): it is the screen after the first page, always: the page's top row brings characters
	// and settings in (Import configuration…, which only the wizard's page shows, Import characters, Import cycle groups, Import launch
	// groups, Add character…). The wizard keeps its intro line, the line that says what the last configuration import did, and above the page
	// the tickable list of the groups found in the launcher's logs or in the profile brought in (WizardForm.LaunchGroups.cs). No group is
	// made for the player: a tick or New group makes one
	public sealed partial class WizardForm
	{
		private Label _groupsIntroLabel;
		// the line above the intro that points at the page's top row
		private Label _charactersImportsLabel;
		// Whether the page is in the host now (GroupsPageShown answered with one)
		private bool _groupsPageLent;

		// Where the lent page goes: the screen's last row, which takes the height the rows above it leave
		public Panel GroupsPageHost { get; private set; }

		// The screen is shown: the window puts its Characters page into the host and says whether it did (false: no page, a wizard without a
		// window). GroupsPageLeft: the screen is left or the wizard closes, the page goes back
		public Func<Panel, bool> GroupsPageShown { get; set; }
		public Action GroupsPageLeft { get; set; }
		// What the lent page lacks in the host as it is laid out now, in its language, in width and height (empty: nothing); the window grows
		// by it for this screen only (WizardForm.Layout.cs)
		public Func<Size> GroupsPageMissingSizeRequested { get; set; }

		private void BuildCycleGroupsScreen()
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.CharactersPage, "CharactersPageScreen");
			this._charactersImportsLabel = this.NewWrappingLabel("CharactersImportsLabel");
			this._groupsIntroLabel = this.NewWrappingLabel("GroupsIntroLabel");
			this.GroupsPageHost = new Panel { Name = "GroupsPageHost", Dock = DockStyle.Fill, Margin = new Padding(0) };

			WizardForm.AddRow(screen, this._charactersImportsLabel);
			WizardForm.AddRow(screen, this._groupsIntroLabel);
			WizardForm.AddRow(screen, this.NewBringInStatusLabel());
			this.BuildFoundGroupsSection(screen);
			WizardForm.AddRow(screen, this.GroupsPageHost, true);
		}

		// The screen is shown: the found groups as the presenter has them now, and the page
		private void PrimeCycleGroups()
		{
			this.ShowFoundGroups();
			if (!this._groupsPageLent)
			{
				this._groupsPageLent = this.GroupsPageShown?.Invoke(this.GroupsPageHost) ?? false;
			}
		}

		// The page goes back to the settings window (the screen is left, or the wizard closes); nothing when it is not here
		private void ReturnGroupsPage()
		{
			if (!this._groupsPageLent)
			{
				return;
			}

			this._groupsPageLent = false;
			this.GroupsPageLeft?.Invoke();
		}

		private void RefreshCycleGroupsTexts()
		{
			this._charactersImportsLabel.Text = WizardForm.WizardText("CharactersPageImports",
				"Bring your characters in with the buttons at the top: import a configuration, characters, cycle groups or launch groups, or add a character by name.");
			this._groupsIntroLabel.Text = WizardForm.WizardText("GroupsPageIntro",
				"Each cycle group has its own keys, which take you through its characters in order. Press New group and drag characters onto it from Per character; a group's keys are in its settings on the right. This is the Characters page of the settings window, where you find it again later.");
			this.RefreshFoundGroupsTexts();
		}
	}
}
