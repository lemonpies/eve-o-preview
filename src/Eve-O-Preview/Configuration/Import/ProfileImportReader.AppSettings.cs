using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	// The Permissions section's reading: the app-settings file of an EVE-O Preview configuration
	public static partial class ProfileImportReader
	{
		// The file EVE-O Preview keeps its app-wide settings in (ConfigurationStorage's APP_SETTINGS_NAME)
		internal const string AppSettingsFileName = "EVE-O-Preview.app-settings";

		// Read, with the answers the player has now: an EVE-O Preview configuration brings the app-wide answers of the app-settings file
		// beside it (for a folder, in the folder itself; for a file in a Profiles folder, also in that folder's parent, where EVE-O keeps
		// it) as the Permissions section. Only a refusal is carried: an answer that disables (the update check off, the game log features
		// disabled, the name lookup off) is Changed where it differs from the player's and Kept where it doesn't, and an answer that
		// allows is Dropped and changes nothing, as nothing but the player's own answer turns a feature on. Another manager's file, or no
		// app-settings file that reads: the report as Read gives it
		public static ProfileImportReport Read(string sourcePath, IReadOnlyDictionary<string, bool> currentPermissions)
		{
			ProfileImportReport report = Read(sourcePath);
			if (!report.IsValidProfile || currentPermissions == null || !IsEveOPreviewImport(report))
			{
				return report;
			}

			Dictionary<string, bool> imported = ReadAppSettingsPermissions(sourcePath);
			List<ProfileImportEntry> kept = new List<ProfileImportEntry>();
			List<ProfileImportEntry> changed = new List<ProfileImportEntry>();
			List<ProfileImportEntry> dropped = new List<ProfileImportEntry>();
			foreach (string key in ProfileImportSections.PermissionKeys)
			{
				if (!imported.TryGetValue(key, out bool value) || !currentPermissions.TryGetValue(key, out bool current))
				{
					continue;
				}

				if (value == ProfileImportSections.PermissionAllowValue(key))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Permissions, key, ImportEntryKind.Dropped, null, value.ToString(), "allowing not carried", AppSettingsFileName));
				}
				else if (value == current)
				{
					kept.Add(new ProfileImportEntry(ProfileImportSection.Permissions, key, ImportEntryKind.Kept, null, value.ToString(), null, null));
				}
				else
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.Permissions, key, ImportEntryKind.Changed, current.ToString(), value.ToString(), "app setting", AppSettingsFileName));
				}
			}

			return (kept.Count + changed.Count + dropped.Count == 0) ? report : report.WithPermissions(kept, changed, dropped);
		}

		// An EVE-O Preview configuration, or a folder holding one: EVE-X, EVE MultiPreview, EVE-APM and EVE-O Plus keep no such file
		private static bool IsEveOPreviewImport(ProfileImportReport report)
		{
			bool IsEveO(string dialect) => dialect == ProfileImportDialect.Heavy || dialect == ProfileImportDialect.OlderEveO;
			return IsEveO(report.Dialect) || report.AvailableProfiles.Any(p => IsEveO(report.GetReportForProfile(p).Dialect));
		}

		// The answers of the app-settings file beside the picked file (in the picked folder, or one folder up from a Profiles folder),
		// those that are true or false. None for a file that is missing, in EVE's own folders or a link into them, over the size limit,
		// or unreadable: the import goes on without them
		private static Dictionary<string, bool> ReadAppSettingsPermissions(string sourcePath)
		{
			Dictionary<string, bool> values = new Dictionary<string, bool>(StringComparer.Ordinal);
			try
			{
				string folder = Directory.Exists(sourcePath) ? sourcePath : Path.GetDirectoryName(Path.GetFullPath(sourcePath));
				string path = Path.Combine(folder, AppSettingsFileName);
				string trimmed = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
				if (!File.Exists(path) && string.Equals(Path.GetFileName(trimmed), "Profiles", StringComparison.OrdinalIgnoreCase))
				{
					// EVE-O keeps its profiles in a Profiles folder and the app settings in the folder above it: one hop, that one name
					string parent = Path.GetDirectoryName(trimmed);
					if (!string.IsNullOrEmpty(parent))
					{
						path = Path.Combine(parent, AppSettingsFileName);
					}
				}

				if ((EveFolderRefusal(path) != null) || !File.Exists(path) || (new FileInfo(path).Length > MaxFileSizeBytes))
				{
					return values;
				}

				JObject root = JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
				foreach (string key in ProfileImportSections.PermissionKeys)
				{
					JToken token = root.GetValue(key, StringComparison.OrdinalIgnoreCase);
					if (token != null && token.Type == JTokenType.Boolean)
					{
						values[key] = token.Value<bool>();
					}
				}
			}
			// A file that can't be read (locked, access denied, a link that loops) or is not a JSON object: no answers, as with no file
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException || ex is JsonException)
			{
				values.Clear();
			}

			return values;
		}
	}
}
