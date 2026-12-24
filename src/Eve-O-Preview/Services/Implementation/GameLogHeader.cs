using System;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// The header of a log file (game-log design 1.3): the rule lines of dashes around "Listener:" and "Session Started:". A pure function
	// of the file's first text, like the parser. The header ends at its second rule line or at the first timed line, so nothing behind it
	// is looked at. The shapes are in GameLogLayout. A Gamelog has the two labels in its client's language and so tells it; a Local file
	// has them in English whatever the client's.
	public readonly struct GameLogHeader
	{
		private GameLogHeader(bool complete, string listener, DateTime? sessionStarted, GameLogLanguage language)
		{
			this.Complete = complete;
			this.Listener = listener;
			this.SessionStarted = sessionStarted;
			this.Language = language;
		}

		// False: the end of the header has not arrived yet, and the file is looked at again when it grew
		public bool Complete { get; }

		// Trimmed; empty when the header has none
		public string Listener { get; }

		public DateTime? SessionStarted { get; }

		// Unknown when the header has neither label in a language EVE has
		public GameLogLanguage Language { get; }

		// A file is bound only by both. Without a Session Started the newest file of a client can't be told, and a guess could put
		// a marker on the wrong character, so such a file counts as one with no Listener.
		public bool CanBind => this.Complete && !string.IsNullOrEmpty(this.Listener) && this.SessionStarted.HasValue;

		// text: the start of the file without its BOM. reachedCap: the text is as long as the reader looks, so a header that has
		// not ended by now is none.
		public static GameLogHeader Parse(string text, bool reachedCap)
		{
			string listener = string.Empty;
			DateTime? sessionStarted = null;
			GameLogLanguage language = GameLogLanguage.Unknown;
			int rules = 0;
			string[] lines = text.Split('\n');
			try
			{
				// The last piece has no line break yet: a line counts only when it is whole
				for (int i = 0; i < lines.Length - 1; i++)
				{
					string line = lines[i].TrimEnd('\r');
					if (line.StartsWith("[ ", StringComparison.Ordinal))
					{
						return Finish(true, i);
					}

					if (GameLogLayout.HeaderRule.IsMatch(line))
					{
						rules++;
						if (rules == 2)
						{
							return Finish(true, i);
						}

						continue;
					}

					Match name = GameLogLayout.HeaderListener.Match(line);
					if (name.Success)
					{
						listener = name.Groups["name"].Value.Trim();
						language = GameLogLanguage.English;
						continue;
					}

					Match session = GameLogLayout.HeaderSession.Match(line);
					if (session.Success && GameLogParser.TryParseTime(session.Groups["time"].Value, out DateTime time))
					{
						sessionStarted = time;
						language = GameLogLanguage.English;
					}
				}
			}
			catch (RegexMatchTimeoutException)
			{
				// A text that makes a pattern run past its timeout is no header: the file stays unbound, like one with no Listener
				return new GameLogHeader(true, string.Empty, null, GameLogLanguage.Unknown);
			}

			return Finish(reachedCap, lines.Length - 1);

			// end: the line the header ends at. Only a header with no English label is asked for another language's
			GameLogHeader Finish(bool complete, int end)
			{
				if (language == GameLogLanguage.Unknown)
				{
					GameLogHeader.ReadLocalized(lines.AsSpan(0, end), ref listener, ref sessionStarted, ref language);
				}

				return new GameLogHeader(complete, listener, sessionStarted, language);
			}
		}

		// The labels in another language, from the header's own lines. The colon may be a wide one or have a space in front
		private static void ReadLocalized(ReadOnlySpan<string> lines, ref string listener, ref DateTime? sessionStarted, ref GameLogLanguage language)
		{
			foreach (string whole in lines)
			{
				ReadOnlySpan<char> line = whole;
				int colon = line.IndexOfAny(':', '\uFF1A');
				if (colon < 0)
				{
					continue;
				}

				ReadOnlySpan<char> label = line.Slice(0, colon).Trim();
				string value = line.Slice(colon + 1).Trim().ToString();
				foreach (GameLogPhrases phrases in GameLogLayout.PhrasesOf(language))
				{
					if (label.SequenceEqual(phrases.Listener) && (value.Length <= GameLogLayout.MaxListenerLength))
					{
						listener = value;
						language = phrases.Language;
					}
					else if (label.SequenceEqual(phrases.SessionStarted) && GameLogParser.TryParseTime(value, out DateTime time))
					{
						sessionStarted = time;
						language = phrases.Language;
					}
				}
			}
		}
	}
}
