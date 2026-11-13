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
		// The most cores a mask holds: one bit each in a long, the mask SetProcessAffinityMask takes for the process's own
		// processor group. On a PC with more logical cores (two groups) only the first MAX_CORES are offered and used; a longer
		// text overflowed the mask, and no client was kept on its cores
		public const int MAX_CORES = 64;

		// The cores a mask can name on a PC with processorCount logical cores
		public static int UsableCores(int processorCount)
		{
			return Math.Min(processorCount, CoreAffinityMask.MAX_CORES);
		}

		public static long Build(string coreAffinity, int processorCount)
		{
			processorCount = CoreAffinityMask.UsableCores(processorCount);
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
			// Only 0 and 1 reach this point, so this is a guard for a malformed string: fallback to all cores. The bits are at most
			// MAX_CORES (64 binary digits are read as two's complement, all ones as -1), so the mask doesn't overflow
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
			processorCount = CoreAffinityMask.UsableCores(processorCount);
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

		// How many of the PC's logical cores the text allows, as Build reads it: all of them for empty text, text that is not a
		// 0 and 1 text, or a text that allows none of the first processorCount cores (Build reads those as all cores). The Cores
		// window says it under the default mask ("Allows 4 of 16 cores")
		public static int AllowedCount(string coreAffinity, int processorCount)
		{
			processorCount = CoreAffinityMask.UsableCores(processorCount);
			if (string.IsNullOrWhiteSpace(coreAffinity) || !IsValidAndNonZero(coreAffinity, processorCount))
			{
				return processorCount;
			}

			int allowed = 0;
			for (int i = 0; i < processorCount && i < coreAffinity.Length; i++)
			{
				if (coreAffinity[i] == '1')
				{
					allowed++;
				}
			}

			return allowed;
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
