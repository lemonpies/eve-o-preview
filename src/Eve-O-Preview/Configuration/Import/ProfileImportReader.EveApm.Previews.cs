using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	// What an EVE-APM file says of the previews other than the characters': the names' look, the login screens and the other programs
	public static partial class ProfileImportReader
	{
		// An on/off setting that is off in EVE-APM until the player switches it on, also when the file doesn't hold it, and on by default in EVE-O
		private static void ConvertApmFlag(QtIniReader reader, string section, string key, string target, ProfileImportSection reportSection,
			JObject eveoRoot, List<ProfileImportEntry> kept, List<ProfileImportEntry> changed)
		{
			if (reader.TryGetBool(section, key, out bool value))
			{
				changed.Add(new ProfileImportEntry(reportSection, $"{section}/{key}", ImportEntryKind.Changed, value.ToString(), value.ToString(), "renamed", $"renamed to {target}"));
			}
			else
			{
				kept.Add(new ProfileImportEntry(reportSection, target, ImportEntryKind.Kept, null, value.ToString(), null, null));
			}

			eveoRoot[target] = value;
		}

		// Only the switch and the look: whether EVE-O may read the logs the name comes from stays the player's own answer
		private static void ConvertApmSystemName(QtIniReader reader, JObject eveoRoot, List<ProfileImportEntry> kept, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			ConvertApmFlag(reader, "overlay", "showSystemName", "GameLogSystemName", ProfileImportSection.ColorsAndOverlay, eveoRoot, kept, changed);
			ConvertApmLabelLook(reader, "systemName", "SystemNameLabel", eveoRoot, changed, dropped);
		}

		// The colour, font and place of one of EVE-APM's two texts on a preview (characterName, systemName), as EVE-O's settings of that label
		private static void ConvertApmLabelLook(QtIniReader reader, string source, string label, JObject eveoRoot, List<ProfileImportEntry> changed, List<ProfileImportEntry> dropped)
		{
			if (reader.TryGetColor("overlay", source + "Color", out Color color))
			{
				eveoRoot[label + "Color"] = JToken.FromObject(color);
				string text = FormatValue(color);
				changed.Add(new ProfileImportEntry(ProfileImportSection.ColorsAndOverlay, $"overlay/{source}Color", ImportEntryKind.Changed, text, text, "renamed", $"renamed to {label}Color"));
			}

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
		private static void ConvertApmLoginPreviews(QtIniReader reader, JObject eveoRoot, List<ProfileImportEntry> kept, List<ProfileImportEntry> changed)
		{
			bool hidden = reader.TryGetBool("thumbnail", "showNotLoggedInClients", out bool shown) && !shown;
			eveoRoot["HideLoginClientThumbnail"] = hidden;
			kept.Add(new ProfileImportEntry(ProfileImportSection.Previews, "HideLoginClientThumbnail", ImportEntryKind.Kept, null, hidden.ToString(), null, null));

			if (reader.TryGetPoint("thumbnail", "notLoggedInReferencePosition", out Point place))
			{
				eveoRoot["LoginThumbnailLocation"] = JToken.FromObject(place);
				string text = FormatValue(place);
				changed.Add(new ProfileImportEntry(ProfileImportSection.Previews, "thumbnail/notLoggedInReferencePosition", ImportEntryKind.Changed, text, text, "renamed", "renamed to LoginThumbnailLocation"));
			}
		}

		// EVE-APM previews every window of a listed program and keeps one place and one size for them all, under the program's name
		private static void AddApmOtherPrograms(List<string> otherPrograms, JObject eveoRoot)
		{
			if (otherPrograms.Count > 0)
			{
				eveoRoot["OtherPrograms"] = JArray.FromObject(otherPrograms.Select(name => new OtherProgramConfiguration { Executable = name, Preview = OtherProgramPreview.EveryWindow }));
			}
		}

		private const string ProgramFileEnding = ".exe";

		// A program's file name where a character's name can be: a character's name has no full stop
		private static bool IsApmProgramKey(string rawName)
		{
			return rawName.Trim().EndsWith(ProgramFileEnding, StringComparison.OrdinalIgnoreCase);
		}

		// The name a listed program's windows go by, spelled as EVE-APM saved it (as Windows does); null for a program the file doesn't list
		private static string ListedProgram(string rawName, List<string> otherPrograms)
		{
			string name = rawName.Trim();
			name = name.Substring(0, name.Length - ProgramFileEnding.Length);
			return otherPrograms.Contains(name, StringComparer.OrdinalIgnoreCase) ? name : null;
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
