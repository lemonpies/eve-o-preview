using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace EveOPreview.UI.Hotkeys
{
	// A CSV file in the logs folder, written on a background thread so a slow disk never delays the caller. Only in debug mode: with it
	// off a line is not written and not queued, and nothing is started or touched, so no file and no folder is made
	sealed class CsvLog
	{
		// Test seam: used by CsvLogTests and L1 tests to redirect log lines to memory. The sink stands in for the file
		// and for debug mode both: it takes every line whether debug mode is on or not, so the tests read the rows either way
		internal static Action<string, string> Sink { get; set; }

		// The gate: whether debug mode is on, read at every line, so turning it on or off takes effect at once. Debug mode is app-wide, so
		// a profile switch or a reload leaves it as it was. Program.Main reads it from the configuration's DebugMode, which is the app
		// settings' once the storage has loaded (off until then); null (a test process) is off
		internal static Func<bool> DebugModeOn { get; set; }

		// Where a log named without a folder goes: logs\ in the folder that takes the crash dump (Program.Main sets it from
		// ConfigurationStorage.LogsDirectory once it knows whether the profiles are in app data, and ConfigurationStorage.EnablePortable when
		// they move next to the exe). A log that is being written goes on in the new folder from its next line (FollowFolder)
		internal static string Folder { get; set; } = Path.Combine(AppContext.BaseDirectory, DiagnosticLogs.FolderName);

		// The block that opens a run in a log file (LogSessionHeader.Build: rows that start with "#"), asked for once per log, on its
		// writer thread, when its first line is written. ConfigurationStorage.Load sets it for the running EVE-O; null (a test process)
		// writes no block. A log with a test's writer (the append function) never writes one
		internal static Func<string> SessionBlock { get; set; }

		// Whether a line of a log is a comment row of that block: a reader skips these, and a log's column header is its first row
		// that is not one
		internal static bool IsComment(string line)
		{
			return (line != null) && line.StartsWith("#", StringComparison.Ordinal);
		}

		// The files that have had this run's block, by full path: a file two CsvLogs write (the identity log) gets one. A test starts
		// another run by clearing it
		internal static readonly ConcurrentDictionary<string, bool> BlocksWritten = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

		internal const long DefaultMaxLogBytes = 10 * 1024 * 1024; // 10 MB

		private readonly string _fileName;
		private readonly string _header;
		private readonly string _threadName;
		private readonly long _maxBytes;
		private readonly Action<string> _append;
		// Set when the writer starts (the first line written in debug mode), never before: the folder is known then, and is made only then
		private string _path;
		// The folder _path was made from
		private string _folder;
		private object _fileLock;
		// The file's full path (the key of BlocksWritten), this run's block text (null: none) and whether this log is done with it:
		// written, or another log of the file wrote it. Set by the writer thread, which is also the only one to read them
		private string _blockKey;
		private string _block;
		private bool _blockDone;
		private readonly object _startLock = new object();
		private volatile bool _started;
		// Lives for the process, never disposed
		private readonly BlockingCollection<string> _lines = new BlockingCollection<string>();
		private readonly Func<DateTime> _utcNow;
		private readonly Action<int> _sleep;
		// After a failed write or start-up check no line is written (or queued) until this time (UTC ticks); then the next one is
		// tried again
		private long _retryAtTicks;

		// The lines not written since the last line that was (skipped while paused, or failed every try), when the first of them
		// was dropped (UTC ticks) and why the log paused: the next line written gets a note row before it, so a gap in the log
		// reads as lines lost, not as nothing happened (review matrix p05)
		private int _dropped;
		private long _droppedSinceTicks;
		private string _pausedBy;

		// Every CsvLog of one file takes that file's lock around its file work, so two logs of the same file (the identity log's two,
		// IdentityCsvLog and the launcher route's) never meet in it
		private static readonly ConcurrentDictionary<string, object> FileLocks = new ConcurrentDictionary<string, object>(StringComparer.OrdinalIgnoreCase);

		// How long writing is skipped after a failed write (an unwritable folder costs one failed write a minute, not one per line)
		internal static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(60);

		// Before that pause a failed line is tried again, after these waits in turn (on the writer thread), so a brief sharing
		// violation (another program reading the file) loses nothing
		internal static readonly int[] RetryBackoffMs = { 100, 300 };

		// The file as the log was made with: a name from DiagnosticLogs (in the logs folder), or a test's full path
		internal string FileName => this._fileName;

		// Not writing: a write or the start-up check (EnsureLogCapped) failed less than RetryAfter ago
		internal bool IsWritingStopped => this._utcNow().Ticks < Interlocked.Read(ref this._retryAtTicks);

		public CsvLog(string fileName, string header, string threadName)
			: this(fileName, header, threadName, DefaultMaxLogBytes)
		{
		}

		internal CsvLog(string fileName, string header, string threadName, long maxBytes)
			: this(fileName, header, threadName, maxBytes, null, null)
		{
		}

		// utcNow, append and sleep: for the unit tests (a clock, a writer that may fail, and the wait between tries); null is the
		// system clock, the file and Thread.Sleep
		internal CsvLog(string fileName, string header, string threadName, long maxBytes, Func<DateTime> utcNow, Action<string> append, Action<int> sleep = null)
		{
			this._utcNow = utcNow ?? (() => DateTime.UtcNow);
			this._sleep = sleep ?? Thread.Sleep;
			this._fileName = fileName;
			this._header = header;
			this._threadName = threadName;
			this._maxBytes = maxBytes;
			this._append = append;
		}

		// Whether debug mode is on (CsvLog's gate)
		internal static bool IsDebugModeOn()
		{
			Func<bool> on = CsvLog.DebugModeOn;
			return (on != null) && on();
		}

		// The first line in debug mode starts the writer: the path is worked out now, from the folder of this moment. False when the
		// path can't be worked out (a folder name Windows refuses): the log pauses as after a failed write
		private bool EnsureWriter()
		{
			if (this._started)
			{
				return true;
			}

			lock (this._startLock)
			{
				if (this._started)
				{
					return true;
				}

				try
				{
					this.TakePath(CsvLog.Folder);
				}
				// An invalid or too long folder (ArgumentException, NotSupportedException, PathTooLongException from GetFullPath): the
				// line is dropped and the next one after RetryAfter tries again, as with a folder that can't be written
				catch (Exception ex)
				{
					this.Pause("a failed start-up check: " + ex.GetType().Name);
					return false;
				}

				new Thread(this.RunWriter) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = this._threadName }.Start();
				this._started = true;
				return true;
			}
		}

		private void TakePath(string folder)
		{
			string path = Path.IsPathRooted(this._fileName) ? this._fileName : Path.Combine(folder, this._fileName);
			string key = Path.GetFullPath(path);
			this._path = path;
			this._folder = folder;
			this._blockKey = key;
			this._fileLock = CsvLog.FileLocks.GetOrAdd(key, _ => new object());
		}

		// On the writer thread, before a line: the logs folder changed since the last one, so the file there is this log's now, with this
		// run's block and the start-up check of its own. true: it did
		private bool FollowFolder()
		{
			string folder = CsvLog.Folder;
			if (string.Equals(folder, this._folder, StringComparison.Ordinal) || Path.IsPathRooted(this._fileName))
			{
				return false;
			}

			try
			{
				this.TakePath(folder);
			}
			// A folder name Windows refuses, as in EnsureWriter: the log stays in the folder it has, and asks no more for this one
			catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is IOException)
			{
				this._folder = folder;
				return false;
			}

			this._blockDone = false;
			return true;
		}

		private void RunWriter()
		{
			// A start-up check that fails (a file another program holds, a folder that can't be written) pauses the log like a
			// failed write, and is made again before the first line after RetryAfter. The run's block is read first, here on the writer
			// thread, so the line that started the log never waits for the screens to be read
			this._block = (this._append == null) ? CsvLog.ReadSessionBlock() : null;
			bool capped = this.TryCapLog(this._header, this._maxBytes);

			foreach (string line in this._lines.GetConsumingEnumerable())
			{
				if (this.FollowFolder())
				{
					capped = false;
				}

				// Queued before a write failed: dropped, not tried one by one
				if (this.IsWritingStopped)
				{
					this.CountDropped();
					continue;
				}
				if (!capped)
				{
					capped = this.TryCapLog(this._header, this._maxBytes);
					if (!capped)
					{
						this.CountDropped();
						continue;
					}
				}
				// Lines dropped before this one: their note row goes first, and is cleared only once it is written
				int dropped = Volatile.Read(ref this._dropped);
				string note = (dropped > 0) ? this.DroppedNote(dropped) : null;
				bool written = false;
				string failure = null;
				for (int attempt = 0; !written && (attempt <= CsvLog.RetryBackoffMs.Length); attempt++)
				{
					if (attempt > 0)
					{
						this._sleep(CsvLog.RetryBackoffMs[attempt - 1]);
					}
					try
					{
						if (note != null)
						{
							this.Append(note, this._header, this._append);
							note = null;
							this.ClearDropped(dropped);
						}
						this.Append(line, this._header, this._append);
						written = true;
					}
					catch (Exception ex)
					{
						// Logging is diagnostic only: tried again after the waits above
						failure = ex.GetType().Name;
					}
				}
				if (!written)
				{
					// Still failing (a folder that can't be written): this log skips its lines for RetryAfter, then tries again
					this.Pause("a failed write: " + failure);
					this.CountDropped();
				}
				else if (Volatile.Read(ref this._dropped) == 0)
				{
					Volatile.Write(ref this._pausedBy, null);
				}
			}
		}

		private static string ReadSessionBlock()
		{
			try
			{
				string block = CsvLog.SessionBlock?.Invoke();
				return string.IsNullOrEmpty(block) ? null : block;
			}
			// The block is diagnostics about the run (it reads the screens and the settings): a failure there must cost the log
			// nothing, so the log is written without it
			catch (Exception)
			{
				return null;
			}
		}

		// What a new file starts with: the block (this run's) and the column header. The file is made now, so it gets the block even
		// when an earlier file of this name had it (the card's Delete the logs, or a rotation)
		private string TakeBlock()
		{
			if (this._block == null)
			{
				return null;
			}

			CsvLog.BlocksWritten[this._blockKey] = true;
			this._blockDone = true;
			return this._block;
		}

		// A file an earlier run left: this run's block goes in before this log's first line, once per file (another log of the file
		// may have written it). Marked written only once it is: an append a reader refuses (the sharing violation the retry is for)
		// writes it on the next try, where marking it first lost it. Under the file's lock, which every log of the file takes, so no
		// other log of it checks or writes between
		private void AppendBlockOnce()
		{
			if ((this._block != null) && !CsvLog.BlocksWritten.ContainsKey(this._blockKey))
			{
				File.AppendAllText(this._path, this._block + Environment.NewLine);
				CsvLog.BlocksWritten[this._blockKey] = true;
			}

			this._blockDone = true;
		}

		// The start-up check under the file's lock; when it fails the log pauses for RetryAfter, as after a failed write
		private bool TryCapLog(string header, long maxBytes)
		{
			bool capped;
			lock (this._fileLock)
			{
				capped = EnsureLogCapped(this._path, header, maxBytes, this._block, out bool startedWithBlock);
				if (startedWithBlock)
				{
					this.TakeBlock();
				}
			}
			if (!capped)
			{
				this.Pause("a failed start-up check");
			}
			return capped;
		}

		// One line to the file (header first if the file is gone), or to the test's writer
		private void Append(string text, string header, Action<string> append)
		{
			if (append != null)
			{
				append(text);
				return;
			}

			lock (this._fileLock)
			{
				if (!File.Exists(this._path))
				{
					// The folder is made on demand: by the first line, or again after the card's Delete the logs or a player removed it
					Directory.CreateDirectory(Path.GetDirectoryName(this._path));
					string block = this.TakeBlock();
					File.WriteAllText(this._path, ((block != null) ? block + Environment.NewLine : string.Empty) + header + Environment.NewLine);
				}
				else if (!this._blockDone)
				{
					this.AppendBlockOnce();
				}
				File.AppendAllText(this._path, text + Environment.NewLine);
			}
		}

		// No line is written for RetryAfter; why: the first pause since the last note row, for the next one
		private void Pause(string why)
		{
			Interlocked.CompareExchange(ref this._pausedBy, why, null);
			Interlocked.Exchange(ref this._retryAtTicks, (this._utcNow() + CsvLog.RetryAfter).Ticks);
		}

		private void CountDropped()
		{
			if (Interlocked.Increment(ref this._dropped) == 1)
			{
				Interlocked.Exchange(ref this._droppedSinceTicks, this._utcNow().Ticks);
			}
		}

		// The note row ahead of the first line written after dropped ones, in the shape of the cycle log's note rows
		// (time,note,"..."), at local time as every row is
		private string DroppedNote(int dropped)
		{
			DateTime now = this._utcNow().ToLocalTime();
			DateTime since = new DateTime(Interlocked.Read(ref this._droppedSinceTicks), DateTimeKind.Utc).ToLocalTime();
			string why = Volatile.Read(ref this._pausedBy);
			string text = ((dropped == 1) ? "1 line" : dropped + " lines") + " not written between " + since.ToString("HH:mm:ss") + " and "
				+ now.ToString("HH:mm:ss") + ((why != null) ? " (the log paused after " + why + ")" : "");
			return string.Join(",", now.ToString("HH:mm:ss.fff"), "note", CsvLog.Quote(text));
		}

		// The note row is written: those lines are noted (lines dropped meanwhile stay counted for the next one)
		private void ClearDropped(int dropped)
		{
			Interlocked.Add(ref this._dropped, -dropped);
		}

		internal static bool EnsureLogCapped(string path, string header, long maxBytes = DefaultMaxLogBytes)
		{
			return CsvLog.EnsureLogCapped(path, header, maxBytes, null, out bool _);
		}

		// block: this run's rows (null: none), written above the column header of the file a rotation starts; startedWithBlock says
		// it was. A file's column header is its first row that is not a comment, so the blocks of earlier runs don't hide it
		internal static bool EnsureLogCapped(string path, string header, long maxBytes, string block, out bool startedWithBlock)
		{
			startedWithBlock = false;
			try
			{
				if (!File.Exists(path))
				{
					return true;
				}

				var fileInfo = new FileInfo(path);
				if (fileInfo.Length > maxBytes)
				{
					string oldPath = Path.ChangeExtension(path, null) + ".old.csv";
					if (File.Exists(oldPath))
					{
						File.Delete(oldPath);
					}
					File.Move(path, oldPath);
					File.WriteAllText(path, ((block != null) ? block + Environment.NewLine : string.Empty) + header + Environment.NewLine);
					startedWithBlock = block != null;
					return true;
				}

				// A file written with other columns is moved aside, so every file has one header
				if (File.ReadLines(path).FirstOrDefault(line => !CsvLog.IsComment(line)) != header)
				{
					File.Move(path, Path.ChangeExtension(path, null) + ".before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
				}
				return true;
			}
			// Read-only directory or file access denial (Controlled Folder Access, Program Files), or a file another program holds:
			// return false, and the writer pauses for RetryAfter and checks again
			catch (Exception)
			{
				return false;
			}
		}

		public void Write(string line)
		{
			// Here, ahead of the ring and the file: both can reach a diagnostics zip
			line = UserProfilePath.Hide(line);
			// The crash ring takes every line first, with debug mode on or off: it is what gives a crash its history when no file is
			// written. It is a slot write, and the caller already built the line's text
			CrashRing.Instance.Add(this._fileName, line, this._utcNow().Ticks);

			var sink = Sink;
			// The gate: with debug mode off the line goes nowhere, and nothing is queued, started or made (the tests' sink takes it)
			if ((sink == null) && !CsvLog.IsDebugModeOn())
			{
				return;
			}
			if (this.IsWritingStopped)
			{
				this.CountDropped();
				return;
			}
			if (sink != null)
			{
				sink(this._fileName, line);
				return;
			}
			if (!this.EnsureWriter())
			{
				this.CountDropped();
				return;
			}
			this._lines.Add(line);
		}

		public const int MaxNameLength = 100;

		// Cuts an incoming field or client name to MaxNameLength to bound log sizes (security pass 2 #4)
		public static string Cut(string s, int maxLength = MaxNameLength)
		{
			if (s == null || s.Length <= maxLength)
			{
				return s;
			}

			return s.Substring(0, maxLength);
		}

		public static string Quote(string s)
		{
			return "\"" + (s ?? "").Replace("\r", " ").Replace("\n", " ").Replace("\"", "\"\"") + "\"";
		}

		public static string Quote(string s, int maxLength)
		{
			return Quote(Cut(s, maxLength));
		}
	}

	// The Windows user name is the folder under Users: text that can leave the PC starts such a path %USERPROFILE% instead. Read
	// from the text alone, so nothing asks Windows for one of the player's folders
	static class UserProfilePath
	{
		// The drive, Users and the name, with the separators as Windows or JSON writes them, or forward slashes. A name holds none
		// of the characters a file name can't, and ends before a second path (" D:")
		private static readonly Regex Profile = new Regex(@"[A-Za-z]:[\\/]+Users[\\/]+(?:(?! [A-Za-z]:)[^\\/"":*?<>|\r\n])+",
			RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

		internal static string Hide(string text)
		{
			// Most lines hold no such path: no match is run for them, and a line with debug mode off allocates nothing
			return ((text != null) && text.Contains("Users", StringComparison.OrdinalIgnoreCase))
				? UserProfilePath.Profile.Replace(text, "%USERPROFILE%")
				: text;
		}
	}

	// The last lines every CsvLog was given, in memory, whether debug mode is on or not: the crash dump carries them
	// (ExceptionHandler), so a crash arrives with its history even when no CSV file is written. Always on, by design: it does not
	// follow the debug setting, and nothing here touches the disk. It holds what the logs hold, so character names and window
	// titles; they leave the process only in a crash dump. Fixed size: a line is a slot write and an index step under a lock held
	// for that and nothing else (the writer thread never takes it), and the ring never grows. The call sites build a line's text
	// before they call Write, so a line costs nothing more to format; only the line's own string stays alive, until 2,000 later
	// lines overwrite it.
	sealed class CrashRing
	{
		// 2,000 lines at about 150 characters are about 1 MB of UTF-16, against the 42.6 MB of private bytes measured through an
		// hour of dense play (r270). So the count is set by what is useful to read before a crash (a few hundred switches and the
		// events around them), not by what it costs
		internal const int Capacity = 2000;

		// The one ring every CsvLog writes to; a test makes its own with the constructor
		internal static readonly CrashRing Instance = new CrashRing(Capacity);

		// One slot: the log's name as the log was made with, the line as the log was given it, and when it was given (UTC ticks)
		internal readonly struct Entry
		{
			public string Name { get; }
			public string Line { get; }
			public long UtcTicks { get; }

			public Entry(string name, string line, long utcTicks)
			{
				this.Name = name;
				this.Line = line;
				this.UtcTicks = utcTicks;
			}
		}

		// How long the crash handler waits for the lock before it reads the slots without it: a writer holds the lock for one slot
		// write, so only a thread stopped inside it keeps the dump from being written
		private const int ReadLockWaitMs = 250;

		private readonly Entry[] _slots;
		private readonly object _lock = new object();
		// Every line ever added: the next slot is _total % length, and what was overwritten is _total less what the slots hold
		private long _total;

		internal CrashRing(int capacity)
		{
			this._slots = new Entry[capacity];
		}

		internal void Add(string name, string line, long utcTicks)
		{
			lock (this._lock)
			{
				this._slots[(int)(this._total % this._slots.Length)] = new Entry(name, line, utcTicks);
				this._total++;
			}
		}

		// The lines kept, oldest first, and how many older ones were overwritten
		internal Entry[] Take(out long overwritten)
		{
			bool locked = Monitor.TryEnter(this._lock, CrashRing.ReadLockWaitMs);
			try
			{
				long total = Interlocked.Read(ref this._total);
				int kept = (int)Math.Min(total, this._slots.Length);
				long first = total - kept;
				Entry[] lines = new Entry[kept];
				for (int i = 0; i < kept; i++)
				{
					lines[i] = this._slots[(int)((first + i) % this._slots.Length)];
				}

				overwritten = first;
				return lines;
			}
			finally
			{
				if (locked)
				{
					Monitor.Exit(this._lock);
				}
			}
		}
	}

	// One CSV line per cycle-key press.
	static class CycleLog
	{
		public const string Header = "key_time,switch_time,button_down_at_key,ms_since_release_at_key,waited_ms,timed_out,presses,from,to,foreground_refused,stack,outcome,queued_ms,switch_ms,target";

		private static readonly CsvLog Log = new CsvLog(DiagnosticLogs.Cycle, Header, "CycleLog");

		public static void Write(string line)
		{
			Log.Write(line);
		}

		public static string Quote(string s)
		{
			return CsvLog.Quote(s);
		}
	}

	// One row per change to a profile's cycle groups (EVE-O-Preview-cycle-groups.csv), so a report of groups that came back reset
	// or jumbled carries what changed them and when (diagnostics for base-fork issue #130). A row says the profile, why (the
	// caller), what changed, and the group and character as short tags: "g<place>-<4 hex of the name's hash>" and
	// "c-<4 hex of the title's hash>", so a name a player typed is never written, and the same group or character reads the
	// same in every row. A profile's name is written as the import log writes it, cut to CsvLog.MaxNameLength
	static class CycleGroupLog
	{
		public const string FileName = DiagnosticLogs.CycleGroups;
		public const string Header = "time,profile,why,change,group,detail";

		private static readonly Lazy<CsvLog> Log = new Lazy<CsvLog>(() => new CsvLog(DiagnosticLogs.CycleGroups, CycleGroupLog.Header, "CycleGroupLog"));

		public static void Write(string profile, string why, string change, string group, string detail)
		{
			CycleGroupLog.Log.Value.Write(string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), CsvLog.Quote(profile, CsvLog.MaxNameLength),
				CsvLog.Quote(why), CsvLog.Quote(change), CsvLog.Quote(group), CsvLog.Quote(detail)));
		}

		// A 4 hex digit tag of a name (FNV-1a, case-insensitive): not a way back to the name, only the same text, the same tag
		public static string Tag(string text)
		{
			uint hash = 2166136261;
			foreach (char c in (text ?? "").ToUpperInvariant())
			{
				hash = unchecked((hash ^ c) * 16777619);
			}

			return (hash & 0xFFFF).ToString("x4");
		}

		private static string GroupTag(int place, string name)
		{
			return "g" + place + "-" + CycleGroupLog.Tag(name);
		}

		private static string MemberTag(string title)
		{
			return "c-" + CycleGroupLog.Tag(title);
		}

		public static string Counts(IReadOnlyDictionary<string, int> order)
		{
			return order.Count + ((order.Count == 1) ? " member" : " members");
		}

		// What differs between two states of a profile's groups, as (change, group tag, detail). Groups are matched by name and
		// occurrence (the k-th group of a name before with the k-th after: an older profile may hold two of one name); a group that left under one name and came back under another with the same members is a rename
		public static List<(string Change, string Group, string Detail)> Diff(
			IReadOnlyList<(string Name, IReadOnlyDictionary<string, int> Order)> before,
			IReadOnlyList<(string Name, IReadOnlyDictionary<string, int> Order)> after)
		{
			var changes = new List<(string Change, string Group, string Detail)>();
			var removed = new List<int>();
			var added = new List<int>();
			List<string> beforeKeys = CycleGroupLog.Keys(before);
			List<string> afterKeys = CycleGroupLog.Keys(after);
			for (int i = 0; i < before.Count; i++)
			{
				if (!afterKeys.Contains(beforeKeys[i]))
				{
					removed.Add(i);
				}
			}
			for (int i = 0; i < after.Count; i++)
			{
				if (!beforeKeys.Contains(afterKeys[i]))
				{
					added.Add(i);
				}
			}

			foreach (int b in removed.ToList())
			{
				int? match = added.Where(candidate => (before[b].Order.Count > 0) && CycleGroupLog.SameMembers(before[b].Order, after[candidate].Order))
					.Select(candidate => (int?)candidate).FirstOrDefault();
				if (match.HasValue)
				{
					int a = match.Value;
					changes.Add(("group renamed", CycleGroupLog.GroupTag(a + 1, after[a].Name), "was " + CycleGroupLog.GroupTag(b + 1, before[b].Name)));
					removed.Remove(b);
					added.Remove(a);
				}
			}
			foreach (int b in removed)
			{
				changes.Add(("group removed", CycleGroupLog.GroupTag(b + 1, before[b].Name), CycleGroupLog.Counts(before[b].Order)));
			}
			foreach (int a in added)
			{
				changes.Add(("group added", CycleGroupLog.GroupTag(a + 1, after[a].Name), CycleGroupLog.Counts(after[a].Order)));
			}

			for (int a = 0; a < after.Count; a++)
			{
				int b = beforeKeys.IndexOf(afterKeys[a]);
				if (b >= 0)
				{
					CycleGroupLog.DiffMembers(CycleGroupLog.GroupTag(a + 1, after[a].Name), before[b].Order, after[a].Order, changes);
				}
			}

			// The groups both states have, in their order: a different order is a move
			List<string> keptBefore = beforeKeys.Where(key => afterKeys.Contains(key)).ToList();
			List<string> keptAfter = afterKeys.Where(key => beforeKeys.Contains(key)).ToList();
			if (!keptBefore.SequenceEqual(keptAfter))
			{
				changes.Add(("groups reordered", "", string.Join(" ", after.Select((group, place) => CycleGroupLog.GroupTag(place + 1, group.Name)))));
			}

			return changes;
		}

		private static void DiffMembers(string group, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after, List<(string Change, string Group, string Detail)> changes)
		{
			foreach (KeyValuePair<string, int> member in after.OrderBy(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal))
			{
				if (!before.TryGetValue(member.Key, out int was))
				{
					changes.Add(("member added", group, CycleGroupLog.MemberTag(member.Key) + " at " + member.Value));
				}
				else if (was != member.Value)
				{
					changes.Add(("member moved", group, CycleGroupLog.MemberTag(member.Key) + " " + was + " to " + member.Value));
				}
			}
			foreach (KeyValuePair<string, int> member in before.OrderBy(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal))
			{
				if (!after.ContainsKey(member.Key))
				{
					changes.Add(("member removed", group, CycleGroupLog.MemberTag(member.Key) + " was at " + member.Value));
				}
			}
		}

		// Each group's name (any case) with its occurrence among the groups of that name, so groups sharing a name pair up in order
		private static List<string> Keys(IReadOnlyList<(string Name, IReadOnlyDictionary<string, int> Order)> groups)
		{
			var seen = new Dictionary<string, int>();
			var keys = new List<string>();
			foreach ((string name, _) in groups)
			{
				string upper = (name ?? string.Empty).ToUpperInvariant();
				seen.TryGetValue(upper, out int count);
				seen[upper] = count + 1;
				keys.Add(upper + "\0" + count);
			}

			return keys;
		}

		private static bool SameMembers(IReadOnlyDictionary<string, int> left, IReadOnlyDictionary<string, int> right)
		{
			return (left.Count == right.Count) && left.All(pair => right.TryGetValue(pair.Key, out int position) && (position == pair.Value));
		}
	}

	// The identity log's rows from the character import (counts and event names, never an id); the launcher route writes the
	// same file through its own CsvLog, and the file's lock keeps the two apart
	static class IdentityCsvLog
	{
		public const string Header = "time,event,detail";

		private static readonly Lazy<CsvLog> Log = new Lazy<CsvLog>(() => new CsvLog(DiagnosticLogs.Identity, IdentityCsvLog.Header, "IdentityImportLog"));

		public static void Write(string eventName, string detail)
		{
			IdentityCsvLog.Log.Value.Write(string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), eventName, CsvLog.Quote(detail)));
		}
	}
}
