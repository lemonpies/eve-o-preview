using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;

namespace EveOPreview.UI.Hotkeys
{
	// A CSV file next to the exe, written on a background thread so a slow disk never delays the caller.
	sealed class CsvLog
	{
		// Test seam: used by CsvLogTests, PipeServerTests, and L1 tests to redirect log lines to memory
		internal static Action<string, string> Sink { get; set; }

		internal const long DefaultMaxLogBytes = 10 * 1024 * 1024; // 10 MB

		private readonly string _fileName;
		private readonly string _path;
		// Lives for the process, never disposed
		private readonly BlockingCollection<string> _lines = new BlockingCollection<string>();
		private readonly Func<DateTime> _utcNow;
		private readonly Action<int> _sleep;
		// After a failed write or start-up check no line is written (or queued) until this time (UTC ticks); then the next one is
		// tried again
		private long _retryAtTicks;

		// Every CsvLog of one file takes that file's lock around its file work, so two logs of the same file (the identity log's two,
		// IdentityCsvLog and the launcher route's) never meet in it
		private static readonly ConcurrentDictionary<string, object> FileLocks = new ConcurrentDictionary<string, object>(StringComparer.OrdinalIgnoreCase);
		private readonly object _fileLock;

		// How long writing is skipped after a failed write (an unwritable folder costs one failed write a minute, not one per line)
		internal static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(60);

		// Before that pause a failed line is tried again, after these waits in turn (on the writer thread), so a brief sharing
		// violation (another program reading the file) loses nothing
		internal static readonly int[] RetryBackoffMs = { 100, 300 };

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
			this._path = Path.IsPathRooted(fileName) ? fileName : Path.Combine(AppContext.BaseDirectory, fileName);
			this._fileLock = CsvLog.FileLocks.GetOrAdd(Path.GetFullPath(this._path), _ => new object());
			if (Sink != null)
			{
				return;
			}
			var writer = new Thread(() =>
			{
				// A start-up check that fails (a file another program holds, a folder that can't be written) pauses the log like a
				// failed write, and is made again before the first line after RetryAfter
				bool capped = this.TryCapLog(header, maxBytes);

				foreach (string line in this._lines.GetConsumingEnumerable())
				{
					// Queued before a write failed: dropped, not tried one by one
					if (this.IsWritingStopped)
					{
						continue;
					}
					if (!capped)
					{
						capped = this.TryCapLog(header, maxBytes);
						if (!capped)
						{
							continue;
						}
					}
					bool written = false;
					for (int attempt = 0; !written && (attempt <= CsvLog.RetryBackoffMs.Length); attempt++)
					{
						if (attempt > 0)
						{
							this._sleep(CsvLog.RetryBackoffMs[attempt - 1]);
						}
						try
						{
							if (append != null)
							{
								append(line);
							}
							else
							{
								lock (this._fileLock)
								{
									if (!File.Exists(this._path))
									{
										File.WriteAllText(this._path, header + Environment.NewLine);
									}
									File.AppendAllText(this._path, line + Environment.NewLine);
								}
							}
							written = true;
						}
						catch (Exception)
						{
							// Logging is diagnostic only: tried again after the waits above
						}
					}
					if (!written)
					{
						// Still failing (a folder that can't be written): this log skips its lines for RetryAfter, then tries again
						Interlocked.Exchange(ref this._retryAtTicks, (this._utcNow() + CsvLog.RetryAfter).Ticks);
					}
				}
			}) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = threadName };
			writer.Start();
		}

		// The start-up check under the file's lock; when it fails the log pauses for RetryAfter, as after a failed write
		private bool TryCapLog(string header, long maxBytes)
		{
			bool capped;
			lock (this._fileLock)
			{
				capped = EnsureLogCapped(this._path, header, maxBytes);
			}
			if (!capped)
			{
				Interlocked.Exchange(ref this._retryAtTicks, (this._utcNow() + CsvLog.RetryAfter).Ticks);
			}
			return capped;
		}

		internal static bool EnsureLogCapped(string path, string header, long maxBytes = DefaultMaxLogBytes)
		{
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
					File.WriteAllText(path, header + Environment.NewLine);
					return true;
				}

				// A file written with other columns is moved aside, so every file has one header
				if (File.ReadLines(path).FirstOrDefault() != header)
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
			if (this.IsWritingStopped)
			{
				return;
			}
			var sink = Sink;
			if (sink != null)
			{
				sink(this._fileName, line);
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

	// One CSV line per cycle-key press.
	static class CycleLog
	{
		public const string Header = "key_time,switch_time,button_down_at_key,ms_since_release_at_key,waited_ms,timed_out,presses,from,to,foreground_refused,stack,outcome,queued_ms,switch_ms,target";

		private static readonly CsvLog Log = new CsvLog("EVE-O-Preview-cycle.csv", Header, "CycleLog");

		public static void Write(string line)
		{
			Log.Write(line);
		}

		public static string Quote(string s)
		{
			return CsvLog.Quote(s);
		}
	}

	// The identity log's rows from the character import (counts and event names, never an id); the launcher route writes the
	// same file through its own CsvLog, and the file's lock keeps the two apart
	static class IdentityCsvLog
	{
		public const string FileName = "EVE-O-Preview-identity.csv";
		public const string Header = "time,event,detail";

		private static readonly Lazy<CsvLog> Log = new Lazy<CsvLog>(() => new CsvLog(IdentityCsvLog.FileName, IdentityCsvLog.Header, "IdentityImportLog"));

		public static void Write(string eventName, string detail)
		{
			IdentityCsvLog.Log.Value.Write(string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), eventName, CsvLog.Quote(detail)));
		}
	}
}
