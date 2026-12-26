using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
		public static bool TryConvertVkHotkey(string field, out Keys keys, out string formatted, out string refusal)
		{
			keys = Keys.None;
			formatted = null;
			refusal = null;

			if (string.IsNullOrWhiteSpace(field))
			{
				return false;
			}

			string[] parts = field.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length < 5)
			{
				return false;
			}

			if (!ProfileImportHelpers.IsTrue(parts[0].Trim()))
			{
				refusal = "hotkey is disabled";
				return false;
			}

			if (!int.TryParse(parts[1].Trim(), out int vk) || vk <= 0)
			{
				refusal = "invalid virtual-key code";
				return false;
			}

			bool ctrl = ProfileImportHelpers.IsTrue(parts[2].Trim());
			bool alt = ProfileImportHelpers.IsTrue(parts[3].Trim());
			bool shift = ProfileImportHelpers.IsTrue(parts[4].Trim());

			Keys baseKey = (Keys)vk;

			// Check refusal for mouse buttons (e.g. LButton, RButton)
			string keyRefusal = HotkeyText.RefusalReason(baseKey);
			if (keyRefusal != null)
			{
				refusal = keyRefusal;
				return false;
			}

			string baseKeyName = HotkeyText.Format(baseKey);
			if (string.IsNullOrEmpty(baseKeyName))
			{
				refusal = $"unknown virtual-key code {vk}";
				return false;
			}

			return ProfileImportHelpers.TryBuildHotkey(ctrl, alt, shift, baseKeyName, candidate => $"unparseable hotkey candidate '{candidate}'",
				out keys, out formatted, out refusal);
		}

		private static void ConvertHotkeyList(
			string rawList,
			List<string> targetList,
			string targetName,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (string.IsNullOrWhiteSpace(rawList))
			{
				return;
			}

			string[] entries = rawList.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
			foreach (string e in entries)
			{
				if (TryConvertVkHotkey(e.Trim(), out _, out string formatted, out string refusal))
				{
					targetList.Add(formatted);
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, targetName, ImportEntryKind.Changed, e.Trim(), formatted, "converted", $"converted to {formatted}"));
				}
				else
				{
					string reason = refusal != null ? "refused" : "unparseable";
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, targetName, ImportEntryKind.Dropped, e.Trim(), null, reason, refusal ?? "unparseable hotkey"));
				}
			}
		}

		private static Font ParseApmFont(string fontStr)
		{
			if (string.IsNullOrWhiteSpace(fontStr))
			{
				return ProfileImportHelpers.ImportedFont(null, ProfileImportHelpers.DefaultImportedFontSize, FontStyle.Bold);
			}

			// Format might be "Arial, 12pt" or "Segoe UI,12,-1,5,50,0,0,0,0,0" (QFont serialization)
			string[] parts = fontStr.Split(',');
			string family = parts[0].Trim();
			float size = ProfileImportHelpers.DefaultImportedFontSize;
			if (parts.Length > 1)
			{
				string s = parts[1].Trim().Replace("pt", "");
				if (ProfileImportHelpers.TryParseFontSize(s, out float parsed))
				{
					size = parsed;
				}
			}

			return ProfileImportHelpers.ImportedFont(family, size, FontStyle.Bold);
		}

		// The key EVE-APM writes for a group's direction that has none
		private const string UnsetApmHotkey = "0,0,0,0,0";

		// Each of [cycleGroups]: "names|forward keys|backward keys|login screens too|no loop", the names split by commas and the keys by semicolons
		private static void ConvertApmCycleGroups(QtIniReader reader, JObject eveoRoot, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			List<CycleGroupConfiguration> cycleGroups = new List<CycleGroupConfiguration>();
			foreach (KeyValuePair<string, string> kvp in reader.GetSection("cycleGroups"))
			{
				string groupName = kvp.Key;
				string[] parts = kvp.Value.Split('|');
				CycleGroupConfiguration group = new CycleGroupConfiguration { Name = groupName };

				foreach (string cn in parts[0].Split(',', StringSplitOptions.RemoveEmptyEntries))
				{
					string rawName = cn.Trim();
					if (ProfileImportSections.IsSamplePlaceholder(rawName))
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ClientsOrder[{rawName}]", ImportEntryKind.Dropped, rawName, null, "placeholder", "sample placeholder skipped"));
						continue;
					}

					string client = NormalizeClientName(rawName);
					if (client != null)
					{
						group.ClientsOrder.TryAdd(client, group.ClientsOrder.Count + 1);
					}
				}

				if (parts.Length > 1)
				{
					ConvertApmGroupKeys(parts[1], ';', group.ForwardHotkeys, $"{groupName}.ForwardHotkeys", dropped);
				}

				if (parts.Length > 2)
				{
					ConvertApmGroupKeys(parts[2], ';', group.BackwardHotkeys, $"{groupName}.BackwardHotkeys", dropped);
				}

				// EVE-APM cycles the login screens after the group's characters
				if (parts.Length > 3 && ProfileImportHelpers.IsTrue(parts[3].Trim()))
				{
					group.ClientsOrder[WindowIdentity.LoginTitle] = group.ClientsOrder.Count + 1;
				}

				if (parts.Length > 4 && ProfileImportHelpers.IsTrue(parts[4].Trim()))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.noLoop", ImportEntryKind.Dropped, parts[4].Trim(), null, "not supported", "non-looping cycle groups not supported"));
				}

				if (group.ClientsOrder.Count > 0)
				{
					AddApmCycleGroup(group, kvp.Value, cycleGroups, changed);
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{groupName}]", ImportEntryKind.Dropped, kvp.Value, null, "empty cycle group dropped", "empty cycle group dropped"));
				}
			}

			AddApmLoginGroup(reader, cycleGroups, changed, dropped);
			if (cycleGroups.Count > 0)
			{
				eveoRoot["CycleGroups"] = JArray.FromObject(cycleGroups);
			}
		}

		// EVE-APM's own keys for the login screens become a group of them alone, named as those windows are
		private static void AddApmLoginGroup(QtIniReader reader, List<CycleGroupConfiguration> cycleGroups, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			string forward = reader.GetString("notLoggedInHotkeys", "forward");
			string backward = reader.GetString("notLoggedInHotkeys", "backward");
			CycleGroupConfiguration group = new CycleGroupConfiguration
			{
				Name = ProfileImportSections.UniqueName(WindowIdentity.LoginTitle, name => cycleGroups.Any(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)))
			};
			ConvertApmGroupKeys(forward, '|', group.ForwardHotkeys, "notLoggedInHotkeys/forward", dropped);
			ConvertApmGroupKeys(backward, '|', group.BackwardHotkeys, "notLoggedInHotkeys/backward", dropped);
			if (group.ForwardHotkeys.Count + group.BackwardHotkeys.Count > 0)
			{
				group.ClientsOrder[WindowIdentity.LoginTitle] = 1;
				AddApmCycleGroup(group, $"{forward}|{backward}", cycleGroups, changed);
			}
		}

		private static void AddApmCycleGroup(CycleGroupConfiguration group, string source, List<CycleGroupConfiguration> cycleGroups, List<ProfileImportEntry> changed)
		{
			cycleGroups.Add(group);
			changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{group.Name}]", ImportEntryKind.Changed, source, $"{group.ClientsOrder.Count} clients", "converted", "converted to CycleGroup"));
		}

		private static void ConvertApmGroupKeys(string rawKeys, char separator, List<string> keys, string reportKey, List<ProfileImportEntry> dropped)
		{
			foreach (string raw in rawKeys.Split(separator, StringSplitOptions.RemoveEmptyEntries))
			{
				string key = raw.Trim();
				if (TryConvertVkHotkey(key, out _, out string formatted, out string refusal))
				{
					keys.Add(formatted);
				}
				else if (key != UnsetApmHotkey)
				{
					string reason = refusal != null ? "refused" : "unparseable";
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, reportKey, ImportEntryKind.Dropped, key, null, reason, refusal ?? "unparseable hotkey"));
				}
			}
		}

		private static void ConvertApmGlobalHotkeys(QtIniReader reader, JObject eveoRoot, List<ProfileImportEntry> kept, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			// EVE-APM's section and key of each list, and EVE-O's list for it
			foreach ((string section, string key, string target) in new[]
			{
				("minimizeAllHotkeys", "minimizeAllClients", "MinimizeAllClientsHotkeys"),
				("toggleThumbnailsVisibilityHotkeys", "toggleThumbnailsVisibility", "ToggleHideAllPreviewsHotkeys"),
				("hotkeys", "suspendHotkey", "ToggleHotkeysHotkeys")
			})
			{
				List<string> hotkeys = new List<string>();
				ConvertHotkeyList(reader.GetString(section, key), hotkeys, target, changed, dropped);
				if (hotkeys.Count > 0)
				{
					eveoRoot[target] = JArray.FromObject(hotkeys);
				}
			}

			if (reader.TryGetBool("hotkey", "onlyWhenEVEFocused", out bool onlyWhenFocused))
			{
				eveoRoot["ContextualDisable"] = onlyWhenFocused;
				changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "hotkey/onlyWhenEVEFocused", ImportEntryKind.Changed, onlyWhenFocused.ToString(), onlyWhenFocused.ToString(), "renamed", "renamed to ContextualDisable"));
			}

			ConvertApmFlag(reader, "hotkey", "wildcardMode", "SwitchKeysWithHeldModifiers", ProfileImportSection.CycleAndHotkeys, eveoRoot, kept, changed);
		}

		// What EVE-O has no setting for, reported when the player used it
		private static void DropApmUnsupported(QtIniReader reader, List<ProfileImportEntry> dropped)
		{
			if (reader.TryGetBool("combatMessages", "enabled", out bool alerts) && alerts)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "alerts/sounds", ImportEntryKind.Dropped, "alerts", null, "not supported", "combat alerts and sounds not supported"));
			}

			foreach (string key in new[] { "characterNameOffsetX", "characterNameOffsetY", "systemNameOffsetX", "systemNameOffsetY" })
			{
				if (reader.TryGetInt("overlay", key, out int offset) && offset != 0)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "overlay/" + key, ImportEntryKind.Dropped, offset.ToString(CultureInfo.InvariantCulture), null, "not supported", "overlay offsets not supported"));
				}
			}

			string closeAll = reader.GetString("closeAllHotkeys", "closeAllClients");
			if (!string.IsNullOrWhiteSpace(closeAll))
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "closeAllHotkeys", ImportEntryKind.Dropped, closeAll, null, "no equivalent", "close-all hotkeys not supported"));
			}
		}
	}
}
