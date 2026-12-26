using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using EveOPreview.Configuration;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Services.Diagnostics
{
	// The tick box of the diagnostics zip: the player who would rather not send character names. The profile's names, as the
	// clients' titles hold them ("EVE - Name") and bare, become "Character 1", "Character 2", ... wherever a whole value or client key
	// of the file is one (the per-client settings are keyed by title, the cycle groups list names) and wherever one stands inside a text
	// the player wrote (FreeTexts, a cycle group's name), and the app settings lose the four lists that name characters. The names are
	// those the caller gives, those of the profile's own name lists (ProfileNameLists) and the character titles the file's per-client
	// settings and cycle groups hold, whether or not this EVE-O still reads the setting. The crash dump stays out of the zip (DiagnosticsZip.Plan). The logs are not changed: they are sent as EVE-O
	// wrote them, and the tick box says so
	static class DiagnosticsScrub
	{
		// The app settings' keys that hold character names or ids (AppSettings.FileData)
		internal static readonly string[] CharacterKeys = { "LauncherIdentity", "ImportedCharacters", "ImportedCharacterNames", "GameLogOptedOutCharacters" };

		// The profile's keys that list characters by title or name without a per-client setting of their own (ThumbnailConfiguration's
		// CharacterOrder and LoginScreenCharacters): every entry is a name to leave out, whether or not the caller knows it
		internal static readonly string[] ProfileNameLists = { "CharacterOrder", LoginScreensKey };

		// The profile's keys that hold a client's title as their key or entry, beside every "PerClient..." one (IsClientKeyed)
		private static readonly string[] ClientKeyed = { "ClientHotkey", "ClientLayout", "CycleGroupExclusions", "DisableThumbnail", "FlatLayout", "PriorityClients" };

		// The profile's keys whose values are the player's own words or a file's path: a name inside one goes too
		private static readonly string[] FreeTexts = { "PerClientLabels", "PerClientAliases", "PerClientPreventPreviewImage", "PreventPreviewImage" };

		private const string PerClientPrefix = "PerClient";
		// Its keys are the active client's titles, and each holds a map of the other clients' places, by title too
		private const string PerClientLayoutKey = "PerClientLayout";
		private const string LoginScreensKey = "LoginScreenCharacters";
		private const string CycleGroupsKey = "CycleGroups";
		private const string GroupNameKey = "Name";
		// A cycle group's members, and the old "CycleGroup1ClientsOrder" to "CycleGroup5ClientsOrder"
		private const string ClientsOrderKey = "ClientsOrder";

		// The profile's text with the names replaced; null and why in error when the file is not a JSON object
		internal static byte[] Profile(byte[] profile, IReadOnlyList<string> clientTitles, out string error)
		{
			error = null;
			try
			{
				JObject root = DiagnosticsScrub.Parse(profile);
				return DiagnosticsScrub.Bytes(DiagnosticsScrub.ReplaceIn(root, new Names(DiagnosticsScrub.TitlesIn(root, clientTitles), DiagnosticsScrub.EntriesOf(root, LoginScreensKey))));
			}
			// A profile that is not JSON, or not an object (JsonException, InvalidCastException): the names can't be left out of it, and
			// it is not sent unscrubbed instead
			catch (Exception ex) when ((ex is JsonException) || (ex is InvalidCastException) || (ex is ArgumentException))
			{
				error = ex.Message;
				return null;
			}
		}

		// A file's text with the user's profile folder, which holds the Windows user name, named %USERPROFILE% (the image and
		// game log folder paths of a profile); the file as it is when it names no such folder
		internal static byte[] HideUserFolder(byte[] file)
		{
			string text = Encoding.UTF8.GetString(file);
			string hidden = UserProfilePath.Hide(text);
			return (hidden == text) ? file : Encoding.UTF8.GetBytes(hidden);
		}

		// The app settings' text without the lists of characters; null and why in error when the file is not a JSON object
		internal static byte[] AppSettings(byte[] settings, out string error)
		{
			error = null;
			try
			{
				JObject root = DiagnosticsScrub.Parse(settings);
				// In any case: EVE-O reads a key so, and a hand-edited file may spell one another way
				foreach (JProperty property in root.Properties().Where(property => DiagnosticsScrub.CharacterKeys.Contains(property.Name, StringComparer.OrdinalIgnoreCase)).ToList())
				{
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

		// The caller's titles first, so their numbers stay as they were, then every text entry of the profile's name lists, then
		// the character titles of its other settings (an application's title there is no character's name)
		private static List<string> TitlesIn(JObject root, IReadOnlyList<string> clientTitles)
		{
			var titles = new List<string>(clientTitles ?? Array.Empty<string>());
			foreach (string key in DiagnosticsScrub.ProfileNameLists)
			{
				titles.AddRange(DiagnosticsScrub.EntriesOf(root, key));
			}

			IEnumerable<JProperty> ofGroups = DiagnosticsScrub.ListsOf(root, CycleGroupsKey).SelectMany(groups => groups).OfType<JObject>().SelectMany(group => group.Properties());
			titles.AddRange(root.Properties().Concat(ofGroups).SelectMany(DiagnosticsScrub.ClientTitlesOf).Where(title => DiagnosticsScrub.PrefixOf(title).Length > 0));
			return titles;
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

		// "EVE - " or "EVE Frontier - " as a character's title starts with it; empty for any other title
		private static string PrefixOf(string title)
		{
			string trimmed = (title ?? string.Empty).Trim();
			KnownCharacterKind kind = KnownCharacters.KindOf(trimmed);
			return ((kind == KnownCharacterKind.Character) || (kind == KnownCharacterKind.FrontierCharacter))
				? trimmed.Substring(0, trimmed.IndexOf(" - ", StringComparison.Ordinal) + 3)
				: string.Empty;
		}

		// The names that go and what stands for each. The same name in another case is the same character (the profile compares login
		// screen names so)
		private sealed class Names
		{
			// Every title, as the file spells it (with more than one space after "EVE - ", say) and as EVE-O makes it, and its bare name
			private readonly Dictionary<string, string> _whole = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			// The characters' bare names in one pattern, the longest first, so "Foo Bar" goes as one name and not as "Foo" and a rest; null
			// when there is none
			private readonly Regex _inside;

			// bareNames: the entries of titles that are a character's name without being its title
			internal Names(IEnumerable<string> titles, IEnumerable<string> bareNames)
			{
				var numbered = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
				var characters = new HashSet<string>(bareNames.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim()), StringComparer.OrdinalIgnoreCase);
				foreach (string title in titles.Where(title => !string.IsNullOrWhiteSpace(title)).Select(title => title.Trim()))
				{
					string prefix = DiagnosticsScrub.PrefixOf(title);
					string name = title.Substring(prefix.Length).Trim();
					if (!numbered.TryGetValue(name, out int number))
					{
						number = numbered.Count + 1;
						numbered[name] = number;
					}

					string stand = "Character " + number.ToString(CultureInfo.InvariantCulture);
					this._whole[title] = prefix + stand;
					this._whole[name] = stand;
					this._whole[KnownCharacters.TitleOfName(name)] = KnownCharacters.TitleOfName(stand);
					// Inside a text only a character's name goes: the login screens' "EVE" and an application's title are words of their own there
					if (prefix.Length > 0)
					{
						characters.Add(name);
					}
				}

				if (characters.Count > 0)
				{
					this._inside = new Regex(string.Join("|", characters.OrderByDescending(name => name.Length).Select(Regex.Escape)), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
				}
			}

			// A whole value or client key that is a name
			internal string Swap(string text)
			{
				return this._whole.TryGetValue(text.Trim(), out string stand) ? stand : text;
			}

			// Every name inside a text
			internal string SwapInside(string text)
			{
				return (this._inside == null) ? text : this._inside.Replace(text, match => this.Swap(match.Value));
			}
		}

		// The profile with the names replaced. Its own keys, and those of a cycle group, are EVE-O's words and stay, whatever a character is called
		private static JObject ReplaceIn(JObject record, Names names, bool isGroup = false)
		{
			var copy = new JObject();
			foreach (JProperty property in record.Properties())
			{
				bool freeText = isGroup ? DiagnosticsScrub.Is(property.Name, GroupNameKey) : DiagnosticsScrub.FreeTexts.Contains(property.Name, StringComparer.OrdinalIgnoreCase);
				if (!isGroup && DiagnosticsScrub.Is(property.Name, CycleGroupsKey) && (property.Value is JArray groups))
				{
					copy[property.Name] = new JArray(groups.Select(group => (group is JObject one) ? DiagnosticsScrub.ReplaceIn(one, names, true) : DiagnosticsScrub.Replace(group, names, false)));
				}
				else
				{
					copy[property.Name] = DiagnosticsScrub.Replace(property.Value, names, freeText);
				}
			}

			return copy;
		}

		private static JToken Replace(JToken token, Names names, bool freeText)
		{
			switch (token)
			{
				case JObject obj:
					var copy = new JObject();
					foreach (JProperty property in obj.Properties())
					{
						copy[names.Swap(property.Name)] = DiagnosticsScrub.Replace(property.Value, names, freeText);
					}

					return copy;
				case JArray array:
					return new JArray(array.Select(item => DiagnosticsScrub.Replace(item, names, freeText)));
				case JValue value when value.Type == JTokenType.String:
					return new JValue(freeText ? names.SwapInside((string)value.Value) : names.Swap((string)value.Value));
				default:
					return token.DeepClone();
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
