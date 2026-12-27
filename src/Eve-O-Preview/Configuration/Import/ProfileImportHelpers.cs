using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using EveOPreview.Configuration.Implementation;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using HotkeyText = EveOPreview.UI.Hotkeys.HotkeyText;
using Keys = System.Windows.Forms.Keys;

namespace EveOPreview.Configuration.Import
{
	internal static class ProfileImportHelpers
	{
		internal static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
		{
			ObjectCreationHandling = ObjectCreationHandling.Replace
		};

		// A file of the player's pick (or beside it), read whole as File.ReadAllText reads it: UTF-8, or the encoding its byte order
		// mark names. The pick may lie in another program's folder, EVE's included, so the file is opened read only and shared for
		// writing and deleting: the program that owns it is never kept from writing, renaming or deleting it while it is read.
		// IO errors throw as File.ReadAllText's do
		internal static string ReadSharedText(string path)
		{
			using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
			using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
			{
				return reader.ReadToEnd();
			}
		}

		public static bool TryParseColor(string str, out Color color)
		{
			color = Color.Empty;
			if (string.IsNullOrWhiteSpace(str))
			{
				return false;
			}

			str = str.Trim();

			// #RGB, #RRGGBB or #AARRGGBB. FromHtml would read any other number of digits too, with no opacity at all: an invisible colour
			if (str.StartsWith("#"))
			{
				if (str.Length != 4 && str.Length != 7 && str.Length != 9)
				{
					return false;
				}

				try
				{
					color = ColorTranslator.FromHtml(str);
					return true;
				}
				catch (Exception) // Protects against FormatException / ArgumentException on invalid hex
				{
					return false;
				}
			}

			// Named color (e.g. Red, Green, Blue)
			Color named = Color.FromName(str);
			if (named.IsKnownColor)
			{
				color = named;
				return true;
			}

			// RGB decimal: r, g, b
			string[] parts = str.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length >= 3 &&
				byte.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte r) &&
				byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte g) &&
				byte.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte b))
			{
				color = Color.FromArgb(r, g, b);
				return true;
			}

			return false;
		}

		public static bool IsEveLoginScreenTitle(string title)
		{
			if (string.IsNullOrWhiteSpace(title))
			{
				return true;
			}

			string trimmed = title.Trim();
			return string.Equals(trimmed, "EVE", StringComparison.OrdinalIgnoreCase) ||
				string.Equals(trimmed, "EVE - EVE", StringComparison.OrdinalIgnoreCase);
		}

		public static string NormalizeClientTitle(string rawName)
		{
			if (rawName == null)
			{
				return null;
			}

			string trimmed = rawName.Trim();
			if (trimmed.StartsWith("EVE - ", StringComparison.OrdinalIgnoreCase))
			{
				return trimmed;
			}

			return "EVE - " + trimmed;
		}

		// Clamps each per-client size to the fixed preview size limits (ThumbnailLimits), in place
		public static void ClampPerClientSizes(
			Dictionary<string, Size> perClientSizes,
			List<ProfileImportEntry> kept,
			List<ProfileImportEntry> changed)
		{
			if (perClientSizes == null) return;

			Size minSize = ThumbnailLimits.ThumbnailMinimumSizeDefault;
			Size maxSize = ThumbnailLimits.ThumbnailMaximumSizeDefault;
			var keys = perClientSizes.Keys.ToList();
			foreach (string client in keys)
			{
				Size current = perClientSizes[client];
				int w = Math.Clamp(current.Width, minSize.Width, maxSize.Width);
				int h = Math.Clamp(current.Height, minSize.Height, maxSize.Height);
				Size clamped = new Size(w, h);
				perClientSizes[client] = clamped;

				if (clamped != current)
				{
					changed?.Add(new ProfileImportEntry(
						ProfileImportSection.PerClient,
						$"PerClientThumbnailSize[{client}]",
						ImportEntryKind.Changed,
						$"{current.Width}, {current.Height}",
						$"{clamped.Width}, {clamped.Height}",
						"clamped",
						$"clamped from {current.Width}x{current.Height} to {clamped.Width}x{clamped.Height}"));
				}
				else if (kept != null)
				{
					kept.Add(new ProfileImportEntry(
						ProfileImportSection.PerClient,
						$"PerClientThumbnailSize[{client}]",
						ImportEntryKind.Kept,
						null,
						$"{current.Width}, {current.Height}",
						null,
						null));
				}
			}
		}

		// The sizes an imported label font may have; nothing else in EVE-O limits it, so this is for the importer only
		internal const float MinImportedFontSize = 6f;
		internal const float MaxImportedFontSize = 72f;

		// An imported hotkey from its modifiers and its key's name (Ctrl, Alt, Shift in that order, then the key), as TryHotkeyOf reads it
		internal static bool TryBuildHotkey(bool ctrl, bool alt, bool shift, string keyName, Func<string, string> unparseable,
			out Keys keys, out string formatted, out string refusal)
		{
			List<string> tokens = new List<string>(4);
			if (ctrl) tokens.Add("Ctrl");
			if (alt) tokens.Add("Alt");
			if (shift) tokens.Add("Shift");
			tokens.Add(keyName);
			return ProfileImportHelpers.TryHotkeyOf(string.Join("+", tokens), unparseable, out keys, out formatted, out refusal);
		}

		// Whether a text can name a hotkey. KeysConverter also reads a number as the key of that code ("12" is Clear) and joins a comma list
		// into one key ("F1,F2" is F2). A digit alone is its key, and no key's name starts with a digit
		private static bool NamesKeysOnly(string candidate)
		{
			return candidate != null && !candidate.Contains(',')
				&& candidate.Split('+').Select(token => token.Trim()).All(token => token.Length < 2 || !(char.IsAsciiDigit(token[0]) || token[0] == '-'));
		}

		// Whether a hotkey has a key of its own: not a modifier or the Windows key alone, nor one of them held with a modifier
		private static bool HasKeyOfItsOwn(Keys hotkey)
		{
			Keys keyCode = hotkey & Keys.KeyCode;
			bool isModifier = (keyCode >= Keys.ShiftKey && keyCode <= Keys.Menu) || (keyCode >= Keys.LShiftKey && keyCode <= Keys.RMenu);
			return keyCode != Keys.None && !isModifier && keyCode != Keys.LWin && keyCode != Keys.RWin;
		}

		// An imported hotkey's text read as every importer reads it: parsed (HotkeyText.Parse), refused where EVE-O can't hold the key
		// (HotkeyText.RefusalReason, keys then None), and written in its stored form (HotkeyText.Format). A text that is no hotkey takes the
		// importer's own words for it (unparseable, given the text; null gives no refusal, so the caller can tell "no hotkey" from "refused")
		internal static bool TryHotkeyOf(string candidate, Func<string, string> unparseable, out Keys keys, out string formatted, out string refusal)
		{
			formatted = null;
			refusal = null;
			keys = ProfileImportHelpers.NamesKeysOnly(candidate) ? HotkeyText.Parse(candidate) : Keys.None;
			if (!ProfileImportHelpers.HasKeyOfItsOwn(keys))
			{
				keys = Keys.None;
				refusal = unparseable?.Invoke(candidate);
				return false;
			}

			string reason = HotkeyText.RefusalReason(keys);
			if (reason != null)
			{
				keys = Keys.None;
				refusal = reason;
				return false;
			}

			formatted = HotkeyText.Format(keys);
			return true;
		}

		// An EVE-APM flag written as "1" or "true" (in any case); anything else is off
		internal static bool IsTrue(string flag)
		{
			return (flag == "1") || string.Equals(flag, "true", StringComparison.OrdinalIgnoreCase);
		}

		// The size of an imported label font that gives none the importer can use (every shape's default)
		internal const float DefaultImportedFontSize = 12f;

		// A font size read as a number: false for one that is infinite, NaN or not above 0; else clamped to the importer's limits, so no
		// Font is built with a size GDI+ refuses
		internal static bool TryImportedFontSize(double number, out float size)
		{
			size = 0f;
			if (!double.IsFinite(number) || number <= 0)
			{
				return false;
			}

			size = (float)Math.Clamp(number, MinImportedFontSize, MaxImportedFontSize);
			return true;
		}

		// An imported label font: its family, or the default one where the file names none or one this PC can't make (GDI+ refuses it)
		internal static Font ImportedFont(string family, float size, FontStyle style)
		{
			if (string.IsNullOrWhiteSpace(family))
			{
				return new Font(ThumbnailLimits.DefaultFontFamily, size, style);
			}

			try
			{
				return new Font(family, size, style);
			}
			catch (Exception) // Protects against GDI+ ArgumentException when the font family is unknown or invalid on this system
			{
				return new Font(ThumbnailLimits.DefaultFontFamily, size, style);
			}
		}

		// A font size written as text in a file (invariant form, "9.5"): read the same on every PC, whatever its culture. false for
		// text that is no finite number above 0; the size is clamped (TryImportedFontSize)
		internal static bool TryParseFontSize(string text, out float size)
		{
			size = 0f;
			return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && TryImportedFontSize(parsed, out size);
		}

		// A font size in a JSON file that is in pixels (96 to the inch), as the points (72 to the inch) that are drawn as large, within the
		// importer's limits (TryImportedFontSize). A number token is read as a number (its text form depends on the culture), a string token
		// as invariant text. Arrays, objects and null give no size
		internal static bool TryReadPixelFontSize(JToken token, out float points)
		{
			points = 0f;
			double pixels;
			if (token?.Type == JTokenType.Float || token?.Type == JTokenType.Integer)
			{
				pixels = ((JValue)token).Value is IConvertible value ? value.ToDouble(CultureInfo.InvariantCulture) : double.NaN;
			}
			else if (token?.Type != JTokenType.String || !double.TryParse(token.Value<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out pixels))
			{
				return false;
			}

			return TryImportedFontSize(pixels * 72.0 / 96.0, out points);
		}

		public static Func<ISet<ProfileImportSection>, ThumbnailConfiguration> CreateFilteredConfigFactory(JObject root)
		{
			return enabledSections =>
			{
				ThumbnailConfiguration config = new ThumbnailConfiguration();
				JObject filtered = new JObject();
				foreach (JProperty prop in root.Properties())
				{
					ProfileImportSection sec = ProfileImportSection.Behaviour;
					if (ProfileImportSections.TryGetSection(prop.Name, out ProfileImportSection s))
					{
						sec = s;
					}
					if (enabledSections == null || enabledSections.Contains(sec))
					{
						filtered.Add(prop.Name, prop.Value.DeepClone());
					}
				}

				JsonConvert.PopulateObject(filtered.ToString(Formatting.None), config, SerializerSettings);
				// A source with no Language (EVE-X, EVE-APM) takes the window's, not the constructor's en-US, so activating the
				// imported profile does not turn the window English
				if (filtered.Property("Language") == null)
				{
					config.Language = LocalizationExtensions.CurrentLanguage;
				}

				config.ApplyRestrictions();

				if (config.CycleGroups != null && config.CycleGroups.Any(g => g.ClientsOrder != null && g.ClientsOrder.Count > 0))
				{
					config.CycleGroupSetupOffered = true;
				}

				if (enabledSections == null || enabledSections.Contains(ProfileImportSection.PerClient))
				{
					ClampPerClientSizes(config.PerClientThumbnailSize, null, null);
				}

				return config;
			};
		}
	}
}
