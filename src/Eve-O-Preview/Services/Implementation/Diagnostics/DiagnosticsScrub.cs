using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using EveOPreview.Configuration;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Services.Diagnostics
{
	// The tick box of the diagnostics zip: the player who would rather not send character names and window titles. The profile's names, as the
	// clients' titles hold them ("EVE - Name") and bare, become "Character 1", "Character 2", ... wherever a whole value or client key
	// of the file is one (the per-client settings are keyed by title, the cycle groups list names) and wherever one stands inside a text
	// the player wrote (FreeTexts, a cycle group's name), the other programs' windows become "Window 1", "Window 2", ... where the file
	// has a client or a window entry (OtherProgramKeys) and in those texts, and the app settings lose the four lists that name characters. The names are
	// those the caller gives, those of the profile's own name lists (ProfileNameLists), the titles the file's per-client
	// settings, cycle groups and window entries hold, whether or not this EVE-O still reads the setting, those of the app settings' lists, and those the
	// logs hold (DiagnosticsNames). Every log goes through the same names, the player's labels with them. The crash dump stays out of the zip (DiagnosticsZip.Plan)
	static class DiagnosticsScrub
	{
		// The app settings' keys that hold character names or ids (AppSettings.FileData)
		internal static readonly string[] CharacterKeys = { "LauncherIdentity", "ImportedCharacters", "ImportedCharacterNames", "GameLogOptedOutCharacters" };

		// The profile's keys that list characters by title or name without a per-client setting of their own (ThumbnailConfiguration's
		// CharacterOrder and LoginScreenCharacters): every entry is a name to leave out, whether or not the caller knows it
		internal static readonly string[] ProfileNameLists = { "CharacterOrder", LoginScreensKey };

		// The profile's keys that hold a client's title as their key or entry, beside every "PerClient..." one (IsClientKeyed)
		private static readonly string[] ClientKeyed = { "ClientHotkey", ClientLayoutKey, "CycleGroupExclusions", "DisableThumbnail", "FlatLayout", "PriorityClients" };

		// The profile's keys whose values are the player's own words or a file's path: a name inside one goes too
		private static readonly string[] FreeTexts = { "PerClientLabels", "PerClientAliases", "PerClientPreventPreviewImage", "PreventPreviewImage" };

		// Those of them that hold the player's own name for the client that is their key
		private static readonly string[] Labels = { "PerClientLabels", "PerClientAliases" };

		// The profile's keys that hold the other programs' windows, and the keys of an entry there that name one
		private static readonly string[] OtherProgramKeys = { "OtherPrograms", "OtherProgramEntries" };
		private static readonly string[] WindowTexts = { "Name", "TitleContains", "WindowTitle", "LegacyTitles" };

		private const string PerClientPrefix = "PerClient";
		// Its keys are the active client's titles, and each holds a map of the other clients' places, by title too
		private const string PerClientLayoutKey = "PerClientLayout";
		// Its keys are clients' titles too, and each holds one window's place under EVE-O's own words (X, Y, Width, Height, IsMaximized)
		private const string ClientLayoutKey = "ClientLayout";
		private const string LoginScreensKey = "LoginScreenCharacters";
		private const string CycleGroupsKey = "CycleGroups";
		private const string GroupNameKey = "Name";
		// A cycle group's members, and the old "CycleGroup1ClientsOrder" to "CycleGroup5ClientsOrder"
		private const string ClientsOrderKey = "ClientsOrder";

		// Every name the profile and the caller hold: the caller's titles first, then the profile's name lists, its other settings and
		// its window entries, then the names of the app settings; null and why in error when the profile is not a JSON object
		internal static DiagnosticsNames NamesOf(byte[] profile, IReadOnlyList<string> clientTitles, IEnumerable<string> characterNames, out string error)
		{
			error = null;
			try
			{
				JObject root = DiagnosticsScrub.Parse(profile);
				var names = new DiagnosticsNames();
				List<string> bareNames = DiagnosticsScrub.EntriesOf(root, LoginScreensKey).Concat(characterNames).ToList();
				List<string> titles = DiagnosticsScrub.TitlesIn(root, clientTitles);
				// The characters before the windows: a bare name in a list of clients is a character's when any title says so
				titles.Where(title => (DiagnosticsNames.PrefixOf(title).Length > 0) || bareNames.Contains(title, StringComparer.OrdinalIgnoreCase)).ToList().ForEach(names.AddCharacter);
				bareNames.ForEach(names.AddCharacter);
				titles.ForEach(names.AddTitle);
				foreach (JObject entry in DiagnosticsScrub.WindowEntriesOf(root))
				{
					names.AddWindows(entry.Properties().Where(property => DiagnosticsScrub.IsWindowText(property.Name)).SelectMany(property => (property.Value is JArray list) ? list : Enumerable.Repeat(property.Value, 1))
						.Where(text => text.Type == JTokenType.String).Select(text => (string)text));
				}

				foreach (JProperty label in root.Properties().Where(property => DiagnosticsScrub.Labels.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
					.Select(property => property.Value).OfType<JObject>().SelectMany(map => map.Properties()).Where(label => label.Value.Type == JTokenType.String))
				{
					names.AddLabel((string)label.Value, label.Name);
				}

				return names;
			}
			// A profile that is not JSON, or not an object (JsonException, InvalidCastException): the names can't be left out of it, and
			// it is not sent unscrubbed instead
			catch (Exception ex) when ((ex is JsonException) || (ex is InvalidCastException) || (ex is ArgumentException))
			{
				error = ex.Message;
				return null;
			}
		}

		// The text of a profile NamesOf has read, with the names replaced
		internal static byte[] Profile(byte[] profile, DiagnosticsNames names)
		{
			return DiagnosticsScrub.Bytes(DiagnosticsScrub.ReplaceIn(DiagnosticsScrub.Parse(profile), names));
		}

		// A log the names were learned from (DiagnosticsNames.LearnFrom), with them and the user's profile folder replaced
		internal static byte[] Log(byte[] log, DiagnosticsNames names)
		{
			return new UTF8Encoding(false).GetBytes(names.SwapInLog(UserProfilePath.Hide(Encoding.UTF8.GetString(log))));
		}

		// A file's text with the user's profile folder, which holds the Windows user name, named %USERPROFILE% (the image and
		// game log folder paths of a profile); the file as it is when it names no such folder
		internal static byte[] HideUserFolder(byte[] file)
		{
			string text = Encoding.UTF8.GetString(file);
			string hidden = UserProfilePath.Hide(text);
			return (hidden == text) ? file : Encoding.UTF8.GetBytes(hidden);
		}

		// The app settings' text without the lists of characters, whose names go in names; null and why in error when the file is not a JSON object
		internal static byte[] AppSettings(byte[] settings, List<string> names, out string error)
		{
			error = null;
			try
			{
				JObject root = DiagnosticsScrub.Parse(settings);
				// In any case: EVE-O reads a key so, and a hand-edited file may spell one another way
				foreach (JProperty property in root.Properties().Where(property => DiagnosticsScrub.CharacterKeys.Contains(property.Name, StringComparer.OrdinalIgnoreCase)).ToList())
				{
					names.AddRange(DiagnosticsScrub.NamesInList(property.Value));
					property.Remove();
				}

				return DiagnosticsScrub.Bytes(root);
			}
			// As Profile: a file that is not a JSON object is not sent unscrubbed
			catch (Exception ex) when ((ex is JsonException) || (ex is InvalidCastException) || (ex is ArgumentException))
			{
				error = ex.Message;
				return null;
			}
		}

		// The names of one of those lists: its entries (ImportedCharacterNames, GameLogOptedOutCharacters), or the names of the characters in it (LauncherIdentity)
		private static IEnumerable<string> NamesInList(JToken value)
		{
			return (value is JArray list)
				? list.Where(item => item.Type == JTokenType.String).Select(item => (string)item)
				: value.SelectTokens("$..Name").Concat(value.SelectTokens("$..LastPlayed")).Where(name => name.Type == JTokenType.String).Select(name => (string)name);
		}

		// The caller's titles first, so their numbers stay as they were, then every text entry of the profile's name lists, then
		// the titles of its other settings
		private static List<string> TitlesIn(JObject root, IReadOnlyList<string> clientTitles)
		{
			var titles = new List<string>(clientTitles ?? Array.Empty<string>());
			foreach (string key in DiagnosticsScrub.ProfileNameLists)
			{
				titles.AddRange(DiagnosticsScrub.EntriesOf(root, key));
			}

			IEnumerable<JProperty> ofGroups = DiagnosticsScrub.ListsOf(root, CycleGroupsKey).SelectMany(groups => groups).OfType<JObject>().SelectMany(group => group.Properties());
			titles.AddRange(root.Properties().Concat(ofGroups).SelectMany(DiagnosticsScrub.ClientTitlesOf));
			return titles.Where(title => !string.IsNullOrWhiteSpace(title)).ToList();
		}

		// The entries of the other programs' windows: every record inside the setting
		private static IEnumerable<JObject> WindowEntriesOf(JObject root)
		{
			return root.Properties().Where(property => DiagnosticsScrub.IsOtherPrograms(property.Name)).Select(property => property.Value).OfType<JContainer>()
				.SelectMany(programs => programs.DescendantsAndSelf()).OfType<JObject>();
		}

		private static bool IsOtherPrograms(string key)
		{
			return DiagnosticsScrub.OtherProgramKeys.Contains(key, StringComparer.OrdinalIgnoreCase);
		}

		private static bool IsWindowText(string key)
		{
			return DiagnosticsScrub.WindowTexts.Contains(key, StringComparer.OrdinalIgnoreCase);
		}

		// The text entries of a list of the profile's, its key in any case
		private static IEnumerable<string> EntriesOf(JObject root, string key)
		{
			return DiagnosticsScrub.ListsOf(root, key).SelectMany(list => list).Where(item => item.Type == JTokenType.String).Select(item => (string)item);
		}

		private static IEnumerable<JArray> ListsOf(JObject root, string key)
		{
			return root.Properties().Where(property => DiagnosticsScrub.Is(property.Name, key)).Select(property => property.Value).OfType<JArray>();
		}

		// The keys of a map of clients (and of the maps in it, for the places), or the entries of a list of them
		private static IEnumerable<string> ClientTitlesOf(JProperty property)
		{
			if (!DiagnosticsScrub.IsClientKeyed(property.Name))
			{
				return Enumerable.Empty<string>();
			}

			switch (property.Value)
			{
				case JObject map:
					IEnumerable<string> keys = map.Properties().Select(entry => entry.Name);
					return DiagnosticsScrub.Is(property.Name, PerClientLayoutKey)
						? keys.Concat(map.Properties().Select(entry => entry.Value).OfType<JObject>().SelectMany(places => places.Properties()).Select(place => place.Name))
						: keys;
				case JArray list:
					return list.Where(item => item.Type == JTokenType.String).Select(item => (string)item);
				default:
					return Enumerable.Empty<string>();
			}
		}

		private static bool IsClientKeyed(string key)
		{
			return key.StartsWith(PerClientPrefix, StringComparison.OrdinalIgnoreCase) || key.EndsWith(ClientsOrderKey, StringComparison.OrdinalIgnoreCase)
				|| DiagnosticsScrub.ClientKeyed.Contains(key, StringComparer.OrdinalIgnoreCase);
		}

		private static bool Is(string key, string other)
		{
			return string.Equals(key, other, StringComparison.OrdinalIgnoreCase);
		}

		// What a value or a key may be: any setting's (a character's name goes), a client's title or a window's (a window's goes too), a text
		// of the player's (each name inside it goes), or a word of EVE-O's own, which stays whatever a character or a window is called
		private enum Holds
		{
			Value,
			Client,
			Text,
			OwnWord
		}

		// The profile with the names replaced. Its own keys, and those of a cycle group, are EVE-O's words and stay, whatever a character is called
		private static JObject ReplaceIn(JObject record, DiagnosticsNames names, bool isGroup = false)
		{
			var copy = new JObject();
			foreach (JProperty property in record.Properties())
			{
				bool freeText = isGroup ? DiagnosticsScrub.Is(property.Name, GroupNameKey) : DiagnosticsScrub.FreeTexts.Contains(property.Name, StringComparer.OrdinalIgnoreCase);
				if (!isGroup && DiagnosticsScrub.Is(property.Name, CycleGroupsKey) && (property.Value is JArray groups))
				{
					copy[property.Name] = new JArray(groups.Select(group => (group is JObject one) ? DiagnosticsScrub.ReplaceIn(one, names, true) : DiagnosticsScrub.Replace(group, names, Holds.Value, Holds.Value, Holds.Value)));
				}
				else if (!isGroup && DiagnosticsScrub.IsOtherPrograms(property.Name))
				{
					copy[property.Name] = DiagnosticsScrub.ReplaceWindows(property.Value, names);
				}
				else
				{
					Holds keys = (DiagnosticsScrub.IsClientKeyed(property.Name) || DiagnosticsScrub.ProfileNameLists.Contains(property.Name, StringComparer.OrdinalIgnoreCase)) ? Holds.Client : Holds.Value;
					// Only the places per client in front have clients' titles for keys on both levels
					Holds innerKeys = DiagnosticsScrub.Is(property.Name, PerClientLayoutKey) ? Holds.Client : DiagnosticsScrub.Is(property.Name, ClientLayoutKey) ? Holds.OwnWord : Holds.Value;
					copy[property.Name] = DiagnosticsScrub.Replace(property.Value, names, keys, innerKeys, freeText ? Holds.Text : (property.Value is JArray) ? keys : Holds.Value);
				}
			}

			return copy;
		}

		// keys: what the keys of a map are; innerKeys: what those of the maps in it are; values: what its values, or the entries of a list, are
		private static JToken Replace(JToken token, DiagnosticsNames names, Holds keys, Holds innerKeys, Holds values)
		{
			switch (token)
			{
				case JObject obj:
					var copy = new JObject();
					foreach (JProperty property in obj.Properties())
					{
						copy[DiagnosticsScrub.Swap(property.Name, names, keys)] = DiagnosticsScrub.Replace(property.Value, names, innerKeys, innerKeys, values);
					}

					return copy;
				case JArray array:
					return new JArray(array.Select(item => DiagnosticsScrub.Replace(item, names, keys, innerKeys, values)));
				case JValue value when value.Type == JTokenType.String:
					return new JValue(DiagnosticsScrub.Swap((string)value.Value, names, values));
				default:
					return token.DeepClone();
			}
		}

		// The other programs' setting: an entry's name and the title it looks for go, the program's own name and the rest stay
		private static JToken ReplaceWindows(JToken token, DiagnosticsNames names)
		{
			switch (token)
			{
				case JObject obj:
					var copy = new JObject();
					foreach (JProperty property in obj.Properties())
					{
						copy[property.Name] = !DiagnosticsScrub.IsWindowText(property.Name) ? DiagnosticsScrub.ReplaceWindows(property.Value, names)
							: (property.Value is JArray list) ? new JArray(list.Select(item => DiagnosticsScrub.ReplaceWindowText(item, names)))
							: DiagnosticsScrub.ReplaceWindowText(property.Value, names);
					}

					return copy;
				case JArray array:
					return new JArray(array.Select(item => DiagnosticsScrub.ReplaceWindows(item, names)));
				default:
					return token.DeepClone();
			}
		}

		private static JToken ReplaceWindowText(JToken token, DiagnosticsNames names)
		{
			return (token.Type == JTokenType.String) ? new JValue(names.SwapClient((string)token)) : DiagnosticsScrub.ReplaceWindows(token, names);
		}

		private static string Swap(string text, DiagnosticsNames names, Holds holds)
		{
			switch (holds)
			{
				case Holds.Client:
					return names.SwapClient(text);
				case Holds.Text:
					return names.SwapInText(text);
				case Holds.OwnWord:
					return text;
				default:
					return names.SwapCharacter(text);
			}
		}

		private static JObject Parse(byte[] text)
		{
			// The file's byte order mark is not part of its text
			int start = ((text.Length >= 3) && (text[0] == 0xEF) && (text[1] == 0xBB) && (text[2] == 0xBF)) ? 3 : 0;
			using (var reader = new System.IO.StringReader(new UTF8Encoding(false).GetString(text, start, text.Length - start)))
			using (var json = new JsonTextReader(reader) { DateParseHandling = DateParseHandling.None })
			{
				return (JObject)JToken.ReadFrom(json);
			}
		}

		private static byte[] Bytes(JToken token)
		{
			return new UTF8Encoding(false).GetBytes(token.ToString(Formatting.Indented));
		}
	}
}
