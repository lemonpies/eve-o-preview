using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the Cycle groups screen offers the EVE launcher's launch groups (read from its logs), each with a tick box and its characters. (the
	// wizard spec of 2026-11-21, items 5 and 6): the list stands at the top of the screen, above the Characters page, and holds the cycle
	// groups of a profile brought in as well; a tick makes the group a cycle group of the page below and taking the tick off takes it out
	// again (FoundGroupTicked; the presenter writes it), with no button between. The list is asked for again as the page's groups change, so a
	// group removed on the page loses its tick. The section is hidden while there is nothing to offer (the launcher's groups are not read
	// while the game log features are refused, MainFormPresenter.WizardFoundGroupOffers)
	public sealed partial class WizardForm
	{
		private Label _launchGroupsLabel;
		// The list is being filled, or a tick is being handled: its ItemCheck is no player's
		private bool _fillingFoundGroups;

		public CheckedListBox LaunchGroupsList { get; private set; }

		// The groups to offer now, each ticked while it is a cycle group of the profile; empty: none (or no presenter)
		public Func<IReadOnlyList<LaunchGroupOffer>> FoundGroupsRequested { get; set; }
		// A group's tick was set (true) or taken off (false)
		public Action<LaunchGroupOffer, bool> FoundGroupTicked { get; set; }

		private void BuildFoundGroupsSection(TableLayoutPanel screen)
		{
			this._launchGroupsLabel = this.NewWrappingLabel("LaunchGroupsLabel");
			this._launchGroupsLabel.Margin = new Padding(0, 0, 0, 4);
			this.LaunchGroupsList = new CheckedListBox
			{
				Name = "LaunchGroupsList",
				CheckOnClick = true,
				IntegralHeight = false,
				HorizontalScrollbar = true,
				Anchor = AnchorStyles.Left | AnchorStyles.Right,
				Height = this.LogicalToDeviceUnits(56),
				Margin = new Padding(0, 0, 0, 6)
			};
			this.LaunchGroupsList.ItemCheck += (sender, e) => this.OnFoundGroupCheck(e);

			WizardForm.AddRow(screen, this._launchGroupsLabel);
			WizardForm.AddRow(screen, this.LaunchGroupsList);
			this.SetFoundGroupsShown(false);
		}

		// The offer as the presenter has it now. Called when the screen is shown and when the page's groups change (MainForm.CharactersLend.cs);
		// not while a tick is being handled, whose list is the one the player ticked in
		public void ShowFoundGroups()
		{
			if (this._fillingFoundGroups)
			{
				return;
			}

			IReadOnlyList<LaunchGroupOffer> offers = this.FoundGroupsRequested?.Invoke() ?? Array.Empty<LaunchGroupOffer>();
			this._fillingFoundGroups = true;
			try
			{
				this.LaunchGroupsList.BeginUpdate();
				this.LaunchGroupsList.Items.Clear();
				foreach (LaunchGroupOffer offer in offers)
				{
					this.LaunchGroupsList.Items.Add(offer, offer.Ticked);
				}

				this.LaunchGroupsList.EndUpdate();
			}
			finally
			{
				this._fillingFoundGroups = false;
			}

			this.SetFoundGroupsShown(offers.Count > 0);
		}

		// The EVE clients open changed (MainForm.UpdateWizardClientWindows): the first group the list offers is made of the characters brought
		// in, typed or open, so the list is asked for again while the Characters page is the screen shown (the by-hand screen that listed the
		// open clients is gone)
		public void OpenClientsChanged()
		{
			if (this.CurrentScreen == WizardScreenId.CharactersPage)
			{
				this.ShowFoundGroups();
			}
		}

		private void SetFoundGroupsShown(bool shown)
		{
			this._launchGroupsLabel.Visible = shown;
			this.LaunchGroupsList.Visible = shown;
		}

		// ItemCheck comes before the tick changes: the group is made or taken out now, and the tick shows what became of it (a name another
		// group took keeps the box clear)
		private void OnFoundGroupCheck(ItemCheckEventArgs change)
		{
			if (this._fillingFoundGroups || !(this.LaunchGroupsList.Items[change.Index] is LaunchGroupOffer offer))
			{
				return;
			}

			bool ticked = change.NewValue == CheckState.Checked;
			this._fillingFoundGroups = true;
			try
			{
				this.FoundGroupTicked?.Invoke(offer, ticked);
				LaunchGroupOffer now = (this.FoundGroupsRequested?.Invoke() ?? Array.Empty<LaunchGroupOffer>())
					.FirstOrDefault(found => (found.Source == offer.Source) && string.Equals(found.Name, offer.Name, StringComparison.Ordinal));
				change.NewValue = ((now != null) && now.Ticked) ? CheckState.Checked : CheckState.Unchecked;
			}
			finally
			{
				this._fillingFoundGroups = false;
			}
		}

		private void RefreshFoundGroupsTexts()
		{
			this._launchGroupsLabel.Text = WizardForm.WizardText("FoundGroupsIntro",
				"Groups found in the EVE launcher's logs or in the settings brought in, with their characters (an id where EVE-O knows no name). A tick makes one a cycle group on the page below; taking the tick off takes it out again. A group with one character does nothing on its key until a second character is added; you can add characters to the group by hand afterwards.");
		}
	}
}
