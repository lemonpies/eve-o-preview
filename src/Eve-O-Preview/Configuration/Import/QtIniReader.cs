using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EveOPreview.Configuration.Import
{
	public class QtIniReader
	{
		private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);
		private static readonly Regex PointRegex = new Regex(@"^@Point\s*\(\s*(-?\d+)[,\s]+(-?\d+)\s*\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex SizeRegex = new Regex(@"^@Size\s*\(\s*(-?\d+)[,\s]+(-?\d+)\s*\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex RectRegex = new Regex(@"^@Rect\s*\(\s*(-?\d+)[,\s]+(-?\d+)[,\s]+(-?\d+)[,\s]+(-?\d+)\s*\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout);

		// Test seam: used by QtIniReaderTests to simulate RegexMatchTimeoutException
		internal static Action MatchSeam { get; set; }

		public const int MaxUnreadableLines = 100;

		// Section -> (Key -> Value)
		private readonly Dictionary<string, Dictionary<string, string>> _sections =
			new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

		private readonly List<string> _unreadableLines = new List<string>();
		private int _omittedUnreadableLinesCount;

		public IReadOnlyList<string> UnreadableLines => this._unreadableLines;
		public int OmittedUnreadableLinesCount => this._omittedUnreadableLinesCount;

		public static QtIniReader Parse(string content)
		{
			QtIniReader reader = new QtIniReader();
			reader.Load(content);
			return reader;
		}

		private void Load(string content)
		{
			if (string.IsNullOrWhiteSpace(content))
			{
				return;
			}

			// Strip UTF-8 BOM if present
			if (content.Length > 0 && content[0] == '\uFEFF')
			{
				content = content.Substring(1);
			}

			string currentSection = "";
			string[] lines = content.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

			for (int i = 0; i < lines.Length; i++)
			{
				string line = lines[i].Trim();
				if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#"))
				{
					continue;
				}

				if (line.StartsWith("[") && line.EndsWith("]"))
				{
					currentSection = line.Substring(1, line.Length - 2).Trim();
					if (!this._sections.ContainsKey(currentSection))
					{
						this._sections[currentSection] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
					}
					continue;
				}

				int eqIdx = line.IndexOf('=');
				if (eqIdx < 0)
				{
					// Tolerant: unreadable line recorded as dropped and skipped, capped to prevent UI freeze
					if (this._unreadableLines.Count < MaxUnreadableLines)
					{
						this._unreadableLines.Add(line);
					}
					else
					{
						this._omittedUnreadableLinesCount++;
					}
					continue;
				}

				string rawKey = line.Substring(0, eqIdx).Trim();
				string rawVal = line.Substring(eqIdx + 1).Trim();

				string section = currentSection;
				string key = rawKey;

				// If key itself contains a section path e.g. "config/version"
				int slashIdx = rawKey.IndexOf('/');
				if (slashIdx >= 0)
				{
					section = rawKey.Substring(0, slashIdx).Trim();
					key = rawKey.Substring(slashIdx + 1).Trim();
				}

				string unescapedKey = UnescapeQtKey(key);
				string unquotedVal = UnquoteValue(rawVal);

				if (!this._sections.TryGetValue(section, out Dictionary<string, string> dict))
				{
					dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
					this._sections[section] = dict;
				}

				dict[unescapedKey] = unquotedVal;
			}
		}

		public static string UnescapeQtKey(string key)
		{
			if (string.IsNullOrEmpty(key))
			{
				return key;
			}

			try
			{
				return Uri.UnescapeDataString(key);
			}
			catch (Exception) // Protects against UriFormatException if malformed % sequences exist in key
			{
				return key;
			}
		}

		public static string UnquoteValue(string val)
		{
			if (string.IsNullOrEmpty(val))
			{
				return val;
			}

			string trimmed = val.Trim();

			// Handle @String("...") or @ByteArray("...")
			if (trimmed.StartsWith("@String(", StringComparison.OrdinalIgnoreCase) && trimmed.EndsWith(")"))
			{
				trimmed = trimmed.Substring(8, trimmed.Length - 9).Trim();
			}
			else if (trimmed.StartsWith("@ByteArray(", StringComparison.OrdinalIgnoreCase) && trimmed.EndsWith(")"))
			{
				trimmed = trimmed.Substring(11, trimmed.Length - 12).Trim();
			}

			if (trimmed.Length >= 2 && trimmed.StartsWith("\"") && trimmed.EndsWith("\""))
			{
				trimmed = trimmed.Substring(1, trimmed.Length - 2)
					.Replace("\\\"", "\"")
					.Replace("\\\\", "\\")
					.Replace("\\n", "\n")
					.Replace("\\r", "\r")
					.Replace("\\t", "\t");
			}

			return trimmed;
		}

		public bool HasSection(string section)
		{
			return this._sections.ContainsKey(section);
		}

		public IReadOnlyDictionary<string, string> GetSection(string section)
		{
			return this._sections.TryGetValue(section, out Dictionary<string, string> dict)
				? dict
				: (IReadOnlyDictionary<string, string>)new Dictionary<string, string>();
		}

		public IEnumerable<string> GetSections()
		{
			return this._sections.Keys;
		}

		public bool TryGetString(string section, string key, out string val)
		{
			val = null;
			if (this._sections.TryGetValue(section, out Dictionary<string, string> dict) &&
				dict.TryGetValue(key, out string found))
			{
				val = found;
				return true;
			}

			// Fallback: check root section with compound key "section/key"
			if (this._sections.TryGetValue("", out Dictionary<string, string> rootDict) &&
				rootDict.TryGetValue($"{section}/{key}", out string rootFound))
			{
				val = rootFound;
				return true;
			}

			return false;
		}

		public string GetString(string section, string key, string defaultValue = "")
		{
			return this.TryGetString(section, key, out string val) ? val : defaultValue;
		}

		public bool TryGetBool(string section, string key, out bool val)
		{
			val = false;
			if (!this.TryGetString(section, key, out string str))
			{
				return false;
			}

			if (string.Equals(str, "true", StringComparison.OrdinalIgnoreCase) || str == "1" ||
				string.Equals(str, "yes", StringComparison.OrdinalIgnoreCase))
			{
				val = true;
				return true;
			}

			if (string.Equals(str, "false", StringComparison.OrdinalIgnoreCase) || str == "0" ||
				string.Equals(str, "no", StringComparison.OrdinalIgnoreCase))
			{
				val = false;
				return true;
			}

			return false;
		}

		public bool TryGetInt(string section, string key, out int val)
		{
			val = 0;
			return this.TryGetString(section, key, out string str) &&
				int.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out val);
		}

		public bool TryGetDouble(string section, string key, out double val)
		{
			val = 0;
			return this.TryGetString(section, key, out string str) &&
				double.TryParse(str, NumberStyles.Float, CultureInfo.InvariantCulture, out val);
		}

		public bool TryGetPoint(string section, string key, out Point point)
		{
			point = Point.Empty;
			if (!this.TryGetString(section, key, out string str))
			{
				return false;
			}

			return TryParsePoint(str, out point);
		}

		public static bool TryParsePoint(string str, out Point point)
		{
			point = Point.Empty;
			if (string.IsNullOrWhiteSpace(str))
			{
				return false;
			}

			try
			{
				MatchSeam?.Invoke();
				Match m = PointRegex.Match(str.Trim());
				if (m.Success &&
					int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) &&
					int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
				{
					point = new Point(x, y);
					return true;
				}
			}
			catch (RegexMatchTimeoutException) // Protects against regex backtracking timeout on crafted Point value
			{
				return false;
			}

			return false;
		}

		public bool TryGetSize(string section, string key, out Size size)
		{
			size = Size.Empty;
			if (!this.TryGetString(section, key, out string str))
			{
				return false;
			}

			return TryParseSize(str, out size);
		}

		public static bool TryParseSize(string str, out Size size)
		{
			size = Size.Empty;
			if (string.IsNullOrWhiteSpace(str))
			{
				return false;
			}

			try
			{
				MatchSeam?.Invoke();
				Match m = SizeRegex.Match(str.Trim());
				if (m.Success &&
					int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) &&
					int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int h))
				{
					size = new Size(w, h);
					return true;
				}
			}
			catch (RegexMatchTimeoutException) // Protects against regex backtracking timeout on crafted Size value
			{
				return false;
			}

			return false;
		}

		public bool TryGetRect(string section, string key, out Rectangle rect)
		{
			rect = Rectangle.Empty;
			if (!this.TryGetString(section, key, out string str))
			{
				return false;
			}

			return TryParseRect(str, out rect);
		}

		public static bool TryParseRect(string str, out Rectangle rect)
		{
			rect = Rectangle.Empty;
			if (string.IsNullOrWhiteSpace(str))
			{
				return false;
			}

			try
			{
				MatchSeam?.Invoke();
				Match m = RectRegex.Match(str.Trim());
				if (m.Success &&
					int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) &&
					int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int y) &&
					int.TryParse(m.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) &&
					int.TryParse(m.Groups[4].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int h))
				{
					rect = new Rectangle(x, y, w, h);
					return true;
				}
			}
			catch (RegexMatchTimeoutException) // Protects against regex backtracking timeout on crafted Rect value
			{
				return false;
			}

			return false;
		}

		public bool TryGetColor(string section, string key, out Color color)
		{
			color = Color.Empty;
			if (!this.TryGetString(section, key, out string str))
			{
				return false;
			}

			return TryParseColor(str, out color);
		}

		public static bool TryParseColor(string str, out Color color)
		{
			color = Color.Empty;
			if (string.IsNullOrWhiteSpace(str))
			{
				return false;
			}

			try
			{
				color = ColorTranslator.FromHtml(str.Trim());
				return true;
			}
			catch (Exception) // Protects against FormatException or ArgumentException on malformed color strings
			{
				color = Color.Empty;
				return false;
			}
		}
	}
}
