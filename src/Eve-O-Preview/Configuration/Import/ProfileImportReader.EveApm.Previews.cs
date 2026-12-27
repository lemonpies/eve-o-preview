using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using EveOPreview.Services;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	// What an EVE-APM file says of the previews other than the characters': the names' look, the login screens and the other programs
	public static partial class ProfileImportReader
	{
		// A value EVE-O takes as EVE-APM saved it, reported under EVE-O's own key: the import window's Summary names a setting by that key, and
		// would write EVE-APM's key out in English words in every language
		private static void KeepApmValue(ProfileImportSection reportSection, string target, JToken value, string text, JObject eveoRoot, List<ProfileImportEntry> kept)
		{
			eveoRoot[target] = value;
			kept.Add(new ProfileImportEntry(reportSection, target, ImportEntryKind.Kept, null, text, null, null));
		}

		// An on/off setting that is off in EVE-APM until the player switches it on, also when the file doesn't hold it, so the value is
		// always written, whatever EVE-O's own default is
		private static void ConvertApmFlag(QtIniReader reader, string section, string key, string target, ProfileImportSection reportSection,
			JObject eveoRoot, List<ProfileImportEntry> kept)
		{
			bool value = reader.TryGetBool(section, key, out bool saved) && saved;
			KeepApmValue(reportSection, target, value, value.ToString(), eveoRoot, kept);
		}

		// Only the switch and the look: whether EVE-O may read the logs the name comes from stays the player's own answer
		private static void ConvertApmSystemName(QtIniReader reader, JObject eveoRoot, List<ProfileImportEntry> kept, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			ConvertApmFlag(reader, "overlay", "showSystemName", "GameLogSystemName", ProfileImportSection.ColorsAndOverlay, eveoRoot, kept);
			if (reader.TryGetColor("overlay", "systemNameColor", out Color color))
			{
				KeepApmValue(ProfileImportSection.ColorsAndOverlay, "SystemNameLabelColor", JToken.FromObject(color), FormatValue(color), eveoRoot, kept);
			}

			ConvertApmLabelLook(reader, "systemName", "SystemNameLabel", eveoRoot, changed, dropped);
		}

		// The font and place of one of EVE-APM's two texts on a preview (characterName, systemName), as EVE-O's settings of that label
		private static void ConvertApmLabelLook(QtIniReader reader, string source, string label, JObject eveoRoot, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			if (reader.TryGetString("overlay", source + "Font", out string fontText))
			{
				Font font = ParseApmFont(fontText);
				eveoRoot[label + "Font"] = JToken.FromObject(font);
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, label + "Font", ImportEntryKind.Changed, fontText, string.Create(CultureInfo.InvariantCulture, $"{font.FontFamily.Name} {font.Size}pt"), "converted", $"converted to {label}Font"));
			}

			if (reader.TryGetString("overlay", source + "Position", out string placeText))
			{
				if (TryParseApmAnchor(placeText, out ZoomAnchor anchor))
				{
					eveoRoot[label + "Anchor"] = (int)anchor;
					changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, label + "Anchor", ImportEntryKind.Changed, placeText, anchor.ToString(), "converted", $"converted to {label}Anchor"));
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, $"overlay/{source}Position", ImportEntryKind.Dropped, placeText, null, "unparseable", "property value could not be parsed"));
				}
			}
		}

		// EVE-APM numbers the nine places as ZoomAnchor does: 0 to 8, from the top left, row by row
		private static bool TryParseApmAnchor(string text, out ZoomAnchor anchor)
		{
			anchor = int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int place) ? (ZoomAnchor)place : (ZoomAnchor)(-1);
			return Enum.IsDefined(anchor);
		}

		// EVE-APM draws a custom name in the character name's place and look; EVE-O draws it as the character's label, which has a look of its own
		private static void CopyNameLookToCustomLabels(JObject eveoRoot, List<ProfileImportEntry> kept)
		{
			foreach (string part in new[] { "Color", "Font", "Anchor" })
			{
				if (eveoRoot["OverlayLabel" + part] is JToken look)
				{
					eveoRoot["ClientLabel" + part] = look.DeepClone();
					string text = (part == "Anchor") ? ((ZoomAnchor)(int)look).ToString() : look.ToString();
					kept.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, "ClientLabel" + part, ImportEntryKind.Kept, null, text, null, null));
				}
			}
		}

		// EVE-APM shows the login screens' previews unless the file says no
		private static void ConvertApmLoginPreviews(QtIniReader reader, JObject eveoRoot, List<ProfileImportEntry> kept)
		{
			bool hidden = reader.TryGetBool("thumbnail", "showNotLoggedInClients", out bool shown) && !shown;
			KeepApmValue(ProfileImportSection.Previews, "HideLoginClientThumbnail", hidden, hidden.ToString(), eveoRoot, kept);

			if (reader.TryGetPoint("thumbnail", "notLoggedInReferencePosition", out Point place))
			{
				KeepApmValue(ProfileImportSection.Previews, "LoginThumbnailLocation", JToken.FromObject(place), FormatValue(place), eveoRoot, kept);
			}
		}

		// EVE-APM previews every window of a listed program and keeps one place and one size for them all, under the program's name
		private static void AddApmOtherPrograms(List<string> otherPrograms, JObject eveoRoot)
		{
			if (otherPrograms.Count > 0)
			{
				eveoRoot["OtherPrograms"] = JArray.FromObject(otherPrograms.Select(name => new OtherProgramConfiguration
				{
					Executable = name,
					Entries = new List<OtherProgramEntry> { new OtherProgramEntry { Name = WindowIdentity.ProgramKey(name), Match = EntryMatch.Process, Windows = EntryWindows.Every } }
				}));
			}
		}

		// Where Windows puts a minimized window. EVE-APM saved it as a window's place until 2026-02-06 and has taken such places out of its
		// files since: it is no place, and the 160 x 28 beside it is no client's size
		private static readonly Point MinimizedWindowPlace = new Point(-32000, -32000);

		private static ProfileImportEntry MinimizedPlace(string key, string value)
		{
			return new ProfileImportEntry(ProfileImportSection.Previews, key, ImportEntryKind.Dropped, value, null, "unparseable", "the window was minimized when its place was saved");
		}

		private const string ProgramFileEnding = ".exe";

		// A program's file name where a character's name can be: a character's name has no full stop
		private static bool IsApmProgramKey(string rawName)
		{
			return rawName.Trim().EndsWith(ProgramFileEnding, StringComparison.OrdinalIgnoreCase);
		}

		// The name a listed program's windows go by, as AddApmOtherPrograms names their entry; null for a program the file doesn't list
		private static string ListedProgram(string rawName, List<string> otherPrograms)
		{
			string name = rawName.Trim();
			name = name.Substring(0, name.Length - ProgramFileEnding.Length);
			string listed = otherPrograms.FirstOrDefault(program => string.Equals(program, name, StringComparison.OrdinalIgnoreCase));
			return (listed != null) ? WindowIdentity.ProgramKey(listed) : null;
		}

		private static ProfileImportEntry UnlistedProgram(ProfileImportSection section, string source, string rawName, string value)
		{
			return new ProfileImportEntry(section, $"{source}[{rawName}]", ImportEntryKind.Dropped, value, null, "no equivalent", "program not in the list of programs to preview");
		}

		private static void AddApmProgramSizes(QtIniReader reader, List<string> otherPrograms, Dictionary<string, Size> perClientSizes, List<ProfileImportEntry> dropped)
		{
			foreach (KeyValuePair<string, string> kvp in reader.GetSection("processThumbnailSizes"))
			{
				string program = IsApmProgramKey(kvp.Key) ? ListedProgram(kvp.Key, otherPrograms) : null;
				if (program == null)
				{
					dropped.Add(UnlistedProgram(ProfileImportSection.PerClient, "processThumbnailSizes", kvp.Key, kvp.Value));
				}
				else if (QtIniReader.TryParseSize(kvp.Value, out Size size))
				{
					perClientSizes[program] = size;
				}
				else
				{
					dropped.Add(new ProfileImportEntry(ProfileImportSection.PerClient, $"PerClientThumbnailSize[{program}]", ImportEntryKind.Dropped, kvp.Value, null, "unparseable", "property value could not be parsed"));
				}
			}
		}
	}
}
