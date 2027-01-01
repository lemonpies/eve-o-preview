using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;

namespace EveOPreview.Configuration.Implementation
{
	// The move to the new name: up to 9.0.0 the folder in %APPDATA% was "EVE-O Preview", and it is "EVE-BridgeView" since. The first start
	// of the new name copies the old folder's contents to the new one. The old folder is only read: it stays as it was, so an older copy
	// started later still finds its own settings there
	sealed partial class ConfigurationStorage
	{
		// The name of the folder in %APPDATA% up to 9.0.0
		internal const string LEGACY_CONFIG_FOLDER_NAME = "EVE-O Preview";

		// The profiles are gathered here first, next to the Profiles folder they become. A start that ended half-way leaves it, and the
		// next start writes its files again
		internal const string INCOMING_PROFILES_FOLDER_NAME = "Profiles.incoming";

		private static string LegacyConfigDirectory(string configDirectory)
		{
			return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configDirectory)), LEGACY_CONFIG_FOLDER_NAME);
		}

		// For a start that keeps its profiles in AppData, before anything creates the Profiles folder there: with no Profiles folder under
		// the new name and one under the old, the old folder's contents are copied. The Profiles folder comes last and in one step, so it
		// never holds half a copy, and a folder already there is never added to. false: old profiles are there and did not come along
		private static bool BringInLegacyFolder(string profilesDirectory)
		{
			try
			{
				string configDirectory = Path.GetDirectoryName(Path.GetFullPath(profilesDirectory));
				string legacyDirectory = LegacyConfigDirectory(configDirectory);
				string legacyProfiles = Path.Combine(legacyDirectory, PROFILES_FOLDER_NAME);
				if (Directory.Exists(profilesDirectory) || File.Exists(profilesDirectory) || !Directory.Exists(legacyProfiles))
				{
					return true;
				}

				Directory.CreateDirectory(configDirectory);
				CopyLegacyExtras(legacyDirectory, configDirectory);
				if (!TryCopyLegacyProfiles(legacyProfiles, Path.Combine(configDirectory, INCOMING_PROFILES_FOLDER_NAME), profilesDirectory))
				{
					return false;
				}

				LogRow("note", $"the settings of {legacyDirectory} were copied to {configDirectory}; the old folder was left as it was");
				return true;
			}
			// The old folder can't be read or the new one can't be made: this start goes on without the old settings, and the first start
			// offers the old profiles (FindConfigOfNineOrNewer)
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				LogRow("error", $"the settings under the old name were not copied for {profilesDirectory}: {ex.GetType().Name}: {ex.Message}");
				return false;
			}
		}

		// The app settings are in AppData for a portable copy too, whose profiles stay next to the exe and whose old folder may hold no
		// Profiles: without them the player's answers (the game log features and the name lookup switched off) would be gone. So they come
		// along at every start that finds none under the new name. Returns the old file when it is there and could not be copied (a lock):
		// its answers then count as refused and nothing is written under the new name until the copy is made (_oldSettingsLeftBehind).
		// tell: a failed copy gets its row; the tries after the start's, every save being one, add none
		private static string BringInLegacyAppSettings(string configDirectory, bool tell)
		{
			string source = Path.Combine(LegacyConfigDirectory(configDirectory), APP_SETTINGS_NAME);
			string destination = Path.Combine(configDirectory, APP_SETTINGS_NAME);
			if (!File.Exists(source) || File.Exists(destination))
			{
				return null;
			}

			try
			{
				Directory.CreateDirectory(configDirectory);
				AtomicFile.Copy(source, destination, false);
				return null;
			}
			// A locked file, a full disk, or an AppData folder that can't be written: the old file stays the player's answers
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				if (tell)
				{
					LogRow("error", $"{source} was not copied to {destination}, so nothing is written there until it is: {ex.GetType().Name}: {ex.Message}");
				}

				return source;
			}
		}

		// Everything of the old folder but its profiles and its app settings, which have a copy of their own (BringInLegacyAppSettings): the
		// logs, the priority ledger and the animation marker. A file that can't be copied is left out and named in the log
		private static void CopyLegacyExtras(string legacyDirectory, string configDirectory)
		{
			foreach (string source in LegacyFiles(legacyDirectory))
			{
				string relative = Path.GetRelativePath(legacyDirectory, source);
				if (!relative.StartsWith(PROFILES_FOLDER_NAME + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
					&& !string.Equals(relative, APP_SETTINGS_NAME, StringComparison.OrdinalIgnoreCase))
				{
					string destination = Path.Combine(configDirectory, relative);
					Directory.CreateDirectory(Path.GetDirectoryName(destination));
					if (!File.Exists(destination))
					{
						TryCopyLegacyFile(source, destination);
					}
				}
			}
		}

		private static bool TryCopyLegacyProfiles(string legacyProfiles, string incoming, string profilesDirectory)
		{
			try
			{
				Directory.CreateDirectory(incoming);
				foreach (string source in LegacyFiles(legacyProfiles))
				{
					string destination = Path.Combine(incoming, Path.GetRelativePath(legacyProfiles, source));
					Directory.CreateDirectory(Path.GetDirectoryName(destination));
					AtomicFile.Copy(source, destination, true);
				}

				Directory.Move(incoming, profilesDirectory);
				return true;
			}
			// A locked profile or a full disk: no half set of profiles is used. What was gathered goes, and the first start offers the old
			// profiles instead
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				LogRow("error", $"the profiles of {legacyProfiles} were not copied: {ex.GetType().Name}: {ex.Message}");
				TryDeleteIncoming(incoming);
				return false;
			}
		}

		private static void TryDeleteIncoming(string incoming)
		{
			try
			{
				if (Directory.Exists(incoming))
				{
					Directory.Delete(incoming, true);
				}
			}
			// A copied file held by a scanner: the folder of copies stays, which no start reads
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				LogRow("error", $"the folder {incoming} could not be removed: {ex.GetType().Name}: {ex.Message}");
			}
		}

		private static void TryCopyLegacyFile(string source, string destination)
		{
			try
			{
				AtomicFile.Copy(source, destination, false);
			}
			// A locked file or a full disk: this one file is missing under the new name, the rest still comes along
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				LogRow("error", $"{source} was not copied to {destination}: {ex.GetType().Name}: {ex.Message}");
			}
		}

		// Links are not followed: one could lead out of the folder, or back into it
		private static List<string> LegacyFiles(string folder)
		{
			EnumerationOptions options = new EnumerationOptions
			{
				RecurseSubdirectories = true,
				IgnoreInaccessible = false,
				AttributesToSkip = FileAttributes.ReparsePoint
			};
			return Directory.EnumerateFiles(folder, "*", options).ToList();
		}
	}
}
