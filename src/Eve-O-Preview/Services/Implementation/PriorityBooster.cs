using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using EveOPreview.Services.Interop;

using EveOPreview.Services.Implementation;

namespace EveOPreview.Services
{
	// Raises the scheduling priority of chosen EVE clients the way Process Lasso's foreground boost does:
	// Windows CPU priority class Above Normal.
	// Each row of the priority log carries the time the change began and how long the CPU call took ("cpu 0.1 ms" in the
	// note), so a slow or blocking call shows in the log.
	// OS scheduling only: a client is opened with PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION (the rights
	// EVE-O uses for core affinity) only when its class must change, or when first seen if the ledger lists its pid. A class
	// found raised (not at Normal) by someone else when EVE-O wanted to raise it is left alone and not opened again until the
	// wanted role or state changes, the client leaves, or the setting goes off.
	// Nothing inside any client is read or written, and no input is sent.
	// A persistent ledger (EVE-O-Preview-priority.ledger) records the pid and process creation time (via GetProcessTimes)
	// of clients EVE-O raised itself. Leftovers from a crashed EVE-O run are adopted and restored when no longer wanted;
	// clients raised by hand or by other tools are left alone. The UI thread only posts the wanted state; one background
	// thread applies it.
	public interface IPriorityBooster
	{
		void Update(List<(int Pid, string Title, PriorityBooster.Role Role)> clients);
	}

	public sealed class PriorityBooster : IPriorityBooster
	{
		public enum Role { None, Next, Front }

		private const int ERROR_ACCESS_DENIED = 5;
		private const uint NORMAL_PRIORITY_CLASS = 0x20;
		private const uint ABOVE_NORMAL_PRIORITY_CLASS = 0x8000;

		private sealed class ClientState
		{
			public string Title;
			public bool IsEve;
			public long StartTime;
			public bool LoggedNotOurs;
			// Windows refused the process handle (access denied, such as for an elevated client): not tried again for this
			// process, so it costs no handle call, ledger save or log line at every switch (the state ends with the process)
			public bool OpenDenied;
			public bool Cpu; // raised by us
			// The role for which the CPU class was found not at Normal (raised by someone else) when a raise was wanted:
			// Set doesn't open the client again for that class while the same role and wanted state hold
			public Role? CpuElsewhereFor;
			// Restores in a row that left the class EVE-O raised still raised (a failed read or change): each next Set tries again,
			// up to MaxRestoreTries
			public int RestoreFailures;
			// The class read failed while a raise was wanted: logged once, as each next Set reads again (a put-back's failed reads
			// are logged each, up to MaxRestoreTries)
			public bool LoggedRaiseReadFailure;
		}

		// A restore that failed is tried again at the next update, at most this many tries in all: then the client isn't opened
		// for it again until EVE-O exits (one more try), and its ledger row stays for the next run to take back
		private const int MaxRestoreTries = 3;

		private static readonly CsvLog Log = new CsvLog(DiagnosticLogs.Priority,"time,client,pid,role,cpu,note", "PriorityLog");

		private readonly PriorityLedger _ledger;
		private readonly IProcessControl _processControl;
		// The process names by pid from Windows' list of processes, for the ledger prune at start (ProcessMonitor.ReadProcessList; tests pass
		// a fake list)
		private readonly Func<IReadOnlyDictionary<int, string>> _processList;
		private readonly bool _startThread;
		private readonly Lock _wantedSync = new Lock();
		// Lives for the process, never disposed
		private readonly AutoResetEvent _signal = new AutoResetEvent(false);
		private List<(int Pid, string Title, Role Role)> _wanted;

		// Guarded by itself; used by the background thread and by RestoreAll on exit
		private readonly Dictionary<int, ClientState> _clients = new Dictionary<int, ClientState>();
		private bool _stopped;

		public PriorityBooster(IProcessControl processControl)
			: this(new PriorityLedger(), processControl, true)
		{
		}

		internal PriorityBooster(PriorityLedger ledger, IProcessControl processControl = null, bool startThread = true,
			Func<IReadOnlyDictionary<int, string>> processList = null)
		{
			this._ledger = ledger ?? new PriorityLedger();
			// The ledger's own read and write failures go to the priority log: a ledger never written is why a crashed run's
			// raise isn't taken back
			this._ledger.Log = text => Log.Write(Now() + ",,,,," + CsvLog.Quote(text));
			this._processControl = processControl;
			this._processList = processList ?? ProcessMonitor.ReadProcessList;
			this._startThread = startThread;

			if (startThread)
			{
				new Thread(this.Run) { IsBackground = true, Name = "PriorityBooster" }.Start();

				// Never leave a client raised after EVE-O has gone
				Application.ApplicationExit += (s, e) => this.RestoreAll();
				AppDomain.CurrentDomain.ProcessExit += (s, e) => this.RestoreAll();
				AppDomain.CurrentDomain.UnhandledException += (s, e) => this.RestoreAll();
			}
		}

		// Every client EVE-O shows (EVE or not) with its wanted role; clients missing from the list are put back.
		public void Update(List<(int Pid, string Title, Role Role)> clients)
		{
			if (!this._startThread)
			{
				lock (this._clients)
				{
					if (!this._stopped)
					{
						this.Apply(clients ?? new List<(int Pid, string Title, Role Role)>());
					}
				}
				return;
			}

			lock (this._wantedSync)
			{
				this._wanted = clients;
			}
			this._signal.Set();
		}

		private void Run()
		{
			lock (this._clients)
			{
				this.PruneLedgerAtStart();
			}

			while (true)
			{
				this._signal.WaitOne();

				List<(int Pid, string Title, Role Role)> wanted;
				lock (this._wantedSync)
				{
					wanted = this._wanted;
					this._wanted = null;
				}
				if (wanted == null)
				{
					continue;
				}

				try
				{
					lock (this._clients)
					{
						if (!this._stopped)
						{
							this.Apply(wanted);
						}
					}
				}
				// A process that exited, or a process call Windows refused, while the classes were applied: logged, and the next
				// update is applied as usual
				catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
				{
					Log.Write(Now() + ",,,,," + CsvLog.Quote("error: " + ex.Message));
				}
			}
		}

		internal void PruneLedgerAtStart()
		{
			try
			{
				this._ledger.Load();
				int listed = this._ledger.Count;
				if (listed == 0)
				{
					return;
				}

				// After a restart a pid the ledger lists may belong to another program: only a process the list names as an EVE
				// client is opened
				IReadOnlyDictionary<int, string> names = this._processList();
				bool changed = this._ledger.Prune((pid, recordedStartTime) =>
				{
					if (!names.TryGetValue(pid, out string name) || string.IsNullOrEmpty(name) || !Implementation.ProcessMonitor.IsEveProcessName(name))
					{
						return false;
					}

					IntPtr handle = Kernel32NativeMethods.OpenProcess(Kernel32NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
					if (handle == IntPtr.Zero)
					{
						return false;
					}
					try
					{
						if (Kernel32NativeMethods.GetProcessTimes(handle, out long startTime, out _, out _, out _))
						{
							return startTime == recordedStartTime;
						}
						return false;
					}
					finally
					{
						Kernel32NativeMethods.CloseHandle(handle);
					}
				});

				int kept = this._ledger.Count;
				Log.Write(Now() + ",,,,," + CsvLog.Quote("ledger at start: " + listed + " clients listed, " + (listed - kept) + " gone or another process, " + kept + " kept to take back when seen"));
				if (changed)
				{
					this._ledger.Save();
				}
			}
			// A failed read of the process list during the startup prune: log and continue. The ledger reports its own file
			// failures (PriorityLedger.Log) and doesn't throw them. By the exception's type only: a message can name a folder
			catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
			{
				Log.Write(Now() + ",,,,," + CsvLog.Quote("ledger prune error: "+ ex.GetType().Name));
			}
		}

		internal void Apply(List<(int Pid, string Title, Role Role)> wanted)
		{
			// One entry per process, strongest role wins
			var byPid = new Dictionary<int, (string Title, Role Role)>();
			foreach (var w in wanted)
			{
				if (w.Pid <= 0)
				{
					continue;
				}
				if (!byPid.TryGetValue(w.Pid, out var known) || w.Role > known.Role)
				{
					byPid[w.Pid] = (w.Title, w.Role);
				}
			}

			foreach (var entry in byPid)
			{
				int pid = entry.Key;
				if (!this._clients.TryGetValue(pid, out ClientState client))
				{
					client = new ClientState { Title = entry.Value.Title, IsEve = IsEveClient(pid) };
					this._clients[pid] = client;
					// Opened when first seen only when the ledger lists its pid: a client it doesn't list is opened by Set,
					// and only when its class must change
					if (client.IsEve && this._ledger.Contains(pid))
					{
						this.Adopt(pid, client);
					}
				}
				client.Title = entry.Value.Title;

				if (client.IsEve)
				{
					Role role = entry.Value.Role;
					if (!this.Set(pid, client, role, role != Role.None))
					{
						this._clients.Remove(pid);
					}
				}
			}

			// Clients that closed or are no longer shown
			foreach (int pid in this._clients.Keys.Where(p => !byPid.ContainsKey(p)).ToList())
			{
				ClientState client = this._clients[pid];
				if (client.IsEve && client.Cpu)
				{
					// A restore that failed leaves the client raised: it is kept, so the next update tries again, while its start
					// time is known (Set checks it, so a pid Windows gave to another process is never changed) and under the limit
					if (this.Set(pid, client, Role.None, false) && client.Cpu && client.StartTime != 0
						&& client.RestoreFailures < MaxRestoreTries)
					{
						continue;
					}
				}
				this._clients.Remove(pid);
			}
		}

		// Runs only for a client whose pid the ledger lists. A client already raised when first seen was left behind by an
		// earlier EVE-O run (or, when the start time doesn't match, is a new process on a reused pid raised by another tool):
		// take it over only if the ledger records that pid with that start time, so it goes back to Normal when it is not wanted.
		private void Adopt(int pid, ClientState client)
		{
			IntPtr handle = Kernel32NativeMethods.OpenProcess(Kernel32NativeMethods.PROCESS_SET_INFORMATION | Kernel32NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
			if (handle == IntPtr.Zero)
			{
				return;
			}
			try
			{
				if (Kernel32NativeMethods.GetProcessTimes(handle, out long startTime, out _, out _, out _))
				{
					client.StartTime = startTime;
				}

				uint foundClass = Kernel32NativeMethods.GetPriorityClass(handle);
				if (foundClass == 0)
				{
					// The read failed (0 is no class): the class is unknown, not Normal. The row stays, so a raise an earlier run left
					// behind is still listed, and nothing is taken over or dropped here
					Log.Write(string.Join(",", Now(), CsvLog.Quote(client.Title), pid, "", "", "cpu get failed " + Marshal.GetLastWin32Error() + "; ledger row kept"));
					return;
				}

				bool isCpuRaised = foundClass == ABOVE_NORMAL_PRIORITY_CLASS;

				if (isCpuRaised)
				{
					if (client.StartTime != 0 && this._ledger.TryGet(pid, client.StartTime, out bool wasCpu))
					{
						client.Cpu = wasCpu;
						if (client.Cpu)
						{
							Log.Write(string.Join(",", Now(), CsvLog.Quote(client.Title), pid, "", "AboveNormal", "found raised, taken over"));
						}
						else
						{
							this._ledger.Remove(pid);
							this._ledger.SaveDebounced();
						}
					}
					else
					{
						client.Cpu = false;
						if (!client.LoggedNotOurs)
						{
							client.LoggedNotOurs = true;
							Log.Write(string.Join(",", Now(), CsvLog.Quote(client.Title), pid, "", "AboveNormal", "found raised, not ours, left alone"));
						}
					}
				}
				else
				{
					// Found at Normal: nothing left to take back. The row goes, so a later raise by someone else is never
					// taken for one an earlier EVE-O run left behind
					this._ledger.Remove(pid);
					this._ledger.SaveDebounced();
				}
			}
			finally
			{
				Kernel32NativeMethods.CloseHandle(handle);
			}
		}

		// false: the pid now belongs to another process than the one this state was made for, so nothing was changed and the
		// state is spent; the caller forgets the pid, and a later update sees it as a new client
		private bool Set(int pid, ClientState client, Role role, bool wantCpu)
		{
			// A mark holds only for the role and wanted state it was made for; a change lets the next want check the class once more
			if (client.CpuElsewhereFor != null && (!wantCpu || client.CpuElsewhereFor != role))
			{
				client.CpuElsewhereFor = null;
			}

			bool checkCpu = client.Cpu != wantCpu && client.CpuElsewhereFor == null;
			// A restore that failed MaxRestoreTries times isn't tried again, except once more at exit
			if (client.RestoreFailures >= MaxRestoreTries && !this._stopped)
			{
				checkCpu = checkCpu && wantCpu;
			}
			if (!checkCpu)
			{
				return true;
			}

			if (client.OpenDenied)
			{
				return true;
			}

			// The row's time: when the change began, not when the row is written (the ledger file is saved in between)
			string time = Now();
			IntPtr handle = Kernel32NativeMethods.OpenProcess(Kernel32NativeMethods.PROCESS_SET_INFORMATION | Kernel32NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
			if (handle == IntPtr.Zero)
			{
				int error = Marshal.GetLastWin32Error();
				client.OpenDenied = (error == ERROR_ACCESS_DENIED);
				client.Cpu = false;
				this._ledger.Remove(pid);
				this._ledger.SaveDebounced();
				Log.Write(string.Join(",", time, CsvLog.Quote(client.Title), pid, role, "", "open failed " + error));
				return true;
			}

			// The pid must still be the process this state was made for: one Windows gave to another process since is not
			// ours to change. The state and its ledger row are dropped, and the caller forgets the pid
			bool hasStartTime = Kernel32NativeMethods.GetProcessTimes(handle, out long creation, out _, out _, out _);
			if (client.StartTime == 0 && hasStartTime)
			{
				client.StartTime = creation;
			}
			else if (client.StartTime != 0 && (!hasStartTime || creation != client.StartTime))
			{
				Kernel32NativeMethods.CloseHandle(handle);
				client.Cpu = false;
				this._ledger.Remove(pid);
				this._ledger.SaveDebounced();
				Log.Write(string.Join(",", time, CsvLog.Quote(client.Title), pid, role, "", CsvLog.Quote(hasStartTime ? "another process, left alone" : "start time read failed, left alone")));
				return false;
			}

			string cpu = "", note = "", timing = "";
			bool prevCpu = client.Cpu;
			bool raiseReadFailed = false;

			try
			{
				uint from = wantCpu ? NORMAL_PRIORITY_CLASS : ABOVE_NORMAL_PRIORITY_CLASS;
				uint to = wantCpu ? ABOVE_NORMAL_PRIORITY_CLASS : NORMAL_PRIORITY_CLASS;
				var watch = Stopwatch.StartNew();
				uint current = Kernel32NativeMethods.GetPriorityClass(handle);
				if (current == 0)
				{
					// The read failed (0 is no class): the class is unknown, not changed by someone else. A raise being put back
					// stays tracked, and a wanted raise gets no "elsewhere" mark: the next update tries again
					if (wantCpu)
					{
						raiseReadFailed = true;
					}
					if (!wantCpu || !client.LoggedRaiseReadFailure)
					{
						note += "cpu get failed " + Marshal.GetLastWin32Error() + "; ";
					}
				}
				else if (current != from)
				{
					// Changed by someone else: not ours to touch
					client.Cpu = false;
					if (wantCpu)
					{
						client.CpuElsewhereFor = role;
						note += "cpu left at " + ClassName(current) + "; ";
					}
				}
				else if (Kernel32NativeMethods.SetPriorityClass(handle, to))
				{
					client.Cpu = wantCpu;
					cpu = ClassName(from) + "->" + ClassName(Kernel32NativeMethods.GetPriorityClass(handle));
				}
				else
				{
					note += "cpu set failed " + Marshal.GetLastWin32Error() + "; ";
				}
				timing += "cpu " + Elapsed(watch) + "; ";
			}
			finally
			{
				Kernel32NativeMethods.CloseHandle(handle);
			}

			if (raiseReadFailed)
			{
				client.LoggedRaiseReadFailure = true;
			}

			// A put-back that left the class raised counts towards MaxRestoreTries; one that worked starts the count again
			bool restoringCpu = checkCpu && !wantCpu;
			if (restoringCpu && client.Cpu)
			{
				client.RestoreFailures++;
				if (client.RestoreFailures == MaxRestoreTries)
				{
					note += "restore gave up after " + MaxRestoreTries + " tries; ";
				}
			}
			else if (restoringCpu)
			{
				client.RestoreFailures = 0;
			}

			if (client.Cpu != prevCpu)
			{
				if (client.Cpu)
				{
					if (client.StartTime != 0)
					{
						this._ledger.Record(pid, client.StartTime, client.Cpu);
						this._ledger.SaveDebounced();
					}
				}
				else
				{
					this._ledger.Remove(pid);
					this._ledger.SaveDebounced();
				}
			}

			if (cpu != "" || note != "")
			{
				Log.Write(string.Join(",", time, CsvLog.Quote(client.Title), pid, role, cpu, CsvLog.Quote((note + timing).TrimEnd(' ', ';'))));
			}
			return true;
		}

		// How long the calls of the class change took, for the log: "0.3 ms"
		private static string Elapsed(Stopwatch watch)
		{
			return (watch.ElapsedTicks * 1000.0 / Stopwatch.Frequency).ToString("0.0", CultureInfo.InvariantCulture) + " ms";
		}

		internal void RestoreAll()
		{
			lock (this._clients)
			{
				if (this._stopped)
				{
					return;
				}
				this._stopped = true;
				foreach (var entry in this._clients)
				{
					if (entry.Value.IsEve && entry.Value.Cpu)
					{
						try
						{
							this.Set(entry.Key, entry.Value, Role.None, false);
						}
						catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
						{
							// A process call failing for one client (it exited, or its handle is refused) must not stop the others being put back at exit
						}
					}
				}

				// Each client put back has lost its row; a row stays for a client still raised (a failed restore) and for one
				// the ledger lists that this run hasn't seen, so the next run can take it back
				try
				{
					this._ledger.Save();
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					// A ledger file write failing at exit (file I/O) leaves the old rows, which the next run adopts
				}
			}
		}

		private bool IsEveClient(int pid)
		{
			// Process name from the system process list, the same way EVE-O's process monitor finds clients
			try
			{
				string processName = this._processControl != null
					? this._processControl.GetProcessName(pid)
					: GetProcessNameDirect(pid);

				return !string.IsNullOrEmpty(processName) && Implementation.ProcessMonitor.IsEveProcessName(processName);
			}
			// No process has this pid any more (ArgumentException), it exited before its name was read, or Windows refused the
			// read: treat as a non-EVE client
			catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception)
			{
				return false;
			}
		}

		private static string GetProcessNameDirect(int pid)
		{
			using (var process = System.Diagnostics.Process.GetProcessById(pid))
			{
				return process.ProcessName;
			}
		}

		private static string ClassName(uint priorityClass)
		{
			switch (priorityClass)
			{
				case 0x40: return "Idle";
				case 0x4000: return "BelowNormal";
				case NORMAL_PRIORITY_CLASS: return "Normal";
				case ABOVE_NORMAL_PRIORITY_CLASS: return "AboveNormal";
				case 0x80: return "High";
				case 0x100: return "Realtime";
				default: return "0x" + priorityClass.ToString("X");
			}
		}

		private static string Now()
		{
			return DateTime.Now.ToString("HH:mm:ss.fff");
		}
	}
}
