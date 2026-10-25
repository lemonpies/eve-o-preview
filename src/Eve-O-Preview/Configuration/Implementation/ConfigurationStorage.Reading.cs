using System;
using System.IO;
using EveOPreview.Configuration.Import;

namespace EveOPreview.Configuration.Implementation
{
	// Reading profile files with a size limit (security pass 4, SS1): a huge file planted in a Profiles folder is treated like an
	// unreadable one, not read whole
	sealed partial class ConfigurationStorage
	{
		// The same limit as the import of a file
		internal const long MaxProfileFileBytes = ProfileImportReader.MaxFileSizeBytes;

		// False when the file is larger than MaxProfileFileBytes (it is not read). IO errors throw as File.ReadAllText's do
		internal static bool TryReadProfileText(string path, out string text)
		{
			text = null;
			if (new FileInfo(path).Length > MaxProfileFileBytes)
			{
				return false;
			}

			text = File.ReadAllText(path);
			return true;
		}

		// A reparse point (a symbolic link) is not followed by the scans of the other Profiles folders
		internal static bool IsReparsePoint(string path)
		{
			return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
		}
	}
}
