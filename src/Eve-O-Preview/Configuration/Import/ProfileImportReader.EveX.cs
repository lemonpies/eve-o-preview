using System;
using System.Collections.Generic;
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

			string lastUsedProfile = globalSettings["LastUsedProfile"]?.ToString() ?? "";
			List<ProfileImportEntry> globalDropped = new List<ProfileImportEntry>();
			bool? snap = null;
			if (TryReadProperty(globalSettings, "ThumbnailSnap", ProfileImportSection.Previews, globalDropped, out bool snapVal))
			{
				snap = snapVal;
			}
			JToken minSizeTok = globalSettings["ThumbnailMinimumSize"];
			string suspendHotkey = globalSettings["Suspend_Hotkeys_Hotkey"]?.ToString();
			if (globalSettings["Minimize_Delay"] != null)
			{
				globalDropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "Minimize_Delay", ImportEntryKind.Dropped, globalSettings["Minimize_Delay"]?.ToString(), null, "no equivalent", "minimize delay setting has no equivalent in heavy"));
			}
			if (globalSettings["ThumbnailStartLocation"] != null)
			{
				globalDropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailStartLocation", ImportEntryKind.Dropped, globalSettings["ThumbnailStartLocation"]?.ToString(Newtonsoft.Json.Formatting.None), null, "no equivalent", "thumbnail start location has no equivalent in heavy"));
			}
			if (globalSettings["ThumbnailSnap_Distance"] != null)
			{
				globalDropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailSnap_Distance", ImportEntryKind.Dropped, globalSettings["ThumbnailSnap_Distance"]?.ToString(), null, "no equivalent", "thumbnail snap distance has no equivalent in heavy"));
			}

			List<string> profileNames = profilesObj.Properties().Select(p => p.Name).ToList();
			string defaultProfileName = profileNames.Contains(lastUsedProfile, StringComparer.OrdinalIgnoreCase)
				? profileNames.First(p => p.Equals(lastUsedProfile, StringComparison.OrdinalIgnoreCase))
				: profileNames[0];

			Dictionary<string, ProfileImportReport> profileReports = new Dictionary<string, ProfileImportReport>(StringComparer.OrdinalIgnoreCase);

			foreach (string profName in profileNames)
			{
				JObject profObj = profilesObj[profName] as JObject ?? new JObject();
				ProfileImportReport rep = ConvertEveXProfile(profObj, sourcePath, snap, minSizeTok, suspendHotkey, globalDropped);
				profileReports[profName] = rep;
			}

			ProfileImportReport defaultReport = profileReports[defaultProfileName];

			return new ProfileImportReport(
				sourcePath,
				true,
				null,
				ProfileImportDialect.EveX,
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
			bool? globalSnap,
			JToken globalMinSizeTok,
			string globalSuspendHotkey,
			IReadOnlyList<ProfileImportEntry> globalDropped)
		{
			List<ProfileImportEntry> kept = new List<ProfileImportEntry>();
			List<ProfileImportEntry> changed = new List<ProfileImportEntry>();
			List<ProfileImportEntry> dropped = new List<ProfileImportEntry>(globalDropped);

			// 1. Client Settings
			JObject clientSettings = profObj["Client Settings"] as JObject ?? new JObject();
			bool minimizeInactive = false;
			if (TryReadProperty(clientSettings, "MinimizeInactiveClients", ProfileImportSection.Behaviour, dropped, out bool minInactiveVal))
			{
				minimizeInactive = minInactiveVal;
				kept.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "MinimizeInactiveClients", ImportEntryKind.Kept, null, minimizeInactive.ToString(), null, null));
			}

			bool trackPositions = false;
			if (TryReadProperty(clientSettings, "TrackClientPossitions", ProfileImportSection.Previews, dropped, out bool trackPosVal))
			{
				trackPositions = trackPosVal;
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "TrackClientPossitions", ImportEntryKind.Changed, trackPositions.ToString(), trackPositions.ToString(), "renamed", "renamed to EnableClientLayoutTracking"));
			}

			List<string> priorityClients = new List<string>();
			if (clientSettings["Dont_Minimize_Clients"] is JArray dontMin)
			{
				foreach (JToken item in dontMin)
				{
					string rawName = item?.ToString().Trim();
					if (string.IsNullOrWhiteSpace(rawName) || IsEveLoginScreenTitle(rawName))
					{
						continue;
					}

					if (ProfileImportSections.IsSamplePlaceholder(rawName))
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"Dont_Minimize_Clients[{rawName}]", ImportEntryKind.Dropped, rawName, null, "placeholder", "sample placeholder skipped"));
						continue;
					}

					string title = NormalizeClientTitle(rawName);
					if (!priorityClients.Contains(title, StringComparer.OrdinalIgnoreCase))
					{
						priorityClients.Add(title);
					}
				}

				changed.Add(new ProfileImportEntry(ProfileImportSection.PerClient, "Dont_Minimize_Clients", ImportEntryKind.Changed, $"{priorityClients.Count} clients", $"{priorityClients.Count} clients", "converted", "converted Dont_Minimize_Clients to PriorityClients with title prefix"));
			}

			if (clientSettings["AlwaysMaximize"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "AlwaysMaximize", ImportEntryKind.Dropped, clientSettings["AlwaysMaximize"]?.ToString(), null, "no equivalent", "AlwaysMaximize has no equivalent in heavy"));
			}

			// 2. Thumbnail Settings
			JObject thumbSettings = profObj["Thumbnail Settings"] as JObject ?? new JObject();

			int rawOpacity = 80;
			double opacity = 0.8;
			if (TryReadProperty(thumbSettings, "ThumbnailOpacity", ProfileImportSection.Previews, dropped, out int opVal))
			{
				rawOpacity = opVal;
				opacity = Math.Clamp(rawOpacity / 100.0, 0.2, 1.0);
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailOpacity", ImportEntryKind.Changed, $"{rawOpacity}%", $"{opacity:0.##}", "converted", $"opacity converted from percentage and clamped to {opacity:0.##}"));
			}

			bool showHighlight = true;
			if (TryReadProperty(thumbSettings, "ShowClientHighlightBorder", ProfileImportSection.ColorsAndOverlay, dropped, out bool shVal))
			{
				showHighlight = shVal;
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ShowClientHighlightBorder", ImportEntryKind.Changed, showHighlight.ToString(), showHighlight.ToString(), "renamed", "renamed to EnableActiveClientHighlight"));
			}

			Color activeHighlightColor = Color.Blue;
			string rawHighlightColor = thumbSettings["ClientHighligtColor"]?.ToString();
			if (!string.IsNullOrWhiteSpace(rawHighlightColor))
			{
				if (TryParseColor(rawHighlightColor, out Color c))
				{
					activeHighlightColor = c;
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientHighligtColor", ImportEntryKind.Changed, rawHighlightColor, rawHighlightColor, "renamed", "renamed to ActiveClientHighlightColor"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientHighligtColor", ImportEntryKind.Dropped, rawHighlightColor, null, "unparseable", "invalid color format"));
				}
			}

			int rawThickness = 3;
			int highlightThickness = 3;
			if (TryReadProperty(thumbSettings, "ClientHighligtBorderthickness", ProfileImportSection.ColorsAndOverlay, dropped, out int thVal))
			{
				rawThickness = thVal;
				highlightThickness = Math.Clamp(rawThickness, 1, 6);
				if (highlightThickness != rawThickness)
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientHighligtBorderthickness", ImportEntryKind.Changed, rawThickness.ToString(), highlightThickness.ToString(), "clamped", $"clamped from {rawThickness} to {highlightThickness}"));
				}
				else
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientHighligtBorderthickness", ImportEntryKind.Changed, rawThickness.ToString(), highlightThickness.ToString(), "renamed", "renamed to ActiveClientHighlightThickness"));
				}
			}

			bool showOverlay = true;
			if (TryReadProperty(thumbSettings, "ShowThumbnailTextOverlay", ProfileImportSection.ColorsAndOverlay, dropped, out bool soVal))
			{
				showOverlay = soVal;
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ShowThumbnailTextOverlay", ImportEntryKind.Changed, showOverlay.ToString(), showOverlay.ToString(), "renamed", "renamed to ShowThumbnailOverlays"));
			}

			Color overlayColor = Color.White;
			string rawTextColor = thumbSettings["ThumbnailTextColor"]?.ToString();
			if (!string.IsNullOrWhiteSpace(rawTextColor))
			{
				if (TryParseColor(rawTextColor, out Color tc))
				{
					overlayColor = tc;
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ThumbnailTextColor", ImportEntryKind.Changed, rawTextColor, rawTextColor, "renamed", "renamed to OverlayLabelColor"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ThumbnailTextColor", ImportEntryKind.Dropped, rawTextColor, null, "unparseable", "invalid color format"));
				}
			}

			string fontFam = thumbSettings["ThumbnailTextFont"]?.ToString();
			float fontSize = 12f;
			if (TryReadProperty(thumbSettings, "ThumbnailTextSize", ProfileImportSection.ColorsAndOverlay, dropped, out float fsVal))
			{
				fontSize = fsVal;
			}
			Font overlayFont;
			try
			{
				overlayFont = !string.IsNullOrWhiteSpace(fontFam)
					? new Font(fontFam, fontSize > 0 ? fontSize : 12f, FontStyle.Bold)
					: new Font(ThumbnailLimits.DefaultFontFamily, fontSize > 0 ? fontSize : 12f, FontStyle.Bold);
			}
			catch (Exception) // Protects against GDI+ ArgumentException when font family is unknown or invalid on this system
			{
				overlayFont = new Font(ThumbnailLimits.DefaultFontFamily, fontSize > 0 ? fontSize : 12f, FontStyle.Bold);
			}
			changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ThumbnailTextFont/Size", ImportEntryKind.Changed, $"{fontFam ?? "default"} {fontSize}pt", $"{overlayFont.FontFamily.Name} {overlayFont.Size}pt", "converted", "converted to OverlayLabelFont"));

			bool hideOnLostFocus = false;
			if (TryReadProperty(thumbSettings, "HideThumbnailsOnLostFocus", ProfileImportSection.Previews, dropped, out bool hlfVal))
			{
				hideOnLostFocus = hlfVal;
				kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, "HideThumbnailsOnLostFocus", ImportEntryKind.Kept, null, hideOnLostFocus.ToString(), null, null));
			}

			bool alwaysOnTop = true;
			if (TryReadProperty(thumbSettings, "ShowThumbnailsAlwaysOnTop", ProfileImportSection.Previews, dropped, out bool aotVal))
			{
				alwaysOnTop = aotVal;
				kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ShowThumbnailsAlwaysOnTop", ImportEntryKind.Kept, null, alwaysOnTop.ToString(), null, null));
			}

			if (thumbSettings["ClientIABorderColor"] != null || thumbSettings["ClientIABorderthickness"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientIABorderColor/thickness", ImportEntryKind.Dropped, "inactive border", null, "no equivalent", "inactive border colour and thickness have no equivalent in heavy"));
			}
			if (thumbSettings["TextColor"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "TextColor", ImportEntryKind.Dropped, thumbSettings["TextColor"]?.ToString(), null, "no equivalent", "per-character text colour has no equivalent in heavy"));
			}
			if (thumbSettings["TextMargin"] != null || thumbSettings["ThumbnailTextMargin"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ThumbnailTextMargin", ImportEntryKind.Dropped, "text margins", null, "no equivalent", "text margins have no equivalent in heavy"));
			}
			if (thumbSettings["DisableLiveThumbnail"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "DisableLiveThumbnail", ImportEntryKind.Dropped, "DisableLiveThumbnail", null, "not supported", "DisableLiveThumbnail is not supported"));
			}
			if (thumbSettings["CharScreenHotkey"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "CharScreenHotkey", ImportEntryKind.Dropped, "CharScreenHotkey", null, "not supported", "CharScreenHotkey is not supported"));
			}

			// 3. Global settings applied to profile
			bool enableSnap = globalSnap ?? true;
			changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailSnap", ImportEntryKind.Changed, enableSnap.ToString(), enableSnap.ToString(), "renamed", "renamed to EnableThumbnailSnap"));

			Size minSize = new Size(50, 50);
			if (globalMinSizeTok is JObject minSizeObj)
			{
				int mw = 50;
				int mh = 50;
				bool wOk = TryReadProperty(minSizeObj, "width", ProfileImportSection.Previews, null, out int w1)
					|| TryReadProperty(minSizeObj, "Width", ProfileImportSection.Previews, null, out w1);
				if (wOk) mw = w1;

				bool hOk = TryReadProperty(minSizeObj, "height", ProfileImportSection.Previews, null, out int h1)
					|| TryReadProperty(minSizeObj, "Height", ProfileImportSection.Previews, null, out h1);
				if (hOk) mh = h1;

				if (wOk || hOk)
				{
					minSize = new Size(mw, mh);
					kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailMinimumSize", ImportEntryKind.Kept, null, $"{mw}, {mh}", null, null));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailMinimumSize", ImportEntryKind.Dropped, globalMinSizeTok.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "invalid minimum size dimensions"));
				}
			}
			else if (globalMinSizeTok != null && globalMinSizeTok.Type != JTokenType.Null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailMinimumSize", ImportEntryKind.Dropped, globalMinSizeTok.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
			}

			List<string> toggleHotkeys = new List<string>();
			if (!string.IsNullOrWhiteSpace(globalSuspendHotkey))
			{
				if (AhkHotkeyReader.TryRead(globalSuspendHotkey, out _, out string formattedSuspend, out string suspendRefusal))
				{
					toggleHotkeys.Add(formattedSuspend);
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "Suspend_Hotkeys_Hotkey", ImportEntryKind.Changed, globalSuspendHotkey, formattedSuspend, "converted", "converted Suspend_Hotkeys_Hotkey to ToggleHotkeysHotkeys"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "Suspend_Hotkeys_Hotkey", ImportEntryKind.Dropped, globalSuspendHotkey, null, "refused", suspendRefusal ?? "unparseable"));
				}
			}

			// 4. Hotkeys
			Dictionary<string, string> clientHotkeys = new Dictionary<string, string>();
			if (profObj["Hotkeys"] is JArray hotkeysArr)
			{
				foreach (JToken item in hotkeysArr)
				{
					if (item is JObject hkObj)
					{
						foreach (JProperty prop in hkObj.Properties())
						{
							ProcessEveXHotkey(prop.Name, prop.Value?.ToString(), clientHotkeys, kept, changed, dropped);
						}
					}
				}
			}
			else if (profObj["Hotkeys"] is JObject hotkeysObj)
			{
				foreach (JProperty prop in hotkeysObj.Properties())
				{
					ProcessEveXHotkey(prop.Name, prop.Value?.ToString(), clientHotkeys, kept, changed, dropped);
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
					if (IsEveLoginScreenTitle(rawName))
					{
						continue;
					}
					if (ProfileImportSections.IsSamplePlaceholder(rawName))
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"ClientLayout[{rawName}]", ImportEntryKind.Dropped, prop.Value?.ToString(Newtonsoft.Json.Formatting.None), null, "placeholder", "sample placeholder skipped"));
						continue;
					}

					string title = NormalizeClientTitle(rawName);
					if (prop.Value is JObject locObj)
					{
						int lx = 0;
						int ly = 0;
						int lw = 1024;
						int lh = 768;
						bool isMax = false;
						bool parseOk = true;

						JToken xTok = locObj["x"] ?? locObj["X"];
						if (xTok != null && !TryReadValue(xTok, out lx)) parseOk = false;

						JToken yTok = locObj["y"] ?? locObj["Y"];
						if (yTok != null && !TryReadValue(yTok, out ly)) parseOk = false;

						JToken wTok = locObj["width"] ?? locObj["Width"];
						if (wTok != null && !TryReadValue(wTok, out lw)) parseOk = false;

						JToken hTok = locObj["height"] ?? locObj["Height"];
						if (hTok != null && !TryReadValue(hTok, out lh)) parseOk = false;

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
					if (IsEveLoginScreenTitle(rawName))
					{
						continue;
					}
					if (ProfileImportSections.IsSamplePlaceholder(rawName))
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"FlatLayout[{rawName}]", ImportEntryKind.Dropped, prop.Value?.ToString(Newtonsoft.Json.Formatting.None), null, "placeholder", "sample placeholder skipped"));
						continue;
					}

					string title = NormalizeClientTitle(rawName);
					if (prop.Value is JObject posObj)
					{
						int tx = 0;
						int ty = 0;
						int tw = 250;
						int th = 140;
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
							perClientSizes[title] = new Size(tw, th);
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
					ThumbnailConfiguration scratch = new ThumbnailConfiguration();
					scratch.ThumbnailMinimumSize = minSize;
					scratch.ApplyRestrictions();
					scratch.PerClientThumbnailSize = perClientSizes;
					ClampPerClientSizes(scratch, scratch.ThumbnailMinimumSize, scratch.ThumbnailMaximumSize, kept, changed);
				}
			}
			else if (profObj["Thumbnail Positions"] != null && profObj["Thumbnail Positions"].Type != JTokenType.Null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "Thumbnail Positions", ImportEntryKind.Dropped, profObj["Thumbnail Positions"]?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
			}

			// 7. Hotkey Groups -> CycleGroups
			List<CycleGroupConfiguration> cycleGroups = new List<CycleGroupConfiguration>();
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
								if (string.IsNullOrWhiteSpace(rawName) || IsEveLoginScreenTitle(rawName))
								{
									continue;
								}
								if (ProfileImportSections.IsSamplePlaceholder(rawName))
								{
									dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ClientsOrder[{rawName}]", ImportEntryKind.Dropped, rawName, null, "placeholder", "sample placeholder skipped"));
									continue;
								}

								string title = NormalizeClientTitle(rawName);
								if (!clientsOrder.ContainsKey(title))
								{
									clientsOrder[title] = orderIndex++;
								}
							}
						}

						List<string> fwdKeys = new List<string>();
						string rawFwd = grpObj["ForwardsHotkey"]?.ToString() ?? grpObj["ForwardHotkey"]?.ToString();
						if (!string.IsNullOrWhiteSpace(rawFwd))
						{
							if (AhkHotkeyReader.TryRead(rawFwd, out _, out string fwdFormatted, out string fwdRefusal))
							{
								fwdKeys.Add(fwdFormatted);
								changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ForwardHotkeys", ImportEntryKind.Changed, rawFwd, fwdFormatted, "converted", "converted hotkey"));
							}
							else
							{
								dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ForwardHotkeys", ImportEntryKind.Dropped, rawFwd, null, "refused", fwdRefusal ?? "unparseable"));
							}
						}

						List<string> bwdKeys = new List<string>();
						string rawBwd = grpObj["BackwardsHotkey"]?.ToString() ?? grpObj["BackwardHotkey"]?.ToString();
						if (!string.IsNullOrWhiteSpace(rawBwd))
						{
							if (AhkHotkeyReader.TryRead(rawBwd, out _, out string bwdFormatted, out string bwdRefusal))
							{
								bwdKeys.Add(bwdFormatted);
								changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.BackwardHotkeys", ImportEntryKind.Changed, rawBwd, bwdFormatted, "converted", "converted hotkey"));
							}
							else
							{
								dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.BackwardHotkeys", ImportEntryKind.Dropped, rawBwd, null, "refused", bwdRefusal ?? "unparseable"));
							}
						}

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
						dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{groupName}]", ImportEntryKind.Dropped, prop.Value?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
					}
				}
			}
			else if (profObj["Hotkey Groups"] != null && profObj["Hotkey Groups"].Type != JTokenType.Null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "Hotkey Groups", ImportEntryKind.Dropped, profObj["Hotkey Groups"]?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
			}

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
					ProcessEveXVisibility(prop.Name, disableThumbnail, kept, dropped);
				}
			}

			// 9. Custom Colors -> PerClientActiveClientHighlightColor
			Dictionary<string, Color> perClientHighlight = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
			if (profObj["Custom Colors"] is JObject customColors)
			{
				JArray charNames = customColors["CharNames"] as JArray;
				JArray borderColors = customColors["Bordercolor"] as JArray;

				if (charNames != null && borderColors != null)
				{
					int count = Math.Min(charNames.Count, borderColors.Count);
					for (int i = 0; i < count; i++)
					{
						string rawName = charNames[i]?.ToString().Trim();
						if (string.IsNullOrWhiteSpace(rawName) || IsEveLoginScreenTitle(rawName))
						{
							continue;
						}
						if (ProfileImportSections.IsSamplePlaceholder(rawName))
						{
							dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"Custom Colors[{rawName}]", ImportEntryKind.Dropped, rawName, null, "placeholder", "sample placeholder skipped"));
							continue;
						}

						string colorHex = borderColors[i]?.ToString();
						string title = NormalizeClientTitle(rawName);
						if (TryParseColor(colorHex, out Color parsedC))
						{
							perClientHighlight[title] = parsedC;
							kept.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientActiveClientHighlightColor[{title}]", ImportEntryKind.Kept, null, colorHex, null, null));
						}
						else
						{
							dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientActiveClientHighlightColor[{title}]", ImportEntryKind.Dropped, colorHex, null, "unparseable", "invalid color format"));
						}
					}
				}

				if (customColors["IABordercolor"] != null)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "Custom Colors.IABordercolor", ImportEntryKind.Dropped, "IABordercolor", null, "no equivalent", "inactive border color per character is not supported in EVE-O Preview heavy"));
				}
				if (customColors["TextColor"] != null)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "Custom Colors.TextColor", ImportEntryKind.Dropped, "TextColor", null, "no equivalent", "text color per character is not supported in EVE-O Preview heavy"));
				}
			}
			else if (profObj["Custom Colors"] != null && profObj["Custom Colors"].Type != JTokenType.Null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, "Custom Colors", ImportEntryKind.Dropped, profObj["Custom Colors"]?.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
			}

			// 10. MultiPreview extras dropped unread (name keys only, never carry or read paths)
			if (profObj["Crops"] != null || profObj["CropEnabled"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, "Crops / CropEnabled", ImportEntryKind.Dropped, "Crops", null, "forbidden", "shows part of a client: forbidden in EVE-O Preview"));
			}
			if (profObj["Alerts"] != null || profObj["AlertSettings"] != null || profObj["SeverityColors"] != null || profObj["CustomAlerts"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "Alerts", ImportEntryKind.Dropped, "Alerts", null, "not supported", "alerts and severity colours are not supported"));
			}
			if (profObj["SessionTimer"] != null || profObj["SessionTimerSettings"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "SessionTimer", ImportEntryKind.Dropped, "SessionTimer", null, "not supported", "session timer is not supported"));
			}
			if (profObj["PerClientAudioVolume"] != null || profObj["AudioVolume"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "PerClientAudioVolume", ImportEntryKind.Dropped, "PerClientAudioVolume", null, "not supported", "audio volume is not supported"));
			}
			if (profObj["FpsLimiter"] != null || profObj["RTSSFpsLimiter"] != null || profObj["FpsLimit"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "FpsLimiter", ImportEntryKind.Dropped, "FpsLimiter", null, "not supported", "FPS limiter is not supported"));
			}
			if (profObj["GameLogsMonitoring"] != null || profObj["GameLogs"] != null || profObj["LogFolder"] != null || profObj["GameLogPath"] != null)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "GameLogsMonitoring", ImportEntryKind.Dropped, "GameLogsMonitoring", null, "not supported", "game log monitoring is not supported"));
			}

			// 11. Configuration Factory
			JObject heavyRoot = new JObject
			{
				["ThumbnailsOpacity"] = opacity,
				["EnableClientLayoutTracking"] = trackPositions,
				["HideThumbnailsOnLostFocus"] = hideOnLostFocus,
				["ShowThumbnailsAlwaysOnTop"] = alwaysOnTop,
				["EnableThumbnailSnap"] = enableSnap,
				["ThumbnailMinimumSize"] = JToken.FromObject(minSize),
				["FlatLayout"] = JObject.FromObject(flatLayout),
				["ClientLayout"] = JObject.FromObject(clientLayouts),
				["PerClientThumbnailSize"] = JObject.FromObject(perClientSizes),
				["PerClientActiveClientHighlightColor"] = JObject.FromObject(perClientHighlight),
				["DisableThumbnail"] = JObject.FromObject(disableThumbnail),
				["PriorityClients"] = JArray.FromObject(priorityClients),
				["ClientHotkey"] = JObject.FromObject(clientHotkeys),
				["CycleGroups"] = JArray.FromObject(cycleGroups),
				["ToggleHotkeysHotkeys"] = JArray.FromObject(toggleHotkeys),
				["EnableActiveClientHighlight"] = showHighlight,
				["ActiveClientHighlightColor"] = JToken.FromObject(activeHighlightColor),
				["ActiveClientHighlightThickness"] = highlightThickness,
				["ShowThumbnailOverlays"] = showOverlay,
				["OverlayLabelColor"] = JToken.FromObject(overlayColor),
				["OverlayLabelFont"] = JToken.FromObject(overlayFont),
				["MinimizeInactiveClients"] = minimizeInactive,
				["ConfigVersion"] = 2
			};

			Func<ISet<ProfileImportSection>, ThumbnailConfiguration> factory = enabledSections =>
			{
				ThumbnailConfiguration config = new ThumbnailConfiguration();
				JObject filtered = new JObject();
				foreach (JProperty prop in heavyRoot.Properties())
				{
					ProfileImportSection sec = ProfileImportSection.Behaviour;
					if (ProfileImportSections.TryGetSection(prop.Name, out ProfileImportSection s))
					{
						sec = s;
					}
					if (enabledSections == null || enabledSections.Contains(sec))
					{
						filtered.Add(prop.Name, prop.Value.DeepClone());
					}
				}

				Newtonsoft.Json.JsonConvert.PopulateObject(filtered.ToString(Newtonsoft.Json.Formatting.None), config, SerializerSettings);
				config.ConfigVersion = 2;
				config.ApplyRestrictions();

				if (enabledSections == null || enabledSections.Contains(ProfileImportSection.PerClient))
				{
					ClampPerClientSizes(config, config.ThumbnailMinimumSize, config.ThumbnailMaximumSize, null, null);
				}

				return config;
			};

			return new ProfileImportReport(sourcePath, true, null, ProfileImportDialect.EveX, kept, changed, dropped, factory);
		}

		private static void ProcessEveXHotkey(
			string rawName,
			string rawHotkey,
			Dictionary<string, string> clientHotkeys,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed,
			List<ProfileImportEntry> dropped)
		{
			if (string.IsNullOrWhiteSpace(rawName) || IsEveLoginScreenTitle(rawName))
			{
				return;
			}

			if (ProfileImportSections.IsSamplePlaceholder(rawName))
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"Hotkeys[{rawName}]", ImportEntryKind.Dropped, rawHotkey, null, "placeholder", "sample placeholder skipped"));
				return;
			}

			string title = NormalizeClientTitle(rawName);
			if (string.IsNullOrWhiteSpace(rawHotkey))
			{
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
			if (string.IsNullOrWhiteSpace(rawName) || IsEveLoginScreenTitle(rawName))
			{
				return;
			}

			if (ProfileImportSections.IsSamplePlaceholder(rawName))
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"DisableThumbnail[{rawName}]", ImportEntryKind.Dropped, rawName, null, "placeholder", "sample placeholder skipped"));
				return;
			}

			string title = NormalizeClientTitle(rawName);
			disableThumbnail[title] = true;
			kept.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"DisableThumbnail[{title}]", ImportEntryKind.Kept, null, "true", null, null));
		}

		private static bool IsEveLoginScreenTitle(string title)
		{
			if (string.IsNullOrWhiteSpace(title))
			{
				return true;
			}

			string trimmed = title.Trim();
			return string.Equals(trimmed, "EVE", StringComparison.OrdinalIgnoreCase) ||
				string.Equals(trimmed, "EVE - EVE", StringComparison.OrdinalIgnoreCase);
		}

		private static string NormalizeClientTitle(string rawName)
		{
			string trimmed = rawName.Trim();
			if (trimmed.StartsWith("EVE - ", StringComparison.OrdinalIgnoreCase))
			{
				return trimmed;
			}

			return "EVE - " + trimmed;
		}

		private static bool TryParseColor(string colorStr, out Color color)
		{
			color = Color.Empty;
			if (string.IsNullOrWhiteSpace(colorStr))
			{
				return false;
			}

			try
			{
				color = ColorTranslator.FromHtml(colorStr.Trim());
				return true;
			}
			catch (Exception) // Protects against ArgumentException or FormatException on malformed HTML color strings
			{
				color = Color.Empty;
				return false;
			}
		}
	}
}
