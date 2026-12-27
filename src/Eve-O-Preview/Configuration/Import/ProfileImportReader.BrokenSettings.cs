using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration.Import
{
	// A broken setting is named and skipped: a JSON syntax error inside one top-level property of an EVE-O file no longer refuses the whole
	// file. That property is cut out (its text is blanked, so every line and column of the rest stays where the file has it), the rest is
	// read again, and the cut property is a Dropped row with the reason "broken" and the line of the error. A syntax error that lies in no
	// top-level property (the outer braces, a truncated file, a file that is not JSON) still refuses the file, with its line and column
	public static partial class ProfileImportReader
	{
		// The reason code of a cut property's Dropped row (ProfilesImportPreviewRows.Reason gives its text)
		internal const string BrokenReason = "broken";

		// The most properties cut out of one file; the next syntax error refuses the file
		internal const int MaxBrokenSettings = 10;

		// The longest text of a cut property shown in its row, the cut mark included
		internal const int BrokenTextMaxLength = 60;

		private const string BrokenDetailPrefix = "line ";

		// A setting's name with its colon, as every setting of a profile starts. A licence key's text never does: it holds a | or stands alone
		private static readonly Regex SettingStart = new Regex(@"\G[""']?[A-Za-z_]\w*[""']?\s*:", RegexOptions.CultureInvariant);

		// A top-level property of the file's root object as the text has it: where it starts, where it ends (just after its last character,
		// comments and spaces not counted), the comma that follows it (-1 for none) and its name as written
		private sealed class TopLevelProperty
		{
			public int Start;
			public int End;
			public int Comma = -1;
			public string Name = "";
		}

		// The root object as the player's file has it, with every property that holds a syntax error left out (at most MaxBrokenSettings of
		// them, each in broken; firstError is the first of those errors, null for none). A syntax error that no property holds is thrown as it is,
		// for ReadJson to refuse the file with
		private static JObject LoadRootSkippingBrokenSettings(string json, out List<ProfileImportEntry> broken, out JsonReaderException firstError)
		{
			broken = new List<ProfileImportEntry>();
			firstError = null;
			List<TopLevelProperty> properties = null;
			HashSet<int> cut = new HashSet<int>();
			string text = json;
			while (true)
			{
				try
				{
					return ParseRoot(text);
				}
				// A syntax error of the file: the top-level property that holds it is cut out and the rest read again; one that no property
				// holds (or the eleventh) is thrown on, and the file is refused. Other failures are not caught here
				catch (JsonReaderException ex) when (cut.Count < MaxBrokenSettings)
				{
					properties ??= WithTheLicenceKeyWhole(json, ScanTopLevelProperties(json));
					int index = PropertyHolding(json, properties, cut, ex.LineNumber, ex.LinePosition);
					if (index < 0)
					{
						throw;
					}

					firstError ??= ex;
					cut.Add(index);
					broken.Add(BrokenEntry(json, properties[index], ex.LineNumber));
					text = TextWithout(json, properties, cut);
				}
			}
		}

		private static JObject ParseRoot(string text)
		{
			using (StringReader sr = new StringReader(text))
			using (JsonTextReader reader = new JsonTextReader(sr))
			{
				return JObject.Load(reader, new JsonLoadSettings
				{
					CommentHandling = CommentHandling.Ignore,
					DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Replace
				});
			}
		}

		// The refusal of a file whose JSON can't be read: the reader's message for the log, and the line and column of the error, when it
		// has them, for the message the player sees
		private static ProfileImportReport RefusedJson(string sourcePath, Exception ex)
		{
			ProfileImportReport report = new ProfileImportReport(sourcePath, false, "Not a valid JSON file: " + ex.Message, null, null, null, null);
			if (ex is JsonReaderException readerException && readerException.LineNumber > 0)
			{
				report.RefusalLine = readerException.LineNumber;
				report.RefusalColumn = readerException.LinePosition;
			}

			return report;
		}

		// A comma typed for the licence key's colon, or one inside its value, makes the rest of the key look like properties of their own, and
		// the key's text like a setting's name. So what follows the licence key belongs to it, up to the next text that starts as a setting does
		private static List<TopLevelProperty> WithTheLicenceKeyWhole(string json, List<TopLevelProperty> properties)
		{
			List<TopLevelProperty> whole = new List<TopLevelProperty>();
			bool afterLicenceKey = false;
			foreach (TopLevelProperty property in properties)
			{
				if (afterLicenceKey && !SettingStart.IsMatch(json, property.Start))
				{
					whole[^1].End = property.End;
					whole[^1].Comma = property.Comma;
					continue;
				}

				whole.Add(property);
				afterLicenceKey = NamesLicenceKey(json.Substring(property.Start, property.End - property.Start));
			}

			return whole;
		}

		private static ProfileImportEntry BrokenEntry(string json, TopLevelProperty property, int line)
		{
			string source = json.Substring(property.Start, property.End - property.Start);
			// A licence key is never listed: not as the broken setting, and not where a missing quote or comma made it part of another's text
			if (NamesLicenceKey(source))
			{
				string otherName = SettingStart.IsMatch(json, property.Start) ? property.Name : "?";
				string shownName = NamesLicenceKey(property.Name) ? LicenceKeyName : otherName;
				return new ProfileImportEntry(ProfileImportSection.Behaviour, shownName, ImportEntryKind.Dropped, null, null, "broken", BrokenDetailPrefix + line);
			}

			string key = string.IsNullOrEmpty(property.Name) ? "?" : property.Name;
			ProfileImportSection section = ProfileImportSections.TryGetSection(key, out ProfileImportSection known) ? known : ProfileImportSection.Behaviour;
			string text = Regex.Replace(source, @"\s+", " ");
			if (text.Length > BrokenTextMaxLength)
			{
				text = text.Substring(0, BrokenTextMaxLength - 1) + "…";
			}

			return new ProfileImportEntry(section, key, ImportEntryKind.Dropped, null, null, "broken", BrokenDetailPrefix + line + ": " + text);
		}

		// The line of a "broken" row's error, read from its detail; 0 for a row that has none
		internal static int BrokenLineOf(ProfileImportEntry entry)
		{
			string detail = entry.Detail ?? "";
			if (!detail.StartsWith(BrokenDetailPrefix, StringComparison.Ordinal))
			{
				return 0;
			}

			int end = BrokenDetailPrefix.Length;
			while (end < detail.Length && detail[end] >= '0' && detail[end] <= '9')
			{
				end++;
			}

			return int.TryParse(detail.Substring(BrokenDetailPrefix.Length, end - BrokenDetailPrefix.Length), out int line) ? line : 0;
		}

		// The text of the file with the cut properties blanked out and the commas that separated them gone, so the others and their line
		// breaks stay where they were. The comma after a property stays only when that property stays and another one follows it
		private static string TextWithout(string json, List<TopLevelProperty> properties, HashSet<int> cut)
		{
			char[] text = json.ToCharArray();
			foreach (int index in cut)
			{
				Blank(text, properties[index].Start, properties[index].End);
			}

			for (int i = 0; i < properties.Count; i++)
			{
				if (properties[i].Comma < 0)
				{
					continue;
				}

				bool stays = !cut.Contains(i);
				bool staysAfter = Enumerable.Range(i + 1, properties.Count - i - 1).Any(j => !cut.Contains(j));
				if (!(stays && staysAfter))
				{
					text[properties[i].Comma] = ' ';
				}
			}

			return new string(text);
		}

		private static void Blank(char[] text, int start, int end)
		{
			for (int i = start; i < end; i++)
			{
				if (text[i] != '\r' && text[i] != '\n')
				{
					text[i] = ' ';
				}
			}
		}

		// The index of the property (not yet cut) whose text holds the error at that line and position, or -1. The position is the reader's
		// own: the index in the line of the character it stopped at, or of the one it had just read (1-based), so both places are tried
		private static int PropertyHolding(string json, List<TopLevelProperty> properties, HashSet<int> cut, int line, int position)
		{
			int offset = OffsetOf(json, line, position);
			if (offset < 0)
			{
				return -1;
			}

			foreach (int at in new[] { offset, offset - 1 })
			{
				for (int i = 0; i < properties.Count; i++)
				{
					if (!cut.Contains(i) && at >= properties[i].Start && at < properties[i].End)
					{
						return i;
					}
				}
			}

			return -1;
		}

		// The index in the text of the character at a position of a 1-based line (counted from 0 in the line), with a line break being \r, \n
		// or \r\n as the reader counts them; -1 for a line the text does not have
		private static int OffsetOf(string text, int line, int position)
		{
			if (line < 1)
			{
				return -1;
			}

			int current = 1;
			int i = 0;
			while (current < line && i < text.Length)
			{
				if (text[i] == '\r')
				{
					if (i + 1 < text.Length && text[i + 1] == '\n')
					{
						i++;
					}

					current++;
				}
				else if (text[i] == '\n')
				{
					current++;
				}

				i++;
			}

			return current == line ? i + Math.Max(position, 0) : -1;
		}

		// The top-level properties of the root object of a text, found as a reader finds them: strings (with their escapes), // and /* */
		// comments, and nesting of braces and brackets are known, so a } or a // inside a string or a comment is no structure. An empty list for a
		// text that does not open with an object. A text that is broken in its structure gives the properties as far as they can be told
		private static List<TopLevelProperty> ScanTopLevelProperties(string text)
		{
			List<TopLevelProperty> properties = new List<TopLevelProperty>();
			int i = SkipSpacesAndComments(text, 0);
			if (i >= text.Length || text[i] != '{')
			{
				return properties;
			}

			i++;
			int depth = 1;
			TopLevelProperty current = null;
			while (i < text.Length)
			{
				i = SkipSpacesAndComments(text, i);
				if (i >= text.Length)
				{
					break;
				}

				char c = text[i];
				if (depth == 1 && c == ',')
				{
					if (current != null)
					{
						current.Comma = i;
						properties.Add(current);
						current = null;
					}

					i++;
					continue;
				}

				if (depth == 1 && c == '}')
				{
					break;
				}

				if (depth == 1 && current == null)
				{
					current = new TopLevelProperty { Start = i };
					current.Name = NameAt(text, i);
				}

				if (c == '"')
				{
					i = SkipString(text, i);
					current.End = i;
					continue;
				}

				if (c == '{' || c == '[')
				{
					depth++;
				}
				else if (c == '}' || c == ']')
				{
					depth--;
				}

				i++;
				current.End = i;
			}

			if (current != null)
			{
				properties.Add(current);
			}

			return properties;
		}

		// The name of the property that starts at a position: the text of a quoted name as written, or what an unquoted name holds up to its colon
		private static string NameAt(string text, int start)
		{
			if (text[start] == '"')
			{
				int end = SkipString(text, start);
				int closing = (end > start + 1 && text[end - 1] == '"') ? end - 1 : end;
				return text.Substring(start + 1, Math.Max(closing - start - 1, 0));
			}

			int colon = text.IndexOf(':', start);
			int stop = colon < 0 ? Math.Min(text.Length, start + BrokenTextMaxLength) : colon;
			return text.Substring(start, stop - start).Trim();
		}

		// The position after the string that starts at a quote; the end of the text for a string that is never closed
		private static int SkipString(string text, int quote)
		{
			int i = quote + 1;
			while (i < text.Length)
			{
				if (text[i] == '\\')
				{
					i += 2;
				}
				else if (text[i] == '"')
				{
					return i + 1;
				}
				else
				{
					i++;
				}
			}

			return text.Length;
		}

		private static int SkipSpacesAndComments(string text, int start)
		{
			int i = start;
			while (i < text.Length)
			{
				if (char.IsWhiteSpace(text[i]))
				{
					i++;
				}
				else if (text[i] == '/' && i + 1 < text.Length && text[i + 1] == '/')
				{
					while (i < text.Length && text[i] != '\n' && text[i] != '\r')
					{
						i++;
					}
				}
				else if (text[i] == '/' && i + 1 < text.Length && text[i + 1] == '*')
				{
					int close = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
					i = close < 0 ? text.Length : close + 2;
				}
				else
				{
					break;
				}
			}

			return i;
		}
	}
}
