using System;
using System.Collections.Generic;
using System.IO;

namespace EveOPreview.Configuration.Import
{
	// (Data about EVE: EVE-O reads EVE's and the launcher's logs, not EVE's settings, cache or install). The profile import reads
	// only the file or folder the player picks, so a pick in one of EVE's own folders is refused before anything there is opened:
	// Read checks the picked path, and the folder import checks each file it would read too
	public static partial class ProfileImportReader
	{
		internal const string EveFolderRefusalReason = "EVE's own settings and install folders are not read.";

		internal const string TooManyLinksRefusalReason = "The path goes through too many links.";

		// The most links (symbolic links, junctions) followed on one path; a path with more is refused, as its end can't be told
		internal const int MaxLinksFollowed = 8;

		// The folder names, in a row, that mark one of EVE's own folders anywhere on a path (compared without case). CCP\EVE: EVE's
		// settings and character files (%LOCALAPPDATA%\CCP\EVE) and an install under that name (Program Files\CCP\EVE); SharedCache:
		// the EVE launcher's shared cache, which holds the client; steamapps\common\EVE Online: the Steam install
		private static readonly string[][] EveFolderNames =
		{
			new[] { "CCP", "EVE" },
			new[] { "SharedCache" },
			new[] { "steamapps", "common", "EVE Online" }
		};

		// null: the path may be read. Otherwise why it is refused. The names are checked before any link on the path is looked at,
		// and each link's target before anything beneath it, so nothing in EVE's folders is opened or listed. Throws what
		// Path.GetFullPath and the link reads throw (an invalid path, a link that loops or can't be read): the callers refuse those
		internal static string EveFolderRefusal(string sourcePath)
		{
			string path = Path.GetFullPath(sourcePath);
			for (int followed = 0; ; followed++)
			{
				if (NamesEveFolder(path))
				{
					return EveFolderRefusalReason;
				}

				string next = FollowFirstLink(path);
				if (next == null)
				{
					return null;
				}

				if (followed == MaxLinksFollowed)
				{
					return TooManyLinksRefusalReason;
				}

				path = next;
			}
		}

		// Whether a full path lies in (or is) one of EVE's own folders, by its folder names alone: no file system access
		internal static bool NamesEveFolder(string fullPath)
		{
			string[] parts = fullPath.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
			foreach (string[] names in EveFolderNames)
			{
				for (int start = 0; start + names.Length <= parts.Length; start++)
				{
					// Windows drops a name's trailing dots and spaces ("EVE." is EVE)
					int matched = 0;
					while ((matched < names.Length) && string.Equals(parts[start + matched].TrimEnd('.', ' '), names[matched], StringComparison.OrdinalIgnoreCase))
					{
						matched++;
					}

					if (matched == names.Length)
					{
						return true;
					}
				}
			}

			return false;
		}

		// The path with its first link from the root (a folder or the file itself) replaced by what that link finally points at.
		// null: no link on the path, or the path ends before one (nothing beneath a missing folder is there to be read)
		private static string FollowFirstLink(string fullPath)
		{
			List<string> chain = new List<string>();
			for (string current = fullPath; current != null; current = Path.GetDirectoryName(current))
			{
				chain.Add(current);
			}

			chain.Reverse();
			foreach (string current in chain)
			{
				FileSystemInfo entry = new DirectoryInfo(current);
				if (!entry.Exists)
				{
					entry = new FileInfo(current);
					if (!entry.Exists)
					{
						return null;
					}
				}

				if (entry.LinkTarget == null)
				{
					continue;
				}

				FileSystemInfo target = entry.ResolveLinkTarget(true);
				if (target == null)
				{
					continue;
				}

				return Path.GetFullPath(Path.Combine(target.FullName, Path.GetRelativePath(current, fullPath)));
			}

			return null;
		}
	}
}
