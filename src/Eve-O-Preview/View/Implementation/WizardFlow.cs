using System.Collections.Generic;

namespace EveOPreview.View
{
	// How the player starts the setup wizard (wizard redesign, first screen): none is ticked to start with
	public enum WizardWay
	{
		None,
		// Questions about switching, keys and previews
		StepByStep,
		// Settings from another program or an older EVE-O come in first (the import dialog), then the same basics
		BringIn,
		// The character import (the launcher's log, the names of EVE's character files, the optional name lookup) and login screens
		FindCharacters
	}

	// The screens of the wizard. Found is the first start's offer of a config found elsewhere; it stands before the ways
	public enum WizardScreenId
	{
		Found,
		Start,
		BringIn,
		Characters,
		LoginScreens,
		Switching,
		CycleKeys,
		Previews,
		Done
	}

	// Which screens a way shows, in order (the step label counts them). Pure, so a test can read each way's list
	public static class WizardFlow
	{
		private static readonly WizardScreenId[] StartOnly = { WizardScreenId.Start };

		private static readonly WizardScreenId[] StepByStep =
		{
			WizardScreenId.Start, WizardScreenId.Switching, WizardScreenId.CycleKeys, WizardScreenId.Previews, WizardScreenId.Done
		};

		private static readonly WizardScreenId[] BringIn =
		{
			WizardScreenId.Start, WizardScreenId.BringIn, WizardScreenId.Switching, WizardScreenId.CycleKeys, WizardScreenId.Previews, WizardScreenId.Done
		};

		private static readonly WizardScreenId[] FindCharacters =
		{
			WizardScreenId.Start, WizardScreenId.Characters, WizardScreenId.LoginScreens, WizardScreenId.Switching, WizardScreenId.CycleKeys,
			WizardScreenId.Previews, WizardScreenId.Done
		};

		public static IReadOnlyList<WizardScreenId> Screens(WizardWay way)
		{
			switch (way)
			{
				case WizardWay.StepByStep:
					return WizardFlow.StepByStep;
				case WizardWay.BringIn:
					return WizardFlow.BringIn;
				case WizardWay.FindCharacters:
					return WizardFlow.FindCharacters;
				default:
					return WizardFlow.StartOnly;
			}
		}
	}
}
