using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
		private static ParsedSections ParseAllSections(
			JObject root,
			ThumbnailConfiguration defaults,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			ParsedSections parsed = new ParsedSections();

			// First: collect retired and unknown keys
			foreach (JProperty property in root.Properties())
			{
				string key = property.Name;
				if (ProfileImportSections.IsRetiredKey(key))
				{
					dropped.Add(new ProfileImportEntry(
						ProfileImportSection.Behaviour,
						key,
						ImportEntryKind.Dropped,
						property.Value?.ToString(Newtonsoft.Json.Formatting.None),
						null,
						"retired",
						"key is retired in EVE-O Preview heavy"));
					continue;
				}

				if (!ProfileImportSections.TryGetSection(key, out _))
				{
					dropped.Add(new ProfileImportEntry(
						ProfileImportSection.Behaviour,
						key,
						ImportEntryKind.Dropped,
						property.Value?.ToString(Newtonsoft.Json.Formatting.None),
						null,
						"unknown",
						"unknown configuration key"));
				}
			}

			// Previews
			ParsePreviewsSection(root, defaults, parsed.Previews, kept, changed, dropped);

			Size minSize = parsed.Previews.TryGetValue("ThumbnailMinimumSize", out object minObj) && minObj is Size minS
				? minS
				: defaults.ThumbnailMinimumSize;
			Size maxSize = parsed.Previews.TryGetValue("ThumbnailMaximumSize", out object maxObj) && maxObj is Size maxS
				? maxS
				: defaults.ThumbnailMaximumSize;

			// Per-client
			ParsePerClientSection(root, defaults, minSize, maxSize, parsed.PerClient, kept, changed, dropped);

			// Cycle and hotkeys
			ParseCycleAndHotkeysSection(root, defaults, parsed.CycleAndHotkeys, kept, changed, dropped);

			// Colours and overlay
			ParseColorsAndOverlaySection(root, defaults, parsed.ColorsAndOverlay, kept, changed, dropped);

			// Behaviour
			ParseBehaviourSection(root, defaults, parsed.Behaviour, kept, changed, dropped);

			return parsed;
		}

		private static void ParsePreviewsSection(
			JObject root,
			ThumbnailConfiguration defaults,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			const ProfileImportSection sec = ProfileImportSection.Previews;

			// ThumbnailMinimumSize & ThumbnailMaximumSize first to establish dimensions
			Size minSize = defaults.ThumbnailMinimumSize;
			if (TryGetProperty(root, "ThumbnailMinimumSize", out JToken minTok))
			{
				if (TryParseSize(minTok, out Size s))
				{
					int w = Clamp(s.Width, 1, 999999);
					int h = Clamp(s.Height, 1, 999999);
					minSize = new Size(w, h);
					RecordClampedOrKept(sec, "ThumbnailMinimumSize", s, minSize, kept, changed);
					target["ThumbnailMinimumSize"] = minSize;
				}
				else
				{
					RecordDropped(sec, "ThumbnailMinimumSize", minTok, "unparseable", "invalid size format", dropped);
				}
			}

			Size maxSize = defaults.ThumbnailMaximumSize;
			if (TryGetProperty(root, "ThumbnailMaximumSize", out JToken maxTok))
			{
				if (TryParseSize(maxTok, out Size s))
				{
					int w = Clamp(s.Width, 1, 999999);
					int h = Clamp(s.Height, 1, 999999);
					if (w < minSize.Width) w = minSize.Width;
					if (h < minSize.Height) h = minSize.Height;
					maxSize = new Size(w, h);
					RecordClampedOrKept(sec, "ThumbnailMaximumSize", s, maxSize, kept, changed);
					target["ThumbnailMaximumSize"] = maxSize;
				}
				else
				{
					RecordDropped(sec, "ThumbnailMaximumSize", maxTok, "unparseable", "invalid size format", dropped);
				}
			}

			if (TryGetProperty(root, "ThumbnailSize", out JToken sizeTok))
			{
				if (TryParseSize(sizeTok, out Size s))
				{
					int w = Clamp(s.Width, minSize.Width, maxSize.Width);
					int h = Clamp(s.Height, minSize.Height, maxSize.Height);
					Size clampedSize = new Size(w, h);
					RecordClampedOrKept(sec, "ThumbnailSize", s, clampedSize, kept, changed);
					target["ThumbnailSize"] = clampedSize;
				}
				else
				{
					RecordDropped(sec, "ThumbnailSize", sizeTok, "unparseable", "invalid size format", dropped);
				}
			}

			// ThumbnailOpacity / ThumbnailsOpacity
			string opacityKey = root.Property("ThumbnailsOpacity") != null ? "ThumbnailsOpacity" : "ThumbnailOpacity";
			if (TryGetProperty(root, opacityKey, out JToken opTok))
			{
				if (TryParseDouble(opTok, out double op))
				{
					int percent = (int)Math.Round(op * 100.0);
					int clampedPercent = Clamp(percent, 20, 100);
					double clampedOp = clampedPercent / 100.0;
					RecordClampedOrKept(sec, opacityKey, op, clampedOp, kept, changed);
					target["ThumbnailOpacity"] = clampedOp;
				}
				else
				{
					RecordDropped(sec, opacityKey, opTok, "unparseable", "invalid opacity value", dropped);
				}
			}

#if LINUX
			ParseIntProperty(root, "ThumbnailRefreshPeriod", defaults.ThumbnailRefreshPeriod, 10, 1000, sec, target, kept, changed, dropped);
#else
			ParseIntProperty(root, "ThumbnailRefreshPeriod", defaults.ThumbnailRefreshPeriod, 100, 2000, sec, target, kept, changed, dropped);
#endif
			ParseIntProperty(root, "ThumbnailResizeTimeoutPeriod", defaults.ThumbnailResizeTimeoutPeriod, 200, 5000, sec, target, kept, changed, dropped);

			// EnableThumbnailZoom / ThumbnailZoomEnabled
			string zoomKey = root.Property("EnableThumbnailZoom") != null ? "EnableThumbnailZoom" : "ThumbnailZoomEnabled";
			ParseBoolProperty(root, zoomKey, "ThumbnailZoomEnabled", sec, target, kept, changed, dropped);

			ParseIntProperty(root, "ThumbnailZoomFactor", defaults.ThumbnailZoomFactor, 2, 10, sec, target, kept, changed, dropped);
			ParseEnumProperty<ZoomAnchor>(root, "ThumbnailZoomAnchor", defaults.ThumbnailZoomAnchor, sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "EnablePerClientThumbnailLayouts", "EnablePerClientThumbnailLayouts", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "LockThumbnailLocation", "LockThumbnailLocation", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "EnableThumbnailSnap", "EnableThumbnailSnap", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "ThumbnailSnapToGrid", "ThumbnailSnapToGrid", sec, target, kept, changed, dropped);
			ParseIntProperty(root, "ThumbnailSnapToGridSizeX", 100, 1, 999999, sec, target, kept, changed, dropped);
			ParseIntProperty(root, "ThumbnailSnapToGridSizeY", 50, 1, 999999, sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "ShowThumbnailFrames", "ShowThumbnailFrames", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "ShowThumbnailsAlwaysOnTop", "ShowThumbnailsAlwaysOnTop", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "HideThumbnailsOnLostFocus", "HideThumbnailsOnLostFocus", sec, target, kept, changed, dropped);
			ParseIntProperty(root, "HideThumbnailsDelay", defaults.HideThumbnailsDelay, 0, 100, sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "HideActiveClientThumbnail", "HideActiveClientThumbnail", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "HideLoginClientThumbnail", "HideLoginClientThumbnail", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "PreventPreviews", "PreventPreviews", sec, target, kept, changed, dropped);
			ParseColorProperty(root, "PreventPreviewColor", defaults.PreventPreviewColor, sec, target, kept, changed, dropped);
			ParsePointProperty(root, "LoginThumbnailLocation", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "EnableClientLayoutTracking", "EnableClientLayoutTracking", sec, target, kept, changed, dropped);

			// Layout dictionaries
			ParsePointDictionary(root, "FlatLayout", sec, target, kept, changed, dropped);
			ParseNestedPointDictionary(root, "PerClientLayout", sec, target, kept, changed, dropped);
			ParseClientLayoutDictionary(root, "ClientLayout", sec, target, kept, changed, dropped);
		}

		private static void ParsePerClientSection(
			JObject root,
			ThumbnailConfiguration defaults,
			Size minSize,
			Size maxSize,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			const ProfileImportSection sec = ProfileImportSection.PerClient;

			// PerClientThumbnailSize (and renamed PerClientThumbnailSizes)
			string sizeKey = root.Property("PerClientThumbnailSizes") != null ? "PerClientThumbnailSizes" : "PerClientThumbnailSize";
			if (TryGetProperty(root, sizeKey, out JToken sizeDictTok) && sizeDictTok is JObject sizeObj)
			{
				Dictionary<string, Size> sizes = new Dictionary<string, Size>();
				bool isRename = string.Equals(sizeKey, "PerClientThumbnailSizes", StringComparison.OrdinalIgnoreCase);
				if (isRename)
				{
					changed.Add(new ProfileImportEntry(sec, "PerClientThumbnailSizes", ImportEntryKind.Changed, "PerClientThumbnailSizes", "PerClientThumbnailSize", "renamed", "renamed to PerClientThumbnailSize"));
				}

				foreach (JProperty prop in sizeObj.Properties())
				{
					string client = prop.Name;
					if (ProfileImportSections.IsSamplePlaceholder(client))
					{
						dropped.Add(new ProfileImportEntry(sec, $"PerClientThumbnailSize[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
						continue;
					}

					if (TryParseSize(prop.Value, out Size parsedSize))
					{
						int clampedW = Clamp(parsedSize.Width, minSize.Width, maxSize.Width);
						int clampedH = Clamp(parsedSize.Height, minSize.Height, maxSize.Height);
						Size clampedSize = new Size(clampedW, clampedH);
						sizes[client] = clampedSize;

						if (clampedSize != parsedSize)
						{
							changed.Add(new ProfileImportEntry(
								sec,
								$"PerClientThumbnailSize[{client}]",
								ImportEntryKind.Changed,
								$"{parsedSize.Width}, {parsedSize.Height}",
								$"{clampedSize.Width}, {clampedSize.Height}",
								"clamped",
								$"clamped from {parsedSize.Width}x{parsedSize.Height} to {clampedSize.Width}x{clampedSize.Height}"));
						}
						else
						{
							kept.Add(new ProfileImportEntry(
								sec,
								$"PerClientThumbnailSize[{client}]",
								ImportEntryKind.Kept,
								null,
								$"{parsedSize.Width}, {parsedSize.Height}",
								null,
								null));
						}
					}
					else
					{
						dropped.Add(new ProfileImportEntry(sec, $"PerClientThumbnailSize[{client}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "unparseable", "invalid size format"));
					}
				}
				target["PerClientThumbnailSize"] = sizes;
			}

			ParseEnumDictionary<ZoomAnchor>(root, "PerClientZoomAnchor", sec, target, kept, changed, dropped);
			ParseColorDictionary(root, "PerClientActiveClientHighlightColor", sec, target, kept, changed, dropped);
			ParseColorDictionary(root, "PerClientPreventPreviewColor", sec, target, kept, changed, dropped);
			ParseBoolDictionary(root, "PerClientPreventPreviews", sec, target, kept, changed, dropped);
			ParseStringDictionary(root, "PerClientCoreAffinity", sec, target, kept, changed, dropped);
			ParseStringDictionary(root, "PerClientAliases", sec, target, kept, changed, dropped);
			ParseBoolDictionary(root, "DisableThumbnail", sec, target, kept, changed, dropped);
			ParseStringList(root, "PriorityClients", sec, target, kept, changed, dropped);
			ParseStringList(root, "PriorityBoostAlwaysCpu", sec, target, kept, changed, dropped);
			ParseStringList(root, "LoginScreenCharacters", sec, target, kept, changed, dropped);
		}

		private static void ParseCycleAndHotkeysSection(
			JObject root,
			ThumbnailConfiguration defaults,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			const ProfileImportSection sec = ProfileImportSection.CycleAndHotkeys;

			ParseClientHotkeyDictionary(root, "ClientHotkey", sec, target, kept, changed, dropped);
			ParseHotkeyList(root, "MinimizeAllClientsHotkeys", sec, target, kept, changed, dropped);
			ParseHotkeyList(root, "RefreshMinimizedClientsHotkeys", sec, target, kept, changed, dropped);
			ParseHotkeyList(root, "ToggleHideAllPreviewsHotkeys", sec, target, kept, changed, dropped);
			ParseHotkeyList(root, "ToggleHotkeysHotkeys", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "CaretDisable", "CaretDisable", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "ContextualDisable", "ContextualDisable", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "CycleKeepStackOrder", "CycleKeepStackOrder", sec, target, kept, changed, dropped);
			ParseBoolDictionary(root, "CycleGroupExclusions", sec, target, kept, changed, dropped);

			// Dynamic CycleGroups or legacy CycleGroup1..5
			if (TryGetProperty(root, "CycleGroups", out JToken cgTok) && cgTok is JArray cgArr && cgArr.Count > 0)
			{
				List<CycleGroupConfiguration> groups = new List<CycleGroupConfiguration>();
				int index = 0;
				foreach (JToken gTok in cgArr)
				{
					index++;
					if (!(gTok is JObject gObj)) continue;
					CycleGroupConfiguration group = new CycleGroupConfiguration();
					group.Name = gObj.Value<string>("Name") ?? ("Group " + index);
					group.KeepPlace = gObj.Value<bool?>("KeepPlace") ?? false;
					group.ForwardHotkeys = CleanAndValidateHotkeys(gObj["ForwardHotkeys"], sec, $"{group.Name}.ForwardHotkeys", kept, changed, dropped);
					group.BackwardHotkeys = CleanAndValidateHotkeys(gObj["BackwardHotkeys"], sec, $"{group.Name}.BackwardHotkeys", kept, changed, dropped);

					group.ClientsOrder = new Dictionary<string, int>();
					if (gObj["ClientsOrder"] is JObject orderObj)
					{
						foreach (JProperty prop in orderObj.Properties())
						{
							if (ProfileImportSections.IsSamplePlaceholder(prop.Name))
							{
								dropped.Add(new ProfileImportEntry(sec, $"{group.Name}.ClientsOrder[{prop.Name}]", ImportEntryKind.Dropped, prop.Value?.ToString(), null, "placeholder", "sample placeholder skipped"));
								continue;
							}
							if (int.TryParse(prop.Value?.ToString(), out int pos))
							{
								group.ClientsOrder[prop.Name] = pos;
								kept.Add(new ProfileImportEntry(sec, $"{group.Name}.ClientsOrder[{prop.Name}]", ImportEntryKind.Kept, null, pos.ToString(), null, null));
							}
						}
					}
					groups.Add(group);
				}
				target["CycleGroups"] = groups;
				kept.Add(new ProfileImportEntry(sec, "CycleGroups", ImportEntryKind.Kept, null, $"{groups.Count} groups", null, null));
			}
			else
			{
				// Check for legacy cycle groups
				List<CycleGroupConfiguration> legacyGroups = ParseLegacyCycleGroups(root, sec, kept, changed, dropped);
				if (legacyGroups.Count > 0)
				{
					target["CycleGroups"] = legacyGroups;
					changed.Add(new ProfileImportEntry(sec, "CycleGroups", ImportEntryKind.Changed, "legacy CycleGroup1..5", $"{legacyGroups.Count} groups", "converted", "converted legacy cycle groups 1..5 into CycleGroups"));
				}
			}
		}

		private static void ParseColorsAndOverlaySection(
			JObject root,
			ThumbnailConfiguration defaults,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			const ProfileImportSection sec = ProfileImportSection.ColorsAndOverlay;

			ParseBoolProperty(root, "ShowThumbnailOverlays", "ShowThumbnailOverlays", sec, target, kept, changed, dropped);
			ParseColorProperty(root, "OverlayLabelColor", defaults.OverlayLabelColor, sec, target, kept, changed, dropped);
			ParseEnumProperty<ZoomAnchor>(root, "OverlayLabelAnchor", defaults.OverlayLabelAnchor, sec, target, kept, changed, dropped);
			ParseColorProperty(root, "OverlayLabelOutlineColor", defaults.OverlayLabelOutlineColor, sec, target, kept, changed, dropped);
			ParseIntProperty(root, "OverlayLabelOutlineSize", defaults.OverlayLabelOutlineSize, 0, 10, sec, target, kept, changed, dropped);

			// OverlayLabelFont and renamed OverlayLabelSize
			Font font = defaults.OverlayLabelFont ?? new Font(FontFamily.GenericSansSerif, 10.0F, FontStyle.Bold);
			bool hasFont = false;
			if (TryGetProperty(root, "OverlayLabelFont", out JToken fontTok))
			{
				if (TryParseFont(fontTok, out Font parsedFont))
				{
					font = parsedFont;
					hasFont = true;
					kept.Add(new ProfileImportEntry(sec, "OverlayLabelFont", ImportEntryKind.Kept, null, $"{font.FontFamily.Name}, {font.Size}pt", null, null));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(sec, "OverlayLabelFont", ImportEntryKind.Dropped, fontTok.ToString(), null, "unparseable", "invalid font format"));
				}
			}

			if (TryGetProperty(root, "OverlayLabelSize", out JToken sizeTok) && int.TryParse(sizeTok.ToString(), out int fontSize) && fontSize > 0)
			{
				font = new Font(font.FontFamily, fontSize, font.Style);
				changed.Add(new ProfileImportEntry(sec, "OverlayLabelSize", ImportEntryKind.Changed, sizeTok.ToString(), $"{fontSize}pt", "converted", "converted OverlayLabelSize into OverlayLabelFont size"));
				hasFont = true;
			}
			if (hasFont)
			{
				target["OverlayLabelFont"] = font;
			}

			ParseColorProperty(root, "SystemNameLabelColor", defaults.SystemNameLabelColor, sec, target, kept, changed, dropped);
			ParseFontProperty(root, "SystemNameLabelFont", defaults.SystemNameLabelFont, sec, target, kept, changed, dropped);
			ParseEnumProperty<ZoomAnchor>(root, "SystemNameLabelAnchor", defaults.SystemNameLabelAnchor, sec, target, kept, changed, dropped);
			ParseColorProperty(root, "SystemNameLabelOutlineColor", defaults.SystemNameLabelOutlineColor, sec, target, kept, changed, dropped);
			ParseIntProperty(root, "SystemNameLabelOutlineSize", defaults.SystemNameLabelOutlineSize, 0, 10, sec, target, kept, changed, dropped);
			ParseEnumProperty<ZoomAnchor>(root, "CycleGroupIndicatorAnchor", defaults.CycleGroupIndicatorAnchor, sec, target, kept, changed, dropped);

			ParseBoolProperty(root, "EnableActiveClientHighlight", "EnableActiveClientHighlight", sec, target, kept, changed, dropped);
			ParseColorProperty(root, "ActiveClientHighlightColor", defaults.ActiveClientHighlightColor, sec, target, kept, changed, dropped);
			ParseIntProperty(root, "ActiveClientHighlightThickness", defaults.ActiveClientHighlightThickness, 1, 6, sec, target, kept, changed, dropped);
			ParseEnumProperty<OutlineStyle>(root, "ActiveClientHighlightDashStyle", defaults.ActiveClientHighlightDashStyle, sec, target, kept, changed, dropped);

			ParseColorArray(root, "AlertColors", 10, sec, target, kept, changed, dropped);
			ParseIntProperty(root, "AlertSeconds", defaults.AlertSeconds, 1, 3600, sec, target, kept, changed, dropped);
			ParseIntProperty(root, "AlertThickness", defaults.AlertThickness, 1, 10, sec, target, kept, changed, dropped);
			ParseColorProperty(root, "AgressionColor", defaults.AgressionColor, sec, target, kept, changed, dropped);
			ParseIntProperty(root, "AgressionSeconds", defaults.AgressionSeconds, 1, 3600, sec, target, kept, changed, dropped);
			ParseEnumProperty<ZoomAnchor>(root, "AgressionAnchor", defaults.AgressionAnchor, sec, target, kept, changed, dropped);
			ParseIntProperty(root, "AgressionSize", defaults.AgressionSize, 1, 100, sec, target, kept, changed, dropped);
		}

		private static void ParseBehaviourSection(
			JObject root,
			ThumbnailConfiguration defaults,
			Dictionary<string, object> target,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			const ProfileImportSection sec = ProfileImportSection.Behaviour;

			ParseIntProperty(root, "ConfigVersion", defaults.ConfigVersion, 1, 100, sec, target, kept, changed, dropped);
			ParseStringProperty(root, "Language", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "DarkMode", "DarkMode", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "MinimizeToTray", "MinimizeToTray", sec, target, kept, changed, dropped);
			ParsePointProperty(root, "MainWindowLocation", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "MainWindowMinimized", "MainWindowMinimized", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "MinimizeInactiveClients", "MinimizeInactiveClients", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "UseLazyMinimize", "UseLazyMinimize", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "UnminimizeNextInCycle", "UnminimizeNextInCycle", sec, target, kept, changed, dropped);
			ParseEnumProperty<CaptionBarStyle>(root, "CaptionOnClientsStyle", defaults.CaptionOnClientsStyle, sec, target, kept, changed, dropped);
			ParseEnumProperty<AnimationStyle>(root, "WindowsAnimationStyle", defaults.WindowsAnimationStyle, sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "WindowsAnimationStyleChosen", "WindowsAnimationStyleChosen", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "PriorityBoostEnabled", "PriorityBoostEnabled", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "PriorityBoostFrontGpu", "PriorityBoostFrontGpu", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "PriorityBoostNextInCycle", "PriorityBoostNextInCycle", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "EveOPriorityHigh", "EveOPriorityHigh", sec, target, kept, changed, dropped);
			ParseStringProperty(root, "DefaultCoreAffinity", sec, target, kept, changed, dropped);

			string coreAffinityKey = root.Property("CoreAffinity") != null ? "CoreAffinity" : (root.Property("CoreAfffinity") != null ? "CoreAfffinity" : null);
			if (coreAffinityKey != null)
			{
				ParseBoolProperty(root, coreAffinityKey, "CoreAffinity", sec, target, kept, changed, dropped);
			}

			// WineCompatibilityMode & CompatibilityMode
			if (TryGetProperty(root, "CompatibilityMode", out JToken compatTok))
			{
#if LINUX
				if (bool.TryParse(compatTok.ToString(), out bool compat))
				{
					target["WineCompatibilityMode"] = compat;
					changed.Add(new ProfileImportEntry(sec, "CompatibilityMode", ImportEntryKind.Changed, compat.ToString(), compat.ToString(), "renamed", "renamed to WineCompatibilityMode"));
				}
#else
				changed.Add(new ProfileImportEntry(sec, "CompatibilityMode", ImportEntryKind.Changed, compatTok.ToString(), "false", "renamed", "renamed to WineCompatibilityMode (ignored on Windows)"));
#endif
			}
			else if (TryGetProperty(root, "WineCompatibilityMode", out JToken wineTok))
			{
				ParseBoolProperty(root, "WineCompatibilityMode", "WineCompatibilityMode", sec, target, kept, changed, dropped);
			}

			ParseBoolProperty(root, "ExcludeLoginScreensTogether", "ExcludeLoginScreensTogether", sec, target, kept, changed, dropped);
			ParseBoolProperty(root, "KeepCharacterAfterLogOff", "KeepCharacterAfterLogOff", sec, target, kept, changed, dropped);
			ParseStringProperty(root, "IconName", sec, target, kept, changed, dropped);
			ParseStringList(root, "ExecutablesToPreview", sec, target, kept, changed, dropped);
			ParseOtherPrograms(root, sec, target, kept, changed, dropped);
		}
	}
}
