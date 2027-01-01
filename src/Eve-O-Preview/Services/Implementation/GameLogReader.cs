using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace EveOPreview.Services.Implementation
{
	// Reads EVE's game logs and the Local chat logs (game-log design, section 1), read only, and gives what the parser makes of
	// their new lines to the caller, GameLogHub.
	//
	// The files: <logs>\Gamelogs\*.txt and <logs>\Chatlogs\Local_<date>_<time>[_<id>].txt, and no other channel's log. <logs> is the
	// player's override, or EVE\logs under Documents (LogsFolder). A suite build reads its own suite-documents and nothing else.
	//
	// Binding (design 1.3): a file is tied to a client by the Listener in its header, the newest session of that character per
	// folder. A file is never dropped for good on one look: see FileState. A file that lost its binding is taken up again with a
	// tail read, so the lines in between are not replayed. The one exception is a lost connection, which EVE writes to a file with no
	// Listener: GameLogReader.Unnamed.cs.
	// Reading (design 1.4): each file is opened for reading only, shared with EVE's writing, rotating and deleting (FileShare.ReadWrite | FileShare.Delete), and closed
	// again in the same call: EVE is never blocked and no handle stays open. A poll asks a bound file for its length once (a stat); only a file that grew is opened, and
	// what the stat said is read in one read at the file's offset, so a poll of a growing file is a stat, an open and a read, and a quiet one is the stat alone (design
	// 1.5). Io counts all of it. Per file the byte offset read up to is kept; an I/O error leaves it as it was. A file that got shorter is another file with the same
	// name and starts over. A line counts only when its line break has arrived. A file that was there at the first listing, or whose binding was lost, gets a tail read:
	// only its latest system line, no alert, and the offset goes to the end. A file that came later is read from the start.
	//
	// Listing (GameLogReader.Listing.cs): with no client open nothing can be bound, so no folder is listed and nothing of a file is kept,
	// only a check per folder. With a client a listing keeps only the files inside the window of design 1.4; the rest are passed over in
	// the enumeration itself, so a long log history costs no memory. While a client is open a watcher on each folder asks for a listing
	// when a log file is created, so a new session's file is found at once instead of at the next listing.
	//
	// The caller decides when, on one thread of its own: this class is not thread-safe (ListWanted aside), and it starts nothing but the
	// folder watchers, which Dispose stops.
	public sealed partial class GameLogReader : IGameLogSource, IDisposable
	{
		public const string GamelogFolderName = "Gamelogs";
		public const string ChatlogFolderName = "Chatlogs";

		// A suite build's Documents, next to its EVE-BridgeView.exe (see SuiteLogsFolder)
		public const string SuiteDocumentsFolderName = "suite-documents";

		public const long MaxFileBytes = 64L * 1024 * 1024;

		// Per poll and file, and of a tail: a burst can't stall the thread, and the rest stays in the file for the next poll (design 1.5)
		public const int MaxReadBytes = 64 * 1024;

		public const int MaxHeaderBytes = 4 * 1024;

		// A Local file is looked at every this many polls, not every one: it tells a system name the Gamelog's jump line tells a poll
		// sooner (a login has no jump line, and a name two seconds late is not seen), and in a busy Local the players' lines make it grow
		// all the time, so a read every second would only read them to drop them (design 1.5)
		public const int LocalEveryPolls = 2;

		// A file last written before the oldest client's start less this can't be a file of an open client (design 1.4)
		public static readonly TimeSpan LastWriteMargin = TimeSpan.FromMinutes(5);

		// Session Started is EVE's UTC time, the process start time the PC's clock (design 1.3)
		public static readonly TimeSpan SessionMargin = TimeSpan.FromMinutes(2);

		// Offline, and FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS, which .NET has no name for: reading such a file would download it
		private const FileAttributes CloudOnlyAttributes = FileAttributes.Offline | (FileAttributes)0x400000;

		private static readonly Encoding Utf8 = new UTF8Encoding(false, false);
		private static readonly Encoding Utf16 = new UnicodeEncoding(false, false, false);

		// What is known of a file (design 1.3)
		private enum FileState
		{
			// Not looked at yet
			Unread,
			// Shorter than its header: looked at again at the next listing, if it grew
			HeaderIncomplete,
			// The header is complete, and no open client has that name (yet)
			NoClientYet,
			// The header is complete and has no Listener: never guessed from the time or the file order, its lines are dropped
			NoListener,
			// The same, but its name says the second its session began and an open client's says so too: read for the lost connections
			// alone, for every such client (GameLogReader.Unnamed.cs)
			Shared,
			// Tied to one client: only these files are read
			Bound,
			// Outside the window, or replaced by a newer file of that client
			Old
		}

		private sealed class LogFile
		{
			public LogFile(string path, bool isLocal, bool fromStart)
			{
				this.Path = path;
				this.IsLocal = isLocal;
				this.FromStart = fromStart;
				this.Encoding = isLocal ? GameLogReader.Utf16 : GameLogReader.Utf8;
				if (!isLocal && GameLogParser.TryParseGamelogFileName(System.IO.Path.GetFileName(path), out this.Second, out bool hasCharacter))
				{
					this.IsUnnamed = !hasCharacter;
				}
			}

			public readonly string Path;
			public readonly bool IsLocal;
			// Of a Gamelog, from its name: the second its session began, null for a name of another shape, and whether it has no character's id
			public readonly string Second;
			public readonly bool IsUnnamed;
			public FileState State;
			public int Listing;

			// From the listing. For a file EVE still has open these can lag behind the file: they only say which files to look at. A
			// cloud-only file is never kept (IsRecentLogFile)
			public DateTime LastWrite;
			public long Length;

			public GameLogHeader Header;
			// Its lines': a Gamelog's as its header tells, a Local file's as the Gamelog of the same character does (its own header is always English)
			public GameLogLanguage Language;
			public long HeaderLength = -1;
			// How long the file was at the first look into it: what a shared file held then is not replayed, unless the file is new
			public long FirstLength = -1;
			public Encoding Encoding;
			public int BomLength;

			public string Character;
			// While Shared: the clients its lost connections go to. IsShareStarted: its offset is set, and stays while no client shares it
			public IReadOnlyList<string> Sharers;
			public bool IsShareStarted;
			public bool FromStart;
			public bool TailPending;
			public long Offset;
			// The poll with the Local files (GameLogReader._localPolls) from which a Local file is looked at again
			public long NextPoll;
			public Decoder Decoder;
			public bool Discarding;
			public readonly StringBuilder Line = new StringBuilder();
			// Read from the start and no line with a time yet: what comes is the file's header, no message going on
			public bool InHeader;
			public GameLogReloadFilter Filter;
			public GameLogWarpPairing Pairing;
			// What the pairing let through, on its way to the filter
			public readonly List<GameLogEvent> Paired = new List<GameLogEvent>();

			public void ResetText()
			{
				this.Decoder = this.Encoding.GetDecoder();
				this.Line.Clear();
				this.Discarding = false;
				this.Filter = new GameLogReloadFilter();
				this.Pairing = new GameLogWarpPairing();
				this.Paired.Clear();
			}
		}

		private readonly long _maxFileBytes;
		private readonly LogFolder[] _folders;
		private readonly Dictionary<string, LogFile> _files = new Dictionary<string, LogFile>(StringComparer.OrdinalIgnoreCase);
		private readonly byte[] _bytes = new byte[GameLogReader.MaxReadBytes];
		private readonly char[] _chars = new char[Encoding.UTF8.GetMaxCharCount(GameLogReader.MaxReadBytes)];
		private readonly int _localEveryPolls;
		private int _listing;
		// The polls that were allowed the Local files (Poll's withLocal)
		private long _localPolls;
		private bool _folderFound;

		public GameLogReader(string logsFolder)
			: this(logsFolder, GameLogReader.MaxFileBytes)
		{
		}

		public GameLogReader(string logsFolder, long maxFileBytes)
			: this(logsFolder, maxFileBytes, GameLogReader.LocalEveryPolls)
		{
		}

		public GameLogReader(string logsFolder, long maxFileBytes, int localEveryPolls)
		{
			this._maxFileBytes = maxFileBytes;
			this._localEveryPolls = Math.Max(1, localEveryPolls);
			this._folders = string.IsNullOrEmpty(logsFolder)
				? new LogFolder[0]
				: new[]
				{
					new LogFolder { Path = Path.Combine(logsFolder, GameLogReader.GamelogFolderName), Pattern = GameLogLayout.GamelogFilePattern, IsLocal = false },
					new LogFolder { Path = Path.Combine(logsFolder, GameLogReader.ChatlogFolderName), Pattern = GameLogLayout.LocalFilePattern, IsLocal = true }
				};
		}

		// What this reader asked of the file system so far (the test seam of the cost, design 1.5)
		public GameLogIoCounts Io { get; } = new GameLogIoCounts();

		// The logs folder: the player's override, or EVE\logs under Documents as this process sees it. Environment.GetFolderPath
		// follows a redirected Documents (OneDrive, another drive) and is a .NET call, so no new native import (design 1.2).
		public static string LogsFolder(string overrideFolder)
		{
			return GameLogReader.LogsFolder(
				overrideFolder,
				EveProcess.Name,
				AppContext.BaseDirectory,
				Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
				Environment.GetEnvironmentVariable("USERPROFILE"));
		}

		// A suite build reads only its own suite-documents, whatever the profile says: with the reader on by default a lab run would
		// otherwise read real game logs. It is told by EVE's process name, which that build has replaced by the test client's
		public static string LogsFolder(string overrideFolder, string eveProcessName, string baseDirectory, string documents, string userProfile)
		{
			return GameLogReader.IsSuiteBuild(eveProcessName)
				? GameLogReader.SuiteLogsFolder(baseDirectory)
				: GameLogReader.LogsFolder(overrideFolder, documents, userProfile);
		}

		public static bool IsSuiteBuild(string eveProcessName)
		{
			return (eveProcessName ?? string.Empty).Contains("dummy", StringComparison.OrdinalIgnoreCase);
		}

		public static string SuiteLogsFolder(string baseDirectory)
		{
			return Path.Combine(baseDirectory, GameLogReader.SuiteDocumentsFolderName, "EVE", "logs");
		}

		// Empty when there is nothing to go by: the reader then finds no folder and stays quiet
		public static string LogsFolder(string overrideFolder, string documents, string userProfile)
		{
			if (!string.IsNullOrWhiteSpace(overrideFolder))
			{
				return overrideFolder.Trim();
			}

			if (!string.IsNullOrEmpty(documents))
			{
				return Path.Combine(documents, "EVE", "logs");
			}

			return string.IsNullOrEmpty(userProfile) ? string.Empty : Path.Combine(userProfile, "Documents", "EVE", "logs");
		}

		public GameLogStatus List(IReadOnlyCollection<GameLogClient> clients)
		{
			GameLogStatus status = new GameLogStatus();
			Interlocked.Exchange(ref this._listWanted, 0);
			this._listing++;
			this._folderFound = false;
			this._listedOld = 0;
			DateTime limit = GameLogReader.WindowStart(clients);
			if (clients.Count == 0)
			{
				// No client: no file can be bound, so no folder is listed and nothing of a file is kept (Forget); the check of each
				// folder tells the report whether it is there
				this.Forget();
				foreach (LogFolder folder in this._folders)
				{
					this.CheckFolder(folder, status);
				}

				return this.Count(status, limit);
			}

			foreach (LogFolder folder in this._folders)
			{
				this.ListFolder(folder, status, limit);
			}

			this._listedLimit = limit;
			foreach (LogFile file in this._files.Values)
			{
				if (this.IsRecent(file, limit) && !file.Header.Complete)
				{
					this.ReadHeader(file, status);
				}
			}

			this.Bind(clients);
			return this.Count(status, limit);
		}

		// The last client gone: nothing is kept (Forget). A client whose files no listing has looked for yet (the first client, or one
		// that started before every other) asks for a listing at once (ListWanted), as its files are not known until then
		public GameLogStatus Rebind(IReadOnlyCollection<GameLogClient> clients)
		{
			DateTime limit = GameLogReader.WindowStart(clients);
			if (clients.Count == 0)
			{
				this.Forget();
			}
			else if (limit < this._listedLimit)
			{
				Interlocked.Exchange(ref this._listWanted, 1);
			}

			this.Bind(clients);
			return this.Count(new GameLogStatus(), limit);
		}

		public List<GameLogRead> Poll(DateTime nowUtc)
		{
			return this.Poll(nowUtc, true);
		}

		// withLocal false: only the bound Gamelogs are asked, and a Local file only for its first tail. The caller's fast polls leave the
		// Local files out, so they keep the pace of LocalEveryPolls polls that were allowed them (design 1.5)
		public List<GameLogRead> Poll(DateTime nowUtc, bool withLocal)
		{
			List<GameLogRead> reads = new List<GameLogRead>();
			if (withLocal)
			{
				this._localPolls++;
			}

			foreach (LogFile file in this._files.Values)
			{
				if (file.IsUnnamed && (file.State != FileState.Bound))
				{
					this.PollUnnamed(file, reads, nowUtc);
					continue;
				}

				if ((file.State != FileState.Bound) || (file.IsLocal && !file.TailPending && (!withLocal || (this._localPolls < file.NextPoll))))
				{
					continue;
				}

				file.NextPoll = this._localPolls + this._localEveryPolls;
				GameLogRead read = new GameLogRead(file.Character);
				this.ReadFile(file, read, nowUtc);
				file.Paired.Clear();
				file.Pairing.Release(nowUtc, file.Paired);
				read.Events.AddRange(file.Paired);
				file.Filter.Release(nowUtc, read.Events);
				if ((read.NewLines > 0) || (read.Events.Count > 0))
				{
					reads.Add(read);
				}
			}

			return reads;
		}

		// Files last written before this are not looked at; with no client that is every file
		private static DateTime WindowStart(IReadOnlyCollection<GameLogClient> clients)
		{
			return clients.Count == 0 ? DateTime.MaxValue : clients.Min(client => client.StartUtc) - GameLogReader.LastWriteMargin;
		}

		private bool IsRecent(LogFile file, DateTime limit)
		{
			return this.IsRecent(file.LastWrite, file.Length, false, limit);
		}

		private bool IsRecent(DateTime lastWrite, long length, bool cloudOnly, DateTime limit)
		{
			return !cloudOnly && (length <= this._maxFileBytes) && (lastWrite >= limit);
		}

		private void ReadHeader(LogFile file, GameLogStatus status)
		{
			try
			{
				using (SafeFileHandle handle = this.Open(file))
				{
					// The listing's length can lag behind a file EVE has open, so "it grew" is asked of the open file
					this.Io.Stats++;
					long length = RandomAccess.GetLength(handle);
					if (file.FirstLength < 0)
					{
						file.FirstLength = length;
					}

					if (length == file.HeaderLength)
					{
						return;
					}

					int read = this.ReadBytes(handle, 0, (int)Math.Min(GameLogReader.MaxHeaderBytes, length));
					GameLogReader.ChooseEncoding(file, this._bytes, read);
					string text = file.Encoding.GetString(this._bytes, file.BomLength, read - file.BomLength);
					file.Header = GameLogHeader.Parse(text, read >= GameLogReader.MaxHeaderBytes);
					file.HeaderLength = length;
					file.Language = file.IsLocal ? GameLogLanguage.Unknown : file.Header.Language;
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				// Deleted, locked or not readable just now: nothing is decided about the file, and the next listing looks again
				status.Unreadable++;
			}
		}

		// The decoder doesn't strip a BOM, so the reader skips it itself; with none, Local files are UTF-16 and Gamelogs UTF-8 (design 1.4)
		private static void ChooseEncoding(LogFile file, byte[] bytes, int count)
		{
			if ((count >= 3) && (bytes[0] == 0xEF) && (bytes[1] == 0xBB) && (bytes[2] == 0xBF))
			{
				file.Encoding = GameLogReader.Utf8;
				file.BomLength = 3;
			}
			else if ((count >= 2) && (bytes[0] == 0xFF) && (bytes[1] == 0xFE))
			{
				file.Encoding = GameLogReader.Utf16;
				file.BomLength = 2;
			}
			else
			{
				file.Encoding = file.IsLocal ? GameLogReader.Utf16 : GameLogReader.Utf8;
				file.BomLength = 0;
			}
		}

		// Sets every file's state from what is known of it now, so a client's new or lost name needs nothing else
		private void Bind(IReadOnlyCollection<GameLogClient> clients)
		{
			DateTime limit = GameLogReader.WindowStart(clients);
			Dictionary<string, GameLogClient> byName = new Dictionary<string, GameLogClient>(StringComparer.OrdinalIgnoreCase);
			foreach (GameLogClient client in clients)
			{
				string name = client.Name.Trim();
				if (name.Length > 0)
				{
					byName.TryAdd(name, client);
				}
			}

			Dictionary<string, LogFile> newestGamelog = new Dictionary<string, LogFile>(StringComparer.OrdinalIgnoreCase);
			Dictionary<string, LogFile> newestLocal = new Dictionary<string, LogFile>(StringComparer.OrdinalIgnoreCase);
			foreach (LogFile file in this._files.Values)
			{
				FileState state = this.StateBeforeBinding(file, limit, byName);
				if (state != FileState.Bound)
				{
					GameLogReader.SetState(file, state);
					continue;
				}

				Dictionary<string, LogFile> newest = file.IsLocal ? newestLocal : newestGamelog;
				if (!newest.TryGetValue(file.Header.Listener, out LogFile other))
				{
					newest[file.Header.Listener] = file;
				}
				else if (GameLogReader.IsNewer(file, other))
				{
					GameLogReader.SetState(other, FileState.Old);
					newest[file.Header.Listener] = file;
				}
				else
				{
					GameLogReader.SetState(file, FileState.Old);
				}
			}

			foreach (LogFile file in newestLocal.Values)
			{
				// With no Gamelog to tell the language only "EVE System" speaks for EVE: another language's name for it may be a player's
				file.Language = newestGamelog.TryGetValue(file.Header.Listener, out LogFile gamelog) ? gamelog.Language : GameLogLanguage.English;
			}

			foreach (LogFile file in newestGamelog.Values.Concat(newestLocal.Values))
			{
				GameLogReader.BindTo(file, byName[file.Header.Listener]);
			}

			this.ShareUnnamed(clients, newestGamelog.Values);
		}

		// Bound here means: this file may be bound, if it is the newest of its client
		private FileState StateBeforeBinding(LogFile file, DateTime limit, Dictionary<string, GameLogClient> byName)
		{
			if (!this.IsRecent(file, limit))
			{
				return FileState.Old;
			}

			if (!file.Header.Complete)
			{
				return file.HeaderLength < 0 ? FileState.Unread : FileState.HeaderIncomplete;
			}

			if (!file.Header.CanBind)
			{
				return FileState.NoListener;
			}

			if (!byName.TryGetValue(file.Header.Listener, out GameLogClient client))
			{
				return FileState.NoClientYet;
			}

			return file.Header.SessionStarted.Value < client.StartUtc - GameLogReader.SessionMargin ? FileState.Old : FileState.Bound;
		}

		private static bool IsNewer(LogFile file, LogFile other)
		{
			int order = file.Header.SessionStarted.Value.CompareTo(other.Header.SessionStarted.Value);
			return order != 0 ? order > 0 : string.CompareOrdinal(file.Path, other.Path) > 0;
		}

		private static void BindTo(LogFile file, GameLogClient client)
		{
			if ((file.State == FileState.Bound) && (file.Character == client.Name))
			{
				return;
			}

			GameLogReader.SetState(file, FileState.Bound);
			file.Character = client.Name;
			file.ResetText();
			file.InHeader = file.FromStart;
			if (file.FromStart)
			{
				file.FromStart = false;
				file.Offset = file.BomLength;
			}
			else
			{
				file.TailPending = true;
			}
		}

		private static void SetState(LogFile file, FileState state)
		{
			if (file.State == FileState.Bound)
			{
				file.Character = null;
				file.TailPending = false;
			}

			file.State = state;
		}

		// Another file with the same name: nothing known of the old one holds, its header and its binding included
		private static void StartOver(LogFile file)
		{
			GameLogReader.SetState(file, FileState.Unread);
			file.Header = default;
			file.HeaderLength = -1;
			file.FirstLength = -1;
			file.IsShareStarted = false;
			file.Offset = 0;
			file.FromStart = true;
		}

		private GameLogStatus Count(GameLogStatus status, DateTime limit)
		{
			status.FolderFound = this._folderFound;
			status.BoundCharacters = this._files.Values.Where(file => file.State == FileState.Bound).Select(file => file.Character).Distinct(StringComparer.OrdinalIgnoreCase).Count();
			foreach (LogFile file in this._files.Values)
			{
				status.RecentFiles += this.IsRecent(file, limit) ? 1 : 0;
				status.Bound += file.State == FileState.Bound ? 1 : 0;
				status.HeaderIncomplete += file.State == FileState.HeaderIncomplete ? 1 : 0;
				status.NoClientYet += file.State == FileState.NoClientYet ? 1 : 0;
				status.NoListener += (file.State == FileState.NoListener) || (file.State == FileState.Shared) ? 1 : 0;
				status.Shared += file.State == FileState.Shared ? 1 : 0;
				status.Old += file.State == FileState.Old ? 1 : 0;
			}

			// The files the last listing passed over as outside the window: counted, never kept
			status.Old += this._listedOld;
			return status;
		}

		private void ReadFile(LogFile file, GameLogRead read, DateTime nowUtc)
		{
			try
			{
				// The one call a quiet file costs per poll (design 1.5); only a file that grew is opened
				this.Io.Stats++;
				long length = new FileInfo(file.Path).Length;
				if (length > this._maxFileBytes)
				{
					return;
				}

				if (length < file.Offset)
				{
					// The next listing reads its header, which decides whose it is
					GameLogReader.StartOver(file);
					return;
				}

				if (file.TailPending)
				{
					this.ReadTail(file, read, length);
				}
				else if (length > file.Offset)
				{
					this.ReadNew(file, read, nowUtc, length);
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				// Deleted, locked or not readable just now: tried again at the next poll, from the same offset
				return;
			}
		}

		// length is what the stat just said: the read asks for that much and no more, so it needs no read to find the end
		private void ReadNew(LogFile file, GameLogRead read, DateTime nowUtc, long length)
		{
			int count;
			using (SafeFileHandle handle = this.Open(file))
			{
				count = this.ReadBytes(handle, file.Offset, (int)Math.Min(GameLogReader.MaxReadBytes, length - file.Offset));
			}

			file.Offset += count;
			this.Feed(file, count, line =>
			{
				if (GameLogReader.MayUse(file, line))
				{
					read.NewLines++;
					bool known = GameLogParser.TryParse(line, out GameLogEvent result, file.Language);
					if (known || GameLogParser.HasOwnTime(line))
					{
						file.InHeader = false;
					}
					else if (!file.InHeader)
					{
						read.ContinuationLines++;
					}

					if (known)
					{
						file.Paired.Clear();
						file.Pairing.Add(this.WithEnglishSystem(file, line, result), nowUtc, file.Paired);
						foreach (GameLogEvent paired in file.Paired)
						{
							file.Filter.Add(paired, nowUtc, read.Events);
						}
					}
				}
			});
		}

		// First bind: the latest system line of the last bytes, nothing else, and the offset goes to the end (design 1.4). A half
		// line at the end stays in the line buffer and is finished at the next read: that line is new.
		private void ReadTail(LogFile file, GameLogRead read, long length)
		{
			long start = Math.Max(file.BomLength, length - GameLogReader.MaxReadBytes);
			if (file.Encoding == GameLogReader.Utf16)
			{
				start -= start % 2;
			}

			int count = 0;
			if (length > start)
			{
				using (SafeFileHandle handle = this.Open(file))
				{
					count = this.ReadBytes(handle, start, (int)Math.Min(GameLogReader.MaxReadBytes, length - start));
				}
			}

			// A read into the middle of the file starts in a line: all up to the next line end is dropped
			file.Discarding = start > file.BomLength;
			file.Offset = start + count;
			file.TailPending = false;
			GameLogEvent? latest = null;
			this.Feed(file, count, line =>
			{
				if (GameLogReader.MayUse(file, line) && GameLogParser.TryParse(line, out GameLogEvent result, file.Language)
					&& (result.Kind == GameLogEventKind.SystemChanged))
				{
					latest = this.WithEnglishSystem(file, line, result);
				}
			});
			if (latest.HasValue)
			{
				read.Events.Add(latest.Value);
			}
		}

		// Design 1.6: of a Local file only EVE System's lines go on. Any other line ends here, and is held no longer than this call
		private static bool MayUse(LogFile file, string line)
		{
			return !file.IsLocal || GameLogParser.IsLocalSystemLine(line, file.Language);
		}

		// Decodes the bytes in the buffer and cuts whole lines. A line over the length cap is dropped up to its line end, so the
		// rest of it can never be taken for a line of its own (design 1.5). Room is left for its carriage return.
		private void Feed(LogFile file, int count, Action<string> take)
		{
			int chars = file.Decoder.GetChars(this._bytes, 0, count, this._chars, 0);
			for (int i = 0; i < chars; i++)
			{
				char c = this._chars[i];
				if (c == '\n')
				{
					if (!file.Discarding)
					{
						take(file.Line.ToString().TrimEnd('\r'));
					}

					file.Line.Clear();
					file.Discarding = false;
				}
				else if (!file.Discarding)
				{
					if (file.Line.Length > GameLogLayout.MaxLineLength)
					{
						file.Line.Clear();
						file.Discarding = true;
					}
					else
					{
						file.Line.Append(c);
					}
				}
			}
		}

		// Reads up to limit bytes at the offset into the buffer: a read at an offset, no seek, and no read past the limit to find the end
		private int ReadBytes(SafeFileHandle handle, long offset, int limit)
		{
			int total = 0;
			int read;
			while (total < limit)
			{
				this.Io.Reads++;
				read = RandomAccess.Read(handle, new Span<byte>(this._bytes, total, limit - total), offset + total);
				if (read <= 0)
				{
					break;
				}

				total += read;
			}

			return total;
		}

		private SafeFileHandle Open(LogFile file)
		{
			this.Io.Opens++;
			return File.OpenHandle(file.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		}
	}
}
