using System.Collections.Generic;
using System.Windows.Forms;

namespace EveOPreview.Configuration.Implementation
{
	// The keys a new cycle group gets when the player sets none (the design rule of 2026-10-27): one F-key per group, the forward key
	// Fx and the back key Control+Fx, x from 13 to 24, the lowest x whose two keys nothing holds. When no pair is free the group gets
	// none. Pure: the keys in use come in, the pair goes out (its tests are in EveoLogic.Tests)
	internal static class CycleGroupDefaultKeys
	{
		public const int FirstNumber = 13;
		public const int LastNumber = 24;

		// The forward and the back key of F-key number x (13 to 24)
		public static (Keys Forward, Keys Backward) PairOf(int number)
		{
			Keys key = (Keys)((int)Keys.F1 + number - 1);
			return (key, Keys.Control | key);
		}

		// Every key a pair can be made of, pair by pair (forward, then back): the keys a caller checks for a holder
		public static IEnumerable<Keys> Candidates()
		{
			for (int number = CycleGroupDefaultKeys.FirstNumber; number <= CycleGroupDefaultKeys.LastNumber; number++)
			{
				(Keys forward, Keys backward) = CycleGroupDefaultKeys.PairOf(number);
				yield return forward;
				yield return backward;
			}
		}

		// The lowest pair neither of whose keys is in use, or null when every pair has a key in use
		public static (Keys Forward, Keys Backward)? FirstFreePair(IEnumerable<Keys> inUse)
		{
			HashSet<Keys> held = new HashSet<Keys>(inUse ?? new List<Keys>());
			for (int number = CycleGroupDefaultKeys.FirstNumber; number <= CycleGroupDefaultKeys.LastNumber; number++)
			{
				(Keys forward, Keys backward) = CycleGroupDefaultKeys.PairOf(number);
				if (!held.Contains(forward) && !held.Contains(backward))
				{
					return (forward, backward);
				}
			}

			return null;
		}
	}
}
