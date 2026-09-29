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
				coreAffinity = new string('1', processorCount);
			}

			// Core 0 is the lowest bit, so the bits are written last core first
			string affinityBits = "";
			for (int i = 0; i < processorCount; i++)
			{
				char bit = (i > coreAffinity.Length - 1) ? '0' : coreAffinity[i];
				affinityBits = bit + affinityBits;
			}

			return Convert.ToInt64(affinityBits, 2);
		}
	}
}
