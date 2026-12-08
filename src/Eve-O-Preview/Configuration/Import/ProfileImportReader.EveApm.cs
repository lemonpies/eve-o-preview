using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	public static partial class ProfileImportReader
	{
		public static ProfileImportReport ReadEveApm(string iniContent, string sourcePath = "")
		{
			QtIniReader reader = QtIniReader.Parse(iniContent);

			if (!ProfileImportDialect.DetectEveApm(reader, sourcePath, out string dialect, out string refusalReason))
			{
				return new ProfileImportReport(sourcePath, false, refusalReason, null, null, null, null, null);
			}

			return ConvertEveApmProfile(reader, sourcePath, dialect);
		}

		// Only through Read, which has refused a folder in EVE's own folders. A file of the folder that is a link into them is skipped.
		// The picked folder is searched, top level only, and when it holds no profile there, its Profiles subfolder is searched the same
		// way: EVE-O keeps its profiles in a Profiles folder of its config folder, which is the folder a player calls "where the config is".
		// That is the one hop made, and only for that one name: no other subfolder is looked into, and nothing below the Profiles folder is entered either
		private static ProfileImportReport ReadDirectory(string directoryPath)
		{
			if (!Directory.Exists(directoryPath))
			{
				return new ProfileImportReport(directoryPath, false, "Directory does not exist.", null, null, null, null);
			}

			ProfileImportReport found = ReadFolderLevel(directoryPath);
			if (found != null)
			{
				return found;
			}

			string profilesPath = Path.Combine(directoryPath, ConfigurationStorage.PROFILES_FOLDER_NAME);
			if (Directory.Exists(profilesPath))
			{
				// The subfolder takes the same check as the pick, before it is listed: it may be a link into EVE's own folders
				string refusal = EveFolderRefusal(profilesPath);
				if (refusal != null)
				{
					return new ProfileImportReport(directoryPath, false, refusal, null, null, null, null);
				}

				found = ReadFolderLevel(profilesPath);
				if (found != null)
				{
					return found;
				}
			}

			return new ProfileImportReport(directoryPath, false, NoFolderProfilesReason, null, null, null, null);
		}

		// One folder's own files, as ReadDirectory lists them (the subfolders are not entered). The folder is searched for every shape the
		// file import takes: EVE-O Preview configs, EVE-X-Preview.json and EVE MultiPreview.json (all *.json) and EVE-APM *.ini files.
		// What is found goes into one report, whose profiles are the preview's list: the EVE-O Preview configs first (the one a player
		// most likely means, and the one preselected), then the EVE-X profiles, then the EVE-APM ones. null: the folder holds no profile
		private static ProfileImportReport ReadFolderLevel(string directoryPath)
		{
			string[] iniFiles;
			string[] jsonFiles;
			try
			{
				// At most MaxFolderIniFiles and MaxFolderJsonFiles are read, so a folder of thousands of files isn't parsed on the window thread
				iniFiles = Directory.EnumerateFiles(directoryPath, "*.ini", SearchOption.TopDirectoryOnly).Take(MaxFolderIniFiles).ToArray();
				jsonFiles = Directory.EnumerateFiles(directoryPath, "*.json", SearchOption.TopDirectoryOnly).Take(MaxFolderJsonFiles).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) // Directory read or permission failure
			{
				return new ProfileImportReport(directoryPath, false, "Could not read directory: " + ex.Message, null, null, null, null);
			}

			Dictionary<string, ProfileImportReport> apmReports = ReadEveApmFolderFiles(directoryPath, iniFiles, out string apmDefault);
			List<KeyValuePair<string, ProfileImportReport>> jsonReports = ReadJsonFolderFiles(jsonFiles);

			// The ini profiles keep their file names; a json profile that would share one gets a qualified name
			HashSet<string> taken = new HashSet<string>(apmReports.Keys, StringComparer.OrdinalIgnoreCase);
			Dictionary<string, ProfileImportReport> profileReports = new Dictionary<string, ProfileImportReport>(apmReports, StringComparer.OrdinalIgnoreCase);
			List<string> eveONames = new List<string>();
			List<string> eveXNames = new List<string>();
			string eveXDefault = null;

			foreach (KeyValuePair<string, ProfileImportReport> found in jsonReports)
			{
				string stem = Path.GetFileNameWithoutExtension(found.Key);
				ProfileImportReport report = found.Value;
				if (report.Dialect == ProfileImportDialect.EveX)
				{
					// A file of several profiles: each comes over under its own name, as it does when the file is picked
					foreach (string inner in report.AvailableProfiles)
					{
						string name = ClaimProfileName(taken, inner, stem + " - " + inner);
						profileReports[name] = report.GetReportForProfile(inner);
						eveXNames.Add(name);
						if ((eveXDefault == null) && string.Equals(inner, report.DefaultProfileName, StringComparison.OrdinalIgnoreCase))
						{
							eveXDefault = name;
						}
					}
				}
				else
				{
					string name = ClaimProfileName(taken, stem, stem + " (json)");
					profileReports[name] = report;
					eveONames.Add(name);
				}
			}

			if (profileReports.Count == 0)
			{
				return null;
			}

			List<string> apmNames = apmReports.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
			string defaultProfile = eveONames.FirstOrDefault() ?? eveXDefault ?? eveXNames.FirstOrDefault();
			if (defaultProfile == null)
			{
				defaultProfile = (!string.IsNullOrEmpty(apmDefault) && apmReports.ContainsKey(apmDefault)) ? apmDefault : apmNames[0];
			}

			ProfileImportReport defaultReport = profileReports[defaultProfile];

			return new ProfileImportReport(
				directoryPath,
				true,
				null,
				defaultReport.Dialect,
				defaultReport.Kept,
				defaultReport.Changed,
				defaultReport.Dropped,
				defaultReport.CreateConfiguration,
				eveONames.Concat(eveXNames).Concat(apmNames).ToList(),
				defaultProfile,
				profileReports);
		}

		// The name a profile of the folder is listed under: its own when free, else the fallback (with a number when that is taken too)
		private static string ClaimProfileName(HashSet<string> taken, string preferred, string fallback)
		{
			string name = taken.Contains(preferred) ? fallback : preferred;
			for (int number = 2; taken.Contains(name); number++)
			{
				name = fallback + " (" + number + ")";
			}

			taken.Add(name);
			return name;
		}

		// The valid EVE-APM profiles among the folder's *.ini files, by file name, and the profile settings.global.ini names as last used (or null)
		private static Dictionary<string, ProfileImportReport> ReadEveApmFolderFiles(string directoryPath, string[] iniFiles, out string defaultProfile)
		{
			defaultProfile = null;
			string globalIniPath = Path.Combine(directoryPath, "settings.global.ini");
			if (File.Exists(globalIniPath))
			{
				try
				{
					// A file over the size limit counts as unreadable (the import of a single file has the same limit)
					if ((EveFolderRefusal(globalIniPath) == null) && (new FileInfo(globalIniPath).Length <= MaxFileSizeBytes))
					{
						string globalText = File.ReadAllText(globalIniPath);
						QtIniReader globalReader = QtIniReader.Parse(globalText);
						defaultProfile = globalReader.GetString("global", "lastUsedProfile", null);
					}
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) // Access failure reading settings.global.ini, or a link to it that loops or can't be read
				{
					// Fall through, defaultProfile stays null
				}
			}

			Dictionary<string, ProfileImportReport> profileReports = new Dictionary<string, ProfileImportReport>(StringComparer.OrdinalIgnoreCase);

			foreach (string file in iniFiles)
			{
				string fileName = Path.GetFileName(file);
				if (fileName.Equals("settings.global.ini", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				try
				{
					// A file over the size limit, or a link into EVE's own folders, is skipped like an unreadable one
					if ((EveFolderRefusal(file) != null) || (new FileInfo(file).Length > MaxFileSizeBytes))
					{
						continue;
					}

					string content = File.ReadAllText(file);
					ProfileImportReport report = ReadEveApm(content, file);
					if (report.IsValidProfile)
					{
						string profileName = Path.GetFileNameWithoutExtension(file);
						profileReports[profileName] = report;
					}
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) // Skip unreadable file in directory (a link that loops or can't be read too)
				{
				}
			}

			return profileReports;
		}

		// The valid reports among the folder's *.json files, each with its file path, in the order given: an EVE-O Preview config, EVE-X-Preview.json
		// or EVE MultiPreview.json is read as when it is picked as a file. What isn't a profile (app settings, other json) is skipped
		private static List<KeyValuePair<string, ProfileImportReport>> ReadJsonFolderFiles(string[] jsonFiles)
		{
			List<KeyValuePair<string, ProfileImportReport>> reports = new List<KeyValuePair<string, ProfileImportReport>>();
			foreach (string file in jsonFiles)
			{
				try
				{
					// A file over the size limit, or a link into EVE's own folders, is skipped like an unreadable one
					if ((EveFolderRefusal(file) != null) || (new FileInfo(file).Length > MaxFileSizeBytes))
					{
						continue;
					}

					ProfileImportReport report = ReadJson(File.ReadAllText(file, Encoding.UTF8), file);
					if (report.IsValidProfile)
					{
						reports.Add(new KeyValuePair<string, ProfileImportReport>(file, report));
					}
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) // Skip unreadable file in directory (a link that loops or can't be read too)
				{
				}
			}

			return reports;
		}

		private static ProfileImportReport ConvertEveApmProfile(QtIniReader reader, string sourcePath, string dialect)
		{
			List<ProfileImportEntry> kept = new List<ProfileImportEntry>();
			List<ProfileImportEntry> changed = new List<ProfileImportEntry>();
			List<ProfileImportEntry> dropped = new List<ProfileImportEntry>();

			// Record unreadable lines dropped by QtIniReader
			foreach (string badLine in reader.UnreadableLines)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "syntax", ImportEntryKind.Dropped, badLine, null, "syntax", "unreadable line dropped"));
			}
			if (reader.OmittedUnreadableLinesCount > 0)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "syntax", ImportEntryKind.Dropped, $"{reader.OmittedUnreadableLinesCount} more unreadable lines", null, "syntax", "unreadable lines omitted"));
			}

			JObject heavyRoot = new JObject
			{
				["ConfigVersion"] = 2
			};

			// 1. Config version
			if (reader.TryGetString("config", "version", out string cfgVer) || reader.TryGetString("", "config/version", out cfgVer))
			{
				kept.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "config/version", ImportEntryKind.Kept, null, cfgVer, null, null));
			}

			// 2. Thumbnail sizing and opacity
			int tw = reader.TryGetInt("thumbnail", "width", out int w) ? w : 0;
			int th = reader.TryGetInt("thumbnail", "height", out int h) ? h : 0;
			if (tw > 0 && th > 0)
			{
				Size defaultMin = ThumbnailLimits.ThumbnailMinimumSizeDefault;
				Size defaultMax = ThumbnailLimits.ThumbnailMaximumSizeDefault;
				int cw = Math.Clamp(tw, defaultMin.Width, defaultMax.Width);
				int ch = Math.Clamp(th, defaultMin.Height, defaultMax.Height);
				heavyRoot["ThumbnailSize"] = JToken.FromObject(new Size(cw, ch));
				if (cw != tw || ch != th)
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailSize", ImportEntryKind.Changed, $"{tw}, {th}", $"{cw}, {ch}", "clamped", $"clamped from {tw}x{th} to {cw}x{ch}"));
				}
				else
				{
					kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailSize", ImportEntryKind.Kept, null, $"{tw}, {th}", null, null));
				}
			}

			if (reader.TryGetDouble("thumbnail", "opacity", out double rawOp))
			{
				double opVal = rawOp > 1.0 ? rawOp / 100.0 : rawOp;
				double clamped = Math.Clamp(opVal, ThumbnailLimits.OpacityMin / 100.0, ThumbnailLimits.OpacityMax / 100.0);
				heavyRoot["ThumbnailsOpacity"] = clamped;
				if (Math.Abs(clamped - opVal) > 0.001)
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailsOpacity", ImportEntryKind.Changed, $"{rawOp}", $"{clamped:0.##}", "clamped", $"clamped from {rawOp} to {clamped:0.##}"));
				}
				else
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ThumbnailsOpacity", ImportEntryKind.Changed, $"{rawOp}", $"{clamped:0.##}", "converted", $"converted {rawOp} to {clamped:0.##}"));
				}
			}

			// Process names -> ExecutablesToPreview
			if (reader.TryGetString("thumbnail", "processNames", out string procNames))
			{
				string[] procs = procNames.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
				List<string> executablesToPreview = NormalizeExecutablesToPreview(procs, out List<string> otherNames, out List<string> droppedNames);
				heavyRoot["ExecutablesToPreview"] = JArray.FromObject(executablesToPreview);
				foreach (string droppedName in droppedNames)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "thumbnail/processNames", ImportEntryKind.Dropped, droppedName, null, "invalid process name", "contains path separators, control characters, or invalid length"));
				}
				string detail = FormatExecutablesReportDetail(otherNames);
				changed.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "thumbnail/processNames", ImportEntryKind.Changed, procNames, string.Join(", ", executablesToPreview), "converted", detail));
			}

			// Hidden characters -> DisableThumbnail
			Dictionary<string, bool> disableThumbnail = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
			if (reader.TryGetString("thumbnail", "hiddenCharacters", out string hiddenChars))
			{
				string[] names = hiddenChars.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
				foreach (string rawName in names)
				{
					string trimmed = rawName.Trim();
					if (ProfileImportSections.IsSamplePlaceholder(trimmed))
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"DisableThumbnail[{trimmed}]", ImportEntryKind.Dropped, trimmed, null, "placeholder", "sample placeholder skipped"));
						continue;
					}
					string client = NormalizeClientName(trimmed);
					if (client != null)
					{
						disableThumbnail[client] = true;
						kept.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"DisableThumbnail[{client}]", ImportEntryKind.Kept, null, "true", null, null));
					}
				}
				if (disableThumbnail.Count > 0)
				{
					heavyRoot["DisableThumbnail"] = JObject.FromObject(disableThumbnail);
				}
			}

			// 3. UI Settings
			if (reader.TryGetBool("ui", "highlightActiveWindow", out bool hl))
			{
				heavyRoot["EnableActiveClientHighlight"] = hl;
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ui/highlightActiveWindow", ImportEntryKind.Changed, hl.ToString(), hl.ToString(), "renamed", "renamed to EnableActiveClientHighlight"));
			}

			if (reader.TryGetColor("ui", "highlightColor", out Color hlColor))
			{
				heavyRoot["ActiveClientHighlightColor"] = JToken.FromObject(hlColor);
				string hlStr = hlColor.IsNamedColor ? hlColor.Name : $"{hlColor.R},{hlColor.G},{hlColor.B}";
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ui/highlightColor", ImportEntryKind.Changed, hlStr, hlStr, "renamed", "renamed to ActiveClientHighlightColor"));
			}

			if (reader.TryGetInt("ui", "highlightBorderWidth", out int hlWidth))
			{
				int clampedWidth = Math.Clamp(hlWidth, ThumbnailLimits.ActiveClientHighlightThicknessMin, ThumbnailLimits.ActiveClientHighlightThicknessMax);
				heavyRoot["ActiveClientHighlightThickness"] = clampedWidth;
				if (clampedWidth != hlWidth)
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ActiveClientHighlightThickness", ImportEntryKind.Changed, hlWidth.ToString(), clampedWidth.ToString(), "clamped", $"clamped from {hlWidth} to {clampedWidth}"));
				}
				else
				{
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ui/highlightBorderWidth", ImportEntryKind.Changed, hlWidth.ToString(), clampedWidth.ToString(), "renamed", "renamed to ActiveClientHighlightThickness"));
				}
			}

			if (reader.TryGetString("ui", "activeBorderStyle", out string borderStyleStr))
			{
				if (int.TryParse(borderStyleStr, out int styleInt) && styleInt >= 0 && styleInt <= 3)
				{
					// Its solid line stays Solid; its three patterned lines (1 to 3, numbered as EVE-O's were earlier) are Dash
					OutlineStyle ds = ThumbnailConfiguration.LoadedOutlineStyle((OutlineStyle)styleInt);
					heavyRoot["ActiveClientHighlightDashStyle"] = (int)ds;
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ActiveClientHighlightDashStyle", ImportEntryKind.Changed, borderStyleStr, ds.ToString(), "converted", "converted to ActiveClientHighlightDashStyle"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ui/activeBorderStyle", ImportEntryKind.Dropped, borderStyleStr, null, "no equivalent", "border style has no equivalent in EVE-O Preview"));
				}
			}

			if (reader.TryGetBool("ui", "hideActiveClientThumbnail", out bool hideActive))
			{
				heavyRoot["HideActiveClientThumbnail"] = hideActive;
				kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, "HideActiveClientThumbnail", ImportEntryKind.Kept, null, hideActive.ToString(), null, null));
			}

			if (reader.TryGetBool("ui", "hideThumbnailsWhenEVENotFocused", out bool hideLostFocus))
			{
				heavyRoot["HideThumbnailsOnLostFocus"] = hideLostFocus;
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "ui/hideThumbnailsWhenEVENotFocused", ImportEntryKind.Changed, hideLostFocus.ToString(), hideLostFocus.ToString(), "renamed", "renamed to HideThumbnailsOnLostFocus"));
			}

			// 4. Window Settings
			if (reader.TryGetBool("window", "alwaysOnTop", out bool aot))
			{
				heavyRoot["ShowThumbnailsAlwaysOnTop"] = aot;
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "window/alwaysOnTop", ImportEntryKind.Changed, aot.ToString(), aot.ToString(), "renamed", "renamed to ShowThumbnailsAlwaysOnTop"));
			}

			if (reader.TryGetBool("window", "minimizeInactiveClients", out bool minInactive))
			{
				heavyRoot["MinimizeInactiveClients"] = minInactive;
				kept.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "MinimizeInactiveClients", ImportEntryKind.Kept, null, minInactive.ToString(), null, null));
			}

			List<string> priorityClients = new List<string>();
			// The membership test for the names below, so a long list is not scanned once per name
			HashSet<string> seenPriorityClients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			if (reader.TryGetString("window", "neverMinimizeCharacters", out string neverMin))
			{
				string[] names = neverMin.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
				foreach (string rawName in names)
				{
					string trimmed = rawName.Trim();
					if (ProfileImportSections.IsSamplePlaceholder(trimmed))
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PriorityClients[{trimmed}]", ImportEntryKind.Dropped, trimmed, null, "placeholder", "sample placeholder skipped"));
						continue;
					}
					string client = NormalizeClientName(trimmed);
					if (client != null && seenPriorityClients.Add(client))
					{
						priorityClients.Add(client);
						kept.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PriorityClients[{client}]", ImportEntryKind.Kept, null, client, null, null));
					}
				}
				if (priorityClients.Count > 0)
				{
					heavyRoot["PriorityClients"] = JArray.FromObject(priorityClients);
				}
			}

			if (reader.TryGetBool("window", "saveClientLocation", out bool saveLoc))
			{
				heavyRoot["EnableClientLayoutTracking"] = saveLoc;
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "window/saveClientLocation", ImportEntryKind.Changed, saveLoc.ToString(), saveLoc.ToString(), "renamed", "renamed to EnableClientLayoutTracking"));
			}

			// 5. Position Settings
			if (reader.TryGetBool("position", "lockPositions", out bool lockPos))
			{
				heavyRoot["LockThumbnailLocation"] = lockPos;
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "position/lockPositions", ImportEntryKind.Changed, lockPos.ToString(), lockPos.ToString(), "renamed", "renamed to LockThumbnailLocation"));
			}

			if (reader.TryGetBool("position", "enableSnapping", out bool snap))
			{
				heavyRoot["EnableThumbnailSnap"] = snap;
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "position/enableSnapping", ImportEntryKind.Changed, snap.ToString(), snap.ToString(), "renamed", "renamed to EnableThumbnailSnap"));
			}

			// 6. Overlay Settings
			if (reader.TryGetBool("overlay", "showCharacterName", out bool showName))
			{
				heavyRoot["ShowThumbnailOverlays"] = showName;
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "overlay/showCharacterName", ImportEntryKind.Changed, showName.ToString(), showName.ToString(), "renamed", "renamed to ShowThumbnailOverlays"));
			}

			if (reader.TryGetColor("overlay", "characterNameColor", out Color nameColor))
			{
				heavyRoot["OverlayLabelColor"] = JToken.FromObject(nameColor);
				string cStr = nameColor.IsNamedColor ? nameColor.Name : $"{nameColor.R},{nameColor.G},{nameColor.B}";
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "overlay/characterNameColor", ImportEntryKind.Changed, cStr, cStr, "renamed", "renamed to OverlayLabelColor"));
			}

			if (reader.TryGetString("overlay", "characterNameFont", out string fontStr))
			{
				Font font = ParseApmFont(fontStr);
				heavyRoot["OverlayLabelFont"] = JToken.FromObject(font);
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "OverlayLabelFont", ImportEntryKind.Changed, fontStr, $"{font.FontFamily.Name} {font.Size}pt", "converted", "converted to OverlayLabelFont"));
			}

			if (reader.TryGetString("overlay", "characterNamePosition", out string posStr))
			{
				ZoomAnchor anchor = ParseApmAnchor(posStr);
				heavyRoot["OverlayLabelAnchor"] = (int)anchor;
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "OverlayLabelAnchor", ImportEntryKind.Changed, posStr, anchor.ToString(), "converted", "converted to OverlayLabelAnchor"));
			}

			// 7. Per-client sections
			Dictionary<string, Point> flatLayout = new Dictionary<string, Point>(StringComparer.OrdinalIgnoreCase);
			Dictionary<string, Size> perClientSizes = new Dictionary<string, Size>(StringComparer.OrdinalIgnoreCase);
			bool hasLayoutPositions = false;

			IReadOnlyDictionary<string, string> positions = reader.GetSection("thumbnailPositions");
			foreach (var kvp in positions)
			{
				string rawName = kvp.Key;
				if (ProfileImportSections.IsSamplePlaceholder(rawName))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"FlatLayout[{rawName}]", ImportEntryKind.Dropped, kvp.Value, null, "placeholder", "sample placeholder skipped"));
					continue;
				}
				string client = NormalizeClientName(rawName);
				if (client != null && QtIniReader.TryParsePoint(kvp.Value, out Point pt))
				{
					flatLayout[client] = pt;
					hasLayoutPositions = true;
					kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"FlatLayout[{client}]", ImportEntryKind.Kept, null, $"{pt.X}, {pt.Y}", null, null));
				}
				else if (client != null)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"FlatLayout[{client}]", ImportEntryKind.Dropped, kvp.Value, null, "unparseable", "property value could not be parsed"));
				}
			}

			IReadOnlyDictionary<string, string> sizes = reader.GetSection("thumbnailSizes");
			foreach (var kvp in sizes)
			{
				string rawName = kvp.Key;
				if (ProfileImportSections.IsSamplePlaceholder(rawName))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientThumbnailSize[{rawName}]", ImportEntryKind.Dropped, kvp.Value, null, "placeholder", "sample placeholder skipped"));
					continue;
				}
				string client = NormalizeClientName(rawName);
				if (client != null && QtIniReader.TryParseSize(kvp.Value, out Size sz))
				{
					perClientSizes[client] = sz;
				}
				else if (client != null)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientThumbnailSize[{client}]", ImportEntryKind.Dropped, kvp.Value, null, "unparseable", "property value could not be parsed"));
				}
			}

			if (perClientSizes.Count > 0)
			{
				ThumbnailConfiguration scratch = new ThumbnailConfiguration();
				scratch.ApplyRestrictions();
				scratch.PerClientThumbnailSize = perClientSizes;
				ProfileImportHelpers.ClampPerClientSizes(scratch, scratch.ThumbnailMinimumSize, scratch.ThumbnailMaximumSize, kept, changed);
			}

			if (hasLayoutPositions)
			{
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "FlatLayout", ImportEntryKind.Changed, "positions", "FlatLayout", "converted", "positions saved by EVE-APM may be off on a scaled display"));
			}

			if (flatLayout.Count > 0)
			{
				heavyRoot["FlatLayout"] = JObject.FromObject(flatLayout);
			}
			if (perClientSizes.Count > 0)
			{
				heavyRoot["PerClientThumbnailSize"] = JObject.FromObject(perClientSizes);
			}

			Dictionary<string, ClientLayout> clientLayouts = new Dictionary<string, ClientLayout>(StringComparer.OrdinalIgnoreCase);
			IReadOnlyDictionary<string, string> rects = reader.GetSection("clientWindowRects");
			foreach (var kvp in rects)
			{
				string rawName = kvp.Key;
				if (ProfileImportSections.IsSamplePlaceholder(rawName))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"ClientLayout[{rawName}]", ImportEntryKind.Dropped, kvp.Value, null, "placeholder", "sample placeholder skipped"));
					continue;
				}
				string client = NormalizeClientName(rawName);
				if (client != null && QtIniReader.TryParseRect(kvp.Value, out Rectangle r))
				{
					clientLayouts[client] = new ClientLayout(r.X, r.Y, r.Width, r.Height, false);
					kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"ClientLayout[{client}]", ImportEntryKind.Kept, null, $"{r.X}, {r.Y}, {r.Width}, {r.Height}", null, null));
				}
				else if (client != null)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.Previews, $"ClientLayout[{client}]", ImportEntryKind.Dropped, kvp.Value, null, "unparseable", "property value could not be parsed"));
				}
			}
			if (clientLayouts.Count > 0)
			{
				heavyRoot["ClientLayout"] = JObject.FromObject(clientLayouts);
			}

			Dictionary<string, Color> perClientHighlight = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
			IReadOnlyDictionary<string, string> borderColors = reader.GetSection("characterBorderColors");
			foreach (var kvp in borderColors)
			{
				string rawName = kvp.Key;
				if (ProfileImportSections.IsSamplePlaceholder(rawName))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientActiveClientHighlightColor[{rawName}]", ImportEntryKind.Dropped, kvp.Value, null, "placeholder", "sample placeholder skipped"));
					continue;
				}
				string client = NormalizeClientName(rawName);
				if (client != null && ProfileImportHelpers.TryParseColor(kvp.Value, out Color c))
				{
					perClientHighlight[client] = c;
					kept.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientActiveClientHighlightColor[{client}]", ImportEntryKind.Kept, null, c.IsNamedColor ? c.Name : $"{c.R},{c.G},{c.B}", null, null));
				}
				else if (client != null)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientActiveClientHighlightColor[{client}]", ImportEntryKind.Dropped, kvp.Value, null, "unparseable", "property value could not be parsed"));
				}
			}
			if (perClientHighlight.Count > 0)
			{
				heavyRoot["PerClientActiveClientHighlightColor"] = JObject.FromObject(perClientHighlight);
			}

			// EVE-APM's custom thumbnail names replaced the character's name on its thumbnail: here each becomes the character's
			// label with its name hidden, so the preview reads the same
			Dictionary<string, string> aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			IReadOnlyDictionary<string, string> aliasSection = reader.GetSection("thumbnailCustomNames");
			foreach (var kvp in aliasSection)
			{
				string rawName = kvp.Key;
				if (ProfileImportSections.IsSamplePlaceholder(rawName))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientLabels[{rawName}]", ImportEntryKind.Dropped, kvp.Value, null, "placeholder", "sample placeholder skipped"));
					continue;
				}
				string client = NormalizeClientName(rawName);
				if (client != null && !string.IsNullOrWhiteSpace(kvp.Value))
				{
					string label = ThumbnailConfiguration.CapClientLabel(kvp.Value);
					aliases[client] = label;
					kept.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientLabels[{client}]", ImportEntryKind.Kept, null, label, null, null));
				}
			}
			if (aliases.Count > 0)
			{
				heavyRoot["PerClientLabels"] = JObject.FromObject(aliases);
				heavyRoot["PerClientHideName"] = JObject.FromObject(aliases.Keys.ToDictionary(client => client, client => true, StringComparer.OrdinalIgnoreCase));
			}

			// 8. Hotkeys
			Dictionary<string, string> clientHotkeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			IReadOnlyDictionary<string, string> charHotkeys = reader.GetSection("characterHotkeys");
			foreach (var kvp in charHotkeys)
			{
				string rawName = kvp.Key;
				if (ProfileImportSections.IsSamplePlaceholder(rawName))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"characterHotkeys[{rawName}]", ImportEntryKind.Dropped, kvp.Value, null, "placeholder", "sample placeholder skipped"));
					continue;
				}
				string client = NormalizeClientName(rawName);
				if (client == null)
				{
					continue;
				}

				string[] keysList = kvp.Value.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
				bool assigned = false;

				for (int i = 0; i < keysList.Length; i++)
				{
					string hotkeyField = keysList[i].Trim();
					if (TryConvertVkHotkey(hotkeyField, out _, out string formatted, out string refusal))
					{
						if (!assigned)
						{
							clientHotkeys[client] = formatted;
							changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"ClientHotkey[{client}]", ImportEntryKind.Changed, hotkeyField, formatted, "converted", $"converted to {formatted}"));
							assigned = true;
						}
						else
						{
							dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"characterHotkeys[{client}][{formatted}]", ImportEntryKind.Dropped, hotkeyField, null, "extra key", "extra key dropped: heavy supports one hotkey per client"));
						}
					}
					else
					{
						string reason = refusal != null ? "refused" : "unparseable";
						dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"characterHotkeys[{client}][{hotkeyField}]", ImportEntryKind.Dropped, hotkeyField, null, reason, refusal ?? "unparseable hotkey"));
					}
				}
			}
			if (clientHotkeys.Count > 0)
			{
				heavyRoot["ClientHotkey"] = JObject.FromObject(clientHotkeys);
			}

			// Cycle groups
			List<CycleGroupConfiguration> cycleGroups = new List<CycleGroupConfiguration>();
			IReadOnlyDictionary<string, string> groupSection = reader.GetSection("cycleGroups");
			foreach (var kvp in groupSection)
			{
				string groupName = kvp.Key;
				string val = kvp.Value;
				string[] parts = val.Split(new[] { '|' });

				CycleGroupConfiguration group = new CycleGroupConfiguration { Name = groupName };

				// Part 0: character list
				if (parts.Length > 0)
				{
					string[] charNames = parts[0].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
					int order = 1;
					foreach (string cn in charNames)
					{
						string rawName = cn.Trim();
						if (ProfileImportSections.IsSamplePlaceholder(rawName))
						{
							dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ClientsOrder[{rawName}]", ImportEntryKind.Dropped, rawName, null, "placeholder", "sample placeholder skipped"));
							continue;
						}
						string client = NormalizeClientName(rawName);
						if (client != null && !group.ClientsOrder.ContainsKey(client))
						{
							group.ClientsOrder[client] = order;
							order++;
						}
					}
				}

				// Part 1: forward hotkeys
				if (parts.Length > 1)
				{
					string[] fwdKeys = parts[1].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
					foreach (string fk in fwdKeys)
					{
						string rawFk = fk.Trim();
						if (TryConvertVkHotkey(rawFk, out _, out string fmt, out string refusal))
						{
							group.ForwardHotkeys.Add(fmt);
						}
						else
						{
							string reason = refusal != null ? "refused" : "unparseable";
							dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.ForwardHotkeys", ImportEntryKind.Dropped, rawFk, null, reason, refusal ?? "unparseable hotkey"));
						}
					}
				}

				// Part 2: backward hotkeys
				if (parts.Length > 2)
				{
					string[] bwdKeys = parts[2].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
					foreach (string bk in bwdKeys)
					{
						string rawBk = bk.Trim();
						if (TryConvertVkHotkey(rawBk, out _, out string fmt, out string refusal))
						{
							group.BackwardHotkeys.Add(fmt);
						}
						else
						{
							string reason = refusal != null ? "refused" : "unparseable";
							dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.BackwardHotkeys", ImportEntryKind.Dropped, rawBk, null, reason, refusal ?? "unparseable hotkey"));
						}
					}
				}

				// Part 3: includeNotLoggedIn -> dropped
				if (parts.Length > 3 && !string.IsNullOrWhiteSpace(parts[3]))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.includeNotLoggedIn", ImportEntryKind.Dropped, parts[3].Trim(), null, "not supported", "includeNotLoggedIn has no equivalent"));
				}

				// Part 4: noLoop -> dropped
				if (parts.Length > 4 && !string.IsNullOrWhiteSpace(parts[4]))
				{
					string nl = parts[4].Trim();
					if (string.Equals(nl, "true", StringComparison.OrdinalIgnoreCase) || nl == "1")
					{
						dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"{groupName}.noLoop", ImportEntryKind.Dropped, nl, null, "not supported", "non-looping cycle groups not supported"));
					}
				}

				if (group.ClientsOrder.Count > 0)
				{
					cycleGroups.Add(group);
					changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{groupName}]", ImportEntryKind.Changed, val, $"{group.ClientsOrder.Count} clients", "converted", "converted to CycleGroup"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, $"CycleGroups[{groupName}]", ImportEntryKind.Dropped, val, null, "empty cycle group dropped", "empty cycle group dropped"));
				}
			}
			if (cycleGroups.Count > 0)
			{
				heavyRoot["CycleGroups"] = JArray.FromObject(cycleGroups);
			}

			// Global hotkeys
			List<string> minAllHotkeys = new List<string>();
			List<string> toggleVisHotkeys = new List<string>();
			List<string> suspendHotkeys = new List<string>();

			if (reader.TryGetString("window", "minimizeAllHotkeys", out string minAll) ||
				reader.TryGetString("hotkeys", "minimizeAllHotkeys", out minAll) ||
				reader.TryGetString("", "minimizeAllHotkeys", out minAll))
			{
				ConvertHotkeyList(minAll, minAllHotkeys, "MinimizeAllClientsHotkeys", changed, dropped);
			}

			if (reader.TryGetString("thumbnail", "toggleThumbnailsVisibilityHotkeys", out string togVis) ||
				reader.TryGetString("hotkeys", "toggleThumbnailsVisibilityHotkeys", out togVis) ||
				reader.TryGetString("", "toggleThumbnailsVisibilityHotkeys", out togVis))
			{
				ConvertHotkeyList(togVis, toggleVisHotkeys, "ToggleHideAllPreviewsHotkeys", changed, dropped);
			}

			if (reader.TryGetString("hotkeys", "suspendHotkey", out string susp) ||
				reader.TryGetString("", "hotkeys/suspendHotkey", out susp) ||
				reader.TryGetString("", "suspendHotkey", out susp))
			{
				ConvertHotkeyList(susp, suspendHotkeys, "ToggleHotkeysHotkeys", changed, dropped);
			}

			if (minAllHotkeys.Count > 0)
			{
				heavyRoot["MinimizeAllClientsHotkeys"] = JArray.FromObject(minAllHotkeys);
			}
			if (toggleVisHotkeys.Count > 0)
			{
				heavyRoot["ToggleHideAllPreviewsHotkeys"] = JArray.FromObject(toggleVisHotkeys);
			}
			if (suspendHotkeys.Count > 0)
			{
				heavyRoot["ToggleHotkeysHotkeys"] = JArray.FromObject(suspendHotkeys);
			}

			// 9. Dropped unread / unsupported features for safety Chat / Game logs (paths never read)
			if (reader.HasSection("gamelog") || reader.HasSection("chat") || reader.HasSection("log") ||
				reader.GetSections().Any(s => s.IndexOf("log", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("chat", StringComparison.OrdinalIgnoreCase) >= 0))
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "chat/gameLogs", ImportEntryKind.Dropped, "log monitoring", null, "not supported", "chat and game-log monitoring not supported (paths never read)"));
			}

			// Combat alerts & sounds
			if (reader.HasSection("alerts") || reader.HasSection("combatAlerts") ||
				reader.GetSections().Any(s => s.IndexOf("alert", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("sound", StringComparison.OrdinalIgnoreCase) >= 0))
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.Behaviour, "alerts/sounds", ImportEntryKind.Dropped, "alerts", null, "not supported", "combat alerts and sounds not supported"));
			}

			// System-name colours
			if (reader.TryGetString("overlay", "systemNameColor", out string sysColor) ||
				reader.TryGetString("", "systemNameColor", out sysColor))
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "systemNameColor", ImportEntryKind.Dropped, sysColor, null, "not supported", "system-name colours not supported"));
			}

			// Overlay offsets
			bool hasOffX = reader.TryGetString("overlay", "offsetX", out string offX);
			bool hasOffY = reader.TryGetString("overlay", "offsetY", out string offY);
			if (hasOffX || hasOffY)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "overlay/offset", ImportEntryKind.Dropped, $"{offX},{offY}", null, "not supported", "overlay offsets not supported"));
			}

			// Close-all hotkeys
			if (reader.TryGetString("hotkeys", "closeAllHotkeys", out string closeAll) ||
				reader.TryGetString("window", "closeAllHotkeys", out closeAll) ||
				reader.TryGetString("", "closeAllHotkeys", out closeAll))
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, "closeAllHotkeys", ImportEntryKind.Dropped, closeAll, null, "no equivalent", "close-all hotkeys not supported"));
			}

			// Factory lambda supporting enabledSections filtering
			Func<ISet<ProfileImportSection>, ThumbnailConfiguration> factory = ProfileImportHelpers.CreateFilteredConfigFactory(heavyRoot);

			return new ProfileImportReport(sourcePath, true, null, dialect, kept, changed, dropped, factory);
		}

		private static string NormalizeClientName(string raw)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return null;
			}

			string trimmed = raw.Trim();

			if (ProfileImportSections.IsSamplePlaceholder(trimmed))
			{
				return null;
			}

			// Login screen "EVE" is not a character
			if (ProfileImportHelpers.IsEveLoginScreenTitle(trimmed))
			{
				return null;
			}

			return ProfileImportHelpers.NormalizeClientTitle(trimmed);
		}
	}
}
