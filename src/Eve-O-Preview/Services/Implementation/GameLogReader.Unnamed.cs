using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	// The Gamelogs with no character. A client that loses its connection has no character any more, so EVE writes the disconnect lines
	// not to <date>_<time>_<character id>.txt but to <date>_<time>.txt, a file with no Listener that it makes at that moment, with the
	// date and time of the character's own log. Clients that logged in within the same second write to the same file.
	//
	// So a lost connection in such a file goes to every open client whose bound Gamelog has that second in its name, or whose process
	// started in it. Which of them wrote the line can't be told: one that is still connected ends its marker with its next line, or by
	// being looked at. Nothing else of the file is used, and a client with no name yet has no marker to show.
	public sealed partial class GameLogReader
	{
		// After the binding: the files with no Listener that a client shares now
		private void ShareUnnamed(IReadOnlyCollection<GameLogClient> clients, IEnumerable<LogFile> boundGamelogs)
		{
			Dictionary<string, List<string>> characters = null;
			foreach (LogFile file in this._files.Values)
			{
				if (!file.IsUnnamed || (file.State != FileState.NoListener))
				{
					continue;
				}

				characters ??= GameLogReader.CharactersBySecond(clients, boundGamelogs);
				if (characters.TryGetValue(file.Second, out List<string> sharers))
				{
					GameLogReader.Share(file, sharers);
				}
			}
		}

		private static Dictionary<string, List<string>> CharactersBySecond(IReadOnlyCollection<GameLogClient> clients, IEnumerable<LogFile> boundGamelogs)
		{
			Dictionary<string, List<string>> characters = new Dictionary<string, List<string>>(StringComparer.Ordinal);
			foreach (LogFile file in boundGamelogs.Where(file => file.Second != null))
			{
				Add(file.Second, file.Character);
			}

			foreach (GameLogClient client in clients.Where(client => client.Name.Trim().Length > 0))
			{
				Add(client.StartUtc.ToString(GameLogLayout.FileSecondFormat, CultureInfo.InvariantCulture), client.Name);
			}

			return characters;

			void Add(string second, string character)
			{
				if (!characters.TryGetValue(second, out List<string> names))
				{
					names = new List<string>();
					characters[second] = names;
				}

				if (!names.Contains(character, StringComparer.OrdinalIgnoreCase))
				{
					names.Add(character);
				}
			}
		}

		// A new file is read from its start, one that was there from where it ended at the first look. The offset is set once: a client whose
		// name comes in later still gets the lines read since, and the hub leaves out those too old to show
		private static void Share(LogFile file, IReadOnlyList<string> sharers)
		{
			file.State = FileState.Shared;
			file.Sharers = sharers;
			if (!file.IsShareStarted)
			{
				file.IsShareStarted = true;
				file.ResetText();
				file.Offset = file.FromStart ? file.BomLength : Math.Max(file.BomLength, file.FirstLength);
			}
		}

		// A shared file is read as a bound one is, and its lost connections go to each of its clients as a read of that client's own. One
		// whose first line was still on its way at the listing asks for the next listing as soon as it grew: the line is news now
		private void PollUnnamed(LogFile file, List<GameLogRead> reads, DateTime nowUtc)
		{
			if (file.State == FileState.HeaderIncomplete)
			{
				if (this.HasGrown(file))
				{
					this.WantListing();
				}

				return;
			}

			if (file.State != FileState.Shared)
			{
				return;
			}

			GameLogRead read = new GameLogRead(string.Empty);
			this.ReadFile(file, read, nowUtc);
			List<GameLogEvent> lost = read.Events.Where(line => line.Kind == GameLogEventKind.Disconnected).ToList();
			if (lost.Count == 0)
			{
				return;
			}

			foreach (string character in file.Sharers)
			{
				GameLogRead own = new GameLogRead(character) { NewLines = lost.Count };
				own.Events.AddRange(lost);
				reads.Add(own);
			}
		}

		private bool HasGrown(LogFile file)
		{
			try
			{
				this.Io.Stats++;
				return new FileInfo(file.Path).Length > file.HeaderLength;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				// Deleted, locked or not readable just now: asked again at the next poll
				return false;
			}
		}
	}
}
