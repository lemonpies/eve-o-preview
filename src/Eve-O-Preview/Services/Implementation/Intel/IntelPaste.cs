namespace EveOPreview.Services.Implementation.Intel
{
	// Where a paste goes
	public enum IntelRoute
	{
		None,
		// One character's name: its zkillboard page, through the id public ESI gives for it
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
		// One line that is not a plausible EVE character name: zkillboard has nothing to show for it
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

		// What is sent: the name, trimmed, for Zkill; the paste as it was copied for the others; null when it goes nowhere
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

		// A d-scan row has at least three columns (name, type, distance; the client of today puts the type id first)
		private const int DscanMinTabs = 2;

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
			int fewestTabs = int.MaxValue;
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

					fewestTabs = (tabs < fewestTabs) ? tabs : fewestTabs;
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
			// d-scan's columns makes it one; tabs in any other shape are nothing this button knows
			if (tabLines > 0)
			{
				return ((tabLines == lines) && (fewestTabs >= IntelPaste.DscanMinTabs))
					? new IntelRouting(IntelRoute.Dscan, IntelRefusal.None, lines, text)
					: IntelPaste.Refuse(IntelRefusal.NotRecognised, lines);
			}

			if (lines == 1)
			{
				return allNames
					? new IntelRouting(IntelRoute.Zkill, IntelRefusal.None, 1, first)
					: IntelPaste.Refuse(IntelRefusal.NotAName, 1);
			}

			// Local's member list, copied, is one name per line; lines that are not all names are not one
			return allNames
				? new IntelRouting(IntelRoute.LocalThreat, IntelRefusal.None, lines, text)
				: IntelPaste.Refuse(IntelRefusal.NotRecognised, lines);
		}

		// Could this be an EVE character's name? Only the cheap "that is not a name, so zkillboard has nothing to show"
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
