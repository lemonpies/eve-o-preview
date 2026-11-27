using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// The setup wizard's Cycle groups screen: what the presenter answers the screen with, and the ticks it hears. the screen shows this
	// window's own Characters page, lent to it while it is shown (MainForm.CharactersLend.cs)
	public partial class MainForm : ILaunchGroupsView
	{
		public Func<IReadOnlyList<string>> WizardCharactersRequested { get; set; }
		public Func<int> WizardGroupCountRequested { get; set; }
		public Func<IReadOnlyList<LaunchGroupOffer>> WizardFoundGroupsRequested { get; set; }
		public Action<LaunchGroupOffer, bool> WizardFoundGroupTicked { get; set; }

		private void WireWizardGroups(WizardForm wizard)
		{
			wizard.CharactersRequested = () => this.WizardCharactersRequested?.Invoke() ?? Array.Empty<string>();
			wizard.GroupCountRequested = () => this.WizardGroupCountRequested?.Invoke() ?? 0;
			wizard.FoundGroupsRequested = () => this.WizardFoundGroupsRequested?.Invoke() ?? Array.Empty<LaunchGroupOffer>();
			wizard.FoundGroupTicked = (offer, ticked) => this.WizardFoundGroupTicked?.Invoke(offer, ticked);
			wizard.GroupsPageShown = host => this.LendCharactersPage(wizard, host);
			wizard.GroupsPageLeft = this.ReturnCharactersPage;
			wizard.GroupsPageMissingWidthRequested = this.CharactersPageMissingWidth;
		}
	}
}
