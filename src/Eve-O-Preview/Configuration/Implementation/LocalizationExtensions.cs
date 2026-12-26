using Newtonsoft.Json;
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Implementation
{
	public static class LocalizationExtensions
	{
		private static readonly object _syncLock = new object();
		private static FrozenDictionary<string, FrozenDictionary<string, string>> _localizations =
			FrozenDictionary<string, FrozenDictionary<string, string>>.Empty;
		private static List<string> _availableLanguages = new List<string>();
		private static string _currentLanguage = "en-US";
		private const string LOCALIZATION_FILENAME = "EVE-O-Preview.locale";
		// The locale's name in the assembly: Eve-O-Preview.csproj embeds EVE-O-Preview.locale under it
		private const string EMBEDDED_LOCALE_NAME = "EveOPreview.EVE-O-Preview.locale";
		private static string _localeFilePath = Path.Combine(AppContext.BaseDirectory, LOCALIZATION_FILENAME);
		// A path given to Reload is read as it is: the embedded texts never stand in for a file it doesn't find
		private static bool _localePathGiven;
		private static readonly HashSet<string> FormatErrorsLogged = new HashSet<string>();
		// A read of the locale file that another program holds for a moment (a scanner) is tried again
		private const int READ_RETRIES = 3;
		private const int READ_RETRY_MS = 50;

		static LocalizationExtensions()
		{
			Reload();
		}

		public static void Reload(string path = null)
		{
			lock (_syncLock)
			{
				if (!string.IsNullOrEmpty(path))
				{
					_localeFilePath = path;
					_localePathGiven = true;
				}

				_availableLanguages = LoadAvailableLanguages();
				var map = new Dictionary<string, FrozenDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

				var en = LoadSingleLanguage("en-US");
				if (en != null)
				{
					map["en-US"] = en.ToFrozenDictionary(StringComparer.Ordinal);
				}

				if (!string.Equals(_currentLanguage, "en-US", StringComparison.OrdinalIgnoreCase))
				{
					var curr = LoadSingleLanguage(_currentLanguage);
					if (curr != null)
					{
						map[_currentLanguage] = curr.ToFrozenDictionary(StringComparer.Ordinal);
					}
					else
					{
						_currentLanguage = "en-US";
					}
				}

				_localizations = map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
			}
		}

		// The texts are always the ones embedded in the program, unless a path was explicitly given to Reload (tests).
		// A loose EVE-O-Preview.locale beside the exe (for example left behind by an 8.x install) is ignored.
		private static bool ReadsEmbeddedLocale => !_localePathGiven;

		private static List<string> LoadAvailableLanguages()
		{
			if (!ReadsEmbeddedLocale)
			{
				return ReadAvailableLanguages(_localeFilePath);
			}

			using Stream stream = OpenEmbeddedLocale();
			return ReadAvailableLanguages(stream);
		}

		private static Dictionary<string, string> LoadSingleLanguage(string language)
		{
			if (!ReadsEmbeddedLocale)
			{
				return ReadSingleLanguage(_localeFilePath, language);
			}

			using Stream stream = OpenEmbeddedLocale();
			return ReadSingleLanguage(stream, language);
		}

		private static Stream OpenEmbeddedLocale()
		{
			return typeof(LocalizationExtensions).Assembly.GetManifestResourceStream(EMBEDDED_LOCALE_NAME)
				?? throw new InvalidOperationException(EMBEDDED_LOCALE_NAME + " is not embedded");
		}

		internal static Dictionary<string, Dictionary<string, string>> ReadLocalizations(string path)
		{
			Dictionary<string, Dictionary<string, string>> localizations = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
			try
			{
				if (!File.Exists(path))
				{
					return localizations;
				}

				string rawData = File.ReadAllText(path);
				JsonSerializerSettings jsonSerializerSettings = new JsonSerializerSettings()
				{
					ObjectCreationHandling = ObjectCreationHandling.Replace
				};

				JsonConvert.PopulateObject(rawData, localizations, jsonSerializerSettings);
			}
			// A locale file that is locked or malformed (edited by the user): English is used and the failure is logged
			catch (Exception ex)
			{
				localizations.Clear();
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"locale file not read, English is used: {ex.Message}"));
			}

			foreach (string language in localizations.Where(entry => entry.Value == null).Select(entry => entry.Key).ToList())
			{
				localizations.Remove(language);
			}

			return localizations;
		}

		internal static List<string> ReadAvailableLanguages(Stream stream)
		{
			List<string> languages = new List<string>();
			using var reader = new StreamReader(stream);
			ListLanguages(reader, languages);
			return languages;
		}

		internal static Dictionary<string, string> ReadSingleLanguage(Stream stream, string language)
		{
			using var reader = new StreamReader(stream);
			return FindLanguage(reader, language);
		}

		// Fills the caller's list, so the languages before a cut or a mistake in the text stay in it when the read throws
		private static void ListLanguages(TextReader reader, List<string> languages)
		{
			using var jsonReader = new JsonTextReader(reader);
			while (jsonReader.Read())
			{
				if (jsonReader.TokenType == JsonToken.PropertyName && jsonReader.Depth == 1)
				{
					languages.Add((string)jsonReader.Value);
				}
			}
		}

		private static Dictionary<string, string> FindLanguage(TextReader reader, string language)
		{
			using var jsonReader = new JsonTextReader(reader);
			var serializer = new JsonSerializer();
			while (jsonReader.Read())
			{
				if (jsonReader.TokenType == JsonToken.PropertyName && jsonReader.Depth == 1 &&
					string.Equals((string)jsonReader.Value, language, StringComparison.OrdinalIgnoreCase))
				{
					jsonReader.Read(); // move to StartObject
					return serializer.Deserialize<Dictionary<string, string>>(jsonReader);
				}
			}

			return null;
		}

		internal static List<string> ReadAvailableLanguages(string path)
		{
			List<string> languages = new List<string>();
			if (!File.Exists(path))
			{
				return languages;
			}

			for (int attempt = 0; ; attempt++)
			{
				try
				{
					languages.Clear();
					using var fileReader = File.OpenText(path);
					ListLanguages(fileReader, languages);
					return languages;
				}
				// Held by another program for a moment: read again after a short wait
				catch (IOException) when (attempt < READ_RETRIES)
				{
					Thread.Sleep(READ_RETRY_MS * (attempt + 1));
				}
				// A locale file that stays locked or is malformed: the language list is shorter and the failure is logged
				catch (Exception ex)
				{
					CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"locale file not read: {ex.Message}"));
					return languages;
				}
			}
		}

		internal static Dictionary<string, string> ReadSingleLanguage(string path, string language)
		{
			if (!File.Exists(path) || string.IsNullOrEmpty(language))
			{
				return null;
			}

			for (int attempt = 0; ; attempt++)
			{
				try
				{
					using var fileReader = File.OpenText(path);
					return FindLanguage(fileReader, language);
				}
				// Held by another program for a moment: read again after a short wait
				catch (IOException) when (attempt < READ_RETRIES)
				{
					Thread.Sleep(READ_RETRY_MS * (attempt + 1));
				}
				// A locale file that stays locked or is malformed: this language gives null and the failure is logged
				catch (Exception ex)
				{
					CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"locale language '{language}' not read: {ex.Message}"));
					return null;
				}
			}
		}

		public static void SetFormLocalization(this Form form)
		{
			form.Text = LocalizationExtensions.GetString($"{form.Name}", form.Text);
		}

		public static string CurrentLanguage => _currentLanguage;

		public static void SetLanguage(string languageCode)
		{
			lock (_syncLock)
			{
				if (string.IsNullOrEmpty(languageCode) || string.Equals(languageCode, "en-US", StringComparison.OrdinalIgnoreCase))
				{
					_currentLanguage = "en-US";
					var en = LoadSingleLanguage("en-US");
					var map = new Dictionary<string, FrozenDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
					if (en != null)
					{
						map["en-US"] = en.ToFrozenDictionary(StringComparer.Ordinal);
					}
					_localizations = map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
					return;
				}

				string matched = _availableLanguages.FirstOrDefault(l => string.Equals(l, languageCode, StringComparison.OrdinalIgnoreCase));
				if (matched == null)
				{
					_currentLanguage = "en-US";
					var en = LoadSingleLanguage("en-US");
					var map = new Dictionary<string, FrozenDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
					if (en != null)
					{
						map["en-US"] = en.ToFrozenDictionary(StringComparer.Ordinal);
					}
					_localizations = map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
					return;
				}

				_currentLanguage = matched;
				var enDict = LoadSingleLanguage("en-US");
				var activeDict = LoadSingleLanguage(matched);

				var newMap = new Dictionary<string, FrozenDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
				if (enDict != null)
				{
					newMap["en-US"] = enDict.ToFrozenDictionary(StringComparer.Ordinal);
				}
				if (activeDict != null)
				{
					newMap[matched] = activeDict.ToFrozenDictionary(StringComparer.Ordinal);
				}
				_localizations = newMap.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
			}
		}

		public static string GetString(string key, string current)
		{
			lock (_syncLock)
			{
				return Lookup(_localizations, _currentLanguage, key) ?? Lookup(_localizations, "en-US", key) ?? current;
			}
		}

		// The en-US text of a key whatever language the window shows: the settings search matches English labels too
		// (settings GUI plan 3.9). Falls back to `current` when the key has no English text.
		public static string GetEnglishString(string key, string current)
		{
			lock (_syncLock)
			{
				return Lookup(_localizations, "en-US", key) ?? current;
			}
		}

		internal static string Lookup<TDict>(IReadOnlyDictionary<string, TDict> localizations, string language, string key)
			where TDict : IReadOnlyDictionary<string, string>
		{
			return (localizations != null && localizations.TryGetValue(language, out TDict texts) && texts != null && texts.TryGetValue(key, out string text)) ? text : null;
		}

		public static string Format(string text, string english, params ReadOnlySpan<object> args)
		{
			try
			{
				return string.Format(text, args);
			}
			// A translation with a bad format string (a mistake in the text): English is used, logged once per text
			catch (FormatException ex)
			{
				bool first;
				lock (FormatErrorsLogged)
				{
					first = FormatErrorsLogged.Add(english);
				}

				if (first)
				{
					CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"translation of \"{english}\" can't be formatted, English is used: {ex.Message}"));
				}

				// The English text is the program's own and formats; this only keeps a mistake in it from ending a click handler
				try
				{
					return string.Format(english, args);
				}
				// The English text itself can't be formatted: show it unformatted rather than end the click handler
				catch (FormatException)
				{
					return english;
				}
			}
		}

		public static List<string> GetLanguages()
		{
			lock (_syncLock)
			{
				if (_availableLanguages.Count > 0)
				{
					return [.. _availableLanguages];
				}
				return ["en-US"];
			}
		}

		internal static int LoadedLanguageCount
		{
			get
			{
				lock (_syncLock)
				{
					return _localizations.Count;
				}
			}
		}
	}
}