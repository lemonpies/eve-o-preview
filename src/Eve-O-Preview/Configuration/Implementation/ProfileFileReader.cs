using System;
using System.IO;
using System.Text;

namespace EveOPreview.Configuration.Implementation
{
	// Reads a small text file with a size limit (security pass 4, SS1): a file larger than the limit, planted where EVE-O reads
	// its own files, is treated like an unreadable one, not read whole
	internal static class ProfileFileReader
	{
		// The most a profile file or a small file beside it can hold (the same limit as the import of a file)
		internal const long MaxFileBytes = 16 * 1024 * 1024;

		// False when the file is larger than maxBytes (it is not read). IO errors throw as File.ReadAllText's do
		internal static bool TryReadText(string path, long maxBytes, Encoding encoding, out string text)
		{
			text = null;
			// A symbolic link's own length is the link's, not the file's: the size is the target's, so a linked profile is read
			// as before and a huge target is not read whole
			FileInfo info = new FileInfo(path);
			FileInfo sized = (info.ResolveLinkTarget(true) as FileInfo) ?? info;
			if (sized.Length > maxBytes)
			{
				return false;
			}

			text = (encoding == null) ? File.ReadAllText(path) : File.ReadAllText(path, encoding);
			return true;
		}
	}
}
