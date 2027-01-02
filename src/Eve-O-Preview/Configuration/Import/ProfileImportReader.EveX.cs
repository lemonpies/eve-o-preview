using System;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
		private static ProfileImportReport ReadEveX(JObject root, string sourcePath)
		{
			if (!(root["_Profiles"] is JObject profilesObj) || !profilesObj.HasValues)
			{
				return new ProfileImportReport(sourcePath, false, "Not an EVE-O profile (no profiles found in EVE-X file).", ProfileImportDialect.EveX, null, null, null, null);
			}

			JObject globalSettings = root["global_Settings"] as JObject ?? new JObject();

			// EVE MultiPreview grew out of EVE-X-Preview and keeps its file's shape: the report names the program the file is from
			string dialect = IsMultiPreview(globalSettings) ? ProfileImportDialect.EveMultiPreview : ProfileImportDialect.EveX;
			string lastUsedProfile = globalSettings["LastUsedProfile"]?.ToString() ?? "";
			List<ProfileImportEntry> globalDropped = new List<ProfileImportEntry>();
			bool? snap = null;
			if (TryReadProperty(globalSettings, "ThumbnailSnap", ProfileImportSection.Previews, globalDropped, out bool snapVal))
			{
				snap = snapVal;
			}
			// The preview size limits are fixed in EVE-O (ThumbnailLimits): EVE-X's minimum size is not taken, so it locks no size
			if (globalSettings["ThumbnailMinimumSize"] != null && globalSettings["ThumbnailMinimumSize"].Type != JTokenType.Null)
			{
				globalDropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailMinimumSize", ImportEntryKind.Dropped, globalSettings["ThumbnailMinimumSize"].ToString(Newtonsoft.Json.Formatting.None), null, "no equivalent", "the preview size limits are fixed in EVE-BridgeView"));
			}
			if (globalSettings["Minimize_Delay"] != null)
			{
				globalDropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "Minimize_Delay", ImportEntryKind.Dropped, globalSettings["Minimize_Delay"]?.ToString(), null, "no equivalent", "minimize delay setting has no equivalent in EVE-BridgeView"));
			}
			// Its width and height are the size of new previews (TakeEveXPreviewSize)
			if (globalSettings["ThumbnailStartLocation"] is JObject startLocation && (startLocation["x"] != null || startLocation["y"] != null))
			{
				globalDropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailStartLocation.x/y", ImportEntryKind.Dropped, $"{startLocation["x"]}, {startLocation["y"]}", null, "no equivalent", "the start position of new previews has no equivalent in EVE-BridgeView"));
			}
			if (globalSettings["ThumbnailSnap_Distance"] != null)
			{
				globalDropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailSnap_Distance", ImportEntryKind.Dropped, globalSettings["ThumbnailSnap_Distance"]?.ToString(), null, "no equivalent", "thumbnail snap distance has no equivalent in EVE-BridgeView"));
			}

			DropUnreadEveXKeys(globalSettings, EveXReadGlobalKeys, globalDropped);

			List<string> profileNames = profilesObj.Properties().Select(p => p.Name).ToList();
			string defaultProfileName = profileNames.Find(p => p == lastUsedProfile)
				?? profileNames.Find(p => p.Equals(lastUsedProfile, StringComparison.OrdinalIgnoreCase))
				?? profileNames[0];

			// By exact name: both programs keep "PvP" and "pvp" as two profiles
			Dictionary<string, ProfileImportReport> profileReports = new Dictionary<string, ProfileImportReport>(StringComparer.Ordinal);

			foreach (string profName in profileNames)
			{
				JObject profObj = profilesObj[profName] as JObject ?? new JObject();
				ProfileImportReport rep = ConvertEveXProfile(profObj, sourcePath, dialect, globalSettings, snap, globalDropped);
				profileReports[profName] = rep;
			}

			ProfileImportReport defaultReport = profileReports[defaultProfileName];

			return new ProfileImportReport(
				sourcePath,
				true,
				null,
				dialect,
				defaultReport.Kept,
				defaultReport.Changed,
				defaultReport.Dropped,
				defaultReport.CreateConfiguration,
				profileNames,
				defaultProfileName,
				profileReports);
		}

		private static ProfileImportReport ConvertEveXProfile(
			JObject profObj,
			string sourcePath,
			string dialect,
			JObject globalSettings,
			bool? globalSnap,
			IReadOnlyList<ProfileImportEntry> globalDropped)
		{
			List<ProfileImportEntry> kept = new List<ProfileImportEntry>();
			List<ProfileImportEntry> changed = new List<ProfileImportEntry>();
			List<ProfileImportEntry> dropped = new List<ProfileImportEntry>(globalDropped);

			// The profile as EVE-O keeps it. A setting the file doesn't have, or has in a form that can't be read, is left out of it, so the
			// profile keeps EVE-O's own default
			JObject eveoRoot = new JObject { ["ConfigVersion"] = 2 };

			// 1. Client Settings
			JObject clientSettings = profObj["Client Settings"] as JObject ?? new JObject();
			if (TryReadProperty(clientSettings, "MinimizeInactiveClients", ProfileImportSection.Behaviour, dropped, out bool minimizeInactive))
			{
				eveoRoot["MinimizeInactiveClients"] = minimizeInactive;
				kept.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "MinimizeInactiveClients", ImportEntryKind.Kept, null, minimizeInactive.ToString(), null, null));
			}

			if (TryReadProperty(clientSettings, "TrackClientPossitions", ProfileImportSection.Previews, dropped, out bool trackPositions))
			{
				eveoRoot["EnableClientLayoutTracking"] = trackPositions;
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "TrackClientPossitions", ImportEntryKind.Changed, trackPositions.ToString(), trackPositions.ToString(), "renamed", "renamed to EnableClientLayoutTracking"));
			}

			List<string> priorityClients = new List<string>();
			// The membership test for the titles below, so a long list is not scanned once per title
			HashSet<string> seenPriorityClients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			if (clientSettings["Dont_Minimize_Clients"] is JArray dontMin)
			{
				foreach (JToken item in dontMin)
				{
					string rawName = item?.ToString().Trim();
					if (string.IsNullOrWhiteSpace(rawName) || ProfileImportHelpers.IsEveLoginScreenTitle(rawName))
					{
						continue;
					}

					if (ProfileImportSections.IsSamplePlaceholder(rawName))
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"Dont_Minimize_Clients[{rawName}]", ImportEntryKind.Dropped, rawName, null, "placeholder", "sample placeholder skipped"));
						continue;
					}

					string title = NormalizeEveXTitle(rawName);
					if (seenPriorityClients.Add(title))
					{
						priorityClients.Add(title);
					}
				}

				changed.Add(new ProfileImportEntry(ProfileImportSection.PerClient, "Dont_Minimize_Clients", ImportEntryKind.Changed, $"{priorityClients.Count} clients", $"{priorityClients.Count} clients", "converted", "converted Dont_Minimize_Clients to PriorityClients with title prefix"));
			}

			if (clientSettings["AlwaysMaximize"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "AlwaysMaximize", ImportEntryKind.Dropped, clientSettings["AlwaysMaximize"]?.ToString(), null, "no equivalent", "AlwaysMaximize has no equivalent in EVE-BridgeView"));
			}

			// 2. Thumbnail Settings
			JObject thumbSettings = profObj["Thumbnail Settings"] as JObject ?? new JObject();

			if (TryReadProperty(thumbSettings, "ThumbnailOpacity", ProfileImportSection.Previews, dropped, out int opVal))
			{
				bool isByte = StoresOpacityAsByte(globalSettings);
				double opacity = EveXOpacity(opVal, isByte);
				eveoRoot["ThumbnailsOpacity"] = opacity;
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailOpacity", ImportEntryKind.Changed, isByte ? opVal.ToString(CultureInfo.InvariantCulture) : $"{opVal}%", opacity.ToString("0.##", CultureInfo.InvariantCulture), "converted", string.Create(CultureInfo.InvariantCulture, $"opacity converted from {(isByte ? "0-255" : "percentage")} and clamped to {opacity:0.##}")));
			}

			if (TryReadProperty(thumbSettings, "ShowClientHighlightBorder", ProfileImportSection.ColorsAndOverlay, dropped, out bool showHighlight))
			{
				eveoRoot["EnableActiveClientHighlight"] = showHighlight;
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ShowClientHighlightBorder", ImportEntryKind.Changed, showHighlight.ToString(), showHighlight.ToString(), "renamed", "renamed to EnableActiveClientHighlight"));
			}

			string rawHighlightColor = thumbSettings["ClientHighligtColor"]?.ToString();
			if (!string.IsNullOrWhiteSpace(rawHighlightColor))
			{
				if (TryParseEveXColor(rawHighlightColor, out Color activeHighlightColor))
				{
					eveoRoot["ActiveClientHighlightColor"] = JToken.FromObject(activeHighlightColor);
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientHighligtColor", ImportEntryKind.Changed, rawHighlightColor, rawHighlightColor, "renamed", "renamed to ActiveClientHighlightColor"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientHighligtColor", ImportEntryKind.Dropped, rawHighlightColor, null, "unparseable", "invalid color format"));
				}
			}

			if (TryReadProperty(thumbSettings, "ClientHighligtBorderthickness", ProfileImportSection.ColorsAndOverlay, dropped, out int rawThickness))
			{
				int highlightThickness = Math.Clamp(rawThickness, ThumbnailLimits.ActiveClientHighlightThicknessMin, ThumbnailLimits.ActiveClientHighlightThicknessMax);
				eveoRoot["ActiveClientHighlightThickness"] = highlightThickness;
				if (highlightThickness != rawThickness)
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientHighligtBorderthickness", ImportEntryKind.Changed, rawThickness.ToString(), highlightThickness.ToString(), "clamped", $"clamped from {rawThickness} to {highlightThickness}"));
				}
				else
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientHighligtBorderthickness", ImportEntryKind.Changed, rawThickness.ToString(), highlightThickness.ToString(), "renamed", "renamed to ActiveClientHighlightThickness"));
				}
			}

			if (TryReadProperty(thumbSettings, "ShowThumbnailTextOverlay", ProfileImportSection.ColorsAndOverlay, dropped, out bool showOverlay))
			{
				eveoRoot["ShowThumbnailOverlays"] = showOverlay;
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ShowThumbnailTextOverlay", ImportEntryKind.Changed, showOverlay.ToString(), showOverlay.ToString(), "renamed", "renamed to ShowThumbnailOverlays"));
			}

			string rawTextColor = thumbSettings["ThumbnailTextColor"]?.ToString();
			if (!string.IsNullOrWhiteSpace(rawTextColor))
			{
				if (TryParseEveXColor(rawTextColor, out Color overlayColor))
				{
					eveoRoot["OverlayLabelColor"] = JToken.FromObject(overlayColor);
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ThumbnailTextColor", ImportEntryKind.Changed, rawTextColor, rawTextColor, "renamed", "renamed to OverlayLabelColor"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ThumbnailTextColor", ImportEntryKind.Dropped, rawTextColor, null, "unparseable", "invalid color format"));
				}
			}

			TakeEveXFont(thumbSettings, eveoRoot, changed, dropped);

			if (TryReadProperty(thumbSettings, "HideThumbnailsOnLostFocus", ProfileImportSection.Previews, dropped, out bool hideOnLostFocus))
			{
				eveoRoot["HideThumbnailsOnLostFocus"] = hideOnLostFocus;
				kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, "HideThumbnailsOnLostFocus", ImportEntryKind.Kept, null, hideOnLostFocus.ToString(), null, null));
			}

			if (TryReadProperty(thumbSettings, "ShowThumbnailsAlwaysOnTop", ProfileImportSection.Previews, dropped, out bool alwaysOnTop))
			{
				eveoRoot["ShowThumbnailsAlwaysOnTop"] = alwaysOnTop;
				kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ShowThumbnailsAlwaysOnTop", ImportEntryKind.Kept, null, alwaysOnTop.ToString(), null, null));
			}

			DropUnreadEveXKeys(thumbSettings, EveXReadThumbnailKeys, dropped);
			DropUnreadEveXKeys(clientSettings, EveXReadClientKeys, dropped);

			// 3. Global settings applied to profile
			if (globalSnap is bool enableSnap)
			{
				eveoRoot["EnableThumbnailSnap"] = enableSnap;
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailSnap", ImportEntryKind.Changed, enableSnap.ToString(), enableSnap.ToString(), "renamed", "renamed to EnableThumbnailSnap"));
			}

			List<string> toggleHotkeys = ReadEveXHotkey(globalSettings["Suspend_Hotkeys_Hotkey"]?.ToString(), "Suspend_Hotkeys_Hotkey", "converted Suspend_Hotkeys_Hotkey to ToggleHotkeysHotkeys", changed, dropped);

			// 4. Hotkeys
			Dictionary<string, string> clientHotkeys = new Dictionary<string, string>();
			// The characters met so far: EVE-X-Preview takes a character's first entry, whatever it holds, and never looks at a later one
			HashSet<string> hotkeyTitles = new HashSet<string>(StringComparer.Ordinal);
			if (profObj["Hotkeys"] is JArray hotkeysArr)
			{
				foreach (JToken item in hotkeysArr)
				{
					if (item is JObject hkObj)
					{
						foreach (JProperty prop in hkObj.Properties())
						{
							ProcessEveXHotkey(prop.Name, prop.Value?.ToString(), clientHotkeys, hotkeyTitles, kept, changed, dropped);
						}
					}
				}
			}
			else if (profObj["Hotkeys"] is JObject hotkeysObj)
			{
				foreach (JProperty prop in hotkeysObj.Properties())
				{
					ProcessEveXHotkey(prop.Name, prop.Value?.ToString(), clientHotkeys, hotkeyTitles, kept, changed, dropped);
				}
			}

			// 5. Client Possitions (and misspelled Client Positions)
			Dictionary<string, ClientLayout> clientLayouts = new Dictionary<string, ClientLayout>();
			JToken rawClientPositionsTok = profObj["Client Possitions"] ?? profObj["Client Positions"];
			if (rawClientPositionsTok is JObject possitionsObj)
			{
				foreach (JProperty prop in possitionsObj.Properties())
				{
					string rawName = prop.Name;
					if (ProfileImportHelpers.IsEveLoginScreenTitle(rawName))
					{
						continue;
					}
					if (ProfileImportSections.IsSamplePlaceholder(rawName))
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"ClientLayout[{rawName}]", ImportEntryKind.Dropped, prop.Value?.ToString(Newtonsoft.Json.Formatting.None), null, "placeholder", "sample placeholder skipped"));
						continue;
					}

					string title = NormalizeEveXTitle(rawName);
					if (prop.Value is JObject locObj)
					{
						int lx = 0;
						int ly = 0;
						int lw = 0;
						int lh = 0;
						bool isMax = false;

						// EVE-O has no size of its own for a client's window, so a place without one is no place
						JToken wTok = locObj["width"] ?? locObj["Width"];
						JToken hTok = locObj["height"] ?? locObj["Height"];
						bool parseOk = TryReadValue(wTok, out lw) & TryReadValue(hTok, out lh);

						JToken xTok = locObj["x"] ?? locObj["X"];
						if (xTok != null && !TryReadValue(xTok, out lx)) parseOk = false;

						JToken yTok = locObj["y"] ?? locObj["Y"];
						if (yTok != null && !TryReadValue(yTok, out ly)) parseOk = false;

						JToken maxTok = locObj["IsMaximized"] ?? locObj["isMaximized"];
						if (maxTok != null && !TryReadValue(maxTok, out isMax)) parseOk = false;

						if (parseOk)
						{
							clientLayouts[title] = new ClientLayout(lx, ly, lw, lh, isMax);
							kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"ClientLayout[{title}]", ImportEntryKind.Kept, null, $"{lx},{ly} {lw}x{lh}", null, null));
						}
						else
						{
							dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"ClientLayout[{title}]", ImportEntryKind.Dropped, prop.Value?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
						}
					}
					else
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"ClientLayout[{title}]", ImportEntryKind.Dropped, prop.Value?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
					}
				}
			}
			else if (rawClientPositionsTok != null && rawClientPositionsTok.Type != JTokenType.Null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ClientLayout", ImportEntryKind.Dropped, rawClientPositionsTok.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
			}

			// 6. Thumbnail Positions -> FlatLayout + PerClientThumbnailSize (with layout note)
			Dictionary<string, Point> flatLayout = new Dictionary<string, Point>();
			Dictionary<string, Size> perClientSizes = new Dictionary<string, Size>();
			if (profObj["Thumbnail Positions"] is JObject thumbPosObj)
			{
				bool hasAnyPositions = false;
				foreach (JProperty prop in thumbPosObj.Properties())
				{
					string rawName = prop.Name;
					if (ProfileImportHelpers.IsEveLoginScreenTitle(rawName))
					{
						continue;
					}
					if (ProfileImportSections.IsSamplePlaceholder(rawName))
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"FlatLayout[{rawName}]", ImportEntryKind.Dropped, prop.Value?.ToString(Newtonsoft.Json.Formatting.None), null, "placeholder", "sample placeholder skipped"));
						continue;
					}

					string title = NormalizeEveXTitle(rawName);
					if (prop.Value is JObject posObj)
					{
						int tx = 0;
						int ty = 0;
						int tw = 0;
						int th = 0;
						bool parseOk = true;

						JToken xTok = posObj["x"] ?? posObj["X"];
						if (xTok != null && !TryReadValue(xTok, out tx)) parseOk = false;

						JToken yTok = posObj["y"] ?? posObj["Y"];
						if (yTok != null && !TryReadValue(yTok, out ty)) parseOk = false;

						JToken wTok = posObj["width"] ?? posObj["Width"];
						if (wTok != null && !TryReadValue(wTok, out tw)) parseOk = false;

						JToken hTok = posObj["height"] ?? posObj["Height"];
						if (hTok != null && !TryReadValue(hTok, out th)) parseOk = false;

						if (parseOk)
						{
							flatLayout[title] = new Point(tx, ty);
							// Without a size of its own the preview has the common one
							if (wTok != null && hTok != null)
							{
								perClientSizes[title] = new Size(tw, th);
							}

							hasAnyPositions = true;

							kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"FlatLayout[{title}]", ImportEntryKind.Kept, null, $"{tx}, {ty}", null, null));
						}
						else
						{
							dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"FlatLayout[{title}]", ImportEntryKind.Dropped, prop.Value?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
						}
					}
					else
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"FlatLayout[{title}]", ImportEntryKind.Dropped, prop.Value?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
					}
				}

				if (hasAnyPositions)
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "Thumbnail Positions", ImportEntryKind.Changed, "Thumbnail Positions", "FlatLayout", "dpi note", "positions saved by EVE-X may be off on a scaled display"));
				}

				if (perClientSizes.Count > 0)
				{
					ProfileImportHelpers.ClampPerClientSizes(perClientSizes, kept, changed);
				}
			}
			else if (profObj["Thumbnail Positions"] != null && profObj["Thumbnail Positions"].Type != JTokenType.Null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "Thumbnail Positions", ImportEntryKind.Dropped, profObj["Thumbnail Positions"]?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
			}

			// 7. Hotkey Groups -> CycleGroups
			List<CycleGroupConfiguration> cycleGroups = new List<CycleGroupConfiguration>();
			bool groupKeyHasWildcard = false;
			if (profObj["Hotkey Groups"] is JObject groupsObj)
			{
				foreach (JProperty prop in groupsObj.Properties())
				{
					string groupName = prop.Name;
					if (prop.Value is JObject grpObj)
					{
						Dictionary<string, int> clientsOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
						int orderIndex = 1;

						if (grpObj["Characters"] is JArray charsArr)
						{
							foreach (JToken charTok in charsArr)
							{
								string rawName = charTok?.ToString().Trim();
								if (string.IsNullOrWhiteSpace(rawName) || ProfileImportHelpers.IsEveLoginScreenTitle(rawName))
								{
									continue;
								}
								if (ProfileImportSections.IsSamplePlaceholder(rawName))
								{
									dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ClientsOrder[{rawName}]", ImportEntryKind.Dropped, rawName, null, "placeholder", "sample placeholder skipped"));
									continue;
								}

								string title = NormalizeEveXTitle(rawName);
								if (!clientsOrder.ContainsKey(title))
								{
									clientsOrder[title] = orderIndex++;
								}
							}
						}

						if (clientsOrder.Count > 0)
						{
							string rawFwd = grpObj["ForwardsHotkey"]?.ToString() ?? grpObj["ForwardHotkey"]?.ToString();
							List<string> fwdKeys = ReadEveXGroupKey(rawFwd, $"{groupName}.ForwardHotkeys", ref groupKeyHasWildcard, changed, dropped);

							string rawBwd = grpObj["BackwardsHotkey"]?.ToString() ?? grpObj["BackwardHotkey"]?.ToString();
							List<string> bwdKeys = ReadEveXGroupKey(rawBwd, $"{groupName}.BackwardHotkeys", ref groupKeyHasWildcard, changed, dropped);

							cycleGroups.Add(new CycleGroupConfiguration
							{
								Name = groupName,
								ClientsOrder = clientsOrder,
								ForwardHotkeys = fwdKeys,
								BackwardHotkeys = bwdKeys
							});

							kept.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{groupName}]", ImportEntryKind.Kept, null, $"{clientsOrder.Count} clients", null, null));
						}
						else
						{
							dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{groupName}]", ImportEntryKind.Dropped, groupName, null, "empty cycle group dropped", "empty cycle group dropped"));
						}
					}
					else
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{groupName}]", ImportEntryKind.Dropped, prop.Value?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
					}
				}
			}
			else if (profObj["Hotkey Groups"] != null && profObj["Hotkey Groups"].Type != JTokenType.Null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "Hotkey Groups", ImportEntryKind.Dropped, profObj["Hotkey Groups"]?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
			}

			AddEveXLoginScreenGroup(globalSettings, cycleGroups, ref groupKeyHasWildcard, kept, changed, dropped);

			// 8. Thumbnail Visibility -> DisableThumbnail
			Dictionary<string, bool> disableThumbnail = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
			if (profObj["Thumbnail Visibility"] is JArray visArr)
			{
				foreach (JToken item in visArr)
				{
					ProcessEveXVisibility(item?.ToString(), disableThumbnail, kept, dropped);
				}
			}
			else if (profObj["Thumbnail Visibility"] is JObject visObj)
			{
				foreach (JProperty prop in visObj.Properties())
				{
					// EVE-X-Preview lists hidden previews only (1); EVE MultiPreview writes 0 for a preview set to shown
					if (TryReadEveXFlag(prop.Value, out bool hidden) && !hidden)
					{
						continue;
					}

					ProcessEveXVisibility(prop.Name, disableThumbnail, kept, dropped);
				}
			}

			// 9. Custom Colors -> PerClientActiveClientHighlightColor
			Dictionary<string, Color> perClientHighlight = ReadEveXCustomColors(profObj["Custom Colors"], kept, dropped);

			// 10. What the profile holds beside these, by name only
			DropUnreadEveXKeys(profObj, EveXReadProfileKeys, dropped);

			// 11. Configuration Factory
			eveoRoot["FlatLayout"] = JObject.FromObject(flatLayout);
			eveoRoot["ClientLayout"] = JObject.FromObject(clientLayouts);
			eveoRoot["PerClientThumbnailSize"] = JObject.FromObject(perClientSizes);
			eveoRoot["PerClientActiveClientHighlightColor"] = JObject.FromObject(perClientHighlight);
			eveoRoot["DisableThumbnail"] = JObject.FromObject(disableThumbnail);
			eveoRoot["PriorityClients"] = JArray.FromObject(priorityClients);
			eveoRoot["ClientHotkey"] = JObject.FromObject(clientHotkeys);
			eveoRoot["CycleGroups"] = JArray.FromObject(cycleGroups);
			eveoRoot["ToggleHotkeysHotkeys"] = JArray.FromObject(toggleHotkeys);
			TakeEveXGlobalSettings(globalSettings, eveoRoot, kept, changed, dropped);
			TakeEveXHeldModifiers(globalSettings, groupKeyHasWildcard, eveoRoot, kept, dropped);

			Func<ISet<ProfileImportSection>, ThumbnailConfiguration> factory = ProfileImportHelpers.CreateFilteredConfigFactory(eveoRoot);

			return new ProfileImportReport(sourcePath, true, null, dialect, kept, changed, dropped, factory);
		}

		private static void ProcessEveXHotkey(
			string rawName,
			string rawHotkey,
			Dictionary<string, string> clientHotkeys,
			HashSet<string> hotkeyTitles,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (string.IsNullOrWhiteSpace(rawName) || ProfileImportHelpers.IsEveLoginScreenTitle(rawName))
			{
				return;
			}

			if (ProfileImportSections.IsSamplePlaceholder(rawName))
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"Hotkeys[{rawName}]", ImportEntryKind.Dropped, rawHotkey, null, "placeholder", "sample placeholder skipped"));
				return;
			}

			string title = NormalizeEveXTitle(rawName);
			bool isFirst = hotkeyTitles.Add(title);
			if (string.IsNullOrWhiteSpace(rawHotkey))
			{
				return;
			}

			if (!isFirst)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"ClientHotkey[{title}]", ImportEntryKind.Dropped, rawHotkey, null, "extra key", "the character is listed twice: its first hotkey is kept"));
				return;
			}

			if (AhkHotkeyReader.TryRead(rawHotkey, out _, out string formatted, out string refusal))
			{
				clientHotkeys[title] = formatted;
				if (!string.Equals(rawHotkey, formatted, StringComparison.Ordinal))
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"ClientHotkey[{title}]", ImportEntryKind.Changed, rawHotkey, formatted, "converted", $"normalized hotkey from '{rawHotkey}' to '{formatted}'"));
				}
				else
				{
					kept.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"ClientHotkey[{title}]", ImportEntryKind.Kept, null, formatted, null, null));
				}
			}
			else
			{
				string reason = refusal != null && refusal.Contains("not supported") ? "refused" : (refusal != null && refusal.Contains("can't be hotkeys") ? "refused" : "unparseable");
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"ClientHotkey[{title}]", ImportEntryKind.Dropped, rawHotkey, null, reason, refusal ?? $"unparseable hotkey '{rawHotkey}'"));
			}
		}

		private static void ProcessEveXVisibility(
			string rawName,
			Dictionary<string, bool> disableThumbnail,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> dropped)
		{
			if (string.IsNullOrWhiteSpace(rawName) || ProfileImportHelpers.IsEveLoginScreenTitle(rawName))
			{
				return;
			}

			if (ProfileImportSections.IsSamplePlaceholder(rawName))
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"DisableThumbnail[{rawName}]", ImportEntryKind.Dropped, rawName, null, "placeholder", "sample placeholder skipped"));
				return;
			}

			string title = NormalizeEveXTitle(rawName);
			disableThumbnail[title] = true;
			kept.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"DisableThumbnail[{title}]", ImportEntryKind.Kept, null, "true", null, null));
		}
	}
}
