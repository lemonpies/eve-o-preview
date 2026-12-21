using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace EveOPreview.Services.Implementation
{
	// Where the launcher's log text comes from: the reader below, or a fake in tests
	public interface ILauncherLogSource
	{
		// What was added to the launcher's log files since the last call (see LauncherLogReader.Read)
		LauncherLogResult Read(DateTime oldestStart);
		// A new route starts: what was read before is read again (it was handed to a matcher that is gone)
		void Reset();
	}

	// What the one-time backfill read: one result for each file that was read, oldest file first
	public sealed class LauncherBackfill
	{
		public List<LauncherLogResult> Files { get; } = new List<LauncherLogResult>();
		// Launcher log files in the folder
		public int FilesFound { get; set; }
		public int FilesTooBig { get; set; }
		public int FilesUnreadable { get; set; }
		// The time limit was reached: the files after the last one read were not
		public bool StoppedEarly { get; set; }
	}

	// Where the one-time backfill's text comes from: the reader below, or a fake in tests
	public interface ILauncherBackfillSource
	{
		// Reads every launcher log file once, oldest first, read only; files over maxFileBytes are skipped, and it stops after
		// timeLimit (measured with utcNow). Meant for a background thread: it touches nothing the live reads use
		LauncherBackfill ReadAll(long maxFileBytes, TimeSpan timeLimit, Func<DateTime> utcNow);
	}

	// Reads the EVE launcher's log files (client-identity design 2.5), read only, and gives the new text to one
	// LauncherLogParser per file.
	//
	// The files: %APPDATA%\EVE Online\logs\eve-online-launcher-<YYYY.MM.DD-HH.MM.SS>.log, one per launcher start. Which of
	// them are read follows from their names (SelectFiles): from the newest back to the first one named more than a day
	// before the oldest start time still to match, and every file written since that start whatever its name (a launcher that
	// has run for days keeps writing to its first file). Nothing older.
	//
	// How: each file is opened for reading only, shared with the launcher's writing, rotating and deleting
	// (FileShare.ReadWrite | FileShare.Delete), so the launcher is never blocked. Per file the byte offset read up to is kept
	// and only what was added since is read; a file that got shorter is read again from the start. A launch or a list cut at
	// the end of one read is finished at the next (the parser keeps it). The folder is a parameter, so tests use a folder of
	// their own. The caller decides when to read (design 2.5: at the start, when a window appears and while one waits for
	// its line) and on which thread: this class is not thread-safe and does one read per call.
	public sealed class LauncherLogReader : ILauncherLogSource, ILauncherBackfillSource
	{
		public const string FilePrefix = "eve-online-launcher-";
		public const string FileSuffix = ".log";
		private const string NameFormat = "yyyy.MM.dd-HH.mm.ss";
		public const long MaxFileBytes = LauncherBackfillRunner.MaxFileBytes;

		// The margin of the name rule: the name's time zone is unknown (the lines are UTC, the name may be local), and no
		// zone is a day off
		public static readonly TimeSpan NameMargin = TimeSpan.FromDays(1);

		// A file last written before the oldest start less this can't hold the launch lines of the clients still to match
		public static readonly TimeSpan LastWriteMargin = TimeSpan.FromMinutes(1);

		// 32 KB a read: the chars it decodes to (at most 32,769) and the string made of them stay under the large object heap's
		// 85,000 bytes, so a burst of reads leaves short-lived garbage only
		private const int ReadSize = 32 * 1024;

		private sealed class FileState
		{
			public long Offset;
			public LauncherLogParser Parser = new LauncherLogParser();
			public Decoder Decoder = new UTF8Encoding(false, false).GetDecoder();
		}

		private readonly string _folder;
		private readonly long _maxFileBytes;
		private readonly Dictionary<string, FileState> _files = new Dictionary<string, FileState>(StringComparer.OrdinalIgnoreCase);
		// The live reads' buffers, used under the lock on _files only (the backfill has its own)
		private readonly byte[] _bytes = new byte[LauncherLogReader.ReadSize];
		private readonly char[] _chars = new char[Encoding.UTF8.GetMaxCharCount(LauncherLogReader.ReadSize)];

		public LauncherLogReader(string folder)
			: this(folder, LauncherLogReader.MaxFileBytes)
		{
		}

		public LauncherLogReader(string folder, long maxFileBytes)
		{
			this._folder = folder;
			this._maxFileBytes = maxFileBytes;
		}

		public string Folder => this._folder;

		// What the live reads asked of the file system so far, for the tests: one stat (the file's own length and write time) per
		// file read before, and an open only for a file that is new to the reader or grew
		public int Stats { get; private set; }

		public int Opens { get; private set; }

		// %APPDATA%\EVE Online\logs, as this process sees %APPDATA% (design 2.10: under Wine that is inside the Wine prefix)
		public static string DefaultFolder()
		{
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EVE Online", "logs");
		}

		// The time in a launcher log's file name, or false when the name isn't one
		public static bool TryParseFileName(string fileName, out DateTime time)
		{
			time = default;
			if ((fileName == null) || !fileName.StartsWith(LauncherLogReader.FilePrefix, StringComparison.OrdinalIgnoreCase)
				|| !fileName.EndsWith(LauncherLogReader.FileSuffix, StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}

			string stamp = fileName.Substring(LauncherLogReader.FilePrefix.Length, fileName.Length - LauncherLogReader.FilePrefix.Length - LauncherLogReader.FileSuffix.Length);
			return DateTime.TryParseExact(stamp, LauncherLogReader.NameFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
		}

		// Which files to read (design 2.5), by their names, newest first: from the newest name back, every file down to and
		// including the first one named more than a day before oldestStart (the start time of the oldest client still to match,
		// or now if there is none). The name's time is taken as it is, whatever its zone: the day's margin covers that. A file
		// whose name isn't a launcher log's is not one.
		// lastWriteUtc (optional): when a file was last written. Every file written since the oldest start (less LastWriteMargin) is
		// selected too, whatever its name says: a launcher that has run for days keeps writing to the file it started with, and a
		// short file of a later second start must not hide it.
		public static List<string> SelectFiles(IEnumerable<string> fileNames, DateTime oldestStart, Func<string, DateTime?> lastWriteUtc = null)
		{
			DateTime limit = oldestStart - LauncherLogReader.NameMargin;
			DateTime writtenSince = oldestStart - LauncherLogReader.LastWriteMargin;
			List<string> selected = new List<string>();
			bool nameRuleDone = false;
			foreach (var file in (fileNames ?? Enumerable.Empty<string>())
				.Select(name => new { Name = name, Valid = LauncherLogReader.TryParseFileName(name, out DateTime time), Time = time })
				.Where(file => file.Valid)
				.OrderByDescending(file => file.Time)
				.ThenByDescending(file => file.Name, StringComparer.OrdinalIgnoreCase))
			{
				DateTime? written = lastWriteUtc?.Invoke(file.Name);
				if (!nameRuleDone || (written.HasValue && (written.Value >= writtenSince)))
				{
					selected.Add(file.Name);
				}

				if (file.Time < limit)
				{
					nameRuleDone = true;
					if (lastWriteUtc == null)
					{
						break;
					}
				}
			}

			return selected;
		}

		// Reads what was added to the files that are to be read, since the last call. oldestStart: the start time of the oldest
		// client still to match (UTC; now if none). The launches come back in the order of the files (oldest file first) and,
		// within a file, of its lines. A launch can come again (a file read from the start again): whoever collects them
		// compares (LauncherLaunch is comparable).
		public LauncherLogResult Read(DateTime oldestStart)
		{
			// One read at a time: a route that was switched off may still have a read on its way when a new one starts
			lock (this._files)
			{
				return this.ReadFiles(oldestStart);
			}
		}

		// The one-time backfill: every launcher log file in the folder, oldest name first, each read from its start with a parser of
		// its own (so the live reads' offsets are not touched), opened for reading only and shared with the launcher's writing,
		// rotating and deleting. Nothing is written, moved or deleted.
		public LauncherBackfill ReadAll(long maxFileBytes, TimeSpan timeLimit, Func<DateTime> utcNow)
		{
			LauncherBackfill backfill = new LauncherBackfill();
			DateTime deadline = utcNow() + timeLimit;
			List<string> names = new List<string>();
			try
			{
				if (Directory.Exists(this._folder))
				{
					names.AddRange(Directory.EnumerateFiles(this._folder, LauncherLogReader.FilePrefix + "*" + LauncherLogReader.FileSuffix).Select(Path.GetFileName));
				}
			}
			// Folder locked or access denied while enumerating backfill files
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				backfill.FilesUnreadable++;
				return backfill;
			}

			var files = names
				.Select(name => new { Name = name, Valid = LauncherLogReader.TryParseFileName(name, out DateTime time), Time = time })
				.Where(file => file.Valid)
				.OrderBy(file => file.Time)
				.ThenBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
				.ToList();
			backfill.FilesFound = files.Count;
			// One pair of buffers for the whole backfill: it runs beside the live reads, so it can't take theirs
			byte[] bytes = new byte[LauncherLogReader.ReadSize];
			char[] chars = new char[Encoding.UTF8.GetMaxCharCount(LauncherLogReader.ReadSize)];
			foreach (var file in files)
			{
				if (utcNow() >= deadline)
				{
					backfill.StoppedEarly = true;
					break;
				}

				try
				{
					using (FileStream stream = new FileStream(Path.Combine(this._folder, file.Name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
					{
						if (stream.Length > maxFileBytes)
						{
							backfill.FilesTooBig++;
							continue;
						}

						LauncherLogParser parser = new LauncherLogParser();
						Decoder decoder = new UTF8Encoding(false, false).GetDecoder();
						LauncherLogResult result = new LauncherLogResult();
						int read;
						bool timedOut = false;
						while ((read = stream.Read(bytes, 0, bytes.Length)) > 0)
						{
							int count = decoder.GetChars(bytes, 0, read, chars, 0);
							result.Add(parser.Feed(new string(chars, 0, count)));
							if (utcNow() >= deadline)
							{
								timedOut = true;
								break;
							}
						}

						// What was read of a file the limit cut short is kept: the lines before the cut are whole
						backfill.Files.Add(result);
						if (timedOut)
						{
							backfill.StoppedEarly = true;
							break;
						}
					}
				}
				// File locked by launcher or access denied during backfill read
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					backfill.FilesUnreadable++;
				}
			}

			return backfill;
		}

		public void Reset()
		{
			lock (this._files)
			{
				this._files.Clear();
			}
		}

		// One file as the folder's listing gave it, and as its own stat gives it when it was read before
		private sealed class ListedFile
		{
			// From the listing (no call per file). For a file the launcher still holds open the folder's entry can lag behind it
			public DateTime ListedWrite;
			// From a stat of the file itself (null: not asked, or it could not be told): asked only of the files read before, as
			// the launcher's own file is one of them once it was read, and those are the ones whose new length decides an open
			public DateTime? Written;
			public long? Length;
		}

		private LauncherLogResult ReadFiles(DateTime oldestStart)
		{
			LauncherLogResult result = new LauncherLogResult();
			Dictionary<string, ListedFile> listed = new Dictionary<string, ListedFile>(StringComparer.OrdinalIgnoreCase);
			try
			{
				if (Directory.Exists(this._folder))
				{
					// DirectoryInfo.EnumerateFiles: each file's last write comes with the listing, no call per file
					foreach (FileInfo info in new DirectoryInfo(this._folder).EnumerateFiles(LauncherLogReader.FilePrefix + "*" + LauncherLogReader.FileSuffix))
					{
						listed[info.Name] = new ListedFile { ListedWrite = info.LastWriteTimeUtc };
					}
				}
			}
			// Folder locked or access denied while enumerating logs during poll
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				result.FilesUnreadable++;
				return result;
			}

			// A file the launcher deleted is forgotten
			foreach (string gone in this._files.Keys.Where(name => !listed.ContainsKey(name)).ToList())
			{
				this._files.Remove(gone);
			}

			foreach (KeyValuePair<string, FileState> known in this._files)
			{
				this.Stat(known.Key, listed[known.Key]);
			}

			List<string> selected = LauncherLogReader.SelectFiles(listed.Keys, oldestStart, name => LauncherLogReader.LastWriteOf(listed[name]));
			selected.Reverse();
			foreach (string name in selected)
			{
				this.ReadFile(name, listed[name].Length, result);
			}

			return result;
		}

		// When a file was last written (UTC): its own stat's time when it was asked, else the listing's
		private static DateTime? LastWriteOf(ListedFile file)
		{
			return file.Written ?? file.ListedWrite;
		}

		// The file's own length and write time, one call (GetFileAttributesEx), not the folder's entry
		private void Stat(string name, ListedFile file)
		{
			try
			{
				this.Stats++;
				FileInfo info = new FileInfo(Path.Combine(this._folder, name));
				if (info.Exists)
				{
					file.Written = info.LastWriteTimeUtc;
					file.Length = info.Length;
				}
			}
			// The log file is gone or locked by the launcher meanwhile: its write time and length are unknown, and the read opens it to
			// find out, as before
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				file.Written = null;
				file.Length = null;
			}
		}

		// length: the file's own length from its stat (null when not asked or not told). A file read before whose length is the offset
		// read up to has nothing new and is not opened
		private void ReadFile(string name, long? length, LauncherLogResult result)
		{
			if (!this._files.TryGetValue(name, out FileState state))
			{
				state = new FileState();
				this._files[name] = state;
			}
			else if (length.HasValue && (length.Value == state.Offset))
			{
				return;
			}

			try
			{
				this.Opens++;
				using (FileStream stream = new FileStream(Path.Combine(this._folder, name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				{
					if (stream.Length < state.Offset)
					{
						// The file got shorter: it is another file with the same name. Read it from the start
						state = new FileState();
						this._files[name] = state;
					}

					if ((state.Offset == 0) && (stream.Length > this._maxFileBytes))
					{
						// A file over the cap (a launcher that has run for days keeps writing to its first file) is read from its
						// last _maxFileBytes on, from the first whole line there, so each read stays bounded and the launches it
						// gets now are still found; later reads take only what was added. A list cut at the start is lost
						state.Offset = this.StartOfLineAfter(stream, stream.Length - this._maxFileBytes);
					}

					if (stream.Length == state.Offset)
					{
						return;
					}

					stream.Seek(state.Offset, SeekOrigin.Begin);
					int read;
					while ((read = stream.Read(this._bytes, 0, this._bytes.Length)) > 0)
					{
						int count = state.Decoder.GetChars(this._bytes, 0, read, this._chars, 0);
						state.Offset += read;
						result.Add(state.Parser.Feed(new string(this._chars, 0, count)));
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				// Deleted, locked or not readable just now: tried again at the next read, from the same offset
				result.FilesUnreadable++;
			}
		}

		// The byte offset just after the first line end at or after position (the file's length when there is none): a byte
		// after '\n' starts a UTF-8 character, so the decoder starts clean there
		private long StartOfLineAfter(FileStream stream, long position)
		{
			stream.Seek(position, SeekOrigin.Begin);
			int read;
			while ((read = stream.Read(this._bytes, 0, this._bytes.Length)) > 0)
			{
				int newline = Array.IndexOf(this._bytes, (byte)'\n', 0, read);
				if (newline >= 0)
				{
					return position + newline + 1;
				}

				position += read;
			}

			return position;
		}
	}
}
