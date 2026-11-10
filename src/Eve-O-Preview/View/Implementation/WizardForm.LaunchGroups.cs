using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the Cycle groups screen offers the EVE launcher's launch groups (two or more characters, read from its logs) under the groups'
	// buttons, each with a tick box and its characters. "Add ticked groups" makes each ticked one a cycle group with its characters in the
	// launcher's order (LaunchGroupsTaken; the presenter writes it), and the list is asked for again: a group that is a cycle group now is
	// offered no more. The section is hidden while there is nothing to offer
	public sealed partial class WizardForm
	{
		private Label _launchGroupsLabel;

		public CheckedListBox LaunchGroupsList { get; private set; }
		public Button LaunchGroupsAddButton { get; private set; }

		// The launch groups to offer now; empty: none (or no presenter)
		public Func<IReadOnlyList<LaunchGroupOffer>> LaunchGroupsRequested { get; set; }
		// The groups ticked when "Add ticked groups" was pressed
		public Action<IReadOnlyList<LaunchGroupOffer>> LaunchGroupsTaken { get; set; }

		private void BuildLaunchGroupsSection(TableLayoutPanel screen)
		{
			this._launchGroupsLabel = this.NewWrappingLabel("LaunchGroupsLabel");
			this._launchGroupsLabel.Margin = new Padding(0, 8, 0, 4);
			this.LaunchGroupsList = new CheckedListBox
			{
				Name = "LaunchGroupsList",
				CheckOnClick = true,
				IntegralHeight = false,
				HorizontalScrollbar = true,
				Anchor = AnchorStyles.Left | AnchorStyles.Right,
				Height = this.LogicalToDeviceUnits(64),
				Margin = new Padding(0, 0, 0, 4)
			};
			this.LaunchGroupsList.ItemCheck += (sender, e) => this.UpdateLaunchGroupsButton(e);
			this.LaunchGroupsAddButton = this.NewGroupsButton("LaunchGroupsAddButton");
			this.LaunchGroupsAddButton.Click += (sender, e) => this.TakeLaunchGroups();

			WizardForm.AddRow(screen, this._launchGroupsLabel);
			WizardForm.AddRow(screen, this.LaunchGroupsList);
			WizardForm.AddRow(screen, this.LaunchGroupsAddButton);
			this.SetLaunchGroupsShown(false);
		}

		// The offer as the presenter has it now, keeping the ticks of the groups still offered
		private void ShowLaunchGroups()
		{
			IReadOnlyList<LaunchGroupOffer> offers = this.LaunchGroupsRequested?.Invoke() ?? Array.Empty<LaunchGroupOffer>();
			HashSet<string> ticked = new HashSet<string>(this.TickedLaunchGroups().Select(offer => offer.Name), StringComparer.Ordinal);
			this.LaunchGroupsList.BeginUpdate();
			this.LaunchGroupsList.Items.Clear();
			foreach (LaunchGroupOffer offer in offers)
			{
				this.LaunchGroupsList.Items.Add(offer, ticked.Contains(offer.Name));
			}

			this.LaunchGroupsList.EndUpdate();
			this.SetLaunchGroupsShown(offers.Count > 0);
			this.UpdateLaunchGroupsButton();
		}

		private void SetLaunchGroupsShown(bool shown)
		{
			this._launchGroupsLabel.Visible = shown;
			this.LaunchGroupsList.Visible = shown;
			this.LaunchGroupsAddButton.Visible = shown;
		}

		private List<LaunchGroupOffer> TickedLaunchGroups()
		{
			return this.LaunchGroupsList.CheckedItems.OfType<LaunchGroupOffer>().ToList();
		}

		private void UpdateLaunchGroupsButton()
		{
			this.LaunchGroupsAddButton.Enabled = this.LaunchGroupsList.CheckedItems.Count > 0;
		}

		// ItemCheck comes before the tick changes: the button counts the tick as it will be
		private void UpdateLaunchGroupsButton(ItemCheckEventArgs change)
		{
			int ticked = this.LaunchGroupsList.CheckedItems.Count
				+ ((change.NewValue == CheckState.Checked) ? 1 : 0) - ((change.CurrentValue == CheckState.Checked) ? 1 : 0);
			this.LaunchGroupsAddButton.Enabled = ticked > 0;
		}

		private void TakeLaunchGroups()
		{
			List<LaunchGroupOffer> ticked = this.TickedLaunchGroups();
			if (ticked.Count == 0)
			{
				return;
			}

			this.LaunchGroupsTaken?.Invoke(ticked);
			for (int index = 0; index < this.LaunchGroupsList.Items.Count; index++)
			{
				this.LaunchGroupsList.SetItemChecked(index, false);
			}

			// The new groups are the last of the list
			this.ShowGroups(this.GroupsRequested?.Invoke(), row => false);
			this.ShowLaunchGroups();
		}

		private void RefreshLaunchGroupsTexts()
		{
			this._launchGroupsLabel.Text = WizardForm.WizardText("LaunchGroupsIntro",
				"Launch groups from the EVE launcher's logs, with their characters (an id where EVE-O knows no name). Tick a group and press \"Add ticked groups\" to make it a cycle group with the same characters, in the launcher's order.");
			this.LaunchGroupsAddButton.Text = WizardForm.WizardText("LaunchGroupsAdd", "Add ticked groups");
		}
	}
}
