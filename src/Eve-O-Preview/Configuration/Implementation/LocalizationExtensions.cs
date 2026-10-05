using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Forms;
using System.Windows.Shapes;
using EveOPreview.UI.Hotkeys;


namespace EveOPreview.Configuration.Implementation
{
	public static class LocalizationExtensions
	{

		private static Dictionary<string, Dictionary<string, string>> _localizations;
		private static string _currentLanguage;
		private const string LOCALIZATION_FILENAME = "EVE-O-Preview.locale";
		private static readonly HashSet<string> FormatErrorsLogged = new HashSet<string>();

		static LocalizationExtensions()
		{
			// Initialize localizations first

			// Next to the exe, not in the current directory: a shortcut's "Start in" folder can be anywhere
			_localizations = ReadLocalizations(System.IO.Path.Combine(AppContext.BaseDirectory, LOCALIZATION_FILENAME));
			_currentLanguage = "en-US";
		}

		// The translations file's languages. A file that is missing, or can't be read (a JSON error), gives none, and a
		// language the file holds as null is left out: the window then shows the English of the code, instead of EVE-O
		// failing to start (this runs in the static constructor)
		internal static Dictionary<string, Dictionary<string, string>> ReadLocalizations(string path)
		{
			Dictionary<string, Dictionary<string, string>> localizations = new Dictionary<string, Dictionary<string, string>>();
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

		public static void ApplyLocalization(this Form form)
		{
			// Reset NotifyIcon text as ApplyLocalization does not handle it
			//this.NotifyIcon.Text = LocalizationManager.GetString("ApplicationTitleText");

			// Apply localization to the main form itself
			SetFormLocalization(form);
			foreach(Control v in form.Controls)
			{
				ApplyLocalization(v, $"{form.Name}");
			}
		}

		public static void ApplyLocalization(this Control control, string path)
		{
			// Handle TabControl (and TabPage) separately to avoid type checking conflicts
			if (control is TabControl tabControl)
			{
				// Set text for TabPage controls
				foreach (TabPage tabPage in tabControl.TabPages)
				{
					tabPage.Text = GetString($"{path}.{tabControl.Name}.{tabPage.Name}", tabPage.Text);

					// Recursively apply localization to TabPage child controls
					foreach (Control child in tabPage.Controls)
					{
						ApplyLocalization(child, $"{path}.{tabControl.Name}.{tabPage.Name}");
					}
				}
				return;
			}

			// Handle container controls
			if (control is Panel panel)
			{
				// This will catch Panel, FlowLayoutPanel, TableLayoutPanel and other Panel-derived controls
				// Recursively apply localization to child controls for container controls
				foreach (Control child in panel.Controls)
				{
					ApplyLocalization(child, path);
				}
				return;
			}

			if (control is GroupBox groupBox)
			{
				// Recursively apply localization to child controls for GroupBox
				foreach (Control child in groupBox.Controls)
				{
					ApplyLocalization(child, path);
				}
				return;
			}

			if (control is UserControl userControl)
			{
				// Recursively apply localization to child controls for UserControl
				foreach (Control child in userControl.Controls)
				{
					ApplyLocalization(child, path);
				}
				return;
			}

			if (control is SplitContainer splitContainer)
			{
				// Recursively apply localization to child controls for SplitContainer
				// Handle both panels of the SplitContainer
				// Panel1 and Panel2 are never null, they are automatically created with the SplitContainer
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

			// Handle specific control types that are not in containers
			if (control is CheckBox checkBox)
			{
				checkBox.Text = GetString($"{path}.{checkBox.Name}", checkBox.Text);
			}
			else if (control is Label label)
			{
				label.Text = GetString($"{path}.{label.Name}", label.Text);
			}
			else if (control is ComboBox comboBox)
			{
				/*

				// Special handling for language combo box
				if (comboBox.Name == "LanguageCombo")
				{
					int selectedIndex = comboBox.SelectedIndex;
					comboBox.Items.Clear();
					//comboBox.Items.Add(LocalizationManager.GetString("English (en-US)"));
					//comboBox.Items.Add(LocalizationManager.GetString("中文 (zh-CN)"));
					if (selectedIndex >= 0 && selectedIndex < comboBox.Items.Count)
					{
						comboBox.SelectedIndex = selectedIndex;
					}
				}
				else
				{
					// Handle other combo boxes if needed
					switch (comboBox.Name)
					{
						case "AnimationStyleCombo":
							// For combo boxes with DataSource, we need to handle localization differently
							// The items are bound to an enum, so we don't need to modify the items directly
							// The text will be displayed using the enum's ToString() method
							// We can customize the display text by handling the Format event if needed
							break;
					}
				}
			    */
			}
			else if (control is Button button)
			{
				button.Text = GetString($"{path}.{button.Name}", button.Text);
			}
			else if (control is NumericUpDown numericUpDown)
			{
				// No specific localization needed for NumericUpDown controls
			}
			else if (control is TrackBar trackBar)
			{
				// No specific localization needed for TrackBar controls
			}
			else if (control is RadioButton radioButton)
			{
				// No specific localization needed for RadioButton controls in this application
			}
			else if (control is ListBox listBox)
			{
				// Special handling for thumbnails list
				if (listBox.Name == "ThumbnailsList")
				{
					// The list items are IThumbnailDescription objects, their text will be updated when the objects are refreshed
				}
			}
			else if (control is LinkLabel linkLabel)
			{
				switch (linkLabel.Name)
				{
					case "DocumentationLink":
						// The text is set from configuration, not localization
						break;
				}
			}
		}

		public static void SetFormLocalization(this Form form)
		{
			form.Text = LocalizationExtensions.GetString($"{form.Name}", form.Text);
		}

		// Separate method to handle ToolStripMenuItems
		public static void ApplyLocalization(this ToolStripItem item, string path)
		{
			if (item is ToolStripMenuItem menuItem)
			{
				item.Text = GetString($"{path}.{item.Name}", item.Text);
			}
		}

		public static string CurrentLanguage => _currentLanguage;

		public static void SetLanguage(string languageCode)
		{
			if (string.IsNullOrEmpty(languageCode) || languageCode == "en-US")
			{
				_currentLanguage = "en-US";
				return;
			}

			// A code the file has no language for is English, not the language that was set before
			_currentLanguage = (_localizations != null && _localizations.ContainsKey(languageCode)) ? languageCode : "en-US";
			//Thread.CurrentThread.CurrentUICulture = new CultureInfo(languageCode);
		}

		public static string GetString(string key, string current)
		{

			System.Diagnostics.Debug.WriteLine($"\"{key}\": \"{current}\"");

			// The current language, then English, then the text the code has
			return Lookup(_localizations, _currentLanguage, key) ?? Lookup(_localizations, "en-US", key) ?? current;
		}

		// A language's text, or null when the language or the text is missing (or null in the file)
		internal static string Lookup(Dictionary<string, Dictionary<string, string>> localizations, string language, string key)
		{
			return (localizations.TryGetValue(language, out Dictionary<string, string> texts) && texts != null && texts.TryGetValue(key, out string text)) ? text : null;
		}

		// string.Format on a text of the translations file. A stray "{" or a placeholder without an argument in a
		// translation throws a FormatException: the English of the code is formatted instead
		public static string Format(string text, string english, params object[] args)
		{
			try
			{
				return string.Format(text, args);
			}
			catch (FormatException ex)
			{
				// Once for each text: it is called at every refresh of a message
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
			 List<string> configuredLanguages = new List<string>();
			foreach(var l in _localizations )
			{
				configuredLanguages.Add(l.Key);
			}
			return configuredLanguages;
		}
	}
}