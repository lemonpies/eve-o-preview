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
				EnsureLogCapped(this._path, header, maxBytes);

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
					catch (IOException)
					{
						// Logging is diagnostic only.
					}
				}
			}) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = threadName };
			writer.Start();
		}

		internal static void EnsureLogCapped(string path, string header, long maxBytes = DefaultMaxLogBytes)
		{
			try
			{
				if (!File.Exists(path))
				{
					return;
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
					return;
				}

				// A file written with other columns is moved aside, so every file has one header
				if (File.ReadLines(path).FirstOrDefault() != header)
				{
					File.Move(path, Path.ChangeExtension(path, null) + ".before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
				}
			}
			catch (IOException)
			{
			}
		}

		public void Write(string line)
		{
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
}
