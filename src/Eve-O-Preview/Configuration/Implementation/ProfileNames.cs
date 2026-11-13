using System;
using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;

namespace EveOPreview.Configuration.Implementation
{
	internal static class ProfileNames
	{
		private static readonly SearchValues<char> InvalidFileNameChars =
			SearchValues.Create([.. Path.GetInvalidFileNameChars(), '/', '\\', ':']);

		private static readonly FrozenSet<string> ReservedDeviceNames = new[]
		{
			"CON", "PRN", "AUX", "NUL",
			"COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
			"LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
			// The superscript digits one to three, which Windows' file-naming rules reserve as well
			"COM¹", "COM²", "COM³",
			"LPT¹", "LPT²", "LPT³"
		}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

		public static bool IsValid(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return false;
			}

			// Reject invalid file-name characters, directory separators, colons, or rooted paths
			if (name.AsSpan().IndexOfAny(InvalidFileNameChars) >= 0
				|| Path.IsPathRooted(name)
				|| name.StartsWith("/") || name.StartsWith("\\"))
			{
				return false;
			}

			// Reject '.' and '..'
			if (name == "." || name == "..")
			{
				return false;
			}

			// Reject trailing dot or space (Win32 filename truncation rules)
			if (name.EndsWith(".") || name.EndsWith(" "))
			{
				return false;
			}

			// Reject reserved DOS device names, with or without an extension, and with spaces before the extension ("NUL .x"):
			// Windows drops them when it checks for a device name
			int dotIndex = name.IndexOf('.');
			string stem = (dotIndex >= 0) ? name.Substring(0, dotIndex) : name;
			stem = stem.TrimEnd(' ');
			if (ReservedDeviceNames.Contains(stem))
			{
				return false;
			}

			return true;
		}
	}
}
