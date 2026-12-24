using System.Globalization;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation.Intel
{
	// Where a paste goes
	public enum IntelRoute
	{
		None,
		// One line, such as the name of a character, corporation, alliance, system or ship: zkillboard's search page for it
		Zkill,
		// A local chat member list: localthreat.xyz
		LocalThreat,
		// A d-scan: dscan.info
		Dscan
	}

	// Why a paste goes nowhere
	public enum IntelRefusal
	{
		None,
		// No text, or only white space
		Empty,
		// The clipboard holds something other than text (a picture, files), or could not be read
		NotText,
		// Longer than IntelPaste.MaxLength
		TooLong,
		// One line that is no name of anything in EVE (IntelPaste.IsSearchable): too long, an address, or characters no name has
		NotAName,
		// Tabs not in a d-scan's columns, or several lines that are not all names
		NotRecognised
	}

	public sealed class IntelRouting
	{
		public IntelRouting(IntelRoute route, IntelRefusal refusal, int lines, string text)
		{
			this.Route = route;
			this.Refusal = refusal;
			this.Lines = lines;
			this.Text = text;
		}

		public IntelRoute Route { get; }
		public IntelRefusal Refusal { get; }

		// The non-empty lines of the paste: what a log line may say about it
		public int Lines { get; }

		// What is looked up: the line, trimmed, for Zkill; the paste as it was copied for the others; null when it goes nowhere
		public string Text { get; }
	}

	// The routing table of the intel button: one pass over the clipboard text, no network, and nothing of EVE's formats beyond the
	// shape. Not a safety filter: a password on one line looks like a name, and the player decides what they copy
	public static class IntelPaste
	{
		// A big local (a few thousand names) or a d-scan of a busy grid fits well inside; past it the paste is no intel
		public const int MaxLength = 128 * 1024;

		// EVE's character names: 3 to 37 characters, letters, digits, spaces, '-' and '\''
		public const int NameMinLength = 3;
		public const int NameMaxLength = 37;
		private const int NameMaxSpaces = 2;

		// The longest single line searched for: room for every name (a corporation's, a ship's), not for a paragraph
		public const int SearchMaxLength = 100;

		// The characters that mean something in an address or in a page's markup: a line with one (a link, an e-mail address, a path) is
		// searched for nowhere
		private const string AddressCharacters = "/\\?#%:@<>\"";

		// A d-scan row has three columns (name, type, distance) or four (the client of today puts the type id first)
		private const int DscanMinColumns = 3;
		private const int DscanMaxColumns = 4;

		// A type id: digits only
		private static readonly Regex TypeId = new Regex(@"^[0-9]{1,10}$", RegexOptions.CultureInvariant);

		// A distance as the overview writes it: "-" off grid, or a number with its separators and a short unit in any client language
		// ("1,234 km", "12.4 AU", "1 234 m", "12,4 AE", or a unit in another alphabet)
		private static readonly Regex Distance = new Regex(@"^(-|[0-9][0-9.,' \u00A0\u202F]*\p{L}[\p{L}.]{0,4})$", RegexOptions.CultureInvariant);

		// text: the clipboard's text, or null when it holds none
		public static IntelRouting Classify(string text)
		{
			if (text == null)
			{
				return IntelPaste.Refuse(IntelRefusal.NotText, 0);
			}

			if (text.Length > IntelPaste.MaxLength)
			{
				return IntelPaste.Refuse(IntelRefusal.TooLong, 0);
			}

			int lines = 0;
			int tabLines = 0;
			bool allDscanRows = true;
			bool allNames = true;
			string first = null;
			int start = 0;
			while (start <= text.Length)
			{
				int end = text.IndexOfAny(IntelPaste.LineBreaks, start);
				if (end < 0)
				{
					end = text.Length;
				}

				// The tabs are counted on the line as copied: a d-scan row may end in an empty column
				string raw = text.Substring(start, end - start);
				string line = raw.Trim();
				if (line.Length > 0)
				{
					lines++;
					int tabs = IntelPaste.Count(raw, '\t');
					if (tabs > 0)
					{
						tabLines++;
					}

					allDscanRows = allDscanRows && IntelPaste.IsDscanRow(raw);
					first = first ?? line;
					allNames = allNames && IntelPaste.IsPlausibleName(line);
				}

				start = end + 1;
			}

			if (lines == 0)
			{
				return IntelPaste.Refuse(IntelRefusal.Empty, 0);
			}

			// The tabs first, before the line count: a d-scan is many lines too, and one of a single row is one line. Every row in a
			// d-scan's columns makes it one (IsDscanRow); tabs in any other shape (a spreadsheet's rows, say) are nothing this button
			// knows, and are never posted
			if (tabLines > 0)
			{
				return ((tabLines == lines) && allDscanRows)
					? new IntelRouting(IntelRoute.Dscan, IntelRefusal.None, lines, text)
					: IntelPaste.Refuse(IntelRefusal.NotRecognised, lines);
			}

			if (lines == 1)
			{
				return IntelPaste.IsSearchable(first)
					? new IntelRouting(IntelRoute.Zkill, IntelRefusal.None, 1, first)
					: IntelPaste.Refuse(IntelRefusal.NotAName, 1);
			}

			// Local's member list, copied, is one name per line; lines that are not all names are not one
			return allNames
				? new IntelRouting(IntelRoute.LocalThreat, IntelRefusal.None, lines, text)
				: IntelPaste.Refuse(IntelRefusal.NotRecognised, lines);
		}

		// Is this line (as copied, tabs and all) in a d-scan's columns? Three or four columns; with four, the first is a type id; the name
		// and the type are not empty; the last is empty or a distance. A shape check only, as for the names: nothing of EVE's data
		public static bool IsDscanRow(string row)
		{
			if (row == null)
			{
				return false;
			}

			string[] columns = row.Split('\t');
			if ((columns.Length < IntelPaste.DscanMinColumns) || (columns.Length > IntelPaste.DscanMaxColumns))
			{
				return false;
			}

			int name = columns.Length - IntelPaste.DscanMinColumns;
			if ((name == 1) && !IntelPaste.TypeId.IsMatch(columns[0].Trim()))
			{
				return false;
			}

			// A row may end in an empty column: the distance is then left out
			string distance = columns[name + 2].Trim();
			return (columns[name].Trim().Length > 0) && (columns[name + 1].Trim().Length > 0)
				&& ((distance.Length == 0) || IntelPaste.Distance.IsMatch(distance));
		}

		// Could zkillboard's search find something for this line (trimmed)? Wider than a character's name: a corporation or an alliance may
		// have a point in it and more words and letters, and a client in another language names systems and ships in its own alphabet. Only
		// what is no name of anything goes: too long, no letter or digit in it (so never "." or "..", which would change the address's
		// path), a control or invisible character, or a character of an address (AddressCharacters)
		public static bool IsSearchable(string line)
		{
			if (string.IsNullOrEmpty(line) || (line.Length > IntelPaste.SearchMaxLength))
			{
				return false;
			}

			bool named = false;
			foreach (char c in line)
			{
				switch (char.GetUnicodeCategory(c))
				{
					case UnicodeCategory.Control:
					case UnicodeCategory.Format:
					case UnicodeCategory.LineSeparator:
					case UnicodeCategory.ParagraphSeparator:
					case UnicodeCategory.Surrogate:
					case UnicodeCategory.PrivateUse:
					case UnicodeCategory.OtherNotAssigned:
						return false;
				}

				if (IntelPaste.AddressCharacters.IndexOf(c) >= 0)
				{
					return false;
				}

				named = named || char.IsLetterOrDigit(c);
			}

			return named;
		}

		// Could this be an EVE character's name? Every line of a local list is one
		public static bool IsPlausibleName(string name)
		{
			if ((name == null) || (name.Length < IntelPaste.NameMinLength) || (name.Length > IntelPaste.NameMaxLength))
			{
				return false;
			}

			if (!IntelPaste.IsLetterOrDigit(name[0]) || !IntelPaste.IsLetterOrDigit(name[name.Length - 1]))
			{
				return false;
			}

			int spaces = 0;
			for (int i = 0; i < name.Length; i++)
			{
				char c = name[i];
				if (c == ' ')
				{
					spaces++;
					if ((spaces > IntelPaste.NameMaxSpaces) || (name[i - 1] == ' '))
					{
						return false;
					}
				}
				else if (!IntelPaste.IsLetterOrDigit(c) && (c != '-') && (c != '\''))
				{
					return false;
				}
			}

			return true;
		}

		private static readonly char[] LineBreaks = { '\r', '\n' };

		private static IntelRouting Refuse(IntelRefusal refusal, int lines)
		{
			return new IntelRouting(IntelRoute.None, refusal, lines, null);
		}

		// ASCII only: EVE's names have no other letters
		private static bool IsLetterOrDigit(char c)
		{
			return ((c >= 'a') && (c <= 'z')) || ((c >= 'A') && (c <= 'Z')) || ((c >= '0') && (c <= '9'));
		}

		private static int Count(string line, char c)
		{
			int count = 0;
			foreach (char x in line)
			{
				if (x == c)
				{
					count++;
				}
			}

			return count;
		}
	}
}
