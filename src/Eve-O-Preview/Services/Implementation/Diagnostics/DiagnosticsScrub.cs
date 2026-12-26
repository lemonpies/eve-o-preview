using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using EveOPreview.Configuration;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Services.Diagnostics
{
	// The tick box of the diagnostics zip: the player who would rather not send character names. The profile's names, as the
	// clients' titles hold them ("EVE - Name") and bare, become "Character 1", "Character 2", ... wherever a whole value or key of
	// the file is one (the per-client settings are keyed by title, the cycle groups list names), and the app settings lose the
	// four lists that name characters. The names are those the caller gives and those of the profile's own name lists
	// (ProfileNameLists). The crash dump stays out of the zip (DiagnosticsZip.Plan). The logs are not changed: they are sent as EVE-O
	// wrote them, and the tick box says so
	static class DiagnosticsScrub
	{
		// The app settings' keys that hold character names or ids (AppSettings.FileData)
		internal static readonly string[] CharacterKeys = { "LauncherIdentity", "ImportedCharacters", "ImportedCharacterNames", "GameLogOptedOutCharacters" };

		// The profile's keys that list characters by title or name without a per-client setting of their own (ThumbnailConfiguration's
		// CharacterOrder and LoginScreenCharacters): every entry is a name to leave out, whether or not the caller knows it
		internal static readonly string[] ProfileNameLists = { "CharacterOrder", "LoginScreenCharacters" };

		// The profile's text with the names replaced; null and why in error when the file is not a JSON object
		internal static byte[] Profile(byte[] profile, IReadOnlyList<string> clientTitles, out string error)
		{
			error = null;
			try
			{
				JObject root = DiagnosticsScrub.Parse(profile);
				Dictionary<string, string> replacements = DiagnosticsScrub.Replacements(DiagnosticsScrub.NamesIn(root, clientTitles));
				JToken scrubbed = DiagnosticsScrub.Replace(root, replacements);
				return DiagnosticsScrub.Bytes(scrubbed);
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
				foreach (string key in DiagnosticsScrub.CharacterKeys)
				{
					root.Remove(key);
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

		// The caller's titles first, so their numbers stay as they were, then every text entry of the profile's name lists
		private static List<string> NamesIn(JObject root, IReadOnlyList<string> clientTitles)
		{
			var titles = new List<string>(clientTitles ?? Array.Empty<string>());
			foreach (string key in DiagnosticsScrub.ProfileNameLists)
			{
				if (root.GetValue(key, StringComparison.OrdinalIgnoreCase) is JArray list)
				{
					titles.AddRange(list.Where(item => item.Type == JTokenType.String).Select(item => (string)item));
				}
			}

			return titles;
		}

		// Every title and its bare name, mapped to "EVE - Character N" and "Character N". A whole value or key is compared, never a part
		// of one. The same name in another case is the same character (the profile compares login screen names so)
		private static Dictionary<string, string> Replacements(IReadOnlyList<string> clientTitles)
		{
			var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			var numbered = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			foreach (string title in (clientTitles ?? Array.Empty<string>()).Where(title => !string.IsNullOrWhiteSpace(title)))
			{
				string name = KnownCharacters.NameOfTitle(title) ?? title.Trim();
				if (!numbered.TryGetValue(name, out int number))
				{
					number = numbered.Count + 1;
					numbered[name] = number;
				}

				string stand = "Character " + number.ToString(CultureInfo.InvariantCulture);
				map[name] = stand;
				map[KnownCharacters.TitleOfName(name)] = KnownCharacters.TitleOfName(stand);
			}

			return map;
		}

		private static JToken Replace(JToken token, Dictionary<string, string> replacements)
		{
			switch (token)
			{
				case JObject obj:
					var copy = new JObject();
					foreach (JProperty property in obj.Properties())
					{
						copy[DiagnosticsScrub.Swap(property.Name, replacements)] = DiagnosticsScrub.Replace(property.Value, replacements);
					}

					return copy;
				case JArray array:
					return new JArray(array.Select(item => DiagnosticsScrub.Replace(item, replacements)));
				case JValue value when value.Type == JTokenType.String:
					return new JValue(DiagnosticsScrub.Swap((string)value.Value, replacements));
				default:
					return token.DeepClone();
			}
		}

		private static string Swap(string text, Dictionary<string, string> replacements)
		{
			return replacements.TryGetValue(text.Trim(), out string stand) ? stand : text;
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
