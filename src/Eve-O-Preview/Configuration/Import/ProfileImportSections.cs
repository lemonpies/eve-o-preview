using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static class ProfileImportSections
	{
		private static readonly FrozenDictionary<string, ProfileImportSection> KeyToSectionMap =
			new Dictionary<string, ProfileImportSection>(StringComparer.OrdinalIgnoreCase)
			{
				// Previews
				{ "ThumbnailSize", ProfileImportSection.Previews },
				{ "ThumbnailSizeMonitor", ProfileImportSection.Previews },
				{ "ThumbnailsOpacity", ProfileImportSection.Previews },
				{ "ThumbnailRefreshPeriod", ProfileImportSection.Previews },
				{ "ThumbnailResizeTimeoutPeriod", ProfileImportSection.Previews },
				{ "EnableThumbnailZoom", ProfileImportSection.Previews },
				{ "ThumbnailZoomFactor", ProfileImportSection.Previews },
				{ "ThumbnailZoomAnchor", ProfileImportSection.Previews },
				{ "EnablePerClientThumbnailLayouts", ProfileImportSection.Previews },
				{ "LockThumbnailLocation", ProfileImportSection.Previews },
				{ "EnableThumbnailSnap", ProfileImportSection.Previews },
				{ "ThumbnailSnapToGrid", ProfileImportSection.Previews },
				{ "LockThumbnailSizeRatio", ProfileImportSection.Previews },
				{ "ShowThumbnailsAlwaysOnTop", ProfileImportSection.Previews },
				{ "HideThumbnailsOnLostFocus", ProfileImportSection.Previews },
				{ "HideActiveClientThumbnail", ProfileImportSection.Previews },
				{ "HideLoginClientThumbnail", ProfileImportSection.Previews },
				{ "PreventPreviews", ProfileImportSection.Previews },
				{ "PreventPreviewColor", ProfileImportSection.Previews },
				{ "PreventPreviewImage", ProfileImportSection.Previews },
				{ "LoginThumbnailLocation", ProfileImportSection.Previews },
				{ "FlatLayout", ProfileImportSection.Previews },
				{ "PerClientLayout", ProfileImportSection.Previews },
				{ "ClientLayout", ProfileImportSection.Previews },
				{ "EnableClientLayoutTracking", ProfileImportSection.Previews },

				// Per-client settings
				{ "PerClientThumbnailSize", ProfileImportSection.PerClient },
				{ "PerClientThumbnailSizes", ProfileImportSection.PerClient },
				{ "PerClientZoomAnchor", ProfileImportSection.PerClient },
				{ "PerClientActiveClientHighlightColor", ProfileImportSection.PerClient },
				{ "PerClientPreventPreviewColor", ProfileImportSection.PerClient },
				{ "PerClientPreventPreviewImage", ProfileImportSection.PerClient },
				{ "PerClientPreventPreviews", ProfileImportSection.PerClient },
				{ "PerClientCoreAffinity", ProfileImportSection.PerClient },
				{ "PerClientAliases", ProfileImportSection.PerClient },
				{ "PerClientHideName", ProfileImportSection.PerClient },
				{ "PerClientLabels", ProfileImportSection.PerClient },
				{ "PerClientRefusedMarkers", ProfileImportSection.PerClient },
				{ "PerClientHideSystemName", ProfileImportSection.PerClient },
				{ "PerClientNoLoginSupport", ProfileImportSection.PerClient },
				{ "PerClientOpacity", ProfileImportSection.PerClient },
				{ "PerClientZoomFactor", ProfileImportSection.PerClient },
				{ "PerClientHideLabel", ProfileImportSection.PerClient },
				{ "PerClientHideHighlight", ProfileImportSection.PerClient },
				{ "PerClientHideDamageMeter", ProfileImportSection.PerClient },
				{ "PerClientHideWormholeClass", ProfileImportSection.PerClient },
				{ "PerClientHideStatusMarkers", ProfileImportSection.PerClient },
				{ "PerClientRefusedBleeds", ProfileImportSection.PerClient },
				{ "DisableThumbnail", ProfileImportSection.PerClient },
				{ "PriorityClients", ProfileImportSection.PerClient },
				{ "LoginScreenCharacters", ProfileImportSection.PerClient },
				{ "CharacterOrder", ProfileImportSection.PerClient },

				// Cycle groups and hotkeys
				{ "CycleGroups", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup1ForwardHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup1BackwardHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup1ClientsOrder", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup2ForwardHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup2BackwardHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup2ClientsOrder", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup3ForwardHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup3BackwardHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup3ClientsOrder", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup4ForwardHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup4BackwardHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup4ClientsOrder", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup5ForwardHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup5BackwardHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroup5ClientsOrder", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroupExclusions", ProfileImportSection.CycleAndHotkeys },
				{ "CycleGroupSetupOffered", ProfileImportSection.CycleAndHotkeys },
				{ "CycleKeepStackOrder", ProfileImportSection.CycleAndHotkeys },
				{ "ClientHotkey", ProfileImportSection.CycleAndHotkeys },
				{ "MinimizeAllClientsHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "RefreshMinimizedClientsHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "ToggleHideAllPreviewsHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "ToggleHotkeysHotkeys", ProfileImportSection.CycleAndHotkeys },
				{ "CaretDisable", ProfileImportSection.CycleAndHotkeys },
				{ "ContextualDisable", ProfileImportSection.CycleAndHotkeys },
				{ "SwitchKeysWithHeldModifiers", ProfileImportSection.CycleAndHotkeys },

				// Colours and overlay
				{ "ShowThumbnailOverlays", ProfileImportSection.ColorsAndOverlay },
				{ "OverlayLabelColor", ProfileImportSection.ColorsAndOverlay },
				{ "OverlayLabelFont", ProfileImportSection.ColorsAndOverlay },
				{ "OverlayLabelAnchor", ProfileImportSection.ColorsAndOverlay },
				{ "OverlayLabelPlace", ProfileImportSection.ColorsAndOverlay },
				{ "ClientLabelAnchor", ProfileImportSection.ColorsAndOverlay },
				{ "ClientLabelPlace", ProfileImportSection.ColorsAndOverlay },
				{ "OverlayLabelOutlineColor", ProfileImportSection.ColorsAndOverlay },
				{ "OverlayLabelOutlineSize", ProfileImportSection.ColorsAndOverlay },
				{ "OverlayLabelSize", ProfileImportSection.ColorsAndOverlay },
				{ "SystemNameLabelColor", ProfileImportSection.ColorsAndOverlay },
				{ "SystemNameLabelFont", ProfileImportSection.ColorsAndOverlay },
				{ "SystemNameLabelAnchor", ProfileImportSection.ColorsAndOverlay },
				{ "SystemNameLabelPlace", ProfileImportSection.ColorsAndOverlay },
				{ "SystemNameLabelOutlineColor", ProfileImportSection.ColorsAndOverlay },
				{ "SystemNameLabelOutlineSize", ProfileImportSection.ColorsAndOverlay },
				{ "ClientLabelEnabled", ProfileImportSection.ColorsAndOverlay },
				{ "ClientLabelColor", ProfileImportSection.ColorsAndOverlay },
				{ "ClientLabelFont", ProfileImportSection.ColorsAndOverlay },
				{ "ClientLabelOutlineColor", ProfileImportSection.ColorsAndOverlay },
				{ "ClientLabelOutlineSize", ProfileImportSection.ColorsAndOverlay },
				{ "EnableActiveClientHighlight", ProfileImportSection.ColorsAndOverlay },
				{ "ActiveClientHighlightColor", ProfileImportSection.ColorsAndOverlay },
				{ "ActiveClientHighlightThickness", ProfileImportSection.ColorsAndOverlay },
				{ "ActiveClientHighlightDashStyle", ProfileImportSection.ColorsAndOverlay },
				{ "CycleGroupIndicatorEnabled", ProfileImportSection.ColorsAndOverlay },
				{ "CycleGroupIndicatorSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogEnabled", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogSystemName", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDisconnected", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDecloak", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogAutopilotArrived", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogOutOfAmmo", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogInvites", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogAggression", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogUnderFire", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogBountyTicks", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogIskCounter", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogRattingIdle", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogIconAnchor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogIconPlace", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogIconSizePercent", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDamageMeterEnabled", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDamagePlace", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDamageIncomingColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDamageOutgoingColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogWormholeClass", ProfileImportSection.ColorsAndOverlay },
				{ "WormholeClassPlace", ProfileImportSection.ColorsAndOverlay },
				{ "WormholeClassFont", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogLimitSimultaneousSymbols", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogMaxSimultaneousSymbols", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogWarpScramble", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogWarpDisruption", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDidntWarp", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogEnergyOnYou", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogNosferatuOnYou", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDecloakEffect", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogStatusBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogStatusBleedPulse", ProfileImportSection.ColorsAndOverlay },
				// Each status effect's bleed reach, strength and colour, with the bleed's box
				// Tab 2 of the Previews page: each status's Bleed box (Taking damage's and Decloaked's are GameLogUnderFire and GameLogDecloakEffect
				// above) and Taking damage's Symbol box, the Status Symbol pulse, one bleed reach and strength, the order of the 17, each symbol's colour
				// and each bleed's colour
				{ "GameLogWarpScrambleBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogWarpDisruptionBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDidntWarpBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogNeutralizerBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDisconnectedBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogAggressionBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogOutOfAmmoBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogAutopilotArrivedBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogInvitesBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogBountyTicksBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogIskCounterBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogRattingIdleBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogUnderFireSymbol", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogStatusSymbolPulse", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogBleedReach", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogBleedStrength", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogStatusOrder", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogWarpScrambleSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogWarpDisruptionSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDidntWarpSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogUnderFireSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDisconnectedSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogNeutralizerSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDecloakSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogAggressionSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogOutOfAmmoSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogAutopilotArrivedSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogInvitesSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogBountyTicksSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogRattingIdleSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogWarpScrambleBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogWarpDisruptionBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDidntWarpBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogUnderFireBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDisconnectedBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogNeutralizerBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogDecloakBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogAggressionBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogOutOfAmmoBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogAutopilotArrivedBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogInvitesBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogBountyTicksBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogIskCounterBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogRattingIdleBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				// The three statuses, each with its boxes and colours
				{ "GameLogEcmJammed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogEcmJammedBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogEcmJammedSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogEcmJammedBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogFleetWarp", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogFleetWarpBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogFleetWarpSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogFleetWarpBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogFleetRegroup", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogFleetRegroupBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogFleetRegroupSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogFleetRegroupBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				// The Nosferatu's own boxes and colours, beside the Neutralizer's
				{ "GameLogNosferatuBleed", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogNosferatuSymbolColor", ProfileImportSection.ColorsAndOverlay },
				{ "GameLogNosferatuBleedColorChoice", ProfileImportSection.ColorsAndOverlay },
				// The Intel page's intel button: the import has no section of that page's own, so it comes with this one
				{ "IntelButtonEnabled", ProfileImportSection.ColorsAndOverlay },
				{ "IntelButtonLocation", ProfileImportSection.ColorsAndOverlay },
				// Its hide box and its paste hotkey, with it
				{ "IntelButtonHidden", ProfileImportSection.ColorsAndOverlay },
				{ "IntelClipboardHotkey", ProfileImportSection.ColorsAndOverlay },
				// Its Dotlan button, with it
				{ "DotlanButtonEnabled", ProfileImportSection.ColorsAndOverlay },
				{ "DotlanButtonHidden", ProfileImportSection.ColorsAndOverlay },
				{ "DotlanButtonPage", ProfileImportSection.ColorsAndOverlay },
				{ "DotlanButtonLocation", ProfileImportSection.ColorsAndOverlay },
				// Its two actions' hotkeys, with it: the card's settings stay together
				{ "DotlanSystemHotkey", ProfileImportSection.ColorsAndOverlay },
				{ "DotlanClipboardHotkey", ProfileImportSection.ColorsAndOverlay },
				// The size of each button (the Dotlan button's own), with them
				{ "IntelButtonScalePercent", ProfileImportSection.ColorsAndOverlay },
				{ "DotlanButtonScalePercent", ProfileImportSection.ColorsAndOverlay },
				// Both buttons shown only while an EVE client or EVE-O has the focus, with them
				{ "IntelButtonsOnlyWhenFocused", ProfileImportSection.ColorsAndOverlay },

				// Behaviour
				{ "ConfigVersion", ProfileImportSection.Behaviour },
				// The stamp of the EVE-O that saved the file: no setting, the import drops it before it reads the keys
				{ "AppVersion", ProfileImportSection.Behaviour },
				{ "CreatedByVersion", ProfileImportSection.Behaviour },
				{ "Language", ProfileImportSection.Behaviour },
				{ "MinimizeToTray", ProfileImportSection.Behaviour },
				{ "StartMinimized", ProfileImportSection.Behaviour },
				{ "MinimizeInsteadOfClosing", ProfileImportSection.Behaviour },
				{ "MainWindowLocation", ProfileImportSection.Behaviour },
				{ "MainWindowSize", ProfileImportSection.Behaviour },
				{ "MainWindowMinimized", ProfileImportSection.Behaviour },
				{ "MinimizeInactiveClients", ProfileImportSection.Behaviour },
				{ "UseLazyMinimize", ProfileImportSection.Behaviour },
				{ "UnminimizeNextInCycle", ProfileImportSection.Behaviour },
				{ "CaptionOnClientsStyle", ProfileImportSection.Behaviour },
				{ "WindowsAnimationStyle", ProfileImportSection.Behaviour },
				{ "WindowsAnimationStyleChosen", ProfileImportSection.Behaviour },
				{ "PriorityBoostEnabled", ProfileImportSection.Behaviour },
				{ "PriorityBoostNextInCycle", ProfileImportSection.Behaviour },
				{ "EveOPriorityHigh", ProfileImportSection.Behaviour },
				{ "WineCompatibilityMode", ProfileImportSection.Behaviour },
				{ "CompatibilityMode", ProfileImportSection.Behaviour },
				{ "ExcludeLoginScreensTogether", ProfileImportSection.Behaviour },
				{ "KeepCharacterAfterLogOff", ProfileImportSection.Behaviour },
				{ "IconName", ProfileImportSection.Behaviour },
				{ "ExecutablesToPreview", ProfileImportSection.Behaviour },
				{ "OtherPrograms", ProfileImportSection.Behaviour }
			}.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

		// Keys an old file can carry that no profile holds any more are listed here, so reading one is no failure: the import drops them and says
		// so. DarkMode and the four debug mode keys are app-wide settings now. GameLogFolder is a fact about the PC EVE-O runs on, not about a
		// profile's author: a file's folder, a remote share's included, is never taken, and EVE-O finds its own. The seven keys of the Alerts and
		// markers card styled only the named pipe's alerts, and went with it. GameLogEnergyByYou went with the neut and the nosferatu by you. The
		// Dotlan button's main and side action went when its press was fixed, a click the front system's and a Ctrl+click the clipboard's. Each
		// status effect's own bleed reach, strength and colour went with the Previews page's one Strength X and Y and each row's colour list, and
		// the effects' bleed order with the one order of the 14 statuses. The preview size limits are fixed (ThumbnailLimits), so a file's minimum
		// and maximum size lock no preview at one size. The delay before the previews are hidden is fixed (ThumbnailLimits) too. The profile's own
		// core affinity switch and default mask went with the old Characters page: a character's own mask applies whenever it is set. The cycle
		// group indicator's anchor and place went when the indicator became a status of the Status markers list: it is a symbol of the markers'
		// row, which takes the row's place (retired the two keys). A character's own hotkey never takes held modifiers any more, so
		// CharacterHotkeysWithHeldModifiers, its switch, went. A preview has no window frame any more, so ShowThumbnailFrames went
		public static readonly FrozenSet<string> RetiredKeys = new[]
		{
			"ThumbnailMinimumSize",
			"ThumbnailMaximumSize",
			"HideThumbnailsDelay",
			"CoreAfffinity",
			"DefaultCoreAffinity",
			"AlertColors",
			"AlertSeconds",
			"AlertThickness",
			"AgressionColor",
			"AgressionSeconds",
			"AgressionAnchor",
			"AgressionSize",
			"DarkMode",
			"GameLogFolder",
			"GameLogEnergyByYou",
			"CycleGroupIndicatorAnchor",
			"CycleGroupIndicatorPlace",
			"DebugMode",
			"DebugModeSince",
			"DebugModeSessions",
			"DebugModeReminderOff",
			"PriorityBoostAlwaysCpu",
			"PriorityBoostFrontGpu",
			"UnminimizeNextInCycleDepth",
			"UnminimizeNextInCycleSettleMs",
			"PrewarmSettleMs",
			"UnminimizeNextInCycleAdaptive",
			"CycleWaitForMouseRelease",
			"CycleMouseReleaseSettleMs",
			"CycleMouseReleaseMaxWaitMs",
			"DotlanMainAction",
			"DotlanSideAction",
			"GameLogUnderFireBleedReach",
			"GameLogUnderFireBleedStrength",
			"GameLogUnderFireBleedColor",
			"GameLogWarpScrambleBleedReach",
			"GameLogWarpScrambleBleedStrength",
			"GameLogWarpScrambleBleedColor",
			"GameLogWarpDisruptionBleedReach",
			"GameLogWarpDisruptionBleedStrength",
			"GameLogWarpDisruptionBleedColor",
			"GameLogDidntWarpBleedReach",
			"GameLogDidntWarpBleedStrength",
			"GameLogDidntWarpBleedColor",
			"GameLogNeutralizerOnYouBleedReach",
			"GameLogNeutralizerOnYouBleedStrength",
			"GameLogNeutralizerOnYouBleedColor",
			"GameLogNosferatuOnYouBleedReach",
			"GameLogNosferatuOnYouBleedStrength",
			"GameLogNosferatuOnYouBleedColor",
			"GameLogDecloakEffectBleedReach",
			"GameLogDecloakEffectBleedStrength",
			"GameLogDecloakEffectBleedColor",
			"GameLogStatusEffectOrder",
			"CharacterHotkeysWithHeldModifiers",
			"ShowThumbnailFrames"
		}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

		public static readonly FrozenSet<string> SamplePlaceholders = new[]
		{
			"EVE - Example DPS Toon 1",
			"EVE - Example DPS Toon 2",
			"EVE - Example DPS Toon 3",
			"EVE - Example Logi Toon 1",
			"EVE - Example Scout Toon 2",
			"EVE - Example Tackle Toon 3",
			"EVE - cycle group 3",
			"EVE - cycle group 4",
			"EVE - cycle group 5",
			"EVE - Example Toon 1",
			"EVE - Example Toon 2",
			"Example Name1",
			"Example Name2",
			"Example Name3",
			"EVE - Example Name1",
			"EVE - Example Name2",
			"EVE - Example Name3",
			"Example Char",
			"EVE - Example Char"
		}.ToFrozenSet(StringComparer.Ordinal);

		// The Permissions section's keys: the app-wide answers read from the app-settings file beside an EVE-O Preview configuration, by their
		// names there. The game log features have one answer: the name lookup has no switch of its own, and a file that has one is read with
		// it (ReadPermissionAnswers). Nothing else of that file is read
		public static readonly IReadOnlyList<string> PermissionKeys = new[]
		{
			"CheckForUpdates",
			"DisableGameLogFeatures"
		};

		// The answers of the app-settings file beside the picked file (in the picked folder, or one folder up from a Profiles folder),
		// those that are true or false. None for a file that is missing, the player's own app-settings file, over the size limit, or
		// unreadable: the import goes on without them
		internal static Dictionary<string, bool> ReadPermissionAnswers(string sourcePath)
		{
			Dictionary<string, bool> values = new Dictionary<string, bool>(StringComparer.Ordinal);
			try
			{
				string folder = Directory.Exists(sourcePath) ? sourcePath : Path.GetDirectoryName(Path.GetFullPath(sourcePath));
				string path = Path.Combine(folder, ProfileImportReader.AppSettingsFileName);
				string trimmed = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
				if (!File.Exists(path) && string.Equals(Path.GetFileName(trimmed), "Profiles", StringComparison.OrdinalIgnoreCase))
				{
					// EVE-O keeps its profiles in a Profiles folder and the app settings in the folder above it: one hop, that one name
					string parent = Path.GetDirectoryName(trimmed);
					if (!string.IsNullOrEmpty(parent))
					{
						path = Path.Combine(parent, ProfileImportReader.AppSettingsFileName);
					}
				}

				if (IsOwnAppSettingsFile(path) || !File.Exists(path) || (new FileInfo(path).Length > ProfileImportReader.MaxFileSizeBytes))
				{
					return values;
				}

				JObject root = JObject.Parse(ProfileImportHelpers.ReadSharedText(path));
				foreach (string key in PermissionKeys)
				{
					JToken token = root.GetValue(key, StringComparison.OrdinalIgnoreCase);
					if (token != null && token.Type == JTokenType.Boolean)
					{
						values[key] = token.Value<bool>();
					}
				}

				// A refusal the file marks as the fallback of a copy that could not read its own settings is no answer of the player's
				// (AppSettings.ReadGameLogFeatures reads it so too): not imported. The retired lookup key below is an answer still
				JToken unknown = root.GetValue(AppSettings.GameLogAnswerUnknownKey, StringComparison.OrdinalIgnoreCase);
				if (unknown != null && unknown.Type == JTokenType.Boolean && unknown.Value<bool>())
				{
					values.Remove("DisableGameLogFeatures");
				}

				// A file written before 2026-12-07 with the lookup switched off on its own refuses the game log features as a whole ("an
				// imported configuration or settings file with the lookup off and the features allowed refuses the game-log features as a
				// whole"), whatever its own refusal says
				JToken lookUp = root.GetValue(AppSettings.RetiredLookUpKey, StringComparison.OrdinalIgnoreCase);
				if (lookUp != null && lookUp.Type == JTokenType.Boolean && !lookUp.Value<bool>())
				{
					values["DisableGameLogFeatures"] = true;
				}
			}
			// A file that can't be read (locked, access denied) or is not a JSON object: no answers, as with no file
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException || ex is JsonException)
			{
				values.Clear();
			}

			return values;
		}

		// The player's own current app-settings file: "Import automatically" looks in %APPDATA%\EVE-BridgeView, where EVE-O keeps it, and
		// its answers are the player's, not the imported configuration's. The same full path, compared as Windows compares paths (the
		// full form, then the case ignored)
		private static bool IsOwnAppSettingsFile(string path)
		{
			return string.Equals(Path.GetFullPath(path), Path.GetFullPath(ConfigurationStorage.AppSettingsPathUncreated), StringComparison.OrdinalIgnoreCase);
		}

		// The value of a permission key that allows its feature: an import never sets it, only the player's own answer does
		public static bool PermissionAllowValue(string key)
		{
			return key != "DisableGameLogFeatures";
		}

		public static IReadOnlyDictionary<string, ProfileImportSection> KeyMap => KeyToSectionMap;

		public static bool TryGetSection(string key, out ProfileImportSection section)
		{
			return KeyToSectionMap.TryGetValue(key, out section);
		}

		public static bool IsRetiredKey(string key)
		{
			return RetiredKeys.Contains(key);
		}

		// The name a thing takes when the one it came with is taken: "Name (2)", "Name (3)", the first that is free. The profile import's
		// duplicate names (MainFormPresenter.MakeUniqueProfileName) and the imported cycle groups' (ProfileImportCycleGroups) both take it,
		// so the product has one form for it
		public static string UniqueName(string baseName, Func<string, bool> isTaken)
		{
			string candidateName = baseName;
			int suffix = 2;
			while (isTaken(candidateName))
			{
				candidateName = baseName + " (" + suffix + ")";
				suffix++;
			}

			return candidateName;
		}

		public static bool IsSamplePlaceholder(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return false;
			}

			return SamplePlaceholders.Contains(name) ||
				SamplePlaceholders.Contains("EVE - " + name) ||
				(name.StartsWith("EVE - ", StringComparison.OrdinalIgnoreCase) && SamplePlaceholders.Contains(name.Substring(6)));
		}
	}

	// What AddBeside did: the groups it added in the order they came, the groups that came in under another name (the name the file
	// gave, the name they have now), and the keys left off a group because something else held them (the group's name now, the key)
	public sealed class AddedCycleGroups
	{
		public List<CycleGroupConfiguration> Groups { get; } = new List<CycleGroupConfiguration>();
		public List<(string From, string To)> Renamed { get; } = new List<(string From, string To)>();
		public List<(string Group, string Key)> KeysLeftOff { get; } = new List<(string Group, string Key)>();
	}

	// The Characters page's Import cycle groups: the groups of a configuration come in beside the ones there are. A group is never
	// replaced, merged into or dropped, and the groups there are left as they are
	public static class ProfileImportCycleGroups
	{
		// The name of a group that came with none, as the group editors name a blank one
		private const string BlankGroupName = "New Group";

		// Adds a copy of each imported group to the end of groups: its name (renamed to "Name (2)" and so on when another group, or
		// one added before it, has it in any case), its members in their order (a name no character is known by yet stays as a name,
		// as the profile import keeps one) and its forward and backward keys. A key that keyIsTaken says is held already, by another
		// group, a character or anything else, is left off the copy and listed; so is a key the copy would hold twice. keyIsTaken is
		// asked while the copy is in groups with the keys it has so far, so a key an earlier group of this import took is taken too.
		// Its keep place goes the way of the one priority group (CycleGroupPriority.BringIn): the first imported group that has it
		// takes it from the group there that had it, and the later ones come in without it
		public static AddedCycleGroups AddBeside(List<CycleGroupConfiguration> groups, IEnumerable<CycleGroupConfiguration> imported, Func<string, bool> keyIsTaken)
		{
			AddedCycleGroups result = new AddedCycleGroups();
			List<(CycleGroupConfiguration Group, bool Priority)> incoming = new List<(CycleGroupConfiguration Group, bool Priority)>();
			foreach (CycleGroupConfiguration source in imported)
			{
				string wanted = string.IsNullOrWhiteSpace(source.Name) ? BlankGroupName : source.Name.Trim();
				string name = ProfileImportSections.UniqueName(wanted, candidate => groups.Any(group => string.Equals(group.Name, candidate, StringComparison.OrdinalIgnoreCase)));
				CycleGroupConfiguration added = new CycleGroupConfiguration
				{
					Name = name,
					ClientsOrder = new Dictionary<string, int>(source.ClientsOrder ?? new Dictionary<string, int>())
				};
				groups.Add(added);
				incoming.Add((added, source.KeepPlace));
				TakeKeys(result, added, source.ForwardHotkeys, added.ForwardHotkeys, keyIsTaken);
				TakeKeys(result, added, source.BackwardHotkeys, added.BackwardHotkeys, keyIsTaken);

				if (!string.Equals(name, wanted, StringComparison.Ordinal))
				{
					result.Renamed.Add((wanted, name));
				}

				result.Groups.Add(added);
			}

			CycleGroupPriority.BringIn(groups, incoming);
			return result;
		}

		private static void TakeKeys(AddedCycleGroups result, CycleGroupConfiguration added, IEnumerable<string> keys, List<string> into, Func<string, bool> keyIsTaken)
		{
			foreach (string key in keys ?? Enumerable.Empty<string>())
			{
				if (string.IsNullOrWhiteSpace(key) || added.ForwardHotkeys.Concat(added.BackwardHotkeys).Contains(key, StringComparer.OrdinalIgnoreCase))
				{
					continue;
				}

				if (keyIsTaken(key))
				{
					result.KeysLeftOff.Add((added.Name, key));
					continue;
				}

				into.Add(key);
			}
		}
	}
}
