using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using EveOPreview.Services.Interop;

using EveOPreview.Services.Implementation;

namespace EveOPreview.Services
{
	// Raises the scheduling priority of chosen EVE clients the way Process Lasso's foreground boost does:
	// Windows CPU priority class Above Normal and, for the client in front when asked (ThumbnailManager asks only for a client
	// on the primary monitor, see UpdatePriorityBoost), GPU scheduling priority class Above Normal.
	// Each row of the priority log carries the time the change began and how long the CPU and GPU calls took ("cpu 0.1 ms;
	// gpu 0.2 ms" in the note), so a slow or blocking call shows in the log.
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
		void Update(List<(int Pid, string Title, PriorityBooster.Role Role)> clients, bool frontGpu);
	}

	public sealed class PriorityBooster : IPriorityBooster
	{
		public enum Role { None, Next, Front }

		private const int ERROR_ACCESS_DENIED = 5;
		private const uint PROCESS_SET_INFORMATION = 0x0200;
		private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
		private const uint NORMAL_PRIORITY_CLASS = 0x20;
		private const uint ABOVE_NORMAL_PRIORITY_CLASS = 0x8000;
		// D3DKMT_SCHEDULINGPRIORITYCLASS
		private const int GPU_NORMAL = 2;
		private const int GPU_ABOVE_NORMAL = 3;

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
			public bool Gpu; // raised by us
			// The role for which the CPU / GPU class was found not at Normal (raised by someone else) when a raise was wanted:
			// Set doesn't open the client again for that class while the same role and wanted state hold
			public Role? CpuElsewhereFor;
			public Role? GpuElsewhereFor;
			// Restores in a row that left a class EVE-O raised still raised (a failed read or change): each next Set tries again,
			// up to MaxRestoreTries
			public int RestoreFailures;
			// A class read failed while a raise was wanted: logged once, as each next Set reads again (a put-back's failed reads
			// are logged each, up to MaxRestoreTries)
			public bool LoggedRaiseReadFailure;
		}

		// A restore that failed is tried again at the next update, at most this many tries in all: then the client isn't opened
		// for it again until EVE-O exits (one more try), and its ledger row stays for the next run to take back
		private const int MaxRestoreTries = 3;

		private static readonly CsvLog Log = new CsvLog("EVE-O-Preview-priority.csv", "time,client,pid,role,cpu,gpu,note", "PriorityLog");

		private readonly PriorityLedger _ledger;
		private readonly IProcessControl _processControl;
		// The process names by pid from Windows' list of processes, for the ledger prune at start (ReadProcessList; tests pass
		// a fake list)
		private readonly Func<IReadOnlyDictionary<int, string>> _processList;
		private readonly bool _startThread;
		private readonly Lock _wantedSync = new Lock();
		// Lives for the process, never disposed
		private readonly AutoResetEvent _signal = new AutoResetEvent(false);
		private List<(int Pid, string Title, Role Role)> _wanted;
		private bool _wantedFrontGpu;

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
			this._ledger.Log = text => Log.Write(Now() + ",,,,,," + CsvLog.Quote(text));
			this._processControl = processControl;
			this._processList = processList ?? ReadProcessList;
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
		public void Update(List<(int Pid, string Title, Role Role)> clients, bool frontGpu)
		{
			if (!this._startThread)
			{
				lock (this._clients)
				{
					if (!this._stopped)
					{
						this.Apply(clients ?? new List<(int Pid, string Title, Role Role)>(), frontGpu);
					}
				}
				return;
			}

			lock (this._wantedSync)
			{
				this._wanted = clients;
				this._wantedFrontGpu = frontGpu;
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
				bool frontGpu;
				lock (this._wantedSync)
				{
					wanted = this._wanted;
					frontGpu = this._wantedFrontGpu;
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
							this.Apply(wanted, frontGpu);
						}
					}
				}
				// Process exited or access denied during priority/affinity application: log and continue
				catch (Exception ex)
				{
					Log.Write(Now() + ",,,,,," + CsvLog.Quote("error: " + ex.Message));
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

					IntPtr handle = Kernel32NativeMethods.OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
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
				Log.Write(Now() + ",,,,,," + CsvLog.Quote("ledger at start: " + listed + " clients listed, " + (listed - kept) + " gone or another process, " + kept + " kept to take back when seen"));
				if (changed)
				{
					this._ledger.Save();
				}
			}
			// A failed read of the process list during the startup prune: log and continue. The ledger reports its own file
			// failures (PriorityLedger.Log) and doesn't throw them. By the exception's type only: a message can name a folder
			catch (Exception ex)
			{
				Log.Write(Now() + ",,,,,," + CsvLog.Quote("ledger prune error: " + ex.GetType().Name));
			}
		}

		internal void Apply(List<(int Pid, string Title, Role Role)> wanted, bool frontGpu)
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
					if (!this.Set(pid, client, role, role != Role.None, frontGpu && role == Role.Front))
					{
						this._clients.Remove(pid);
					}
				}
			}

			// Clients that closed or are no longer shown
			foreach (int pid in this._clients.Keys.Where(p => !byPid.ContainsKey(p)).ToList())
			{
				ClientState client = this._clients[pid];
				if (client.IsEve && (client.Cpu || client.Gpu))
				{
					// A restore that failed leaves the client raised: it is kept, so the next update tries again, while its start
					// time is known (Set checks it, so a pid Windows gave to another process is never changed) and under the limit
					if (this.Set(pid, client, Role.None, false, false) && (client.Cpu || client.Gpu) && client.StartTime != 0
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
			IntPtr handle = Kernel32NativeMethods.OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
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

				bool isCpuRaised = Kernel32NativeMethods.GetPriorityClass(handle) == ABOVE_NORMAL_PRIORITY_CLASS;
				bool isGpuRaised = Gdi32NativeMethods.D3DKMTGetProcessSchedulingPriorityClass(handle, out int gpu) == 0 && gpu == GPU_ABOVE_NORMAL;

				if (isCpuRaised || isGpuRaised)
				{
					if (client.StartTime != 0 && this._ledger.TryGet(pid, client.StartTime, out bool wasCpu, out bool wasGpu))
					{
						client.Cpu = isCpuRaised && wasCpu;
						client.Gpu = isGpuRaised && wasGpu;
						if (client.Cpu || client.Gpu)
						{
							Log.Write(string.Join(",", Now(), CsvLog.Quote(client.Title), pid, "", client.Cpu ? "AboveNormal" : "", client.Gpu ? "3" : "", "found raised, taken over"));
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
						client.Gpu = false;
						if (!client.LoggedNotOurs)
						{
							client.LoggedNotOurs = true;
							Log.Write(string.Join(",", Now(), CsvLog.Quote(client.Title), pid, "", isCpuRaised ? "AboveNormal" : "", isGpuRaised ? "3" : "", "found raised, not ours, left alone"));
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
		private bool Set(int pid, ClientState client, Role role, bool wantCpu, bool wantGpu)
		{
			// A mark holds only for the role and wanted state it was made for; a change lets the next want check the class once more
			if (client.CpuElsewhereFor != null && (!wantCpu || client.CpuElsewhereFor != role))
			{
				client.CpuElsewhereFor = null;
			}
			if (client.GpuElsewhereFor != null && (!wantGpu || client.GpuElsewhereFor != role))
			{
				client.GpuElsewhereFor = null;
			}

			bool checkCpu = client.Cpu != wantCpu && client.CpuElsewhereFor == null;
			bool checkGpu = client.Gpu != wantGpu && client.GpuElsewhereFor == null;
			// A restore that failed MaxRestoreTries times isn't tried again, except once more at exit
			if (client.RestoreFailures >= MaxRestoreTries && !this._stopped)
			{
				checkCpu = checkCpu && wantCpu;
				checkGpu = checkGpu && wantGpu;
			}
			if (!checkCpu && !checkGpu)
			{
				return true;
			}

			if (client.OpenDenied)
			{
				return true;
			}

			// The row's time: when the change began, not when the row is written (the ledger file is saved in between)
			string time = Now();
			IntPtr handle = Kernel32NativeMethods.OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
			if (handle == IntPtr.Zero)
			{
				int error = Marshal.GetLastWin32Error();
				client.OpenDenied = (error == ERROR_ACCESS_DENIED);
				client.Cpu = client.Gpu = false;
				this._ledger.Remove(pid);
				this._ledger.SaveDebounced();
				Log.Write(string.Join(",", time, CsvLog.Quote(client.Title), pid, role, "", "", "open failed " + error));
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
				client.Cpu = client.Gpu = false;
				this._ledger.Remove(pid);
				this._ledger.SaveDebounced();
				Log.Write(string.Join(",", time, CsvLog.Quote(client.Title), pid, role, "", "", CsvLog.Quote(hasStartTime ? "another process, left alone" : "start time read failed, left alone")));
				return false;
			}

			string cpu = "", gpu = "", note = "", timing = "";
			bool prevCpu = client.Cpu;
			bool prevGpu = client.Gpu;
			bool raiseReadFailed = false;

			try
			{
				if (checkCpu)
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

				if (checkGpu)
				{
					int from = wantGpu ? GPU_NORMAL : GPU_ABOVE_NORMAL;
					int to = wantGpu ? GPU_ABOVE_NORMAL : GPU_NORMAL;
					var watch = Stopwatch.StartNew();
					int status = Gdi32NativeMethods.D3DKMTGetProcessSchedulingPriorityClass(handle, out int current);
					if (status != 0)
					{
						// As for the CPU class: unknown, not changed by someone else. A raise being put back stays tracked (a
						// driver reset or a lost device can fail the read), and a wanted raise gets no mark
						if (wantGpu)
						{
							raiseReadFailed = true;
						}
						if (!wantGpu || !client.LoggedRaiseReadFailure)
						{
							note += "gpu get failed 0x" + status.ToString("X") + "; ";
						}
					}
					else if (current != from)
					{
						client.Gpu = false;
						if (wantGpu)
						{
							client.GpuElsewhereFor = role;
							note += "gpu left at " + current + "; ";
						}
					}
					else if ((status = Gdi32NativeMethods.D3DKMTSetProcessSchedulingPriorityClass(handle, to)) == 0)
					{
						client.Gpu = wantGpu;
						Gdi32NativeMethods.D3DKMTGetProcessSchedulingPriorityClass(handle, out int now);
						gpu = from + "->" + now;
					}
					else
					{
						note += "gpu set failed 0x" + status.ToString("X") + "; ";
					}
					timing += "gpu " + Elapsed(watch) + "; ";
				}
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
			bool restoringGpu = checkGpu && !wantGpu;
			if ((restoringCpu && client.Cpu) || (restoringGpu && client.Gpu))
			{
				client.RestoreFailures++;
				if (client.RestoreFailures == MaxRestoreTries)
				{
					note += "restore gave up after " + MaxRestoreTries + " tries; ";
				}
			}
			else if (restoringCpu || restoringGpu)
			{
				client.RestoreFailures = 0;
			}

			if (client.Cpu != prevCpu || client.Gpu != prevGpu)
			{
				if (client.Cpu || client.Gpu)
				{
					if (client.StartTime != 0)
					{
						this._ledger.Record(pid, client.StartTime, client.Cpu, client.Gpu);
						this._ledger.SaveDebounced();
					}
				}
				else
				{
					this._ledger.Remove(pid);
					this._ledger.SaveDebounced();
				}
			}

			if (cpu != "" || gpu != "" || note != "")
			{
				Log.Write(string.Join(",", time, CsvLog.Quote(client.Title), pid, role, cpu, gpu, CsvLog.Quote((note + timing).TrimEnd(' ', ';'))));
			}
			return true;
		}

		// How long the calls of one class change took, for the log: "0.3 ms"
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
					if (entry.Value.IsEve && (entry.Value.Cpu || entry.Value.Gpu))
					{
						try
						{
							this.Set(entry.Key, entry.Value, Role.None, false, false);
						}
						catch
						{
							// Best effort while shutting down
						}
					}
				}

				// Each client put back has lost its row; a row stays for a client still raised (a failed restore) and for one
				// the ledger lists that this run hasn't seen, so the next run can take it back
				try
				{
					this._ledger.Save();
				}
				catch
				{
					// Best effort while shutting down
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
			// Process exited or PID no longer valid: treat as non-EVE client
			catch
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

		// The names by pid from Windows' list of processes: one read of the list, no handle opened per process. Every Process
		// is disposed at the end of the read, and only its id and name are used
		private static IReadOnlyDictionary<int, string> ReadProcessList()
		{
			var names = new Dictionary<int, string>();
			Process[] processes = Process.GetProcesses();
			try
			{
				foreach (Process process in processes)
				{
					names[process.Id] = process.ProcessName;
				}
			}
			finally
			{
				foreach (Process process in processes)
				{
					process.Dispose();
				}
			}
			return names;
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
