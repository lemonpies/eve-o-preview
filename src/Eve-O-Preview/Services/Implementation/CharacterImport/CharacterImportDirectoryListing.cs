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

		// The folders this listing could not list, by the exception's type name (no path, no id): the import's walk row says them,
		// so a denied or missing folder is told from one with no characters in it. One listing serves one walk, on one thread
		private readonly Dictionary<string, int> _notListed = new Dictionary<string, int>(StringComparer.Ordinal);

		public IReadOnlyDictionary<string, int> NotListed => this._notListed;

		private IEnumerable<ListedEntry> NotListedBecause(Exception exception)
		{
			string type = exception.GetType().Name;
			this._notListed[type] = this._notListed.TryGetValue(type, out int count) ? count + 1 : 1;
			return Enumerable.Empty<ListedEntry>();
		}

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
			catch (ArgumentException exception)
			{
				// Protects against invalid path characters or malformed path arguments
				return this.NotListedBecause(exception);
			}
			catch (PathTooLongException exception)
			{
				// Protects against path length exceeding system limits
				return this.NotListedBecause(exception);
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
			catch (DirectoryNotFoundException exception)
			{
				// Protects against directory disappearing concurrently during enumeration
				return this.NotListedBecause(exception);
			}
			catch (UnauthorizedAccessException exception)
			{
				// Protects against permission errors on inaccessible folders
				return this.NotListedBecause(exception);
			}
			catch (IOException exception)
			{
				// Protects against I/O or device errors during enumeration
				return this.NotListedBecause(exception);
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
			catch (DirectoryNotFoundException exception)
			{
				// Protects against directory disappearing concurrently during enumeration
				return this.NotListedBecause(exception);
			}
			catch (UnauthorizedAccessException exception)
			{
				// Protects against permission errors on inaccessible folders
				return this.NotListedBecause(exception);
			}
			catch (IOException exception)
			{
				// Protects against I/O or device errors during enumeration
				return this.NotListedBecause(exception);
			}

			return results;
		}
	}
}
