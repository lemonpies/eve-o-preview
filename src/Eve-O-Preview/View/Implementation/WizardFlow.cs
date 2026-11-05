using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View
{
	// How the player starts the setup wizard (wizard redesign, first screen): none is ticked to start with
	public enum WizardWay
	{
		None,
		// The character import (the launcher's log, the names of EVE's character files, the optional name lookup) and login screens
		FindCharacters,
		// Settings from another program or an older EVE-O come in first (the import dialog), then the same basics
		BringIn,
		// Setting up characters by hand: live list of recognized EVE windows or typing character names / window titles
		SetupByHand,
		// Alias for backward compatibility
		StepByStep = SetupByHand
	}

	// The screens of the wizard. Found is the first start's offer of a config found elsewhere; it stands before the ways
	public enum WizardScreenId
	{
		Found,
		Start,
		BringIn,
		Characters,
		LoginScreens,
		SetupByHand,
		// which cycle groups the characters are in and in which order; shown only when a character was brought in, typed or is open
		CycleGroups,
		Switching,
		CycleKeys,
		Previews,
		// The game log's main switch and folder, on every way (game-log design 4.1)
		GameLog,
		Done
	}

	// Which screens a way shows, in order (the step label counts them). Pure, so a test can read each way's list. Each way's list has the
	// Cycle groups screen after its character screen; the form shows it only when a character was brought in, typed or is open
	// (Screens(way, charactersExist))
	public static class WizardFlow
	{
		// The most cycle groups the wizard makes (its New group refuses a fourth) and the Cycle keys screen has rows for
		public const int MaxGroups = 3;

		private static readonly WizardScreenId[] StartOnly = { WizardScreenId.Start };

		private static readonly WizardScreenId[] SetupByHand =
		{
			WizardScreenId.Start, WizardScreenId.SetupByHand, WizardScreenId.CycleGroups, WizardScreenId.Switching, WizardScreenId.CycleKeys,
			WizardScreenId.Previews, WizardScreenId.GameLog, WizardScreenId.Done
		};

		private static readonly WizardScreenId[] BringIn =
		{
			WizardScreenId.Start, WizardScreenId.BringIn, WizardScreenId.CycleGroups, WizardScreenId.Switching, WizardScreenId.CycleKeys,
			WizardScreenId.Previews, WizardScreenId.GameLog, WizardScreenId.Done
		};

		private static readonly WizardScreenId[] FindCharacters =
		{
			WizardScreenId.Start, WizardScreenId.Characters, WizardScreenId.CycleGroups, WizardScreenId.LoginScreens, WizardScreenId.Switching,
			WizardScreenId.CycleKeys, WizardScreenId.Previews, WizardScreenId.GameLog, WizardScreenId.Done
		};

		// The standalone "Bring characters in" screen (Setup design note step 3): the first screen's three ways, then the one screen of the
		// way that brings characters in. The screens after it (login screens, switching, cycle keys, previews, done) are the wizard's own
		// and are not part of it
		private static readonly WizardScreenId[] CharactersSetupByHand = { WizardScreenId.Start, WizardScreenId.SetupByHand };
		private static readonly WizardScreenId[] CharactersBringIn = { WizardScreenId.Start, WizardScreenId.BringIn };
		private static readonly WizardScreenId[] CharactersFindCharacters = { WizardScreenId.Start, WizardScreenId.Characters };

		public static IReadOnlyList<WizardScreenId> Screens(WizardWay way)
		{
			switch (way)
			{
				case WizardWay.SetupByHand:
					return WizardFlow.SetupByHand;
				case WizardWay.BringIn:
					return WizardFlow.BringIn;
				case WizardWay.FindCharacters:
					return WizardFlow.FindCharacters;
				default:
					return WizardFlow.StartOnly;
			}
		}

		// The screens the form walks: the way's list, without the Cycle groups screen while no character was brought in, typed or is open
		public static IReadOnlyList<WizardScreenId> Screens(WizardWay way, bool charactersExist)
		{
			IReadOnlyList<WizardScreenId> all = WizardFlow.Screens(way);
			return charactersExist ? all : all.Where(id => id != WizardScreenId.CycleGroups).ToList();
		}

		// The screens of a way in the standalone "Bring characters in" screen: the same ways as Screens, each ending at its character screen
		public static IReadOnlyList<WizardScreenId> CharactersOnly(WizardWay way)
		{
			switch (way)
			{
				case WizardWay.SetupByHand:
					return WizardFlow.CharactersSetupByHand;
				case WizardWay.BringIn:
					return WizardFlow.CharactersBringIn;
				case WizardWay.FindCharacters:
					return WizardFlow.CharactersFindCharacters;
				default:
					return WizardFlow.StartOnly;
			}
		}
	}
}
