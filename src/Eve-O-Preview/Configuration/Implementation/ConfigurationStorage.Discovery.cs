using System;
using System.Collections.Generic;
using System.IO;
using EveOPreview.Configuration.Import;

namespace EveOPreview.Configuration.Implementation
{
	sealed partial class ConfigurationStorage
	{
		private const string LEGACY_SPACE_CONFIG_FILE_NAME = "EVE-O Preview.json";

		// One-time lift of a single legacy config into Profiles\Default.json.
		// Finds both EVE-O-Preview.json (hyphen) and EVE-O Preview.json (space) in config and exe folders.
		// Hyphen wins when both exist; says so in the log.
		private void MigrateToProfiles(string profilesDir)
		{
			try
			{
				if (Directory.GetFiles(profilesDir, "*" + PROFILE_FILE_EXTENSION).Length > 0)
				{
					return;
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				// Profiles directory unreadable or missing
				return;
			}

			string configDir = ConfigurationStorage.GetConfigDirectory();
			string exeDir = GetExeDirectory();

			string hyphenConfig = Path.Combine(configDir, LEGACY_CONFIG_FILE_NAME);
			string hyphenExe = Path.Combine(exeDir, LEGACY_CONFIG_FILE_NAME);
			string spaceConfig = Path.Combine(configDir, LEGACY_SPACE_CONFIG_FILE_NAME);
			string spaceExe = Path.Combine(exeDir, LEGACY_SPACE_CONFIG_FILE_NAME);

			string bestHyphen = File.Exists(hyphenConfig) ? hyphenConfig : (File.Exists(hyphenExe) ? hyphenExe : null);
			string bestSpace = File.Exists(spaceConfig) ? spaceConfig : (File.Exists(spaceExe) ? spaceExe : null);

			string chosen = null;
			if (bestHyphen != null && bestSpace != null)
			{
				chosen = bestHyphen;
				ProfileImportLog.WriteMigration(bestHyphen, DEFAULT_PROFILE_NAME, $"hyphen file chosen over space file {bestSpace}");
			}
			else if (bestHyphen != null)
			{
				chosen = bestHyphen;
			}
			else if (bestSpace != null)
			{
				chosen = bestSpace;
			}

			if (chosen == null)
			{
				return;
			}

			string defaultPath = this.GetProfilePath(DEFAULT_PROFILE_NAME);
			try
			{
				File.Copy(chosen, defaultPath);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				// Target already exists, permission denied (read-only target, protected folder), or disk error; Load() will create from defaults
			}
		}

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
				otherProfilesDir = Path.Combine(GetAppDataDirectory(), CONFIG_FOLDER_NAME, PROFILES_FOLDER_NAME);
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

			// 4. EveOPlus profiles: %LOCALAPPDATA%\Eve-O Preview\Profiles\*\EVE-O Preview.json
			string localAppData = GetLocalAppDataDirectory();
			string[] candidateRoots = new[]
			{
				Path.Combine(localAppData, "Eve-O Preview", PROFILES_FOLDER_NAME),
				Path.Combine(localAppData, CONFIG_FOLDER_NAME, PROFILES_FOLDER_NAME)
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
