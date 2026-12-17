using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// The setup wizard's Characters page screen ('s Cycle groups screen): what the presenter answers the screen with, and the ticks it
	// hears. the screen shows this window's own Characters page, lent to it while it is shown (MainForm.CharactersLend.cs)
	public partial class MainForm : ILaunchGroupsView
	{
		public Func<IReadOnlyList<LaunchGroupOffer>> WizardFoundGroupsRequested { get; set; }
		public Action<LaunchGroupOffer, bool> WizardFoundGroupTicked { get; set; }

		private void WireWizardGroups(WizardForm wizard)
		{
			wizard.FoundGroupsRequested = () => this.WizardFoundGroupsRequested?.Invoke() ?? Array.Empty<LaunchGroupOffer>();
			wizard.FoundGroupTicked = (offer, ticked) => this.WizardFoundGroupTicked?.Invoke(offer, ticked);
			wizard.GroupsPageShown = host => this.LendCharactersPage(wizard, host);
			wizard.GroupsPageLeft = this.ReturnCharactersPage;
			wizard.GroupsPageMissingWidthRequested = this.CharactersPageMissingWidth;
		}
	}
}
