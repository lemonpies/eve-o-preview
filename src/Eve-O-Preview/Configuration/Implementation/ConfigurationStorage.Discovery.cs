using System;
using System.Collections.Generic;
using System.IO;
using EveOPreview.Configuration.Import;

namespace EveOPreview.Configuration.Implementation
{
	sealed partial class ConfigurationStorage
	{
		internal const string LEGACY_SPACE_CONFIG_FILE_NAME = "EVE-O Preview.json";

		public IReadOnlyList<DiscoveredConfigFile> DiscoverImportableFiles()
		{
			List<DiscoveredConfigFile> result = new List<DiscoveredConfigFile>();
			HashSet<string> seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			string configDir = ConfigurationStorage.GetConfigDirectory();
			string exeDir = GetExeDirectory();

			void AddCandidate(string path, string displayName)
			{
				try
				{
					if (File.Exists(path) && seenPaths.Add(path))
					{
						DateTime lastModified = File.GetLastWriteTime(path);
						result.Add(new DiscoveredConfigFile(path, lastModified, displayName));
					}
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					// File inaccessible
				}
			}

			// 1. Config folder candidate files
			AddCandidate(Path.Combine(configDir, LEGACY_CONFIG_FILE_NAME), LEGACY_CONFIG_FILE_NAME);
			AddCandidate(Path.Combine(configDir, LEGACY_SPACE_CONFIG_FILE_NAME), LEGACY_SPACE_CONFIG_FILE_NAME);

			// The same two in the folder's name up to 9.0.0, but not a file the move to the new name copied (ConfigurationStorage.LegacyFolder)
			string appDataConfigDir = Path.Combine(GetAppDataDirectory(), CONFIG_FOLDER_NAME);
			string legacyConfigDir = Path.Combine(GetAppDataDirectory(), LEGACY_CONFIG_FOLDER_NAME);
			foreach (string name in new[] { LEGACY_CONFIG_FILE_NAME, LEGACY_SPACE_CONFIG_FILE_NAME })
			{
				if (!File.Exists(Path.Combine(appDataConfigDir, name)))
				{
					AddCandidate(Path.Combine(legacyConfigDir, name), name);
				}
			}

			// 2. Exe folder candidate files (if different from config folder)
			if (!string.Equals(configDir, exeDir, StringComparison.OrdinalIgnoreCase))
			{
				AddCandidate(Path.Combine(exeDir, LEGACY_CONFIG_FILE_NAME), LEGACY_CONFIG_FILE_NAME);
				AddCandidate(Path.Combine(exeDir, LEGACY_SPACE_CONFIG_FILE_NAME), LEGACY_SPACE_CONFIG_FILE_NAME);
			}

			// 3. Profiles of the other Profiles folder
			string otherProfilesDir;
			if (Program.UseAppdata)
			{
				otherProfilesDir = Path.Combine(exeDir, PROFILES_FOLDER_NAME);
			}
			else
			{
				otherProfilesDir = Path.Combine(appDataConfigDir, PROFILES_FOLDER_NAME);
			}

			try
			{
				if (Directory.Exists(otherProfilesDir))
				{
					string[] profileFiles = Directory.GetFiles(otherProfilesDir, "*" + PROFILE_FILE_EXTENSION);
					foreach (string file in profileFiles)
					{
						string fileName = Path.GetFileName(file);
						AddCandidate(file, fileName);
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				// Other profiles directory unreadable
			}

			// The profiles in the folder's name up to 9.0.0, but not one whose name the new folder has too
			try
			{
				string legacyProfilesDir = Path.Combine(legacyConfigDir, PROFILES_FOLDER_NAME);
				if (Directory.Exists(legacyProfilesDir))
				{
					foreach (string file in Directory.GetFiles(legacyProfilesDir, "*" + PROFILE_FILE_EXTENSION))
					{
						string fileName = Path.GetFileName(file);
						if (!File.Exists(Path.Combine(appDataConfigDir, PROFILES_FOLDER_NAME, fileName)))
						{
							AddCandidate(file, fileName);
						}
					}
				}
			}
			// The old folder can't be listed: nothing of it is offered
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}

			// 4. EveOPlus profiles: Profiles\*\EVE-O Preview.json in %LOCALAPPDATA%\Eve-O Preview, or beside the exe when it shares a portable
			// EveOPlus's folder
			string localAppData = GetLocalAppDataDirectory();
			string[] candidateRoots = new[]
			{
				Path.Combine(localAppData, "Eve-O Preview", PROFILES_FOLDER_NAME),
				Path.Combine(localAppData, LEGACY_CONFIG_FOLDER_NAME, PROFILES_FOLDER_NAME),
				Path.Combine(exeDir, PROFILES_FOLDER_NAME)
			};

			foreach (string eveOPlusProfiles in candidateRoots)
			{
				try
				{
					if (Directory.Exists(eveOPlusProfiles))
					{
						string[] subDirs = Directory.GetDirectories(eveOPlusProfiles);
						foreach (string subDir in subDirs)
						{
							string candidate = Path.Combine(subDir, LEGACY_SPACE_CONFIG_FILE_NAME);
							if (File.Exists(candidate))
							{
								string profileName = Path.GetFileName(subDir);
								AddCandidate(candidate, $"EveOPlus: {profileName}");
							}
						}
					}
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					// EveOPlus profiles directory unreadable
				}
			}

			return result;
		}

		internal static string LocalAppDataDirectoryOverride { get; set; }

		private static string GetLocalAppDataDirectory()
		{
			return LocalAppDataDirectoryOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		}
	}
}
