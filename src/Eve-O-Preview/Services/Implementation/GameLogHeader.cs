using System;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// The header of a log file (game-log design 1.3): the rule lines of dashes around "Listener:" and "Session Started:". A pure
	// function of the file's first text, like the parser. The header ends at its second rule line or at the first timed line, so
	// nothing behind it is looked at. The shapes are in GameLogLayout.
	public readonly struct GameLogHeader
	{
		private GameLogHeader(bool complete, string listener, DateTime? sessionStarted)
		{
			this.Complete = complete;
			this.Listener = listener;
			this.SessionStarted = sessionStarted;
		}

		// False: the end of the header has not arrived yet, and the file is looked at again when it grew
		public bool Complete { get; }

		// Trimmed; empty when the header has none
		public string Listener { get; }

		public DateTime? SessionStarted { get; }

		// A file is bound only by both. Without a Session Started the newest file of a client can't be told, and a guess could put
		// a marker on the wrong character, so such a file counts as one with no Listener.
		public bool CanBind => this.Complete && !string.IsNullOrEmpty(this.Listener) && this.SessionStarted.HasValue;

		// text: the start of the file without its BOM. reachedCap: the text is as long as the reader looks, so a header that has
		// not ended by now is none.
		public static GameLogHeader Parse(string text, bool reachedCap)
		{
			string listener = string.Empty;
			DateTime? sessionStarted = null;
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
						return new GameLogHeader(true, listener, sessionStarted);
					}

					if (GameLogLayout.HeaderRule.IsMatch(line))
					{
						rules++;
						if (rules == 2)
						{
							return new GameLogHeader(true, listener, sessionStarted);
						}

						continue;
					}

					Match name = GameLogLayout.HeaderListener.Match(line);
					if (name.Success)
					{
						listener = name.Groups["name"].Value.Trim();
						continue;
					}

					Match session = GameLogLayout.HeaderSession.Match(line);
					if (session.Success && GameLogParser.TryParseTime(session.Groups["time"].Value, out DateTime time))
					{
						sessionStarted = time;
					}
				}
			}
			catch (RegexMatchTimeoutException)
			{
				// A text that makes a pattern run past its timeout is no header: the file stays unbound, like one with no Listener
				return new GameLogHeader(true, string.Empty, null);
			}

			return new GameLogHeader(reachedCap, listener, sessionStarted);
		}
	}
}
