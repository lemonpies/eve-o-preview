using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Implementation
{
	public static class LocalizationExtensions
	{
		private static readonly object _syncLock = new object();
		private static Dictionary<string, Dictionary<string, string>> _localizations = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
		private static List<string> _availableLanguages = new List<string>();
		private static string _currentLanguage = "en-US";
		private const string LOCALIZATION_FILENAME = "EVE-O-Preview.locale";
		private static string _localeFilePath = Path.Combine(AppContext.BaseDirectory, LOCALIZATION_FILENAME);
		private static readonly HashSet<string> FormatErrorsLogged = new HashSet<string>();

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
				}

				_availableLanguages = ReadAvailableLanguages(_localeFilePath);
				_localizations.Clear();

				var en = ReadSingleLanguage(_localeFilePath, "en-US");
				if (en != null)
				{
					_localizations["en-US"] = en;
				}

				if (!string.Equals(_currentLanguage, "en-US", StringComparison.OrdinalIgnoreCase))
				{
					var curr = ReadSingleLanguage(_localeFilePath, _currentLanguage);
					if (curr != null)
					{
						_localizations[_currentLanguage] = curr;
					}
					else
					{
						_currentLanguage = "en-US";
					}
				}
			}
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

		internal static List<string> ReadAvailableLanguages(string path)
		{
			List<string> languages = new List<string>();
			if (!File.Exists(path))
			{
				return languages;
			}

			try
			{
				using var fileReader = File.OpenText(path);
				using var jsonReader = new JsonTextReader(fileReader);
				while (jsonReader.Read())
				{
					if (jsonReader.TokenType == JsonToken.PropertyName && jsonReader.Depth == 1)
					{
						languages.Add((string)jsonReader.Value);
					}
				}
			}
			catch (Exception ex)
			{
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"locale file not read: {ex.Message}"));
			}

			return languages;
		}

		internal static Dictionary<string, string> ReadSingleLanguage(string path, string language)
		{
			if (!File.Exists(path) || string.IsNullOrEmpty(language))
			{
				return null;
			}

			try
			{
				using var fileReader = File.OpenText(path);
				using var jsonReader = new JsonTextReader(fileReader);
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
			}
			catch (Exception ex)
			{
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"locale language '{language}' not read: {ex.Message}"));
			}

			return null;
		}

		public static void ApplyLocalization(this Form form)
		{
			SetFormLocalization(form);
			foreach (Control v in form.Controls)
			{
				ApplyLocalization(v, $"{form.Name}");
			}
		}

		public static void ApplyLocalization(this Control control, string path)
		{
			if (control is TabControl tabControl)
			{
				foreach (TabPage tabPage in tabControl.TabPages)
				{
					tabPage.Text = GetString($"{path}.{tabControl.Name}.{tabPage.Name}", tabPage.Text);
					foreach (Control child in tabPage.Controls)
					{
						ApplyLocalization(child, $"{path}.{tabControl.Name}.{tabPage.Name}");
					}
				}
				return;
			}

			if (control is Panel panel)
			{
				foreach (Control child in panel.Controls)
				{
					ApplyLocalization(child, path);
				}
				return;
			}

			if (control is GroupBox groupBox)
			{
				if (!string.IsNullOrEmpty(groupBox.Name))
				{
					groupBox.Text = GetString($"{path}.{groupBox.Name}", groupBox.Text);
				}
				foreach (Control child in groupBox.Controls)
				{
					ApplyLocalization(child, path);
				}
				return;
			}

			if (control is UserControl userControl)
			{
				foreach (Control child in userControl.Controls)
				{
					ApplyLocalization(child, path);
				}
				return;
			}

			if (control is SplitContainer splitContainer)
			{
				foreach (Control child in splitContainer.Panel1.Controls)
				{
					ApplyLocalization(child, path);
				}
				foreach (Control child in splitContainer.Panel2.Controls)
				{
					ApplyLocalization(child, path);
				}
				return;
			}

			if (string.IsNullOrEmpty(control.Name))
			{
				return;
			}

			if (control is CheckBox checkBox)
			{
				checkBox.Text = GetString($"{path}.{checkBox.Name}", checkBox.Text);
			}
			else if (control is Label label)
			{
				label.Text = GetString($"{path}.{label.Name}", label.Text);
			}
			else if (control is Button button)
			{
				button.Text = GetString($"{path}.{button.Name}", button.Text);
			}
		}

		public static void SetFormLocalization(this Form form)
		{
			form.Text = LocalizationExtensions.GetString($"{form.Name}", form.Text);
		}

		public static void ApplyLocalization(this ToolStripItem item, string path)
		{
			if (item is ToolStripMenuItem)
			{
				item.Text = GetString($"{path}.{item.Name}", item.Text);
			}
		}

		public static string CurrentLanguage => _currentLanguage;

		public static void SetLanguage(string languageCode)
		{
			lock (_syncLock)
			{
				if (string.IsNullOrEmpty(languageCode) || string.Equals(languageCode, "en-US", StringComparison.OrdinalIgnoreCase))
				{
					_currentLanguage = "en-US";
					var en = ReadSingleLanguage(_localeFilePath, "en-US");
					_localizations.Clear();
					if (en != null)
					{
						_localizations["en-US"] = en;
					}
					return;
				}

				string matched = _availableLanguages.FirstOrDefault(l => string.Equals(l, languageCode, StringComparison.OrdinalIgnoreCase));
				if (matched == null)
				{
					_currentLanguage = "en-US";
					var en = ReadSingleLanguage(_localeFilePath, "en-US");
					_localizations.Clear();
					if (en != null)
					{
						_localizations["en-US"] = en;
					}
					return;
				}

				_currentLanguage = matched;
				var enDict = ReadSingleLanguage(_localeFilePath, "en-US");
				var activeDict = ReadSingleLanguage(_localeFilePath, matched);

				_localizations.Clear();
				if (enDict != null)
				{
					_localizations["en-US"] = enDict;
				}
				if (activeDict != null)
				{
					_localizations[matched] = activeDict;
				}
			}
		}

		public static string GetString(string key, string current)
		{
			lock (_syncLock)
			{
				return Lookup(_localizations, _currentLanguage, key) ?? Lookup(_localizations, "en-US", key) ?? current;
			}
		}

		internal static string Lookup(Dictionary<string, Dictionary<string, string>> localizations, string language, string key)
		{
			return (localizations.TryGetValue(language, out Dictionary<string, string> texts) && texts != null && texts.TryGetValue(key, out string text)) ? text : null;
		}

		public static string Format(string text, string english, params object[] args)
		{
			try
			{
				return string.Format(text, args);
			}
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

				return string.Format(english, args);
			}
		}

		public static List<string> GetLanguages()
		{
			lock (_syncLock)
			{
				if (_availableLanguages.Count > 0)
				{
					return new List<string>(_availableLanguages);
				}
				return new List<string> { "en-US" };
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