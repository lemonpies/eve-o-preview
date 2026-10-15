using System;

namespace EveOPreview.Configuration.Implementation
{
	// The CPU affinity mask "Enforce Core Affinity" gives a client, from the text in the profile (DefaultCoreAffinity, or a
	// client's PerClientCoreAffinity): one character per logical core, core 0 first, '1' = the client may run on it.
	// A core beyond the end of the text is off. Empty text (the default of a new profile) allows every logical core, so
	// the default pins nothing; a text saved in a profile is read as it always was. No WinForms here, so its tests run
	// on Linux (tests/unit/EveoLogic.Tests).
	internal static class CoreAffinityMask
	{
		public static long Build(string coreAffinity, int processorCount)
		{
			if (string.IsNullOrWhiteSpace(coreAffinity))
			{
				return AllCores(processorCount);
			}

			for (int i = 0; i < coreAffinity.Length; i++)
			{
				char c = coreAffinity[i];
				if (c != '0' && c != '1')
				{
					return AllCores(processorCount);
				}
			}

			string affinityBits = BuildAffinityBits(coreAffinity, processorCount);

			long mask;
			try
			{
				mask = Convert.ToInt64(affinityBits, 2);
			}
			// Malformed binary affinity string or overflow: fallback to all cores
			catch (FormatException)
			{
				return AllCores(processorCount);
			}

			if (mask == 0L)
			{
				return AllCores(processorCount);
			}

			return mask;
		}

		public static bool IsValidAndNonZero(string coreAffinity, int processorCount)
		{
			if (string.IsNullOrWhiteSpace(coreAffinity))
			{
				return true;
			}

			for (int i = 0; i < coreAffinity.Length; i++)
			{
				char c = coreAffinity[i];
				if (c != '0' && c != '1')
				{
					return false;
				}
			}

			for (int i = 0; i < processorCount && i < coreAffinity.Length; i++)
			{
				if (coreAffinity[i] == '1')
				{
					return true;
				}
			}

			return false;
		}

		private static long AllCores(int processorCount)
		{
			string allOnes = new string('1', processorCount);
			string affinityBits = BuildAffinityBits(allOnes, processorCount);

			return Convert.ToInt64(affinityBits, 2);
		}

		private static string BuildAffinityBits(string coreAffinity, int processorCount)
		{
			// Core 0 is the lowest bit, so the bits are written last core first
			string affinityBits = "";
			for (int i = 0; i < processorCount; i++)
			{
				char bit = (i > coreAffinity.Length - 1) ? '0' : coreAffinity[i];
				affinityBits = bit + affinityBits;
			}

			return affinityBits;
		}
	}
}
