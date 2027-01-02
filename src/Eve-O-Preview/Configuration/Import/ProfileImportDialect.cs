using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static class ProfileImportDialect
	{
		public const string EveO = "EVE-O";
		// A file of EveO's shape that EVE-BridgeView wrote: Detect gives EveO for both, and the reader tells them apart by the version stamp
		public const string EveBridgeView = "EVE-BridgeView";
		public const string OlderEveO = "Older EVE-O";
		public const string EveOPlus = "EveOPlus";
		public const string EveX = "EVE-X / MultiPreview";
		// A file of EveX's shape that EVE MultiPreview wrote: Detect gives EveX for both, and the reader tells them apart
		public const string EveMultiPreview = "EVE MultiPreview";
		public const string EveApm = "EVE-APM";
		public const string EveMaj = "EVE-Maj";

		// The value of the "app" key EVE-Maj Preview writes in each profile and asks for when it reads one
		private const string EveMajApp = "eve-maj-preview";

		// EVE-Maj Preview's file of its own settings, and keys of it, its early versions' too. It has no "app" key; two of the keys together
		// are that file under any name, one is under its own name
		private const string EveMajAppSettingsFile = "global.settings.json";

		private static readonly string[] EveMajAppSettingsKeys = new[]
		{
			"lastUsedProfile",
			"protocolLinks",
			"cpuPriority",
			"profileSwitchHotkeys",
			"logNameKey",
			"logLevel",
			"advancedMode"
		};

		private static readonly string[] EveOPlusSignatures = new[]
		{
			"TitleFontSettings",
			"PreviewApplications",
			"FpsLimiterSettings",
			"AudioMuteSettings",
			"ThumbnailRegions",
			"ClientRegionAssignments",
			"IncludeLoginClients",
			"CycleLoginClientsHotkey",
			"UiAccentColor",
			"EnableAutomaticCpuAffinity",
			"MinimizeAllClientsHotkey",
			"ToggleHideActiveClientsHotkey"
		};

		// The refusal of a file that holds nothing any reader knows
		internal const string NoKnownKeysReason = "Not an EVE-O profile (no known configuration keys found).";

		public static bool Detect(JObject root, string sourcePath, out string dialect, out string refusalReason)
		{
			dialect = null;
			refusalReason = null;

			if (root == null || !root.HasValues)
			{
				refusalReason = "Not an EVE-O profile (no configuration data found).";
				return false;
			}

			// 0. Detect EVE-X / MultiPreview dialect by shape
			if (root["global_Settings"] != null && root["_Profiles"] != null)
			{
				dialect = EveX;
				return true;
			}

			// 0b. Detect EVE-Maj by the name it writes in its profiles, and refuse its app settings (before step 1, which goes by the file's name)
			if (root["app"] is JValue app && app.Type == JTokenType.String && string.Equals(app.Value<string>(), EveMajApp, StringComparison.Ordinal))
			{
				dialect = EveMaj;
				return true;
			}

			string fileName = !string.IsNullOrEmpty(sourcePath) ? Path.GetFileName(sourcePath) : "";
			int eveMajKeys = EveMajAppSettingsKeys.Count(key => root[key] != null);
			if (eveMajKeys >= 2 || (eveMajKeys == 1 && fileName.Equals(EveMajAppSettingsFile, StringComparison.OrdinalIgnoreCase)))
			{
				refusalReason = "EVE-Maj app settings, not a profile";
				return false;
			}

			// 1. Refuse EveOPlus global app settings files
			if (fileName.Equals("EVE-O Preview.settings.json", StringComparison.OrdinalIgnoreCase) ||
				fileName.EndsWith(".settings.json", StringComparison.OrdinalIgnoreCase))
			{
				refusalReason = "EveOPlus app settings, not a profile";
				return false;
			}

			if ((root["ProfilesDirectory"] != null || root["GeneralSettings"] != null) &&
				root["ThumbnailSize"] == null && root["ThumbnailsOpacity"] == null && root["CycleGroups"] == null)
			{
				refusalReason = "EveOPlus app settings, not a profile";
				return false;
			}

			// 2. Detect EveOPlus dialect by shape
			if (root["CycleGroups"] is JArray groupsArr)
			{
				foreach (JToken item in groupsArr)
				{
					if (item is JObject gObj)
					{
						if (gObj["Description"] != null)
						{
							dialect = EveOPlus;
							return true;
						}

						if (gObj["ClientsOrder"] is JObject orderObj)
						{
							foreach (JProperty p in orderObj.Properties())
							{
								if (int.TryParse(p.Name, out _))
								{
									dialect = EveOPlus;
									return true;
								}
							}
						}
					}
				}
			}

			foreach (string sig in EveOPlusSignatures)
			{
				if (root[sig] != null)
				{
					dialect = EveOPlus;
					return true;
				}
			}

			// 3. Detect Older EVE-O single file dialect
			bool hasLegacyCycleGroup = false;
			for (int i = 1; i <= 5; i++)
			{
				if (root[$"CycleGroup{i}ForwardHotkeys"] != null ||
					root[$"CycleGroup{i}BackwardHotkeys"] != null ||
					root[$"CycleGroup{i}ClientsOrder"] != null)
				{
					hasLegacyCycleGroup = true;
					break;
				}
			}

			if (hasLegacyCycleGroup && root["CycleGroups"] == null)
			{
				dialect = OlderEveO;
				return true;
			}

			// 4. Detect the EVE-O / Proopai 8.0.2.29+ dialect
			bool hasKnownKey = false;
			foreach (JProperty property in root.Properties())
			{
				if (ProfileImportSections.TryGetSection(property.Name, out _) || ProfileImportSections.IsRetiredKey(property.Name))
				{
					hasKnownKey = true;
					break;
				}
			}

			if (hasKnownKey)
			{
				dialect = EveO;
				return true;
			}

			refusalReason = NoKnownKeysReason;
			return false;
		}

		private static readonly string[] EveApmSections = new[]
		{
			"thumbnail",
			"ui",
			"window",
			"position",
			"overlay",
			"characterHotkeys",
			"cycleGroups",
			"clientWindowRects",
			"thumbnailPositions",
			"thumbnailSizes",
			"characterBorderColors",
			"thumbnailCustomNames",
			"hotkeys"
		};

		public static bool DetectEveApm(QtIniReader reader, string sourcePath, out string dialect, out string refusalReason)
		{
			dialect = null;
			refusalReason = null;

			if (reader == null)
			{
				refusalReason = "Not an EVE-O profile (no configuration data found).";
				return false;
			}

			string fileName = !string.IsNullOrEmpty(sourcePath) ? Path.GetFileName(sourcePath) : "";

			// Refuse EVE-APM global settings file
			if (fileName.Equals("settings.global.ini", StringComparison.OrdinalIgnoreCase))
			{
				refusalReason = "EVE-APM app settings, not a profile";
				return false;
			}

			bool hasConfigVersion = reader.TryGetString("config", "version", out _) ||
				reader.TryGetString("", "config/version", out _);

			bool hasApmSection = false;
			foreach (string sec in EveApmSections)
			{
				if (reader.HasSection(sec))
				{
					hasApmSection = true;
					break;
				}
			}

			if (reader.HasSection("global") && !hasApmSection)
			{
				refusalReason = "EVE-APM app settings, not a profile";
				return false;
			}

			if (hasConfigVersion || hasApmSection)
			{
				dialect = EveApm;
				return true;
			}

			refusalReason = NoKnownKeysReason;
			return false;
		}
	}
}
