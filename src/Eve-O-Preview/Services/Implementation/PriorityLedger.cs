using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EveOPreview.Services.Implementation
{
	public sealed class PriorityLedgerEntry
	{
		public int Pid { get; set; }
		public long StartTime { get; set; }
		public bool Cpu { get; set; }
		public bool Gpu { get; set; }

		public PriorityLedgerEntry()
		{
		}

		public PriorityLedgerEntry(int pid, long startTime, bool cpu, bool gpu)
		{
			this.Pid = pid;
			this.StartTime = startTime;
			this.Cpu = cpu;
			this.Gpu = gpu;
		}
	}

	/// <summary>
	/// Pure class maintaining a persistent ledger of processes and priorities raised by EVE-O Preview.
	/// Contains no Win32 calls.
	/// </summary>
	public sealed class PriorityLedger
	{
		public const string DefaultFileName = "EVE-O-Preview-priority.ledger";

		private readonly string _path;
		private readonly Dictionary<int, PriorityLedgerEntry> _entries = new Dictionary<int, PriorityLedgerEntry>();

		public PriorityLedger(string path = null)
		{
			this._path = !string.IsNullOrWhiteSpace(path)
				? (Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path))
				: Path.Combine(AppContext.BaseDirectory, DefaultFileName);
		}

		public string PathName => this._path;

		public int Count => this._entries.Count;

		public IReadOnlyCollection<PriorityLedgerEntry> Entries => this._entries.Values;

		public bool TryGet(int pid, long startTime, out bool cpu, out bool gpu)
		{
			if (this._entries.TryGetValue(pid, out var entry) && entry.StartTime == startTime)
			{
				cpu = entry.Cpu;
				gpu = entry.Gpu;
				return true;
			}
			cpu = false;
			gpu = false;
			return false;
		}

		public void Record(int pid, long startTime, bool cpu, bool gpu)
		{
			if (!cpu && !gpu)
			{
				this._entries.Remove(pid);
				return;
			}
			this._entries[pid] = new PriorityLedgerEntry(pid, startTime, cpu, gpu);
		}

		public bool Remove(int pid)
		{
			return this._entries.Remove(pid);
		}

		public void Clear()
		{
			this._entries.Clear();
		}

		public bool Prune(Func<int, long, bool> isAliveAndMatches)
		{
			if (isAliveAndMatches == null)
			{
				return false;
			}

			var toRemove = new List<int>();
			foreach (var entry in this._entries.Values)
			{
				if (!isAliveAndMatches(entry.Pid, entry.StartTime))
				{
					toRemove.Add(entry.Pid);
				}
			}

			foreach (var pid in toRemove)
			{
				this._entries.Remove(pid);
			}

			return toRemove.Count > 0;
		}

		public void Load()
		{
			this._entries.Clear();
			try
			{
				if (!File.Exists(this._path))
				{
					return;
				}
				string text = File.ReadAllText(this._path, Encoding.UTF8);
				var loaded = Parse(text);
				foreach (var kvp in loaded)
				{
					this._entries[kvp.Key] = kvp.Value;
				}
			}
			catch (Exception)
			{
				// Corrupt or inaccessible file: start clean, do not throw
				this._entries.Clear();
			}
		}

		public void Save()
		{
			try
			{
				if (this._entries.Count == 0)
				{
					if (File.Exists(this._path))
					{
						File.Delete(this._path);
					}
					string tmp = this._path + ".tmp";
					if (File.Exists(tmp))
					{
						File.Delete(tmp);
					}
					return;
				}

				string dir = Path.GetDirectoryName(this._path);
				if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
				{
					Directory.CreateDirectory(dir);
				}

				string content = Format(this._entries.Values);
				string tempPath = this._path + ".tmp";
				File.WriteAllText(tempPath, content, Encoding.UTF8);

				if (File.Exists(this._path))
				{
					try
					{
						File.Replace(tempPath, this._path, null);
					}
					catch (PlatformNotSupportedException)
					{
						File.Delete(this._path);
						File.Move(tempPath, this._path);
					}
				}
				else
				{
					File.Move(tempPath, this._path);
				}
			}
			catch (Exception)
			{
				// Logging/ledger disk failures are non-fatal
			}
		}

		public static Dictionary<int, PriorityLedgerEntry> Parse(string text)
		{
			var result = new Dictionary<int, PriorityLedgerEntry>();
			if (string.IsNullOrWhiteSpace(text))
			{
				return result;
			}

			using var reader = new StringReader(text);
			string line;
			while ((line = reader.ReadLine()) != null)
			{
				line = line.Trim();
				if (string.IsNullOrEmpty(line) || line.StartsWith("#"))
				{
					continue;
				}

				string[] parts = line.Split(',');
				if (parts.Length < 4)
				{
					continue;
				}

				if (!int.TryParse(parts[0].Trim(), out int pid))
				{
					continue;
				}
				if (!long.TryParse(parts[1].Trim(), out long startTime))
				{
					continue;
				}
				bool cpu = ParseBool(parts[2].Trim());
				bool gpu = ParseBool(parts[3].Trim());

				if (cpu || gpu)
				{
					result[pid] = new PriorityLedgerEntry(pid, startTime, cpu, gpu);
				}
			}

			return result;
		}

		public static string Format(IEnumerable<PriorityLedgerEntry> entries)
		{
			var sb = new StringBuilder();
			if (entries != null)
			{
				foreach (var entry in entries)
				{
					if (entry == null || (!entry.Cpu && !entry.Gpu))
					{
						continue;
					}
					sb.Append(entry.Pid).Append(',')
					  .Append(entry.StartTime).Append(',')
					  .Append(entry.Cpu ? "1" : "0").Append(',')
					  .Append(entry.Gpu ? "1" : "0").AppendLine();
				}
			}
			return sb.ToString();
		}

		private static bool ParseBool(string val)
		{
			if (bool.TryParse(val, out bool b))
			{
				return b;
			}
			if (int.TryParse(val, out int i))
			{
				return i != 0;
			}
			return string.Equals(val, "cpu", StringComparison.OrdinalIgnoreCase) ||
			       string.Equals(val, "gpu", StringComparison.OrdinalIgnoreCase);
		}
	}
}
