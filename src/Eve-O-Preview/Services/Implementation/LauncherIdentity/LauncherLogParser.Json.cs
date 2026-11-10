using System;
using System.Globalization;
using System.Text;

namespace EveOPreview.Services.Implementation
{
	public sealed partial class LauncherLogParser
	{
		// Scans for the "]" that closes the "[" at Open, looking only at the text added since the last check. Strings, in
		// any of the three quote styles, hide the brackets they hold.
		private sealed class ListEndScanner
		{
			public int Open { get; set; } = -1;
			public int ScanIndex { get; set; }
			public int Depth { get; set; }
			public bool InQuote { get; set; }
			public char QuoteChar { get; set; }
			public bool QuoteEscaped { get; set; }

			public void Reset()
			{
				this.Open = -1;
				this.ScanIndex = 0;
				this.Depth = 0;
				this.InQuote = false;
				this.QuoteChar = '\0';
				this.QuoteEscaped = false;
			}

			public int Scan(StringBuilder text)
			{
				if ((this.Open < 0) || (text == null) || (this.ScanIndex > text.Length))
				{
					return -1;
				}

				while (this.ScanIndex < text.Length)
				{
					char ch = text[this.ScanIndex];
					int currentIndex = this.ScanIndex;
					this.ScanIndex++;

					if (this.InQuote)
					{
						if (this.QuoteEscaped)
						{
							this.QuoteEscaped = false;
						}
						else if (ch == '\\')
						{
							this.QuoteEscaped = true;
						}
						else if (ch == this.QuoteChar)
						{
							this.InQuote = false;
						}

						continue;
					}

					if (LauncherLogParser.IsQuote(ch))
					{
						this.InQuote = true;
						this.QuoteChar = ch;
						this.QuoteEscaped = false;
					}
					else if ((ch == '[') || (ch == '{'))
					{
						this.Depth++;
					}
					else if ((ch == ']') || (ch == '}'))
					{
						this.Depth--;
						if (this.Depth == 0)
						{
							return currentIndex;
						}
					}
				}

				return -1;
			}
		}

		private static void ReadGoneList(string text, int open, int close, LauncherLogResult result)
		{
			int index = open + 1;
			while (true)
			{
				index = LauncherLogParser.SkipWhitespace(text, index, close);
				if (index >= close)
				{
					return;
				}

				if (text[index] == ',')
				{
					index++;
					continue;
				}

				int end = LauncherLogParser.FindValueEnd(text, index, close);
				if (end <= index)
				{
					result.Skip(LauncherLogSkip.GoneEntryUnreadable);
					return;
				}

				LauncherLogParser.ReadGoneEntry(text, index, end, result);
				index = end;
			}
		}

		// One entry, "{ characterId: 1, name: 'Test Pilot One', tenantOrBranchId: 'tranquility', ... }": its three fields, and no
		// other. The value of any other key is skipped without being read.
		private static void ReadGoneEntry(string text, int start, int end, LauncherLogResult result)
		{
			int closeBrace = end - 1;
			while ((closeBrace > start) && char.IsWhiteSpace(text[closeBrace]))
			{
				closeBrace--;
			}

			if ((text[start] != '{') || (text[closeBrace] != '}'))
			{
				result.Skip(LauncherLogSkip.GoneEntryUnreadable);
				return;
			}

			long characterId = 0;
			string name = null;
			string tenant = null;
			int index = start + 1;
			while (true)
			{
				index = LauncherLogParser.SkipWhitespace(text, index, closeBrace);
				if (index >= closeBrace)
				{
					break;
				}

				if (text[index] == ',')
				{
					index++;
					continue;
				}

				string key;
				if (LauncherLogParser.IsQuote(text[index]))
				{
					key = LauncherLogParser.ReadString(text, index, out index);
				}
				else
				{
					int keyStart = index;
					while ((index < closeBrace) && (char.IsLetterOrDigit(text[index]) || (text[index] == '_') || (text[index] == '$')))
					{
						index++;
					}

					key = text.Substring(keyStart, index - keyStart);
				}

				index = LauncherLogParser.SkipWhitespace(text, index, closeBrace);
				if (string.IsNullOrEmpty(key) || (index >= closeBrace) || (text[index] != ':'))
				{
					result.Skip(LauncherLogSkip.GoneEntryUnreadable);
					return;
				}

				index = LauncherLogParser.SkipWhitespace(text, index + 1, closeBrace);
				int valueEnd = LauncherLogParser.FindValueEnd(text, index, closeBrace);
				if (valueEnd < 0)
				{
					result.Skip(LauncherLogSkip.GoneEntryUnreadable);
					return;
				}

				bool read = true;
				if (key == "characterId")
				{
					read = LauncherLogParser.ReadIdValue(text, index, valueEnd, out characterId);
				}
				else if (key == "name")
				{
					read = LauncherLogParser.ReadStringValue(text, index, valueEnd, out name);
				}
				else if (key == "tenantOrBranchId")
				{
					read = LauncherLogParser.ReadStringValue(text, index, valueEnd, out tenant);
				}

				if (!read)
				{
					result.Skip(LauncherLogSkip.GoneEntryUnreadable);
					return;
				}

				index = valueEnd;
			}

			name = name?.Trim();
			if ((characterId <= 1) || string.IsNullOrEmpty(name))
			{
				result.Skip(LauncherLogSkip.GoneEntryNoCharacter);
			}
			else if (!LauncherLogParser.IsName(name))
			{
				result.Skip(LauncherLogSkip.GoneEntryUnreadable);
			}
			else if (string.IsNullOrWhiteSpace(tenant))
			{
				result.Skip(LauncherLogSkip.GoneEntryNoTenant);
			}
			else
			{
				result.Gone.Add(new LauncherGoneClient(characterId, name, tenant.Trim()));
			}
		}

		// The object of a queued client, "{ tenant: 'tranquility', characterId: 1, profile: 'Default', group: 'Mining' }": its group and
		// characterId, and no other field. The value of any other key is skipped without being read. A group that is missing, empty, null
		// or undefined is a launch outside a group: nothing is taken, and nothing is counted as skipped
		private static void ReadQueuedEntry(string text, int start, int end, DateTime time, LauncherLogResult result)
		{
			int closeBrace = end - 1;
			if ((text[start] != '{') || (text[closeBrace] != '}'))
			{
				result.Skip(LauncherLogSkip.QueuedUnreadable);
				return;
			}

			long characterId = 0;
			string group = null;
			int index = start + 1;
			while (true)
			{
				index = LauncherLogParser.SkipWhitespace(text, index, closeBrace);
				if (index >= closeBrace)
				{
					break;
				}

				if (text[index] == ',')
				{
					index++;
					continue;
				}

				string key;
				if (LauncherLogParser.IsQuote(text[index]))
				{
					key = LauncherLogParser.ReadString(text, index, out index);
				}
				else
				{
					int keyStart = index;
					while ((index < closeBrace) && (char.IsLetterOrDigit(text[index]) || (text[index] == '_') || (text[index] == '$')))
					{
						index++;
					}

					key = text.Substring(keyStart, index - keyStart);
				}

				index = LauncherLogParser.SkipWhitespace(text, index, closeBrace);
				if (string.IsNullOrEmpty(key) || (index >= closeBrace) || (text[index] != ':'))
				{
					result.Skip(LauncherLogSkip.QueuedUnreadable);
					return;
				}

				index = LauncherLogParser.SkipWhitespace(text, index + 1, closeBrace);
				int valueEnd = LauncherLogParser.FindValueEnd(text, index, closeBrace);
				if (valueEnd < 0)
				{
					result.Skip(LauncherLogSkip.QueuedUnreadable);
					return;
				}

				bool read = true;
				if (key == "characterId")
				{
					read = LauncherLogParser.ReadIdValue(text, index, valueEnd, out characterId);
				}
				else if (key == "group")
				{
					read = LauncherLogParser.ReadStringValue(text, index, valueEnd, out group);
				}

				if (!read)
				{
					result.Skip(LauncherLogSkip.QueuedUnreadable);
					return;
				}

				index = valueEnd;
			}

			group = group?.Trim();
			if (string.IsNullOrEmpty(group))
			{
				return;
			}

			if (!LauncherLogParser.IsName(group))
			{
				result.Skip(LauncherLogSkip.QueuedUnreadable);
				return;
			}

			// No character (a launch to the login screen) adds no one to the group
			if (characterId <= 1)
			{
				return;
			}

			result.Queued.Add(new LauncherQueuedClient(time, group, characterId));
		}

		// A name a character can have: one line, nothing but printable text
		private static bool IsName(string name)
		{
			if (name.Length > 100)
			{
				return false;
			}

			foreach (char character in name)
			{
				if (char.IsControl(character))
				{
					return false;
				}
			}

			return true;
		}

		// The value of characterId: digits, as a number or in quotes. null or undefined give 0 (no character)
		private static bool ReadIdValue(string text, int start, int end, out long id)
		{
			id = 0;
			string raw;
			if ((start < end) && LauncherLogParser.IsQuote(text[start]))
			{
				raw = LauncherLogParser.ReadString(text, start, out int next);
				if ((raw == null) || (next > end) || (text.Substring(next, end - next).Trim().Length > 0))
				{
					return false;
				}
			}
			else
			{
				raw = text.Substring(start, end - start).Trim();
				if ((raw == "null") || (raw == "undefined"))
				{
					return true;
				}
			}

			return LauncherLogParser.TryReadId(raw, out id);
		}

		// The value of name or tenantOrBranchId: a string in quotes. null, undefined or anything else that isn't a string gives
		// null (absent); a string that doesn't read is a failure
		private static bool ReadStringValue(string text, int start, int end, out string value)
		{
			value = null;
			if ((start >= end) || !LauncherLogParser.IsQuote(text[start]))
			{
				return true;
			}

			value = LauncherLogParser.ReadString(text, start, out int next);
			if (value == null)
			{
				return false;
			}

			// Only white space may follow the string inside its value (not "'a' + 'b'")
			return text.Substring(next, end - next).Trim().Length == 0;
		}

		// ---- JavaScript notation, as far as the list needs it ----

		private static bool IsQuote(char character)
		{
			return (character == '\'') || (character == '"') || (character == '`');
		}

		private static int SkipWhitespace(string text, int index, int limit)
		{
			while ((index < limit) && char.IsWhiteSpace(text[index]))
			{
				index++;
			}

			return index;
		}

		// The index of the quote that closes the string opened at start, or -1
		private static int FindStringEnd(string text, int start)
		{
			char quote = text[start];
			for (int index = start + 1; index < text.Length; index++)
			{
				if (text[index] == '\\')
				{
					index++;
				}
				else if (text[index] == quote)
				{
					return index;
				}
			}

			return -1;
		}

		// Where the value that begins at start ends (exclusive): at the first comma, or closing bracket of the enclosing
		// list or object, outside strings and brackets; or at limit. -1: a string that doesn't end.
		private static int FindValueEnd(string text, int start, int limit)
		{
			int depth = 0;
			for (int index = start; index < limit; index++)
			{
				char character = text[index];
				if (LauncherLogParser.IsQuote(character))
				{
					index = LauncherLogParser.FindStringEnd(text, index);
					if ((index < 0) || (index >= limit))
					{
						return -1;
					}
				}
				else if ((character == '[') || (character == '{'))
				{
					depth++;
				}
				else if ((character == ']') || (character == '}'))
				{
					if (depth == 0)
					{
						return index;
					}

					depth--;
				}
				else if ((character == ',') && (depth == 0))
				{
					return index;
				}
			}

			return limit;
		}

		// The string that begins at start (quote included), with its escapes resolved. next: the index after its closing quote.
		// null: it doesn't end, or has an escape that isn't one.
		private static string ReadString(string text, int start, out int next)
		{
			next = start;
			char quote = text[start];
			StringBuilder value = new StringBuilder();
			int index = start + 1;
			while (index < text.Length)
			{
				char character = text[index];
				if (character == quote)
				{
					next = index + 1;
					return value.ToString();
				}

				if (character != '\\')
				{
					value.Append(character);
					index++;
					continue;
				}

				if (index + 1 >= text.Length)
				{
					return null;
				}

				char escaped = text[index + 1];
				index += 2;
				switch (escaped)
				{
					case 'n': value.Append('\n'); break;
					case 'r': value.Append('\r'); break;
					case 't': value.Append('\t'); break;
					case 'b': value.Append('\b'); break;
					case 'f': value.Append('\f'); break;
					case 'v': value.Append('\v'); break;
					case '0': value.Append('\0'); break;
					case '\n': break;
					case 'x':
					case 'u':
						if (!LauncherLogParser.ReadHexEscape(text, ref index, escaped, value))
						{
							return null;
						}

						break;
					default: value.Append(escaped); break;
				}
			}

			return null;
		}

		// \xHH, \uHHHH and \u{H...} after the "\x" or "\u" (index is after them)
		private static bool ReadHexEscape(string text, ref int index, char kind, StringBuilder value)
		{
			int digits = kind == 'x' ? 2 : 4;
			int start = index;
			int length = digits;
			if ((kind == 'u') && (index < text.Length) && (text[index] == '{'))
			{
				int close = text.IndexOf('}', index);
				if (close < 0)
				{
					return false;
				}

				start = index + 1;
				length = close - start;
				index = close + 1;
			}
			else
			{
				index += digits;
			}

			if ((length < 1) || (length > 6) || (start + length > text.Length)
				|| !int.TryParse(text.AsSpan(start, length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code)
				|| (code > 0x10FFFF))
			{
				return false;
			}

			if (code >= 0x10000)
			{
				value.Append(char.ConvertFromUtf32(code));
			}
			else
			{
				value.Append((char)code);
			}

			return true;
		}
	}
}
