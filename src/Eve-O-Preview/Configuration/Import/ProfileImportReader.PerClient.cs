using System.Collections.Generic;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Configuration.Import
{
	// The Characters page's Add character, Import from config file: a configuration file of any shape the import reads, with the sections that
	// hold its per-client settings (the per-character values, the clients' hotkeys in the hotkeys' section, the preview places in the previews'
	// section). The characters it lists are the titles those settings hold
	public static partial class ProfileImportReader
	{
		/// <summary>The sections of a profile read that hold its per-client settings, as a configuration.</summary>
		internal static ThumbnailConfiguration PerClientOf(ProfileImportReport profile)
		{
			return profile.CreateConfiguration(new HashSet<ProfileImportSection> { ProfileImportSection.PerClient, ProfileImportSection.CycleAndHotkeys, ProfileImportSection.Previews });
		}
	}
}
