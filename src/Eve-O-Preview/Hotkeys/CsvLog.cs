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
		internal static Action<string, string> Sink { get; set; }

		internal const long DefaultMaxLogBytes = 10 * 1024 * 1024; // 10 MB

		private readonly string _fileName;
		private readonly string _path;
		private readonly BlockingCollection<string> _lines = new BlockingCollection<string>();
		private volatile bool _stopped;

		internal bool IsWritingStopped => this._stopped;

		public CsvLog(string fileName, string header, string threadName)
			: this(fileName, header, threadName, DefaultMaxLogBytes)
		{
		}

		internal CsvLog(string fileName, string header, string threadName, long maxBytes)
		{
			this._fileName = fileName;
			this._path = Path.IsPathRooted(fileName) ? fileName : Path.Combine(AppContext.BaseDirectory, fileName);
			if (Sink != null)
			{
				return;
			}
			var writer = new Thread(() =>
			{
				if (!EnsureLogCapped(this._path, header, maxBytes))
				{
					this._stopped = true;
					return;
				}

				foreach (string line in this._lines.GetConsumingEnumerable())
				{
					try
					{
						if (!File.Exists(this._path))
						{
							File.WriteAllText(this._path, header + Environment.NewLine);
						}
						File.AppendAllText(this._path, line + Environment.NewLine);
					}
					catch (Exception)
					{
						// Logging is diagnostic only; stop writing that log after its first failure
						this._stopped = true;
						break;
					}
				}
			}) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = threadName };
			writer.Start();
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
			catch (Exception)
			{
				return false;
			}
		}

		public void Write(string line)
		{
			if (this._stopped)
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

		public static string Quote(string s)
		{
			return "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
		}
	}

	// One CSV line per cycle-key press.
	static class CycleLog
	{
		private static readonly CsvLog Log = new CsvLog("EVE-O-Preview-cycle.csv",
			"key_time,switch_time,button_down_at_key,ms_since_release_at_key,waited_ms,timed_out,presses,from,to,foreground_refused,stack,outcome", "CycleLog");

		public static void Write(string line)
		{
			Log.Write(line);
		}

		public static string Quote(string s)
		{
			return CsvLog.Quote(s);
		}
	}
}
