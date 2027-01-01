using EveOPreview.Configuration.Implementation;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
		private static void ConvertEveOPlus(
			JObject root,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			// 1. Dropped, no equivalent in EVE-O
			const string regionDetail = "screen regions that previews dock into: no equivalent in EVE-BridgeView";
			DropEveOPlusNoEquivalent(root, "ThumbnailRegions", ProfileImportSection.Previews, dropped, regionDetail);
			DropEveOPlusNoEquivalent(root, "ClientRegionAssignments", ProfileImportSection.Previews, dropped, regionDetail);
			DropEveOPlusNoEquivalent(root, "FpsLimiterSettings", ProfileImportSection.Behaviour, dropped);
			DropEveOPlusNoEquivalent(root, "AudioMuteSettings", ProfileImportSection.Behaviour, dropped);
			DropEveOPlusNoEquivalent(root, "UiAccentColor", ProfileImportSection.ColorsAndOverlay, dropped);
			DropEveOPlusNoEquivalent(root, "EnableAutomaticCpuAffinity", ProfileImportSection.Behaviour, dropped);
			DropEveOPlusNoEquivalent(root, "IncludeLoginClients", ProfileImportSection.Behaviour, dropped);
			DropEveOPlusNoEquivalent(root, "CycleLoginClientsHotkey", ProfileImportSection.CycleAndHotkeys, dropped);
			DropEveOPlusNoEquivalent(root, "CycleSkipStyle", ProfileImportSection.CycleAndHotkeys, dropped);
			DropEveOPlusNoEquivalent(root, "SkipStyle", ProfileImportSection.CycleAndHotkeys, dropped);

			// 3. PreviewApplications -> ExecutablesToPreview
			if (root.TryGetValue("PreviewApplications", out JToken previewApps))
			{
				root.Remove("PreviewApplications");
				List<string> rawNames = new List<string>();
				if (previewApps is JArray arr)
				{
					foreach (JToken item in arr)
					{
						string s = item?.ToString();
						if (!string.IsNullOrWhiteSpace(s))
						{
							rawNames.Add(s);
						}
					}
				}
				else if (previewApps != null && previewApps.Type != JTokenType.Null)
				{
					string s = previewApps.ToString();
					if (!string.IsNullOrWhiteSpace(s))
					{
						rawNames.Add(s);
					}
				}

				List<string> normalized = NormalizeExecutablesToPreview(rawNames, out List<string> otherNames, out List<string> droppedNames);
				foreach (string droppedName in droppedNames)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "PreviewApplications", ImportEntryKind.Dropped, droppedName, null, "invalid process name", "contains path separators, control characters, or invalid length"));
				}
				root["ExecutablesToPreview"] = JArray.FromObject(normalized);

				string detail = FormatExecutablesReportDetail(otherNames);
				changed.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "PreviewApplications", ImportEntryKind.Changed, string.Join(", ", rawNames), string.Join(", ", normalized), "converted", detail));
			}

			// 4. Single-string hotkeys to string lists
			if (root.TryGetValue("MinimizeAllClientsHotkey", out JToken minHkTok))
			{
				root.Remove("MinimizeAllClientsHotkey");
				string minHk = minHkTok?.ToString();
				if (!string.IsNullOrWhiteSpace(minHk))
				{
					root["MinimizeAllClientsHotkeys"] = new JArray { minHk };
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "MinimizeAllClientsHotkey", ImportEntryKind.Changed, minHk, minHk, "converted", "converted single string hotkey to MinimizeAllClientsHotkeys list"));
				}
			}

			if (root.TryGetValue("ToggleHideActiveClientsHotkey", out JToken hideHkTok))
			{
				root.Remove("ToggleHideActiveClientsHotkey");
				string hideHk = hideHkTok?.ToString();
				if (!string.IsNullOrWhiteSpace(hideHk))
				{
					root["ToggleHideAllPreviewsHotkeys"] = new JArray { hideHk };
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "ToggleHideActiveClientsHotkey", ImportEntryKind.Changed, hideHk, hideHk, "converted", "converted single string hotkey to ToggleHideAllPreviewsHotkeys list"));
				}
			}

			// 5. TitleFontSettings -> OverlayLabelFont, OverlayLabelColor, OverlayLabelOutline*
			if (root.TryGetValue("TitleFontSettings", out JToken fontSettingsTok) && fontSettingsTok is JObject fontObj)
			{
				root.Remove("TitleFontSettings");

				string family = fontObj["FontFamily"]?.ToString() ?? fontObj["Name"]?.ToString() ?? "Microsoft Sans Serif";
				// EVE-O Plus draws its label with the size in pixels; EVE-O's label font has it in points
				float size = ProfileImportHelpers.DefaultImportedFontSize;
				if (ProfileImportHelpers.TryReadPixelFontSize(fontObj["FontSize"], out float points) || ProfileImportHelpers.TryReadPixelFontSize(fontObj["Size"], out points))
				{
					size = points;
				}

				FontStyle style = FontStyle.Bold;
				if (fontObj["FontStyle"] != null && Enum.TryParse(fontObj["FontStyle"].ToString(), true, out FontStyle parsedStyle))
				{
					style = parsedStyle;
				}
				else if (fontObj["Style"] != null && Enum.TryParse(fontObj["Style"].ToString(), true, out parsedStyle))
				{
					style = parsedStyle;
				}

				Font font = ProfileImportHelpers.ImportedFont(family, size, style);

				root["OverlayLabelFont"] = JToken.FromObject(font);

				string foreColor = fontObj["ForeColor"]?.ToString() ?? fontObj["Color"]?.ToString();
				if (!string.IsNullOrWhiteSpace(foreColor))
				{
					root["OverlayLabelColor"] = foreColor;
				}

				string outlineColor = fontObj["OutlineColor"]?.ToString();
				if (!string.IsNullOrWhiteSpace(outlineColor))
				{
					root["OverlayLabelOutlineColor"] = outlineColor;
				}

				// EVE-O Plus draws the outline as a line of this width along the letters' edge and fills the letters over its inner half; EVE-O adds
				// its size outside the letters. So half the width is what shows (3 becomes 2), at least 1 for an outline that was there, 0 for none
				if (TryReadValue(fontObj["OutlineWidth"], out float outlineWidth) && float.IsFinite(outlineWidth))
				{
					double half = Math.Round(outlineWidth / 2.0, MidpointRounding.AwayFromZero);
					root["OverlayLabelOutlineSize"] = outlineWidth <= 0 ? 0 : (int)Math.Clamp(half, 1, ThumbnailLimits.OverlayLabelOutlineSizeMax);
				}

				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "TitleFontSettings", ImportEntryKind.Changed, fontSettingsTok.ToString(Formatting.None), "OverlayLabelFont/Color/Outline", "converted", "converted TitleFontSettings into OverlayLabelFont, OverlayLabelColor and outline settings"));
			}

			// 6. CycleGroups conversion (a "ClientHk - X" group of one member and one key becomes that client's hotkey)
			ConvertEveOPlusCycleGroups(root, changed, dropped);

			// 7. MaintainThumbnailAspectRatio (10.1.0.34 on): the same switch as LockThumbnailSizeRatio
			if (TryReadProperty(root, "MaintainThumbnailAspectRatio", ProfileImportSection.Previews, dropped, out bool keepsRatio))
			{
				root["LockThumbnailSizeRatio"] = keepsRatio;
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "MaintainThumbnailAspectRatio", ImportEntryKind.Changed, keepsRatio.ToString(), keepsRatio.ToString(), "renamed", "renamed to LockThumbnailSizeRatio"));
			}
			root.Remove("MaintainThumbnailAspectRatio");

			// 8. Ensure ConfigVersion matches EVE-O (avoiding ConfigVersion < 2 legacy migration)
			root["ConfigVersion"] = 2;
		}

		// The setting EVE-O Plus 6.2.7 to 7.0.6 kept its licence key in. EVE-O takes nothing from it, and no report shows its value
		private const string LicenceKeyName = "PremiumLicenseKey";

		private static bool NamesLicenceKey(string text)
		{
			return text != null && text.Contains(LicenceKeyName, StringComparison.OrdinalIgnoreCase);
		}

		// Takes the licence key's value out of a report's entries: of its own, and of one that shows the text of a setting the key lies in
		private static void HideLicenceKey(List<ProfileImportEntry> entries)
		{
			for (int i = 0; i < entries.Count; i++)
			{
				ProfileImportEntry entry = entries[i];
				bool isLicenceKey = NamesLicenceKey(entry.Key);
				if (isLicenceKey || NamesLicenceKey(entry.OldValue) || NamesLicenceKey(entry.NewValue))
				{
					string oldValue = isLicenceKey || NamesLicenceKey(entry.OldValue) ? null : entry.OldValue;
					string newValue = isLicenceKey || NamesLicenceKey(entry.NewValue) ? null : entry.NewValue;
					entries[i] = new ProfileImportEntry(entry.Section, entry.Key, entry.Kind, oldValue, newValue, entry.Reason, entry.Detail);
				}
			}
		}

		// EVE-O Plus keeps each profile in a folder of its own, all under the same file name: Profiles\<name>\EVE-O Preview.json
		private const string EveOPlusProfileFileName = ConfigurationStorage.LEGACY_SPACE_CONFIG_FILE_NAME;

		// The EVE-O Plus profiles of a Profiles folder, one folder down and no deeper. At most MaxFolderJsonFiles folders are looked into
		private static IEnumerable<string> EveOPlusProfileFiles(string profilesFolder)
		{
			return Directory.EnumerateDirectories(profilesFolder).Take(MaxFolderJsonFiles)
				.OrderBy(folder => folder, StringComparer.OrdinalIgnoreCase)
				.Select(folder => Path.Combine(folder, EveOPlusProfileFileName))
				.Where(File.Exists);
		}

		private static bool IsProfilesFolder(string directoryPath)
		{
			return string.Equals(Path.GetFileName(Path.TrimEndingDirectorySeparator(directoryPath)), ConfigurationStorage.PROFILES_FOLDER_NAME, StringComparison.OrdinalIgnoreCase);
		}

		// The name of the profile a file holds: its folder's for an EVE-O Plus profile (Profiles\<name>\EVE-O Preview.json), else the file's own
		internal static string ProfileNameOf(string sourcePath)
		{
			string folder = Path.GetDirectoryName(sourcePath);
			string parent = string.IsNullOrEmpty(folder) ? null : Path.GetDirectoryName(folder);
			bool isEveOPlusProfile = !string.IsNullOrEmpty(parent) && IsProfilesFolder(parent)
				&& string.Equals(Path.GetFileName(sourcePath), EveOPlusProfileFileName, StringComparison.OrdinalIgnoreCase);
			return isEveOPlusProfile ? Path.GetFileName(folder) : Path.GetFileNameWithoutExtension(sourcePath);
		}

		// The start of the name EVE-O Plus gave the groups it made from its older character hotkeys, one group per key: "ClientHk - A, B"
		// for a key that A and B share
		private const string EveOPlusClientHotkeyGroupPrefix = "ClientHk - ";

		// The detail of a group that became its one member's hotkey (TryConvertToClientHotkey): no cycle group is made of it
		internal const string OneMemberGroupDetail = "one-member group converted to client hotkey";

		// EVE-O Plus's cycle groups in EVE-O's shape: Description becomes Name, and the order-to-title members become title-to-order. A
		// character hotkey group becomes that character's own hotkey only when nothing is lost by it (TryConvertToClientHotkey)
		private static void ConvertEveOPlusCycleGroups(JObject root, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			if (!(root["CycleGroups"] is JArray groups))
			{
				return;
			}

			JArray converted = new JArray();
			foreach (JObject group in groups.OfType<JObject>())
			{
				string description = group["Description"]?.ToString() ?? group["Name"]?.ToString();
				string name = description ?? "Group";
				group["Name"] = name;
				group.Remove("Description");
				group.Remove("SkipStyle");
				group.Remove("CycleSkipStyle");

				// Whether the group's keys also go through the clients at the login screen (10.1.0.34 on). A group that had it off loses nothing
				if (TryReadValue(group["IncludeLoginClients"], out bool includesLoginClients) && includesLoginClients)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{name}].IncludeLoginClients", ImportEntryKind.Dropped, bool.TrueString, null, "no equivalent", EveOPlusNoEquivalentDetail));
				}
				group.Remove("IncludeLoginClients");

				if (group["ClientsOrder"] is JObject members)
				{
					group["ClientsOrder"] = EveOPlusMembers(members);
				}

				if (!(group["ClientsOrder"] is JObject order) || order.Count == 0)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{name}]", ImportEntryKind.Dropped, description, null, "empty cycle group dropped", "empty cycle group dropped"));
				}
				else if (name.StartsWith(EveOPlusClientHotkeyGroupPrefix, StringComparison.OrdinalIgnoreCase) && TryConvertToClientHotkey(root, group, order, out string client, out string hotkey))
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{name}]", ImportEntryKind.Changed, description, $"ClientHotkey[{client}] = {hotkey}", "converted", OneMemberGroupDetail));
				}
				else
				{
					converted.Add(group);
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{name}]", ImportEntryKind.Changed, description, name, "converted", "converted Description to Name and ClientsOrder to title-to-order"));
				}
			}

			root["CycleGroups"] = converted;
		}

		// The members by window title with their place. The file holds each window's whole title ("EVE - Pilot", "EVE" for a login screen, or
		// another program's own), which is what EVE-O knows a window by too, so a title is taken as it is
		private static JObject EveOPlusMembers(JObject members)
		{
			JObject order = new JObject();
			foreach (JProperty member in members.Properties())
			{
				string title = member.Value?.ToString();
				if (!string.IsNullOrWhiteSpace(title))
				{
					order[title] = int.TryParse(member.Name, out int place) ? place : 1;
				}
			}

			return order;
		}

		// A character hotkey group as its member's own hotkey: only for one member with one key, forward or backward (both bring a single
		// member up), and only while that member has no other hotkey yet. A client holds one hotkey, so any other group stays a cycle group
		private static bool TryConvertToClientHotkey(JObject root, JObject group, JObject order, out string client, out string hotkey)
		{
			client = null;
			hotkey = null;
			List<string> keys = EveOPlusGroupKeys(group, "ForwardHotkeys").Concat(EveOPlusGroupKeys(group, "BackwardHotkeys")).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			if (order.Count != 1 || keys.Count != 1)
			{
				return false;
			}

			string title = order.Properties().First().Name;
			JObject clientHotkeys = root["ClientHotkey"] as JObject ?? new JObject();
			string current = clientHotkeys[title]?.ToString();
			if (!string.IsNullOrWhiteSpace(current) && !string.Equals(current, keys[0], StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}

			client = title;
			hotkey = keys[0];
			clientHotkeys[client] = hotkey;
			root["ClientHotkey"] = clientHotkeys;
			return true;
		}

		private static IEnumerable<string> EveOPlusGroupKeys(JObject group, string listName)
		{
			return group[listName] is JArray keys
				? keys.Select(key => key.ToString()).Where(key => !string.IsNullOrWhiteSpace(key))
				: Enumerable.Empty<string>();
		}

		private const string EveOPlusNoEquivalentDetail = "feature not supported in EVE-BridgeView";

		private static void DropEveOPlusNoEquivalent(JObject root, string key, ProfileImportSection section, List<ProfileImportEntry> dropped, string detail = EveOPlusNoEquivalentDetail)
		{
			if (root.Property(key) != null)
			{
				dropped.Add(new ProfileImportEntry(section, key, ImportEntryKind.Dropped, root[key]?.ToString(Formatting.None), null, "no equivalent", detail));
				root.Remove(key);
			}
		}
	}
}
