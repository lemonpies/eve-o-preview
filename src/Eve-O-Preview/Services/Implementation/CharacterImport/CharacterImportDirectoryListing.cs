using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EveOPreview.Services.Implementation.CharacterImport
{
	public sealed class CharacterImportDirectoryListing : ICharacterImportDirectoryListing
	{
		public CharacterImportDirectoryListing()
		{
			this.Options = CharacterImportDirectoryListing.CreateEnumerationOptions();
		}

		public EnumerationOptions Options { get; }

		private static EnumerationOptions CreateEnumerationOptions()
		{
			return new EnumerationOptions
			{
				RecurseSubdirectories = false,
				IgnoreInaccessible = true,
				AttributesToSkip = FileAttributes.ReparsePoint
			};
		}

		/// <summary>
		/// Enumerates a directory. By EVE directory layout, a settings profile directory
		/// (leaf name starting with "settings_") is enumerated for matching core_char_*.dat files;
		/// other directories (the root or server folders) are enumerated for immediate subdirectories.
		/// Note: if a server folder was named starting with "settings_", it would be listed for files
		/// instead of subdirectories, but server folders follow CCP naming (e.g. c_ccp_eve_tq_tranquility).
		/// </summary>
		public IEnumerable<ListedEntry> List(string directory)
		{
			if (string.IsNullOrEmpty(directory))
			{
				return Enumerable.Empty<ListedEntry>();
			}

			DirectoryInfo dirInfo;
			try
			{
				dirInfo = new DirectoryInfo(directory);
			}
			catch (ArgumentException)
			{
				// Protects against invalid path characters or malformed path arguments
				return Enumerable.Empty<ListedEntry>();
			}
			catch (PathTooLongException)
			{
				// Protects against path length exceeding system limits
				return Enumerable.Empty<ListedEntry>();
			}

			string folderName = dirInfo.Name;
			if (folderName.StartsWith("settings_", StringComparison.Ordinal))
			{
				return this.ListSettingsFiles(dirInfo);
			}

			return this.ListSubdirectories(dirInfo);
		}

		private IEnumerable<ListedEntry> ListSubdirectories(DirectoryInfo dirInfo)
		{
			List<ListedEntry> results = new List<ListedEntry>();
			try
			{
				foreach (DirectoryInfo subDir in dirInfo.EnumerateDirectories("*", this.Options))
				{
					if ((subDir.Attributes & FileAttributes.ReparsePoint) != 0)
					{
						continue;
					}

					results.Add(new ListedEntry(subDir.Name, true, subDir.Attributes));
				}
			}
			catch (DirectoryNotFoundException)
			{
				// Protects against directory disappearing concurrently during enumeration
				return Enumerable.Empty<ListedEntry>();
			}
			catch (UnauthorizedAccessException)
			{
				// Protects against permission errors on inaccessible folders
				return Enumerable.Empty<ListedEntry>();
			}
			catch (IOException)
			{
				// Protects against I/O or device errors during enumeration
				return Enumerable.Empty<ListedEntry>();
			}

			return results;
		}

		private IEnumerable<ListedEntry> ListSettingsFiles(DirectoryInfo dirInfo)
		{
			List<ListedEntry> results = new List<ListedEntry>();
			try
			{
				foreach (FileInfo itemInfo in dirInfo.EnumerateFiles("core_char_*.dat", this.Options))
				{
					if ((itemInfo.Attributes & FileAttributes.ReparsePoint) != 0 ||
						(itemInfo.Attributes & FileAttributes.Directory) != 0)
					{
						continue;
					}

					if (CharacterIdParser.IsValidFileName(itemInfo.Name))
					{
						results.Add(new ListedEntry(itemInfo.Name, false, itemInfo.Attributes));
					}
				}
			}
			catch (DirectoryNotFoundException)
			{
				// Protects against directory disappearing concurrently during enumeration
				return Enumerable.Empty<ListedEntry>();
			}
			catch (UnauthorizedAccessException)
			{
				// Protects against permission errors on inaccessible folders
				return Enumerable.Empty<ListedEntry>();
			}
			catch (IOException)
			{
				// Protects against I/O or device errors during enumeration
				return Enumerable.Empty<ListedEntry>();
			}

			return results;
		}
	}
}
