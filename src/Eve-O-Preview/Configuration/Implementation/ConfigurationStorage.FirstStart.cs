using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EveOPreview.Configuration.Implementation
{
	// The first start (wizard redesign, decisions 1 and 2). It is a first start when the first Load found no profile in the
	// folder this start uses. Then: a profile of EVE-O 9.x.x.x or newer in the other place is offered ("use it or run the
	// wizard"); a profile of an older EVE-O or of another program is never taken over by itself (it can be imported on purpose,
	// DiscoverImportableFiles); otherwise the wizard runs.
	sealed partial class ConfigurationStorage
	{
		private static FirstStartDecision DecideFirstStart(string profilesDir)
		{
			FoundConfig found = ConfigurationStorage.FindConfigOfNineOrNewer(profilesDir, GetExeDirectory(), GetAppDataDirectory());
			return (found == null) ? FirstStartDecision.RunWizard : new FirstStartDecision(FirstStartAction.OfferFoundConfig, found);
		}

		// The places looked in, and nowhere else on disk: the Profiles folder next to the exe and the Profiles folder in
		// %APPDATA%\EVE-O Preview, except the folder this start uses. Only EVE-O's own *.json profile files are read. The
		// newest file whose AppVersion stamp reads as 9 or newer is found; none when there is none
		internal static FoundConfig FindConfigOfNineOrNewer(string usedProfilesDir, string exeDirectory, string appDataDirectory)
		{
			string used = Path.GetFullPath(usedProfilesDir).TrimEnd(Path.DirectorySeparatorChar);
			IEnumerable<string> places = new[]
			{
				Path.Combine(exeDirectory, PROFILES_FOLDER_NAME),
				Path.Combine(appDataDirectory, CONFIG_FOLDER_NAME, PROFILES_FOLDER_NAME)
			}.Where(place => !string.Equals(Path.GetFullPath(place).TrimEnd(Path.DirectorySeparatorChar), used, StringComparison.OrdinalIgnoreCase));

			FoundConfig newest = null;
			foreach (string place in places)
			{
				string[] files;
				try
				{
					files = Directory.Exists(place) ? Directory.GetFiles(place, "*" + PROFILE_FILE_EXTENSION) : Array.Empty<string>();
				}
				// A folder that cannot be listed has nothing to offer
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					continue;
				}

				foreach (string file in files)
				{
					try
					{
						string stamp = AppVersionStamp.ReadFrom(File.ReadAllText(file));
						DateTime written = File.GetLastWriteTimeUtc(file);
						if (AppVersionStamp.IsFirstPublicOrNewer(stamp) && ((newest == null) || (written > newest.LastWritten)))
						{
							newest = new FoundConfig(file, stamp, written);
						}
					}
					// A file that is locked or cannot be read is not offered
					catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
					{
					}
				}
			}

			return newest;
		}
	}
}
