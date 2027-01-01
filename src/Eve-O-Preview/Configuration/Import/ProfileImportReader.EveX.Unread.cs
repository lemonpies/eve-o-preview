using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	// What an EVE-X-Preview or EVE MultiPreview file holds and the import doesn't take: one Dropped entry per key, by its name in the file.
	// Never its value: one can be a folder of this PC or a webhook's address
	public static partial class ProfileImportReader
	{
		// The keys the reader takes, or reports itself. Language: the import takes the window's language (CreateFilteredConfigFactory)
		private static readonly FrozenSet<string> EveXReadGlobalKeys = KeySet(
			"Suspend_Hotkeys_Hotkey", "Global_Hotkeys", "LastUsedProfile", "Minimize_Delay", "ThumbnailStartLocation", "ThumbnailSnap", "ThumbnailSnap_Distance",
			"ThumbnailMinimumSize", "HideActiveThumbnail", "LockPositions", "LockResizeAspect", "ShowSystemName", "MinimizeToTray", "HideShowThumbnailsHotkey",
			"ThumbnailAnnotations", "CharSelect_CyclingEnabled", "CharSelect_ForwardHotkey", "CharSelect_BackwardHotkey", "Language", "HotkeyWildcardModifiers");

		private static readonly FrozenSet<string> EveXReadProfileKeys = KeySet(
			"Client Settings", "Thumbnail Settings", "Hotkeys", "Client Possitions", "Client Positions", "Thumbnail Positions", "Hotkey Groups", "Thumbnail Visibility",
			"Custom Colors");

		private static readonly FrozenSet<string> EveXReadClientKeys = KeySet("MinimizeInactiveClients", "TrackClientPossitions", "Dont_Minimize_Clients", "AlwaysMaximize");

		private static readonly FrozenSet<string> EveXReadThumbnailKeys = KeySet(
			"ThumbnailOpacity", "ShowClientHighlightBorder", "ClientHighligtColor", "ClientHighligtBorderthickness", "ShowThumbnailTextOverlay", "ThumbnailTextColor",
			"ThumbnailTextFont", "ThumbnailTextSize", "HideThumbnailsOnLostFocus", "ShowThumbnailsAlwaysOnTop");

		// A preview always shows the whole client, never a part of one
		private static readonly FrozenSet<string> EveXPartOfClientKeys = KeySet("Crops", "CropEnabled", "KeepCropsAlwaysOnTop", "HideShowCropsHotkey");

		// EVE-O finds the log folders itself, and whether it may read the logs is the player's own app-wide answer
		private static readonly FrozenSet<string> EveXGameLogKeys = KeySet("EnableGameLogMonitoring", "EnableChatLogMonitoring", "GameLogDirectory", "ChatLogDirectory");

		// Features EVE-O doesn't have. Performance Settings pins a client to one core only while it is in the background; EVE-O's core mask
		// always applies, so taking it would hold the client being played to that core
		private static readonly FrozenSet<string> EveXOnlyFeatureKeys = KeySet(
			"RTSS_Enabled", "RTSS_IdleFPS", "RTSS_ShowFPS", "PerClientAudioVolume", "AutoSoloClientAudio", "MuteAllClientAudioWhenNoneActive", "MuteAllClientsHotkey",
			"UnmuteAllClientsHotkey", "PropagateHeldModifiers", "PropagateHeldKeys", "HideHeldKeysOnSwitch", "ShowSessionTimer", "EnableAlertSounds", "AlertSoundVolume",
			"AlertSounds", "SoundCooldowns", "SeverityColors", "SeverityCooldowns", "SeverityFlashRates", "SeverityTrayNotify", "Performance Settings",
			"Secondary Thumbnails");

		private static readonly FrozenSet<string> EveXNoEquivalentKeys = KeySet(
			"ThumbnailBackgroundColor", "ThumbnailTextMargins", "ShowAllColoredBorders", "InactiveClientBorderColor", "InactiveClientBorderthickness");

		private static FrozenSet<string> KeySet(params string[] keys)
		{
			return keys.ToFrozenSet(StringComparer.Ordinal);
		}

		private static void DropUnreadEveXKeys(JObject source, FrozenSet<string> readKeys, List<ProfileImportEntry> dropped)
		{
			// EVE MultiPreview writes some keys both in the settings every profile shares and in each profile's own: such a key is listed once
			HashSet<string> listed = dropped.Select(entry => entry.Key).ToHashSet(StringComparer.Ordinal);
			foreach (string key in source.Properties().Where(p => !readKeys.Contains(p.Name) && HoldsAValue(p.Value) && listed.Add(p.Name)).Select(p => p.Name))
			{
				ProfileImportSection section = SectionOfUnreadEveXKey(key);
				if (EveXPartOfClientKeys.Contains(key))
				{
					dropped.Add(new ProfileImportEntry(section, key, ImportEntryKind.Dropped, null, null, "forbidden", "shows part of a client: forbidden in EVE-BridgeView"));
				}
				else if (EveXGameLogKeys.Contains(key))
				{
					dropped.Add(new ProfileImportEntry(section, key, ImportEntryKind.Dropped, null, null, "not supported", "game log features are set up in EVE-BridgeView itself"));
				}
				else if (EveXOnlyFeatureKeys.Contains(key))
				{
					dropped.Add(new ProfileImportEntry(section, key, ImportEntryKind.Dropped, null, null, "not supported", "feature not supported in EVE-BridgeView"));
				}
				else if (EveXNoEquivalentKeys.Contains(key))
				{
					dropped.Add(new ProfileImportEntry(section, key, ImportEntryKind.Dropped, null, null, "no equivalent", "no equivalent in EVE-BridgeView"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(section, key, ImportEntryKind.Dropped, null, null, "unknown", "unknown configuration key"));
				}
			}
		}

		// Whether a key holds anything to lose: EVE MultiPreview writes every key it knows, most of them empty (null, "", {} or [])
		private static bool HoldsAValue(JToken token)
		{
			return token != null && token.Type != JTokenType.Null && (token is JContainer container ? container.Count > 0 : token.ToString().Trim().Length > 0);
		}

		// The section a key is listed under, by what its name says
		private static ProfileImportSection SectionOfUnreadEveXKey(string key)
		{
			bool Has(string word) => key.Contains(word, StringComparison.OrdinalIgnoreCase);
			if (Has("Hotkey") || Has("Cycle"))
			{
				return ProfileImportSection.CycleAndHotkeys;
			}

			if (Has("Color") || Has("Border") || Has("Alert") || Has("Severity") || Has("ThumbnailText"))
			{
				return ProfileImportSection.ColorsAndOverlay;
			}

			return Has("Thumbnail") || Has("Crop") ? ProfileImportSection.Previews : ProfileImportSection.Behaviour;
		}
	}
}
