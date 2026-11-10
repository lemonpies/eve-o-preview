using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EveOPreview.Services.Implementation.CharacterImport
{
	/// <summary>
	/// Public API for character import (used by steps 12b and 12c).
	/// Discovers character IDs by walking EVE settings folders without reading file contents.
	/// </summary>
	public sealed class CharacterImporter
	{
		private readonly ICharacterImportDirectoryListing _listing;
		private readonly string _rootOverride;

		// The real walk of the EVE settings folders (file names only), for an importer made without a listing of its own. Only
		// Program.Main sets it, as EVE-O starts; a test process never runs Main, so a test that forgets its fake gets an error and
		// never lists the real EVE folder
		internal static Func<ICharacterImportDirectoryListing> RealListing { get; set; }

		public CharacterImporter(ICharacterImportDirectoryListing listing = null, string rootOverride = null)
		{
			this._listing = listing ?? CharacterImporter.RealListing?.Invoke()
				?? throw new InvalidOperationException("No folder listing: EVE-O's start provides the real one, a test passes its own");
			this._rootOverride = rootOverride;
		}

		// The folder the walk starts from (%LOCALAPPDATA%\CCP\EVE, or the override): what the import panel names when nothing is found
		public string RootDirectory => this._rootOverride ?? GetDefaultRootDirectory();

		// The walk stops at these counts (security pass 4, SC3): a tree of planted folders can't keep it busy for long. The result
		// then says it was cut short
		internal const int MaxServerFolders = 200;
		internal const int MaxSettingsFolders = 500;
		internal const int MaxMatchingFiles = 10000;

		public CharacterImportResult DiscoverCharacters()
		{
			string root = this.RootDirectory;

			IEnumerable<ListedEntry> serverFolderEntries = this._listing.List(root);
			if (serverFolderEntries == null)
			{
				return new CharacterImportResult(Array.Empty<DiscoveredCharacter>(), 0, 0);
			}

			var characterMap = new Dictionary<(string ServerFolder, long CharacterId), HashSet<string>>();
			int totalMatchingFiles = 0;
			var visitedSettingsFolders = new HashSet<string>(StringComparer.Ordinal);
			int serverFolderCount = 0;
			bool truncated = false;

			foreach (ListedEntry serverEntry in serverFolderEntries)
			{
				if (!serverEntry.IsDirectory)
				{
					continue;
				}

				if ((serverEntry.Attributes & FileAttributes.ReparsePoint) != 0)
				{
					continue;
				}

				if (truncated || (++serverFolderCount > CharacterImporter.MaxServerFolders))
				{
					truncated = true;
					break;
				}

				string serverFolder = serverEntry.Name;
				string serverFolderPath = Path.Combine(root, serverFolder);

				IEnumerable<ListedEntry> profileEntries = this._listing.List(serverFolderPath);
				if (profileEntries == null)
				{
					continue;
				}

				foreach (ListedEntry profileEntry in profileEntries)
				{
					if (!profileEntry.IsDirectory)
					{
						continue;
					}

					if ((profileEntry.Attributes & FileAttributes.ReparsePoint) != 0)
					{
						continue;
					}

					if (!profileEntry.Name.StartsWith("settings_", StringComparison.Ordinal))
					{
						continue;
					}

					if (truncated || (visitedSettingsFolders.Count >= CharacterImporter.MaxSettingsFolders))
					{
						truncated = true;
						break;
					}

					string settingsFolder = profileEntry.Name;
					string profileName = settingsFolder.Substring("settings_".Length);
					string settingsFolderPath = Path.Combine(serverFolderPath, settingsFolder);
					visitedSettingsFolders.Add(settingsFolderPath);

					IEnumerable<ListedEntry> entriesInFolder = this._listing.List(settingsFolderPath);
					if (entriesInFolder == null)
					{
						continue;
					}

					foreach (ListedEntry entryItem in entriesInFolder)
					{
						if (entryItem.IsDirectory || (entryItem.Attributes & FileAttributes.ReparsePoint) != 0)
						{
							continue;
						}

						if (CharacterIdParser.TryParse(entryItem.Name, out long characterId))
						{
							if (totalMatchingFiles >= CharacterImporter.MaxMatchingFiles)
							{
								truncated = true;
								break;
							}

							totalMatchingFiles++;
							var key = (serverFolder, characterId);
							if (!characterMap.TryGetValue(key, out HashSet<string> profiles))
							{
								profiles = new HashSet<string>(StringComparer.Ordinal);
								characterMap[key] = profiles;
							}

							if (!string.IsNullOrEmpty(profileName))
							{
								profiles.Add(profileName);
							}
							else
							{
								profiles.Add(settingsFolder);
							}
						}
					}
				}
			}

			var rows = new List<DiscoveredCharacter>(characterMap.Count);
			foreach (var pair in characterMap)
			{
				string serverFolder = pair.Key.ServerFolder;
				long characterId = pair.Key.CharacterId;
				string tenant = DiscoveredCharacter.DetermineTenant(serverFolder);

				List<string> sortedProfiles = pair.Value.OrderBy(p => p, StringComparer.Ordinal).ToList();
				rows.Add(new DiscoveredCharacter(serverFolder, tenant, characterId, sortedProfiles));
			}

			rows.Sort((a, b) =>
			{
				int cmp = string.Compare(a.ServerFolder, b.ServerFolder, StringComparison.Ordinal);
				if (cmp != 0)
				{
					return cmp;
				}

				return a.CharacterId.CompareTo(b.CharacterId);
			});

			return new CharacterImportResult(rows, totalMatchingFiles, visitedSettingsFolders.Count, truncated);
		}

		private static string GetDefaultRootDirectory()
		{
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CCP", "EVE");
		}
	}
}
