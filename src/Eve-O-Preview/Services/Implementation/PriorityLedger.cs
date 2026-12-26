using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Services.Implementation
{
	public sealed class PriorityLedgerEntry
	{
		public int Pid { get; set; }
		public long StartTime { get; set; }
		public bool Cpu { get; set; }

		public PriorityLedgerEntry()
		{
		}

		public PriorityLedgerEntry(int pid, long startTime, bool cpu)
		{
			this.Pid = pid;
			this.StartTime = startTime;
			this.Cpu = cpu;
		}
	}

	/// <summary>
	/// Pure class maintaining a persistent ledger of processes and priorities raised by EVE-O Preview.
	/// Contains no Win32 calls.
	/// </summary>
	public sealed class PriorityLedger : IDisposable
	{
		public const string DefaultFileName = "EVE-O-Preview-priority.ledger";

		// Changed only by MoveTo, under both locks
		private string _path;
		private readonly Dictionary<int, PriorityLedgerEntry> _entries = new Dictionary<int, PriorityLedgerEntry>();
		private readonly Lock _sync = new Lock();
		private readonly Lock _writeSync = new Lock();
		private Timer _debounceTimer;
		private int _saveCount;
		private int _dirtyVersion;
		private int _writtenVersion;
		// A write failed and no write has worked since: the next failure isn't reported again (guarded by _writeSync)
		private bool _saveFailing;
		// The file was there but couldn't be read at Load: its rows (clients an earlier run left raised) aren't in memory, so
		// no write may replace it until it has been read again and merged (guarded by _sync)
		private bool _loadFailed;
		// The pids removed in memory since that failed load: the merge doesn't bring their rows back (guarded by _sync)
		private readonly HashSet<int> _removedSinceFailedLoad = new HashSet<int>();
		// Clear() since that failed load: the merge brings no row back (guarded by _sync)
		private bool _clearedSinceFailedLoad;

		// Test seam: used by PriorityLedgerTests to synchronize with asynchronous writes
		internal Action BeforeWriteHook { get; set; }

		// Where the ledger reports a failed read or write of its file, by the exception's type only (its message can name the
		// user's folder); PriorityBooster writes it to the priority log. null: nowhere
		internal Action<string> Log { get; set; }

		public PriorityLedger(string path = null)
		{
			this._path = !string.IsNullOrWhiteSpace(path)
				? (Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path))
				: PriorityLedger.DefaultPath();
			if (string.IsNullOrWhiteSpace(path))
			{
				PriorityLedger.DefaultPathChanged += this.MoveToDefaultPath;
			}
		}

		// The ledgers made without a path of their own (the running EVE-O's one), told when DefaultPath gives another folder
		private static event Action DefaultPathChanged;

		// The profiles moved next to the exe while EVE-O runs (ConfigurationStorage.EnablePortable): the next start reads the ledger there
		internal static void FollowDefaultPath()
		{
			PriorityLedger.DefaultPathChanged?.Invoke();
		}

		private void MoveToDefaultPath()
		{
			this.MoveTo(PriorityLedger.DefaultPath());
		}

		// The rows go to the new file at once; the old file goes once they are there. A write that fails leaves the old file, and the next
		// save writes the new one
		internal void MoveTo(string path)
		{
			string old;
			lock (this._writeSync)
			{
				// Rows of the old file not read yet come along; while it can't be read it stays where it is, with them in it
				bool read = this.MergeAfterFailedLoad();
				lock (this._sync)
				{
					if (string.Equals(this._path, path, StringComparison.OrdinalIgnoreCase))
					{
						return;
					}

					old = read ? this._path : null;
					this._path = path;
					this._loadFailed = false;
					this._removedSinceFailedLoad.Clear();
					this._clearedSinceFailedLoad = false;
					this._dirtyVersion++;
				}
			}

			this.Save();
			lock (this._writeSync)
			{
				if ((old == null) || this._saveFailing)
				{
					return;
				}

				try
				{
					File.Delete(old);
				}
				// Held by another program, or a folder that refuses it: its rows are in the new file, and a run that reads the old one prunes them
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					this.Report("ledger left in the old folder: " + ex.GetType().Name);
				}
			}
		}

		// The folder of the crash dump and the logs: beside the exe for a portable copy, else the settings' folder in app data, which
		// can be written when the exe's folder (Program Files) can't
		internal static string DefaultPath()
		{
			return Path.Combine(ConfigurationStorage.DiagnosticsDirectory(), DefaultFileName);
		}

		public int Count
		{
			get
			{
				lock (this._sync)
				{
					return this._entries.Count;
				}
			}
		}

		public int SaveCount
		{
			get
			{
				lock (this._sync)
				{
					return this._saveCount;
				}
			}
		}

		public IReadOnlyCollection<PriorityLedgerEntry> Entries
		{
			get
			{
				lock (this._sync)
				{
					return new List<PriorityLedgerEntry>(this._entries.Values);
				}
			}
		}

		public bool TryGet(int pid, long startTime, out bool cpu)
		{
			lock (this._sync)
			{
				if (this._entries.TryGetValue(pid, out var entry) && entry.StartTime == startTime)
				{
					cpu = entry.Cpu;
					return true;
				}
				cpu = false;
				return false;
			}
		}

		// Whether a pid has a record, whatever its start time: PriorityBooster opens a client when first seen only then
		public bool Contains(int pid)
		{
			lock (this._sync)
			{
				return this._entries.ContainsKey(pid);
			}
		}

		public void Record(int pid, long startTime, bool cpu)
		{
			lock (this._sync)
			{
				this._dirtyVersion++;
				if (!cpu)
				{
					this._entries.Remove(pid);
					this.NoteRemoved(pid);
					return;
				}
				this._entries[pid] = new PriorityLedgerEntry(pid, startTime, cpu);
			}
		}

		public bool Remove(int pid)
		{
			lock (this._sync)
			{
				this._dirtyVersion++;
				this.NoteRemoved(pid);
				return this._entries.Remove(pid);
			}
		}

		public void Clear()
		{
			lock (this._sync)
			{
				this._dirtyVersion++;
				this._entries.Clear();
				if (this._loadFailed)
				{
					this._clearedSinceFailedLoad = true;
				}
			}
		}

		// Called under _sync
		private void NoteRemoved(int pid)
		{
			if (this._loadFailed)
			{
				this._removedSinceFailedLoad.Add(pid);
			}
		}

		public bool Prune(Func<int, long, bool> isAliveAndMatches)
		{
			if (isAliveAndMatches == null)
			{
				return false;
			}

			lock (this._sync)
			{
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
					this.NoteRemoved(pid);
				}

				if (toRemove.Count > 0)
				{
					this._dirtyVersion++;
					return true;
				}

				return false;
			}
		}

		public void Load()
		{
			string failure = null;
			lock (this._sync)
			{
				this._entries.Clear();
				this._loadFailed = false;
				this._removedSinceFailedLoad.Clear();
				this._clearedSinceFailedLoad = false;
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
					this._dirtyVersion++;
					this._writtenVersion = this._dirtyVersion;
				}
				catch (Exception ex)
				{
					// Corrupt or inaccessible file (another program holds it): start clean, do not throw; reported below, outside
					// the lock. Its rows are merged before the first write (SaveInternal), so they aren't written over
					this._entries.Clear();
					this._loadFailed = true;
					failure = ex.GetType().Name;
				}
			}

			if (failure != null)
			{
				this.Report("ledger load failed: " + failure);
			}
		}

		public void SaveDebounced(int delayMs = 100)
		{
			lock (this._sync)
			{
				this._dirtyVersion++;
				if (this._debounceTimer == null)
				{
					this._debounceTimer = new Timer(this.OnDebounceTimer, null, delayMs, Timeout.Infinite);
				}
				else
				{
					this._debounceTimer.Change(delayMs, Timeout.Infinite);
				}
			}
		}

		private void OnDebounceTimer(object state)
		{
			lock (this._sync)
			{
				this._debounceTimer?.Dispose();
				this._debounceTimer = null;
				if (this._dirtyVersion <= this._writtenVersion)
				{
					return;
				}
			}

			this.SaveInternal();
		}

		private void CancelDebounce()
		{
			Timer timer;
			lock (this._sync)
			{
				timer = this._debounceTimer;
				this._debounceTimer = null;
			}

			if (timer != null)
			{
				using (var waitHandle = new ManualResetEvent(false))
				{
					if (timer.Dispose(waitHandle))
					{
						waitHandle.WaitOne();
					}
				}
			}
		}

		public void Save()
		{
			this.CancelDebounce();
			this.SaveInternal();
		}

		private void SaveInternal()
		{
			lock (this._writeSync)
			{
				string content;
				bool isEmpty;
				int version;

				if (!this.MergeAfterFailedLoad())
				{
					return;
				}

				lock (this._sync)
				{
					if (this._dirtyVersion <= this._writtenVersion)
					{
						return;
					}

					version = this._dirtyVersion;
					isEmpty = this._entries.Count == 0;
					content = isEmpty ? null : Format(this._entries.Values);
					this._saveCount++;
				}

				try
				{
					this.BeforeWriteHook?.Invoke();

					if (isEmpty)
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
						lock (this._sync)
						{
							if (version > this._writtenVersion)
							{
								this._writtenVersion = version;
							}
						}
						this._saveFailing = false;
						return;
					}

					string dir = Path.GetDirectoryName(this._path);
					if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
					{
						Directory.CreateDirectory(dir);
					}

					AtomicFile.WriteAllText(this._path, content, Encoding.UTF8);

					lock (this._sync)
					{
						if (version > this._writtenVersion)
						{
							this._writtenVersion = version;
						}
					}
					this._saveFailing = false;
				}
				catch (Exception ex)
				{
					// Logging/ledger disk failures are non-fatal (a read-only folder, a file another program holds): reported
					// once per run of failed writes, so a raise the next run can't take back shows in the priority log
					if (!this._saveFailing)
					{
						this._saveFailing = true;
						this.Report("ledger save failed: " + ex.GetType().Name);
					}
				}

			}
		}

		// After a failed Load (called under _writeSync): reads the file again and adds its rows for the pids not in memory and
		// not removed since. false while it still can't be read: then nothing is written or deleted over the rows of clients an
		// earlier run left raised, and the next save tries again
		private bool MergeAfterFailedLoad()
		{
			lock (this._sync)
			{
				if (!this._loadFailed)
				{
					return true;
				}
			}

			Dictionary<int, PriorityLedgerEntry> fromFile;
			try
			{
				fromFile = File.Exists(this._path)
					? Parse(File.ReadAllText(this._path, Encoding.UTF8))
					: new Dictionary<int, PriorityLedgerEntry>();
			}
			catch (Exception ex)
			{
				// Still held by another program or not readable: no write this time. Reported once per run of failed saves
				if (!this._saveFailing)
				{
					this._saveFailing = true;
					this.Report("ledger save held back, the file can't be read: " + ex.GetType().Name);
				}
				return false;
			}

			lock (this._sync)
			{
				if (!this._clearedSinceFailedLoad)
				{
					foreach (var row in fromFile.Values)
					{
						if (!this._entries.ContainsKey(row.Pid) && !this._removedSinceFailedLoad.Contains(row.Pid))
						{
							this._entries[row.Pid] = row;
						}
					}
				}
				this._loadFailed = false;
				this._removedSinceFailedLoad.Clear();
				this._clearedSinceFailedLoad = false;
			}
			return true;
		}

		private void Report(string text)
		{
			try
			{
				this.Log?.Invoke(text);
			}
			// The log is diagnostic only: a failing one must not end the debounce timer's thread or the caller's save
			catch (Exception)
			{
			}
		}

		public void Dispose()
		{
			PriorityLedger.DefaultPathChanged -= this.MoveToDefaultPath;
			this.CancelDebounce();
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
				if (parts.Length < 3)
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

				if (cpu)
				{
					result[pid] = new PriorityLedgerEntry(pid, startTime, cpu);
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
					if (entry == null || !entry.Cpu)
					{
						continue;
					}
					sb.Append(entry.Pid).Append(',')
					  .Append(entry.StartTime).Append(',')
					  .Append(entry.Cpu ? "1" : "0").AppendLine();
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
			return string.Equals(val, "cpu", StringComparison.OrdinalIgnoreCase);
		}
	}
}
