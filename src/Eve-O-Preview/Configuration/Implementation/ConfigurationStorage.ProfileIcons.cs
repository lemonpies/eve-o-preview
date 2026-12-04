using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Implementation
{
	// the Profiles page's settings card edits the selected profile, its icon included, and Duplicate copies the selected profile. The active
	// profile's icon is the live IconName setting; another profile's is read and written in its own file, whose other content and encoding stay
	// as they are
	sealed partial class ConfigurationStorage
	{
		private const string ICON_NAME_KEY = "IconName";

		// The icon a profile names: the live setting for the active profile, its file's top-level IconName for another one. Null when that
		// is not known (no such profile, a file too big, unreadable or not a profile, or one that names no icon)
		public string GetProfileIcon(string profileName)
		{
			if (!IsValidProfileName(profileName))
			{
				return null;
			}

			if (string.Equals(profileName, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
			{
				return this._thumbnailConfiguration?.IconName;
			}

			string path = this.GetProfilePath(profileName);
			try
			{
				if (!File.Exists(path) || !TryReadProfileText(path, out string text))
				{
					return null;
				}

				return ConfigurationStorage.ProfileObject(text)?[ICON_NAME_KEY] is JValue value && value.Type == JTokenType.String ? (string)value : null;
			}
			// A file locked, gone, unreadable or not JSON: its icon is not known, and the page shows the default one
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
			{
				return null;
			}
		}

		// Writes an icon into the file of a profile that is not the active one (the active profile's icon is the live IconName setting, saved with
		// it). Only the icon's value changes: every other byte of the file stays, its encoding and its byte order mark too. False when the
		// profile is the active one, is not there, or its file can't be read as a profile or written
		public bool SetProfileIcon(string profileName, string iconName)
		{
			if (!IsValidProfileName(profileName) || string.IsNullOrEmpty(iconName)
				|| string.Equals(profileName, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
			{
				LogRow("note", $"profile \"{profileName}\": icon not set (not a valid profile name, no icon, or the active profile)");
				return false;
			}

			string path = this.GetProfilePath(profileName);
			lock (_ioSyncRoot)
			{
				try
				{
					FileInfo file = new FileInfo(path);
					if (!file.Exists || file.Length > MaxProfileFileBytes)
					{
						LogRow("note", $"profile {profileName}: icon not set (" + (file.Exists ? "its file is too big" : "its file is not there") + ")");
						return false;
					}

					byte[] bytes = File.ReadAllBytes(path);
					Encoding encoding = ConfigurationStorage.EncodingOf(bytes, out int preamble);
					string text = encoding.GetString(bytes, preamble, bytes.Length - preamble);
					string changed = ConfigurationStorage.WithIconName(text, iconName);
					if (changed == null)
					{
						LogRow("note", $"profile {profileName}: icon not set (its file is not a profile)");
						return false;
					}

					byte[] body = encoding.GetBytes(changed);
					byte[] output = new byte[preamble + body.Length];
					Array.Copy(bytes, output, preamble);
					Array.Copy(body, 0, output, preamble, body.Length);
					AtomicFile.WriteAllBytes(path, output);
					LogRow("note", $"profile {profileName}: icon set to {iconName}");
					return true;
				}
				// The file locked by another program, read-only, or gone between the reads: the icon is not set, the file stays as it was
				catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
				{
					LogRow("error", $"profile {profileName}: icon not set: {e.GetType().Name}: {e.Message}");
					return false;
				}
			}
		}

		// Creates a new profile as a copy of another one: of the live configuration when the source is the active profile (DuplicateProfile(name)),
		// of the source's file otherwise. Either way the copy says it was created by the running version
		public bool DuplicateProfile(string sourceName, string name)
		{
			if (string.IsNullOrEmpty(sourceName) || string.Equals(sourceName, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
			{
				return this.DuplicateProfile(name);
			}

			string path = IsValidProfileName(sourceName) ? this.GetProfilePath(sourceName) : null;
			try
			{
				JObject copy = (path != null && File.Exists(path) && TryReadProfileText(path, out string text)) ? ConfigurationStorage.ProfileObject(text) : null;
				if (copy == null)
				{
					LogRow("note", $"profile {name} not created: the profile \"{sourceName}\" it copies can't be read");
					return false;
				}

				copy.Remove(AppVersionStamp.CreatedByKeyName);
				copy.AddFirst(new JProperty(AppVersionStamp.CreatedByKeyName, AppVersionStamp.Current));
				return this.CreateProfileInternal(name, copy.ToString(Formatting.Indented));
			}
			// The source's file locked, gone or not JSON: no copy is made
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
			{
				LogRow("error", $"profile {name} not created from {sourceName}: {e.GetType().Name}: {e.Message}");
				return false;
			}
		}

		// A profile file's JSON as an object, its strings and numbers read as they are written (no dates, no rounding); null when it is not an object
		private static JObject ProfileObject(string text)
		{
			using (JsonTextReader reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None, FloatParseHandling = FloatParseHandling.Decimal })
			{
				return JToken.ReadFrom(reader) as JObject;
			}
		}

		// The encoding a byte order mark names, and its length: UTF-8 without one
		private static Encoding EncodingOf(byte[] bytes, out int preamble)
		{
			if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
			{
				preamble = 3;
				return new UTF8Encoding(true);
			}

			if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
			{
				preamble = 2;
				return new UnicodeEncoding(false, true);
			}

			if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
			{
				preamble = 2;
				return new UnicodeEncoding(true, true);
			}

			preamble = 0;
			return new UTF8Encoding(false);
		}

		// The profile's text with its top-level IconName set: only the value's characters change when the file has one; a file without one gets
		// it added (the object written again, its values as they were read). Null when the text is not a JSON object
		internal static string WithIconName(string text, string iconName)
		{
			JObject root;
			try
			{
				root = ConfigurationStorage.ProfileObject(text);
			}
			// Not JSON: not a profile, nothing is written
			catch (JsonException)
			{
				return null;
			}

			if (root == null)
			{
				return null;
			}

			if (root.Property(ICON_NAME_KEY, StringComparison.Ordinal)?.Value is JValue value && value.Type == JTokenType.String
				&& ((IJsonLineInfo)value).HasLineInfo())
			{
				int end = ConfigurationStorage.OffsetOf(text, ((IJsonLineInfo)value).LineNumber, ((IJsonLineInfo)value).LinePosition);
				int start = ConfigurationStorage.OpeningQuote(text, end - 1);
				if (start >= 0 && string.Equals(JsonConvert.DeserializeObject<string>(text.Substring(start, end - start)), (string)value, StringComparison.Ordinal))
				{
					return text.Substring(0, start) + JsonConvert.ToString(iconName) + text.Substring(end);
				}
			}

			root[ICON_NAME_KEY] = iconName;
			return root.ToString(Formatting.Indented);
		}

		// The offset just past a token that ends at this 1-based line and position (Json.NET's line info: the characters read on that line)
		private static int OffsetOf(string text, int line, int position)
		{
			int offset = 0;
			for (int current = 1; current < line && offset < text.Length; offset++)
			{
				if (text[offset] == '\n' || (text[offset] == '\r' && (offset + 1 >= text.Length || text[offset + 1] != '\n')))
				{
					current++;
				}
			}

			return Math.Min(text.Length, offset + position);
		}

		// The opening quote of the JSON string whose closing quote is at index close; -1 when there is none
		private static int OpeningQuote(string text, int close)
		{
			if (close <= 0 || close >= text.Length || text[close] != '"')
			{
				return -1;
			}

			for (int i = close - 1; i >= 0; i--)
			{
				if (text[i] != '"')
				{
					continue;
				}

				int backslashes = 0;
				for (int j = i - 1; j >= 0 && text[j] == '\\'; j--)
				{
					backslashes++;
				}

				if (backslashes % 2 == 0)
				{
					return i;
				}
			}

			return -1;
		}
	}
}
