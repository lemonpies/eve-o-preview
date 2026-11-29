using System.Collections.Generic;

namespace EveOPreview.View
{
	// The screens of the wizard. Found is the first start's offer of a config found elsewhere; it stands before the first page
	public enum WizardScreenId
	{
		Found,
		Start,
		// which cycle groups the characters are in and in which order. the settings window's Characters page, with a group's keys in its
		// settings column. (the GUI walk, item 6): the one way in after the first page, where the page's top row imports a configuration,
		// characters, cycle groups or launch groups, or adds a character by name
		CharactersPage,
		LoginScreens,
		Switching,
		Previews,
		// ("we need to add an overlay page for setup wizard"): the settings window's Overlay page, lent to the screen as the Characters
		// page is, with its Dummy preview, its status events and effects and their glow
		OverlayPage,
		Done
	}

	// Which screens the wizard shows, in order (the step label counts them). ("basically all import options and setup manually option can be
	// removed"): the first page has no ways to choose from, so there is one list, and the Characters page is on it whatever was brought. The
	// Found screen stands before it when the first start found a config (WizardForm's constructor). the Overlay page comes after the Previews
	// screen, before Done
	public static class WizardFlow
	{
		private static readonly WizardScreenId[] All =
		{
			WizardScreenId.Start, WizardScreenId.CharactersPage, WizardScreenId.LoginScreens, WizardScreenId.Switching, WizardScreenId.Previews,
			WizardScreenId.OverlayPage, WizardScreenId.Done
		};

		public static IReadOnlyList<WizardScreenId> Screens => WizardFlow.All;
	}
}
