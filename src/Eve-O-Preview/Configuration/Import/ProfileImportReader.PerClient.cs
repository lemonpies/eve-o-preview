using System.Collections.Generic;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Configuration.Import
{
	// The Characters page's Add character, Import from config file: a configuration file of any shape the import reads, with the sections that
	// hold its per-client settings (the per-character values, the clients' hotkeys in the hotkeys' section, the preview places in the previews'
	// section). The characters it lists are the titles those settings hold; nothing else of it is taken
	public static partial class ProfileImportReader
	{
		/// <summary>
		/// The sections of a file's profile (its default profile for a file that holds several) that hold its per-client settings, as a
		/// configuration; null for a file that can't be read, with the reason and the line of its error where the reader knows it.
		/// </summary>
		internal static ThumbnailConfiguration ReadPerClient(string sourcePath, out string refusalReason, out int refusalLine)
		{
			ProfileImportReport report = Read(sourcePath);
			if (!report.IsValidProfile)
			{
				refusalReason = report.RefusalReason;
				refusalLine = report.RefusalLine;
				return null;
			}

			refusalReason = null;
			refusalLine = 0;
			return report.GetReportForProfile(report.DefaultProfileName)
				.CreateConfiguration(new HashSet<ProfileImportSection> { ProfileImportSection.PerClient, ProfileImportSection.CycleAndHotkeys, ProfileImportSection.Previews });
		}
	}
}
