using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using EveOPreview.Configuration.Implementation;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	// How EVE-X-Preview and EVE MultiPreview write a value: a character's name, on/off, opacity, colours, the font and hotkeys
	public static partial class ProfileImportReader
	{
		// A switch that is off in the file with values behind it: they are not taken, and the report says so
		internal const string TurnedOffDetail = "turned off in the file";

		// What stands before a character's name in a file. Both programs save the name alone, but EVE-X-Preview's CleanTitle leaves the " - " of a
		// window title before a name whose first letter is outside ASCII, and a player types the title's start in several ways. "EVE-" without a
		// space is one only in capitals: "Eve-Marie Falk" is a name
		private static readonly Regex EveXTitleStart = new Regex(@"^(?:EVE-|(?i:eve)\s*-\s+|(?i:eve)\s+-|-\s+)\s*(?=\S)", RegexOptions.CultureInvariant);

		// The window title of a character the file names ("EVE - Name")
		private static string NormalizeEveXTitle(string rawName)
		{
			return ProfileImportHelpers.NormalizeClientTitle(EveXTitleStart.Replace(rawName.Trim(), string.Empty));
		}

		// The global settings every EVE MultiPreview file has (its AutoHotkey versions' too) and no EVE-X-Preview file
		private static readonly string[] MultiPreviewKeys = { "ThumbnailAnnotations", "LockPositions", "HideActiveThumbnail", "CharSelect_CyclingEnabled" };

		private static bool IsMultiPreview(JObject globalSettings)
		{
			return MultiPreviewKeys.Any(key => globalSettings.Property(key) != null);
		}

		// EVE MultiPreview stores the opacity as a byte since its version 2.0.0, which also writes ThumbnailAnnotations, empty or not.
		// EVE-X-Preview and MultiPreview's AutoHotkey versions store a percentage and have no such key
		private static bool StoresOpacityAsByte(JObject globalSettings)
		{
			return globalSettings.Property("ThumbnailAnnotations") != null;
		}

		// The opacity as EVE-O keeps it: in whole percents, inside its limits
		private static double EveXOpacity(int stored, bool isByte)
		{
			double percent = isByte ? Math.Round(stored * 100 / 255.0) : stored;
			return Math.Clamp(percent, ThumbnailLimits.OpacityMin, ThumbnailLimits.OpacityMax) / 100.0;
		}

		// On or off: true/false, a number (0 is off), or either as text ("0", as EVE-X-Preview's default file writes cColorActive)
		private static bool TryReadEveXFlag(JToken token, out bool value)
		{
			value = false;
			string text = (token as JValue)?.ToString(CultureInfo.InvariantCulture).Trim();
			if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
			{
				value = number != 0;
				return true;
			}

			return bool.TryParse(text, out value);
		}

		// The forms both programs take: #RRGGBB, 0xRRGGBB, RRGGBB (EVE-X-Preview saves every edited colour so), rgb(r, g, b) and (r, g, b)
		internal static bool TryParseEveXColor(string raw, out Color color)
		{
			string text = (raw ?? string.Empty).Trim();
			if (text.Length == 8 && text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
			{
				text = text.Substring(2);
			}

			if (text.Length == 6 && text.All(char.IsAsciiHexDigit))
			{
				return ProfileImportHelpers.TryParseColor("#" + text, out color);
			}

			if (text.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
			{
				text = text.Substring(3).Trim();
			}

			if (text.StartsWith('(') && text.EndsWith(')'))
			{
				text = text.Substring(1, text.Length - 2);
			}

			return ProfileImportHelpers.TryParseColor(text, out color);
		}

		// ThumbnailTextFont and ThumbnailTextSize -> OverlayLabelFont. What the file leaves out of the two is EVE-O's own default
		private static void TakeEveXFont(JObject thumbSettings, JObject eveoRoot, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			string family = thumbSettings["ThumbnailTextFont"]?.ToString();
			bool hasSize = TryReadProperty(thumbSettings, "ThumbnailTextSize", ProfileImportSection.ColorsAndOverlay, dropped, out float stored);
			if (string.IsNullOrWhiteSpace(family) && !hasSize)
			{
				return;
			}

			// An infinite, huge or non-positive size would make the Font below throw, in its fallback too
			float size = hasSize ? ImportedFontSizeOrDefault(stored) : ThumbnailLimits.DefaultFontSize;
			Font font = ProfileImportHelpers.ImportedFont(family, size, FontStyle.Bold);
			eveoRoot["OverlayLabelFont"] = JToken.FromObject(font);
			changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ThumbnailTextFont/Size", ImportEntryKind.Changed, string.Create(CultureInfo.InvariantCulture, $"{family ?? "default"} {size}pt"), string.Create(CultureInfo.InvariantCulture, $"{font.FontFamily.Name} {font.Size}pt"), "converted", "converted to OverlayLabelFont"));
		}

		// Custom Colors -> PerClientActiveClientHighlightColor: the lists stand under cColors, one place per character, and count only while
		// cColorActive is on
		private static Dictionary<string, Color> ReadEveXCustomColors(JToken customColors, List<ProfileImportEntry> kept, List<ProfileImportEntry> dropped)
		{
			Dictionary<string, Color> highlight = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
			if (customColors == null || customColors.Type == JTokenType.Null)
			{
				return highlight;
			}

			if (!(customColors is JObject colorsObj))
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, "Custom Colors", ImportEntryKind.Dropped, customColors.ToString(Newtonsoft.Json.Formatting.None), null, "unparseable", "property value could not be parsed"));
				return highlight;
			}

			if (!(colorsObj["cColors"] is JObject lists) || !(lists["CharNames"] is JArray charNames))
			{
				return highlight;
			}

			// The places of the characters: the login screen and an empty name are none, and a sample name is reported
			List<(int Index, string Title)> characters = new List<(int Index, string Title)>();
			for (int i = 0; i < charNames.Count; i++)
			{
				string rawName = charNames[i]?.ToString().Trim();
				if (ProfileImportHelpers.IsEveLoginScreenTitle(rawName))
				{
					continue;
				}

				if (ProfileImportSections.IsSamplePlaceholder(rawName))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"Custom Colors[{rawName}]", ImportEntryKind.Dropped, rawName, null, "placeholder", "sample placeholder skipped"));
					continue;
				}

				characters.Add((i, NormalizeEveXTitle(rawName)));
			}

			if (characters.Count == 0)
			{
				return highlight;
			}

			if (!TryReadEveXFlag(colorsObj["cColorActive"], out bool active) || !active)
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, "Custom Colors", ImportEntryKind.Dropped, null, null, "refused", TurnedOffDetail));
				return highlight;
			}

			// A character's first place counts, whatever it holds: EVE-X-Preview stops looking there (CustomColorsGet)
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach ((int index, string title) in characters)
			{
				bool isFirst = seen.Add(title);
				string raw = ColorAt(lists["Bordercolor"], index);
				if (string.IsNullOrWhiteSpace(raw))
				{
					continue;
				}

				if (!isFirst)
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientActiveClientHighlightColor[{title}]", ImportEntryKind.Dropped, raw, null, "unparseable", "the character is listed twice: the first entry is kept"));
					continue;
				}

				if (TryParseEveXColor(raw, out Color color))
				{
					highlight[title] = color;
					kept.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientActiveClientHighlightColor[{title}]", ImportEntryKind.Kept, null, raw, null, null));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientActiveClientHighlightColor[{title}]", ImportEntryKind.Dropped, raw, null, "unparseable", "invalid color format"));
				}
			}

			foreach (string list in new[] { "IABordercolor", "TextColor" })
			{
				if (characters.Any(character => !string.IsNullOrWhiteSpace(ColorAt(lists[list], character.Index))))
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "Custom Colors." + list, ImportEntryKind.Dropped, list, null, "no equivalent", "this color per character is not supported in EVE-BridgeView"));
				}
			}

			return highlight;
		}

		private static string ColorAt(JToken list, int index)
		{
			return list is JArray colors && index < colors.Count ? colors[index]?.ToString() : null;
		}

		// A cycle group's forward or backward key. hasWildcard is set when a key that is taken has AutoHotkey's leading '*' (TakeEveXHeldModifiers)
		private static List<string> ReadEveXGroupKey(string raw, string entryKey, ref bool hasWildcard, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			List<string> keys = ReadEveXHotkey(raw, entryKey, "converted hotkey", changed, dropped);
			hasWildcard |= (keys.Count > 0) && AhkHotkeyReader.HasWildcard(raw);
			return keys;
		}

		// A program's one hotkey as an EVE-O hotkey list: empty when the file has none or EVE-O can't take it
		private static List<string> ReadEveXHotkey(string raw, string entryKey, string detail, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			List<string> keys = new List<string>();
			if (string.IsNullOrWhiteSpace(raw))
			{
				return keys;
			}

			if (AhkHotkeyReader.TryRead(raw, out _, out string formatted, out string refusal))
			{
				keys.Add(formatted);
				changed.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, entryKey, ImportEntryKind.Changed, raw, formatted, "converted", detail));
			}
			else
			{
				dropped.Add(new ProfileImportEntry(ProfileImportSection.CycleAndHotkeys, entryKey, ImportEntryKind.Dropped, raw, null, "refused", refusal ?? "unparseable"));
			}

			return keys;
		}
	}
}
