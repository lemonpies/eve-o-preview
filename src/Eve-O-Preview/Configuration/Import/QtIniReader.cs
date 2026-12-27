using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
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

		// "Section/Key" -> the value as the file has it, its quotes and escapes still in it: a list's items can only be told apart there
		private readonly Dictionary<string, string> _rawValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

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
				string line = WithoutComment(lines[i].Trim());
				if (line.Length == 0 || line.StartsWith("#"))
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

				if (unquotedVal == null)
				{
					// Qt's "no value": the key counts as not in the file
					dict.Remove(unescapedKey);
					this._rawValues.Remove(section + "/" + unescapedKey);
				}
				else
				{
					dict[unescapedKey] = unquotedVal;
					this._rawValues[section + "/" + unescapedKey] = rawVal;
				}
			}
		}

		// A line up to its comment, as QSettings reads it: a semicolon outside quotes starts one, also behind a value. QSettings quotes every
		// value it writes a semicolon in
		private static string WithoutComment(string line)
		{
			int end = IndexOutsideQuotes(line, ';', 0);
			return end < 0 ? line : line.Substring(0, end).TrimEnd();
		}

		// The first place of a character from start on that is in no quotes, or -1. A backslash takes the character after it along
		private static int IndexOutsideQuotes(string text, char wanted, int start)
		{
			bool isQuoted = false;
			for (int i = start; i < text.Length; i++)
			{
				if (text[i] == '\\')
				{
					i++;
				}
				else if (text[i] == '"')
				{
					isQuoted = !isQuoted;
				}
				else if (text[i] == wanted && !isQuoted)
				{
					return i;
				}
			}

			return -1;
		}

		// A key as QSettings writes it: a letter up to U+00FF outside A-Z, a-z, 0-9, "_", "-" and "." is %XX (its code, not UTF-8), a later one
		// %UXXXX (a UTF-16 unit), and a "/" is a backslash. A % that starts neither stays as it is
		public static string UnescapeQtKey(string key)
		{
			if (string.IsNullOrEmpty(key))
			{
				return key;
			}

			StringBuilder text = new StringBuilder(key.Length);
			int i = 0;
			while (i < key.Length)
			{
				char c = key[i];
				if (c == '%')
				{
					bool isWide = (i + 1 < key.Length) && (key[i + 1] == 'U');
					int start = i + (isWide ? 2 : 1);
					int digits = isWide ? 4 : 2;
					if ((start + digits <= key.Length) &&
						ushort.TryParse(key.AsSpan(start, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort code))
					{
						text.Append((char)code);
						i = start + digits;
						continue;
					}
				}

				text.Append((c == '\\') ? '/' : c);
				i++;
			}

			return text.ToString();
		}

		// A value as QSettings reads it, or null for its "no value" (@Invalid(), which it also writes for an empty list). The items of a list
		// come as one text with their commas, each item's own quotes taken off
		public static string UnquoteValue(string val)
		{
			if (string.IsNullOrEmpty(val))
			{
				return val;
			}

			string text = UnescapeQtValue(val.Trim());
			if (text == "@Invalid()")
			{
				return null;
			}

			// A text that starts with "@" is written with a second one before it
			if (text.StartsWith("@@", StringComparison.Ordinal))
			{
				return text.Substring(1);
			}

			foreach (string type in new[] { "@String(", "@ByteArray(" })
			{
				if (text.StartsWith(type, StringComparison.OrdinalIgnoreCase) && text.EndsWith(')'))
				{
					return text.Substring(type.Length, text.Length - type.Length - 1);
				}
			}

			return text;
		}

		// The escapes of one character, and what each stands for at the same place
		private const string EscapeLetters = "abfnrtv\"?'\\";
		private const string EscapedCharacters = "\a\b\f\n\r\t\v\"?'\\";

		// The quotes taken off and the backslash escapes read, inside quotes and outside them: QSettings quotes a value only when it holds a
		// comma, a semicolon, an equals sign or a blank at its ends, and escapes in both. An escape it doesn't know gives nothing
		private static string UnescapeQtValue(string raw)
		{
			StringBuilder text = new StringBuilder(raw.Length);
			int i = 0;
			while (i < raw.Length)
			{
				char c = raw[i++];
				if (c == '"')
				{
					continue;
				}

				if (c != '\\')
				{
					text.Append(c);
					continue;
				}

				if (i >= raw.Length)
				{
					break;
				}

				char escape = raw[i];
				int known = EscapeLetters.IndexOf(escape);
				if (known >= 0)
				{
					text.Append(EscapedCharacters[known]);
					i++;
				}
				else if (escape == 'x')
				{
					i++;
					AppendCode(text, raw, ref i, 16);
				}
				else if (char.IsBetween(escape, '0', '7'))
				{
					AppendCode(text, raw, ref i, 8);
				}
				else
				{
					i++;
				}
			}

			return text.ToString();
		}

		// The character whose code the digits at i give (\x416, \0), i moved past them; nothing when there is no digit
		private static void AppendCode(StringBuilder text, string raw, ref int i, int numberBase)
		{
			int start = i;
			int code = 0;
			while ((i < raw.Length) && char.IsAsciiHexDigit(raw[i]) && (Convert.ToInt32(raw[i].ToString(), 16) < numberBase))
			{
				code = unchecked((code * numberBase) + Convert.ToInt32(raw[i].ToString(), 16)) & 0xFFFF;
				i++;
			}

			if (i > start)
			{
				text.Append((char)code);
			}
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

		// The items of a list. A comma inside an item's quotes belongs to the item: "Smith, John", Rhea Falk is two names
		public bool TryGetList(string section, string key, out IReadOnlyList<string> items)
		{
			items = null;
			if (!this._rawValues.TryGetValue(section + "/" + key, out string raw))
			{
				return false;
			}

			List<string> read = new List<string>();
			int start = 0;
			while (start <= raw.Length)
			{
				int comma = IndexOutsideQuotes(raw, ',', start);
				int end = comma < 0 ? raw.Length : comma;
				string item = UnquoteValue(raw.Substring(start, end - start));
				if (!string.IsNullOrWhiteSpace(item))
				{
					read.Add(item);
				}

				start = end + 1;
			}

			items = read;
			return true;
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

			return ProfileImportHelpers.TryParseColor(str, out color);
		}
	}
}
