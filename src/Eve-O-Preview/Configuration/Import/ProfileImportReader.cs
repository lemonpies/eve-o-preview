using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
		// EVE's process name, as the system process list gives it (the default ExecutablesToPreview names it too). A build
		// for the test suite replaces both with the test client's, so it treats the test clients as EVE clients here too
		internal const string EVE_PROCESS_NAME = Services.Implementation.EveProcess.Name;

		internal static readonly JsonSerializerSettings SerializerSettings = ProfileImportHelpers.SerializerSettings;

		private static readonly JsonObjectContract Contract =
			(JsonObjectContract)new DefaultContractResolver().ResolveContract(typeof(ThumbnailConfiguration));

		// 16 MB limit (Finding 12): the one limit of ProfileFileReader, which the files beside the profiles are read with
		internal const long MaxFileSizeBytes = ProfileFileReader.MaxFileBytes;

		// The most *.ini files of a picked folder that are read (security pass 4, SS2)
		internal const int MaxFolderIniFiles = 100;

		// The most *.json files of a picked folder that are read, for the same reason
		internal const int MaxFolderJsonFiles = 100;

		internal const string NoFolderProfilesReason = "No profile files found in the folder: looked for EVE-O Preview, EVE-X and EVE MultiPreview .json files and EVE-APM .ini files, in the folder and in its Profiles subfolder.";

		public static ProfileImportReport Read(string sourcePath)
		{
			if (string.IsNullOrWhiteSpace(sourcePath))
			{
				return new ProfileImportReport(sourcePath, false, "Could not read file: path cannot be empty.", null, null, null, null);
			}

			// The pick is read wherever it lies, EVE's folders included, read only
			try
			{
				if (Directory.Exists(sourcePath))
				{
					return ReadDirectory(sourcePath);
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) // Unreadable directory or access denied (an invalid path is not a directory: Directory.Exists gives false, and the file read below refuses it)
			{
				return new ProfileImportReport(sourcePath, false, "Could not read file: " + ex.Message, null, null, null, null);
			}

			string content;
			try
			{
				FileInfo info = new FileInfo(sourcePath);
				if (info.Length > MaxFileSizeBytes)
				{
					return new ProfileImportReport(sourcePath, false, $"File exceeds maximum allowed size ({MaxFileSizeBytes / (1024 * 1024)} MB).", null, null, null, null);
				}

				content = ProfileImportHelpers.ReadSharedText(sourcePath);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) // Missing, locked, invalid or inaccessible source file during size check or read
			{
				return new ProfileImportReport(sourcePath, false, "Could not read file: " + ex.Message, null, null, null, null);
			}

			string ext = string.Empty;
			try
			{
				ext = Path.GetExtension(sourcePath);
			}
			catch (Exception ex) when (ex is ArgumentException) // Invalid characters in path string during extension check
			{
				return new ProfileImportReport(sourcePath, false, "Could not read file: " + ex.Message, null, null, null, null);
			}

			if (ext.Equals(".ini", StringComparison.OrdinalIgnoreCase) || LooksLikeIni(content))
			{
				return ReadEveApm(content, sourcePath);
			}

			return ReadJson(content, sourcePath);
		}

		// The file EVE-O Preview keeps its app-wide settings in (ConfigurationStorage's APP_SETTINGS_NAME)
		internal const string AppSettingsFileName = "EVE-O-Preview.app-settings";

		// Read, with the answers the player has now: an EVE-O Preview configuration brings the app-wide answers of the app-settings file beside it (for a
		// folder, in the folder itself; for a file in a Profiles folder, also in that folder's parent, where EVE-O keeps it) as the Permissions section. Only a
		// refusal is carried: an answer that disables (the update check off, the game log features disabled, or an older file's lookup off) is Changed where it
		// differs from the player's and Kept where it doesn't, and an answer that allows and differs from the player's is Dropped and changes nothing, as
		// nothing but the player's own answer turns a feature on. Another manager's file, or no app-settings file that reads: the report as Read gives it
		public static ProfileImportReport Read(string sourcePath, IReadOnlyDictionary<string, bool> currentPermissions)
		{
			ProfileImportReport report = Read(sourcePath);
			if (!report.IsValidProfile || currentPermissions == null || !IsEveOPreviewImport(report))
			{
				return report;
			}

			Dictionary<string, bool> imported = ProfileImportSections.ReadPermissionAnswers(sourcePath);
			List<ProfileImportEntry> kept = new List<ProfileImportEntry>();
			List<ProfileImportEntry> changed = new List<ProfileImportEntry>();
			List<ProfileImportEntry> dropped = new List<ProfileImportEntry>();
			foreach (string key in ProfileImportSections.PermissionKeys)
			{
				if (!imported.TryGetValue(key, out bool value) || !currentPermissions.TryGetValue(key, out bool current))
				{
					continue;
				}

				// An answer the player already has changes nothing, allowing or not: Kept. Only an allowing answer that differs is dropped
				if (value == current)
				{
					kept.Add(new ProfileImportEntry(ProfileImportSection.Permissions, key, ImportEntryKind.Kept, null, value.ToString(), null, null));
				}
				else if (value == ProfileImportSections.PermissionAllowValue(key))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Permissions, key, ImportEntryKind.Dropped, null, value.ToString(), "allowing not carried", AppSettingsFileName));
				}
				else
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.Permissions, key, ImportEntryKind.Changed, current.ToString(), value.ToString(), "app setting", AppSettingsFileName));
				}
			}

			return (kept.Count + changed.Count + dropped.Count == 0) ? report : report.WithPermissions(kept, changed, dropped);
		}

		// Only the cycle groups of a file: read as the profile import reads it (the same checks, the same placeholders and empty groups
		// dropped, the same keys and members), and taken from the configuration the import would build with its Cycle groups and hotkeys
		// section alone. A file of several profiles gives those of its default profile. null: the file can't be read as a configuration, and
		// refusalReason says why, refusalLine the line of the error where the reader knows it (0: none; B26); an empty list: it holds no
		// cycle group. Nothing is changed either way
		public static IReadOnlyList<CycleGroupConfiguration> ReadCycleGroups(string sourcePath, out string refusalReason)
		{
			return ProfileImportReader.ReadCycleGroups(sourcePath, out refusalReason, out _);
		}

		public static IReadOnlyList<CycleGroupConfiguration> ReadCycleGroups(string sourcePath, out string refusalReason, out int refusalLine)
		{
			return ProfileImportReader.ReadCycleGroups(sourcePath, out refusalReason, out refusalLine, out _);
		}

		// programs: the file's records of other programs, whose legacy titles the groups may hold (LegacyWindowTitles.TakeMembers); never null
		public static IReadOnlyList<CycleGroupConfiguration> ReadCycleGroups(string sourcePath, out string refusalReason, out int refusalLine, out IReadOnlyList<OtherProgramConfiguration> programs)
		{
			programs = Array.Empty<OtherProgramConfiguration>();
			ProfileImportReport report = Read(sourcePath);
			if (!report.IsValidProfile)
			{
				refusalReason = report.RefusalReason;
				refusalLine = report.RefusalLine;
				return null;
			}

			refusalReason = null;
			refusalLine = 0;
			ProfileImportReport profile = report.GetReportForProfile(report.DefaultProfileName);
			ThumbnailConfiguration config = profile.CreateConfiguration(new HashSet<ProfileImportSection> { ProfileImportSection.CycleAndHotkeys });
			// The programs are in another section, and only with the groups beside them do they have the groups' titles
			programs = profile.CreateConfiguration(new HashSet<ProfileImportSection> { ProfileImportSection.CycleAndHotkeys, ProfileImportSection.Behaviour })
				.OtherPrograms ?? new List<OtherProgramConfiguration>();
			return (config.CycleGroups ?? new List<CycleGroupConfiguration>()).Where(group => group != null).ToList();
		}

		// An EVE-BridgeView or EVE-O Preview configuration, or a folder holding one: EVE-X, EVE MultiPreview, EVE-APM and EVE-O Plus keep no such file
		private static bool IsEveOPreviewImport(ProfileImportReport report)
		{
			bool IsEveO(string dialect) => dialect == ProfileImportDialect.EveO || dialect == ProfileImportDialect.EveBridgeView || dialect == ProfileImportDialect.OlderEveO;
			return IsEveO(report.Dialect) || report.AvailableProfiles.Any(p => IsEveO(report.GetReportForProfile(p).Dialect));
		}

		// A font size read as a number, for the shapes that read it by type (EVE-X, the Proopai integer): the size clamped to the
		// importer's limits, and 12 for one that is infinite, NaN or not above 0, so no Font is built with a size GDI+ refuses
		internal static float ImportedFontSizeOrDefault(double number)
		{
			return ProfileImportHelpers.TryImportedFontSize(number, out float size) ? size : ProfileImportHelpers.DefaultImportedFontSize;
		}

		private static bool LooksLikeIni(string text)
		{
			if (string.IsNullOrWhiteSpace(text)) return false;
			string trimmed = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
			if (trimmed.StartsWith("{")) return false;
			if (trimmed.StartsWith("[") || trimmed.StartsWith(";") || trimmed.StartsWith("#")) return true;
			if (trimmed.StartsWith("config/", StringComparison.OrdinalIgnoreCase)) return true;
			return false;
		}

		public static ProfileImportReport ReadJson(string json, string sourcePath = "")
		{
			if (string.IsNullOrWhiteSpace(json))
			{
				return new ProfileImportReport(sourcePath, false, "File is empty.", null, null, null, null);
			}

			// Strip UTF-8 BOM if present
			if (json.Length > 0 && json[0] == '\uFEFF')
			{
				json = json.Substring(1);
			}

			if (LooksLikeIni(json))
			{
				return ReadEveApm(json, sourcePath);
			}

			JObject root;
			List<ProfileImportEntry> brokenSettings;
			JsonReaderException syntaxError;
			try
			{
				// A property with a syntax error is cut out and reported, up to 10 of them (ProfileImportReader.BrokenSettings.cs)
				root = LoadRootSkippingBrokenSettings(json, out brokenSettings, out syntaxError);
			}
			catch (Exception ex) when (ex is JsonException || ex is IOException || ex is FormatException || ex is InvalidCastException) // Malformed JSON syntax
			{
				if (LooksLikeIni(json))
				{
					return ReadEveApm(json, sourcePath);
				}
				return RefusedJson(sourcePath, ex);
			}

			if (root == null || !root.HasValues)
			{
				return syntaxError != null
					? RefusedJson(sourcePath, syntaxError)
					: new ProfileImportReport(sourcePath, false, "Not an EVE-O profile (no configuration data found).", null, null, null, null);
			}

			if (!ProfileImportDialect.Detect(root, sourcePath, out string dialect, out string refusalReason))
			{
				// Nothing known is left once the broken property is cut out (EVE-X keeps all its profiles in one): the syntax error is the reason
				if (syntaxError != null && refusalReason == ProfileImportDialect.NoKnownKeysReason)
				{
					return RefusedJson(sourcePath, syntaxError);
				}

				return new ProfileImportReport(sourcePath, false, refusalReason, null, null, null, null, null);
			}

			// EVE-X / MultiPreview has a dedicated multi-profile reader
			if (dialect == ProfileImportDialect.EveX)
			{
				return ReadEveX(root, sourcePath).WithBrokenSettings(brokenSettings);
			}

			// EVE-Maj Preview has a dedicated reader
			if (dialect == ProfileImportDialect.EveMaj)
			{
				return ReadEveMaj(root, sourcePath).WithBrokenSettings(brokenSettings);
			}

			// The program's own file, by the name it had when it last saved it. Read here: step 1 takes the stamp out
			if (dialect == ProfileImportDialect.EveO && AppVersionStamp.IsBridgeView(AppVersionStamp.Of(root)))
			{
				dialect = ProfileImportDialect.EveBridgeView;
			}

			List<ProfileImportEntry> kept = new List<ProfileImportEntry>();
			List<ProfileImportEntry> changed = new List<ProfileImportEntry>();
			List<ProfileImportEntry> dropped = new List<ProfileImportEntry>();

			// Step 0: Convert dialect-specific shapes (e.g. EveOPlus) to EVE-O's shape
			if (dialect == ProfileImportDialect.EveOPlus)
			{
				ConvertEveOPlus(root, kept, changed, dropped);
			}

			// Step 0b: the fixed cycle groups of an older EVE-O (CycleGroup1..5) become CycleGroups, which step 1 then checks.
			// After EveOPlus's conversion, which reads a CycleGroups list in its own order-to-title shape
			bool legacyCycleGroupsConverted = ConvertLegacyCycleGroups(root, dropped);
			RaiseConfigVersion(root);

			// Step 1: Pre-process root for retired/unknown keys, legacy renames, placeholders, and hotkeys
			PreProcessRoot(root, kept, changed, dropped);

			// Step 2: Per-key scratch populate to drop unparseable values
			foreach (JProperty prop in root.Properties().ToList())
			{
				ThumbnailConfiguration scratch = new ThumbnailConfiguration();
				JObject singleProp = new JObject(new JProperty(prop.Name, prop.Value));
				try
				{
					JsonConvert.PopulateObject(singleProp.ToString(Formatting.None), scratch, SerializerSettings);
				}
				// Serializer or TypeConverter failure (e.g. invalid color string, malformed enum or number) drops key as unparseable
				catch (Exception ex) when (ex is JsonException || ex is NotSupportedException || ex is ArgumentException)
				{
					ProfileImportSections.TryGetSection(prop.Name, out ProfileImportSection sec);
					dropped.Add(new ProfileImportEntry(sec, prop.Name, ImportEntryKind.Dropped, prop.Value?.ToString(Formatting.None), null, "unparseable", "invalid or unparseable format"));
					prop.Remove();
				}
			}

			// Step 3: Populate rawConfig (pre-restrictions) and restrictedConfig (post-restrictions)
			ThumbnailConfiguration rawConfig = new ThumbnailConfiguration();
			JsonConvert.PopulateObject(root.ToString(Formatting.None), rawConfig, SerializerSettings);

			ThumbnailConfiguration restrictedConfig = new ThumbnailConfiguration();
			JsonConvert.PopulateObject(root.ToString(Formatting.None), restrictedConfig, SerializerSettings);
			restrictedConfig.ApplyRestrictions();
			rawConfig.BringOtherProgramsUpToDate(restrictedConfig.GetClientSettingTitles());

			// Step 4: Import-only clamp for per-client thumbnail sizes
			ProfileImportHelpers.ClampPerClientSizes(restrictedConfig.PerClientThumbnailSize, kept, changed);

			// Step 5: Compare values before and after ApplyRestrictions() to record Kept vs Changed
			CompareProperties(root, rawConfig, restrictedConfig, legacyCycleGroupsConverted, kept, changed);

			// A licence key's value is never listed (the settings cut out of a broken file leave it out themselves)
			HideLicenceKey(kept);
			HideLicenceKey(changed);
			HideLicenceKey(dropped);

			// Step 6: Factory lambda for building final configuration based on enabled sections
			Func<ISet<ProfileImportSection>, ThumbnailConfiguration> factory = ProfileImportHelpers.CreateFilteredConfigFactory(root);

			return new ProfileImportReport(sourcePath, true, null, dialect, kept, changed, dropped, factory).WithBrokenSettings(brokenSettings);
		}

		private static void PreProcessRoot(
			JObject root,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			// 1. Retired and unknown keys
			foreach (JProperty prop in root.Properties().ToList())
			{
				// The version stamps of the EVE-O that saved and created the file are no setting: they are not carried over, and they are not dropped keys either
				if (prop.Name == AppVersionStamp.KeyName || prop.Name == AppVersionStamp.CreatedByKeyName)
				{
					prop.Remove();
					continue;
				}

				if (ProfileImportSections.IsRetiredKey(prop.Name))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, prop.Name, ImportEntryKind.Dropped, prop.Value?.ToString(Formatting.None), null, "retired", "key is retired in EVE-BridgeView"));
					prop.Remove();
					continue;
				}

				if (!ProfileImportSections.TryGetSection(prop.Name, out _))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, prop.Name, ImportEntryKind.Dropped, prop.Value?.ToString(Formatting.None), null, "unknown", "unknown configuration key"));
					prop.Remove();
				}
			}

			// 2. Published EVE-O legacy aliases / renames (section 3 & 4.1): CompatibilityMode (Phrynohyas 5.0.0, Proopai 6.0.1.3-8.0.1.x, EveOPlus):
			// renamed to WineCompatibilityMode on Wine/Linux, ignored on Windows
			if (root.Property("CompatibilityMode") != null)
			{
				JToken compatTok = root["CompatibilityMode"];
				root.Remove("CompatibilityMode");
#if LINUX
				if (bool.TryParse(compatTok?.ToString(), out bool compat))
				{
					root["WineCompatibilityMode"] = compat;
					changed.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "CompatibilityMode", ImportEntryKind.Changed, compat.ToString(), compat.ToString(), "renamed", "renamed to WineCompatibilityMode"));
				}
#else
				changed.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "CompatibilityMode", ImportEntryKind.Changed, compatTok?.ToString(), "false", "renamed", "renamed to WineCompatibilityMode (ignored on Windows)"));
#endif
			}

			// PerClientThumbnailSizes (EveOPlus 6.1-10.x, plural): renamed to PerClientThumbnailSize
			if (root.Property("PerClientThumbnailSizes") != null)
			{
				JToken sizesTok = root["PerClientThumbnailSizes"];
				root.Remove("PerClientThumbnailSizes");
				if (root.Property("PerClientThumbnailSize") == null)
				{
					root["PerClientThumbnailSize"] = sizesTok;
				}
				changed.Add(new ProfileImportEntry(ProfileImportSection.PerClient, "PerClientThumbnailSizes", ImportEntryKind.Changed, "PerClientThumbnailSizes", "PerClientThumbnailSize", "renamed", "renamed to PerClientThumbnailSize"));
			}

			// OverlayLabelSize (Proopai 8.0.2.0-8.0.2.28, integer font size): converted to OverlayLabelFont
			if (root.Property("OverlayLabelSize") != null)
			{
				JToken sizeTok = root["OverlayLabelSize"];
				root.Remove("OverlayLabelSize");
				if (int.TryParse(sizeTok?.ToString(), out int fontSize) && fontSize > 0)
				{
					if (root.Property("OverlayLabelFont") == null)
					{
						Font font = new Font(ThumbnailLimits.DefaultFontFamily, ImportedFontSizeOrDefault(fontSize), ThumbnailLimits.DefaultFontStyle);
						root["OverlayLabelFont"] = JToken.FromObject(font);
					}
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "OverlayLabelSize", ImportEntryKind.Changed, sizeTok?.ToString(), $"{fontSize}pt", "converted", "converted OverlayLabelSize into OverlayLabelFont size"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "OverlayLabelSize", ImportEntryKind.Dropped, sizeTok?.ToString(), null, "unparseable", "invalid font size"));
				}
			}

			// ExecutablesToPreview: ensure EVE's process name is kept first, imported names stripped of .exe, unique
			if (root.Property("ExecutablesToPreview") != null)
			{
				JToken execTok = root["ExecutablesToPreview"];
				List<string> rawNames = new List<string>();
				bool isArray = execTok is JArray;
				if (isArray)
				{
					foreach (JToken item in (JArray)execTok)
					{
						rawNames.Add(item?.ToString() ?? "");
					}
				}
				else if (execTok != null && execTok.Type != JTokenType.Null)
				{
					rawNames.Add(execTok.ToString());
				}

				List<string> normalized = NormalizeExecutablesToPreview(rawNames, out List<string> otherNames, out List<string> droppedNames);
				foreach (string droppedName in droppedNames)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "ExecutablesToPreview", ImportEntryKind.Dropped, droppedName, null, "invalid process name", "contains path separators, control characters, or invalid length"));
				}
				bool alreadyNormalized = isArray && rawNames.SequenceEqual(normalized, StringComparer.Ordinal);

				if (!alreadyNormalized)
				{
					root["ExecutablesToPreview"] = JArray.FromObject(normalized);

					if (!changed.Any(e => e.Key == "PreviewApplications" || e.Key == "ExecutablesToPreview"))
					{
						string detail = FormatExecutablesReportDetail(otherNames);
						string oldVal = isArray ? string.Join(", ", rawNames) : (execTok?.ToString() ?? "null");
						changed.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "ExecutablesToPreview", ImportEntryKind.Changed, oldVal, string.Join(", ", normalized), "converted", detail));
					}
				}
			}

			// 3. Dictionary collections: placeholders, hotkeys, sizes, and per-entry reporting
			foreach (JProperty prop in root.Properties().ToList())
			{
				if (prop.Value is JObject dictObj)
				{
					// A font or a component's place: one value, which CompareProperties lists
					if (!IsPerClientList(prop.Name))
					{
						continue;
					}

					ProfileImportSections.TryGetSection(prop.Name, out ProfileImportSection sec);
					foreach (JProperty child in dictObj.Properties().ToList())
					{
						string client = child.Name;
						if (ProfileImportSections.IsSamplePlaceholder(client))
						{
							child.Remove();
							dropped.Add(new ProfileImportEntry(sec, $"{prop.Name}[{client}]", ImportEntryKind.Dropped, child.Value?.ToString(Formatting.None), null, "placeholder", "sample placeholder skipped"));
							continue;
						}

						if (prop.Name == "ClientHotkey")
						{
							string raw = child.Value?.ToString();
							if (!ProfileImportHelpers.TryHotkeyOf(raw, null, out _, out string formatted, out string refusal))
							{
								child.Remove();
								string reason = refusal != null ? "refused" : "unparseable";
								string detail = refusal ?? $"unparseable hotkey '{raw}'";
								dropped.Add(new ProfileImportEntry(sec, $"ClientHotkey[{client}]", ImportEntryKind.Dropped, raw, null, reason, detail));
							}
							else
							{
								if (!string.Equals(raw, formatted, StringComparison.Ordinal))
								{
									child.Value = formatted;
									changed.Add(new ProfileImportEntry(sec, $"ClientHotkey[{client}]", ImportEntryKind.Changed, raw, formatted, "converted", $"normalized hotkey from '{raw}' to '{formatted}'"));
								}
								else
								{
									kept.Add(new ProfileImportEntry(sec, $"ClientHotkey[{client}]", ImportEntryKind.Kept, null, formatted, null, null));
								}
							}
						}
						else if (prop.Name == "PerClientThumbnailSize")
						{
							if (!TryParseSize(child.Value, out _))
							{
								child.Remove();
								dropped.Add(new ProfileImportEntry(sec, $"PerClientThumbnailSize[{client}]", ImportEntryKind.Dropped, child.Value?.ToString(), null, "unparseable", "invalid size format"));
							}
						}
						else
						{
							kept.Add(new ProfileImportEntry(sec, $"{prop.Name}[{client}]", ImportEntryKind.Kept, null, TextOf(child.Value), null, null));
						}
					}
				}
				else if (IsHotkeyListKey(prop.Name) && prop.Value is JArray hotkeysArr)
				{
					ProfileImportSections.TryGetSection(prop.Name, out ProfileImportSection sec);
					CleanHotkeyList(hotkeysArr, sec, prop.Name, kept, changed, dropped);
				}
			}

			// 4. CycleGroups array
			if (root.Property("CycleGroups") != null && root["CycleGroups"] is JArray groupsArr)
			{
				foreach (JToken groupTok in groupsArr.ToList())
				{
					if (groupTok is JObject groupObj)
					{
						string groupName = groupObj["Name"]?.ToString() ?? "CycleGroup";
						if (groupObj["ClientsOrder"] is JObject orderObj)
						{
							foreach (JProperty clientProp in orderObj.Properties().ToList())
							{
								string client = clientProp.Name;
								if (ProfileImportSections.IsSamplePlaceholder(client))
								{
									clientProp.Remove();
									dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ClientsOrder[{client}]", ImportEntryKind.Dropped, clientProp.Value?.ToString(Formatting.None), null, "placeholder", "sample placeholder skipped"));
								}
								else
								{
									kept.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ClientsOrder[{client}]", ImportEntryKind.Kept, null, clientProp.Value?.ToString(), null, null));
								}
							}
						}

						bool hasMembers = (groupObj["ClientsOrder"] is JObject remainingOrder) && remainingOrder.Count > 0;
						if (hasMembers)
						{
							CleanHotkeyList(groupObj["ForwardHotkeys"] as JArray, ProfileImportSection.CycleAndHotkeys, $"{groupName}.ForwardHotkeys", kept, changed, dropped);
							CleanHotkeyList(groupObj["BackwardHotkeys"] as JArray, ProfileImportSection.CycleAndHotkeys, $"{groupName}.BackwardHotkeys", kept, changed, dropped);
						}
						else
						{
							groupObj.Remove();
							dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{groupName}]", ImportEntryKind.Dropped, groupName, null, "empty cycle group dropped", "empty cycle group dropped"));
						}
					}
				}
			}
		}

		// The fixed cycle groups an older EVE-O wrote before the named groups (its single EVE-O-Preview.json, ConfigVersion 1 or
		// none): three keys for each of five groups, CycleGroup1ForwardHotkeys, CycleGroup1BackwardHotkeys, CycleGroup1ClientsOrder
		// and so on. ThumbnailConfiguration still reads them for the load path (MigrateCycleGroupsIfNeeded)
		private const int LegacyCycleGroupCount = 5;

		private static bool HasLegacyCycleGroupKeys(JObject root)
		{
			for (int i = 1; i <= LegacyCycleGroupCount; i++)
			{
				if (root.Property($"CycleGroup{i}ForwardHotkeys") != null ||
					root.Property($"CycleGroup{i}BackwardHotkeys") != null ||
					root.Property($"CycleGroup{i}ClientsOrder") != null)
				{
					return true;
				}
			}

			return false;
		}

		// A file with the fixed cycle groups and no CycleGroups: they become CycleGroups on the root, named "Group 1" to "Group 5"
		// as MigrateCycleGroupsIfNeeded names them, without the empty key entries the old defaults held (as AddLegacyCycleGroup).
		// A group with no member and no key makes no group. PreProcessRoot then checks the members and keys of the others and
		// drops a group without members, as for every import. The 15 keys leave the root and ConfigVersion is 2, so the groups are
		// what is saved. A file with CycleGroups as well is left as it is: CycleGroups is what EVE-O loads from it. Returns whether
		// the groups were converted
		private static bool ConvertLegacyCycleGroups(JObject root, List<ProfileImportEntry> dropped)
		{
			if (root.Property("CycleGroups") != null || !HasLegacyCycleGroupKeys(root))
			{
				return false;
			}

			JArray groups = new JArray();
			for (int i = 1; i <= LegacyCycleGroupCount; i++)
			{
				string name = $"Group {i}";
				JArray forward = TakeLegacyHotkeys(root, $"CycleGroup{i}ForwardHotkeys", dropped);
				JArray backward = TakeLegacyHotkeys(root, $"CycleGroup{i}BackwardHotkeys", dropped);
				JObject order = TakeLegacyClientsOrder(root, $"CycleGroup{i}ClientsOrder", name, dropped);

				if (forward.Count == 0 && backward.Count == 0 && order.Count == 0)
				{
					continue;
				}

				groups.Add(new JObject
				{
					["Name"] = name,
					["ForwardHotkeys"] = forward,
					["BackwardHotkeys"] = backward,
					["ClientsOrder"] = order
				});
			}

			root["CycleGroups"] = groups;
			root["ConfigVersion"] = 2;
			return true;
		}

		// One fixed group's key list, taken off the root: its entries without the empty ones. A value that is no list is dropped
		// as unparseable, as the per-key check (step 2) dropped it before
		private static JArray TakeLegacyHotkeys(JObject root, string key, List<ProfileImportEntry> dropped)
		{
			JArray hotkeys = new JArray();
			JProperty prop = root.Property(key);
			if (prop == null)
			{
				return hotkeys;
			}

			prop.Remove();
			if (prop.Value is JArray list)
			{
				foreach (JToken item in list)
				{
					string text = item.Type == JTokenType.Null ? null : item.ToString();
					if (!string.IsNullOrWhiteSpace(text))
					{
						hotkeys.Add(item.DeepClone());
					}
				}
			}
			else if (prop.Value.Type != JTokenType.Null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, key, ImportEntryKind.Dropped, prop.Value.ToString(Formatting.None), null, "unparseable", "invalid or unparseable format"));
			}

			return hotkeys;
		}

		// One fixed group's members (window title to place in the cycle), taken off the root. A member whose place is no number
		// is dropped on its own; a value that is no object is dropped as unparseable
		private static JObject TakeLegacyClientsOrder(JObject root, string key, string groupName, List<ProfileImportEntry> dropped)
		{
			JObject order = new JObject();
			JProperty prop = root.Property(key);
			if (prop == null)
			{
				return order;
			}

			prop.Remove();
			if (prop.Value is JObject members)
			{
				foreach (JProperty member in members.Properties())
				{
					if (TryReadValue(member.Value, out int place))
					{
						order[member.Name] = place;
					}
					else
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ClientsOrder[{member.Name}]", ImportEntryKind.Dropped, member.Value?.ToString(Formatting.None), null, "unparseable", "the place in the cycle is not a number"));
					}
				}
			}
			else if (prop.Value.Type != JTokenType.Null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, key, ImportEntryKind.Dropped, prop.Value.ToString(Formatting.None), null, "unparseable", "invalid or unparseable format"));
			}

			return order;
		}

		// From here on every root holds its cycle groups as CycleGroups (converted above, its own, or none). A ConfigVersion below
		// 2 would have ApplyRestrictions replace them with the fixed groups' defaults (MigrateCycleGroupsIfNeeded), so it is raised
		// to 2 on the root, which every configuration of this import is built from. A value that can't be read is left to the
		// per-key check, which drops it; the configuration then keeps its own 2
		private static void RaiseConfigVersion(JObject root)
		{
			if (TryReadValue(root["ConfigVersion"], out int version) && version < 2)
			{
				root["ConfigVersion"] = 2;
			}
		}

		private static void CleanHotkeyList(
			JArray arr,
			ProfileImportSection section,
			string contextKey,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (arr == null) return;
			foreach (JToken item in arr.ToList())
			{
				string raw = item.ToString();
				if (!ProfileImportHelpers.TryHotkeyOf(raw, null, out _, out string formatted, out string refusal))
				{
					item.Remove();
					string reason = refusal != null ? "refused" : "unparseable";
					string detail = refusal ?? $"unparseable hotkey '{raw}'";
					dropped.Add(new ProfileImportEntry(section, $"{contextKey}[{raw}]", ImportEntryKind.Dropped, raw, null, reason, detail));
				}
				else
				{
					if (!string.Equals(raw, formatted, StringComparison.Ordinal))
					{
						item.Replace(new JValue(formatted));
						changed.Add(new ProfileImportEntry(section, $"{contextKey}[{raw}]", ImportEntryKind.Changed, raw, formatted, "converted", $"normalized hotkey from '{raw}' to '{formatted}'"));
					}
					else
					{
						kept.Add(new ProfileImportEntry(section, $"{contextKey}[{raw}]", ImportEntryKind.Kept, null, formatted, null, null));
					}
				}
			}
		}

		internal static bool TryReadValue<T>(JToken token, out T value)
		{
			value = default(T);
			if (token == null || token.Type == JTokenType.Null)
			{
				return false;
			}

			try
			{
				value = token.ToObject<T>();
				return true;
			}
			catch (Exception ex) when (ex is JsonException || ex is FormatException || ex is InvalidCastException || ex is OverflowException || ex is ArgumentException) // Protects against type conversion, format, overflow or deserialization errors on malformed property values
			{
				value = default(T);
				return false;
			}
		}

		internal static bool TryReadProperty<T>(JObject parent, string propertyName, ProfileImportSection section, List<ProfileImportEntry> dropped, out T value)
		{
			value = default(T);
			if (parent == null || !parent.TryGetValue(propertyName, out JToken token) || token == null || token.Type == JTokenType.Null)
			{
				return false;
			}

			if (TryReadValue(token, out value))
			{
				return true;
			}

			if (dropped != null)
			{
				dropped.Add(new ProfileImportEntry(section, propertyName, ImportEntryKind.Dropped, token.ToString(Formatting.None), null, "unparseable", "property value could not be parsed"));
			}

			return false;
		}

		private static bool TryParseSize(JToken token, out Size size)
		{
			size = Size.Empty;
			if (token == null) return false;

			try
			{
				size = token.ToObject<Size>();
				return true;
			}
			// SizeConverter or JSON deserialization failure on invalid size format (e.g. non-numeric dimensions)
			catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is NotSupportedException)
			{
				size = Size.Empty;
				return false;
			}
		}

		private static void CompareProperties(
			JObject root,
			ThumbnailConfiguration rawConfig,
			ThumbnailConfiguration restrictedConfig,
			bool legacyCycleGroupsConverted,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed)
		{
			foreach (JProperty prop in root.Properties())
			{
				string key = prop.Name;
				if (key == "PerClientThumbnailSize" || key == "ClientHotkey")
				{
					continue;
				}

				if (IsHotkeyListKey(key))
				{
					continue;
				}

				if (key == "ExecutablesToPreview" && changed.Any(e => e.Key == "ExecutablesToPreview" || e.Key == "PreviewApplications"))
				{
					continue;
				}

				if (prop.Value == null || prop.Value.Type == JTokenType.Null)
				{
					continue;
				}

				if (prop.Value is JObject && IsPerClientList(key))
				{
					continue;
				}

				ProfileImportSections.TryGetSection(key, out ProfileImportSection section);

				if (key == "CycleGroups")
				{
					int count = restrictedConfig.CycleGroups?.Count ?? 0;
					if (legacyCycleGroupsConverted)
					{
						// The one entry of the conversion (step 0b), with the groups that are left after step 1 dropped the empty ones
						changed.Add(new ProfileImportEntry(section, "CycleGroups", ImportEntryKind.Changed, "legacy CycleGroup1..5", $"{count} groups", "converted", "converted legacy cycle groups 1..5 into CycleGroups"));
					}
					else
					{
						kept.Add(new ProfileImportEntry(section, "CycleGroups", ImportEntryKind.Kept, null, $"{count} groups", null, null));
					}
					continue;
				}

				JsonProperty jsonProp = Contract.Properties.GetClosestMatchProperty(key);
				if (jsonProp == null || jsonProp.ValueProvider == null)
				{
					kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, prop.Value.ToString(Formatting.None), null, null));
					continue;
				}

				object rawVal = jsonProp.ValueProvider.GetValue(rawConfig);
				object restrictedVal = jsonProp.ValueProvider.GetValue(restrictedConfig);

				if (key == "ConfigVersion")
				{
					kept.Add(new ProfileImportEntry(section, key, ImportEntryKind.Kept, null, FormatValue(rawVal), null, null));
					continue;
				}

				string rawJson = JsonConvert.SerializeObject(rawVal);
				string restrictedJson = JsonConvert.SerializeObject(restrictedVal);

				bool isChanged = !string.Equals(rawJson, restrictedJson, StringComparison.Ordinal);
				if (isChanged && rawVal is double d1 && restrictedVal is double d2)
				{
					isChanged = Math.Abs(d1 - d2) > 0.0001;
				}

				string rawStr = FormatValue(rawVal);
				string restrictedStr = FormatValue(restrictedVal);

				if (isChanged)
				{
					changed.Add(new ProfileImportEntry(
						section,
						key,
						ImportEntryKind.Changed,
						rawStr,
						restrictedStr,
						"clamped",
						$"clamped from {rawStr} to {restrictedStr}"));
				}
				else
				{
					kept.Add(new ProfileImportEntry(
						section,
						key,
						ImportEntryKind.Kept,
						null,
						restrictedStr,
						null,
						null));
				}
			}
		}

		public const int MaxProcessNameLength = 64;

		internal static bool IsValidProcessName(string name)
		{
			if (string.IsNullOrWhiteSpace(name) || name.Length > MaxProcessNameLength || name == "." || name == "..")
			{
				return false;
			}

			for (int i = 0; i < name.Length; i++)
			{
				char c = name[i];
				if (char.IsControl(c) || c == '\\' || c == '/' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
				{
					return false;
				}
			}

			return true;
		}

		internal static List<string> NormalizeExecutablesToPreview(IEnumerable<string> rawNames, out List<string> otherNames, out List<string> droppedNames)
		{
			List<string> normalized = new List<string> { EVE_PROCESS_NAME };
			otherNames = new List<string>();
			droppedNames = new List<string>();
			// The membership test of the loop below: a list scan per name would take minutes for a file of 100,000 names
			HashSet<string> seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			if (rawNames != null)
			{
				foreach (string raw in rawNames)
				{
					if (string.IsNullOrWhiteSpace(raw))
					{
						continue;
					}

					string name = raw.Trim();
					if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
					{
						name = name.Substring(0, name.Length - 4).Trim();
					}

					if (string.IsNullOrEmpty(name))
					{
						continue;
					}

					if (string.Equals(name, EVE_PROCESS_NAME, StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}

					if (!IsValidProcessName(name))
					{
						droppedNames.Add(raw.Trim());
						continue;
					}

					if (seenNames.Add(name))
					{
						otherNames.Add(name);
						normalized.Add(name);
					}
				}
			}

			return normalized;
		}

		internal static string FormatExecutablesReportDetail(IReadOnlyList<string> otherNames)
		{
			return (otherNames != null && otherNames.Count > 0)
				? $"ExecutablesToPreview: EVE's client kept, plus {string.Join(", ", otherNames)}"
				: "ExecutablesToPreview: EVE's client kept";
		}

		private static bool IsHotkeyListKey(string key)
		{
			return key.EndsWith("Hotkeys", StringComparison.OrdinalIgnoreCase);
		}

		private static string FormatValue(object val)
		{
			if (val == null) return "null";
			if (val is Size s) return $"{s.Width}, {s.Height}";
			if (val is Point p) return $"{p.X}, {p.Y}";
			if (val is Color c) return c.IsNamedColor ? c.Name : $"{c.R},{c.G},{c.B}";
			if (val is Font f) return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{f.FontFamily.Name}, {f.Size}pt");
			if (val is double d) return d.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
			if (val is float fl) return fl.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
			if (val is PartPlace place) return TextOf(place);
			if (val is IEnumerable<OtherProgramConfiguration> programs) return TextOf(programs);
			if (val is IEnumerable<string> list && !(val is string)) return string.Join(", ", list);
			if (val is IFormattable formattable) return formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture);
			return val.ToString();
		}
	}
}
