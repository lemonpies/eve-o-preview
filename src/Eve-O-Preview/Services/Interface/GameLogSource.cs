using System;
using System.Collections.Generic;

namespace EveOPreview.Services
{
	// Where the game log's events come from: GameLogReader, or a fake in tests (game-log design 1.1)
	public interface IGameLogSource
	{
		// Lists the log folders, reads the headers of new files and binds files to clients. Every 10 seconds (design 1.5)
		GameLogStatus List(IReadOnlyCollection<GameLogClient> clients);
		// Binds again from the headers already read, without a listing: a client's name came in or changed
		GameLogStatus Rebind(IReadOnlyCollection<GameLogClient> clients);
		// What the bound files got since the last call, one entry per file that got something. Every second (design 1.5)
		List<GameLogRead> Poll(DateTime nowUtc);

		// The same, and withLocal false leaves the Local files out: the runner's fast polls between two seconds' polls (GameLogRunner.
		// FastPollEvery). A source with no Local files of its own to leave out polls as Poll does
		List<GameLogRead> Poll(DateTime nowUtc, bool withLocal) => this.Poll(nowUtc);

		// True when a listing should come before its time (a log file was created, say), read from any thread. A source that never
		// knows it says false, and is listed every 10 seconds only
		bool ListWanted => false;
	}

	// One open client as the reader needs it. Name is the character name EVE-O knows, empty while the client has none yet; such a
	// client binds nothing, but its start still counts for which files are recent. StartUtc is the process start time.
	public sealed class GameLogClient
	{
		public GameLogClient(string name, DateTime startUtc)
		{
			this.Name = name ?? string.Empty;
			this.StartUtc = startUtc;
		}

		public string Name { get; }

		public DateTime StartUtc { get; }
	}

	// What one bound file got in one poll. Character is the client's Name, as it was given. NewLines counts the new whole lines
	// whatever they are (a new line ends Disconnected, design 4), and in a Local file EVE System's only: what players type is
	// not used, not even as a count (design 1.6). A tail read is no new line: it gives its system name with NewLines 0.
	// ContinuationLines counts those of NewLines that have no time of their own: a blank line, or one that goes on with the message of
	// the line before it, as a lost connection's lines do. Such a line ends nothing. A new file's header lines are not among them.
	// A file with no character gives a read for each client that shares it, with its lost connections and no other line, counted or not.
	public sealed class GameLogRead
	{
		public GameLogRead(string character)
		{
			this.Character = character;
		}

		public string Character { get; }

		public int NewLines { get; set; }

		public int ContinuationLines { get; set; }

		public List<GameLogEvent> Events { get; } = new List<GameLogEvent>();
	}

	// The counts of a listing (design 1.2 and 4.1): numbers only, over the Gamelogs and the Local files together
	public sealed class GameLogStatus
	{
		// Gamelogs or Chatlogs exists
		public bool FolderFound { get; set; }
		// Files inside the window of design 1.4
		public int RecentFiles { get; set; }
		public int Bound { get; set; }
		// The characters those bound files belong to: a client with a Gamelog and a Local file counts once
		public int BoundCharacters { get; set; }
		public int HeaderIncomplete { get; set; }
		public int NoClientYet { get; set; }
		public int NoListener { get; set; }
		// Those of NoListener that are read for an open client's lost connection
		public int Shared { get; set; }
		public int Old { get; set; }
		// A folder or a header that could not be read in this listing; tried again at the next
		public int Unreadable { get; set; }
	}
}
