using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Raises the scheduling priority of chosen EVE clients the way Process Lasso's foreground boost does:
	// Windows CPU priority class Above Normal and, for the client in front, GPU scheduling priority class Above Normal.
	// OS scheduling only: each client is opened with PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION
	// (the rights EVE-O already uses for core affinity). Nothing inside any client is read or written, and no input is sent.
	// Only clients at Normal are raised, and only clients raised here are put back, so priorities set by hand or by
	// other tools are left alone. The UI thread only posts the wanted state; one background thread applies it.
	public interface IPriorityBooster
	{
		void Update(List<(int Pid, string Title, PriorityBooster.Role Role)> clients, bool frontGpu);
	}

	public sealed class PriorityBooster : IPriorityBooster
	{
		public enum Role { None, Always, Next, Front }

		private const uint PROCESS_SET_INFORMATION = 0x0200;
		private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
		private const uint NORMAL_PRIORITY_CLASS = 0x20;
		private const uint ABOVE_NORMAL_PRIORITY_CLASS = 0x8000;
		// D3DKMT_SCHEDULINGPRIORITYCLASS
		private const int GPU_NORMAL = 2;
		private const int GPU_ABOVE_NORMAL = 3;

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, uint processId);
		[DllImport("kernel32.dll")]
		private static extern bool CloseHandle(IntPtr handle);
		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern uint GetPriorityClass(IntPtr process);
		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool SetPriorityClass(IntPtr process, uint priorityClass);
		[DllImport("gdi32.dll")]
		private static extern int D3DKMTGetProcessSchedulingPriorityClass(IntPtr process, out int priorityClass);
		[DllImport("gdi32.dll")]
		private static extern int D3DKMTSetProcessSchedulingPriorityClass(IntPtr process, int priorityClass);

		private sealed class ClientState
		{
			public string Title;
			public bool IsEve;
			public bool Cpu; // raised by us
			public bool Gpu; // raised by us
		}

		private static readonly CsvLog Log = new CsvLog("EVE-O-Preview-priority.csv", "time,client,pid,role,cpu,gpu,note", "PriorityLog");

		private readonly object _wantedSync = new object();
		private readonly AutoResetEvent _signal = new AutoResetEvent(false);
		private List<(int Pid, string Title, Role Role)> _wanted;
		private bool _wantedFrontGpu;

		// Guarded by itself; used by the background thread and by RestoreAll on exit
		private readonly Dictionary<int, ClientState> _clients = new Dictionary<int, ClientState>();
		private bool _stopped;

		public PriorityBooster()
		{
			new Thread(this.Run) { IsBackground = true, Name = "PriorityBooster" }.Start();

			// Never leave a client raised after EVE-O has gone
			Application.ApplicationExit += (s, e) => this.RestoreAll();
			AppDomain.CurrentDomain.ProcessExit += (s, e) => this.RestoreAll();
			AppDomain.CurrentDomain.UnhandledException += (s, e) => this.RestoreAll();
		}

		// Every client EVE-O shows (EVE or not) with its wanted role; clients missing from the list are put back.
		public void Update(List<(int Pid, string Title, Role Role)> clients, bool frontGpu)
		{
			lock (this._wantedSync)
			{
				this._wanted = clients;
				this._wantedFrontGpu = frontGpu;
			}
			this._signal.Set();
		}

		private void Run()
		{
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
				catch (Exception ex)
				{
					Log.Write(Now() + ",,,,,," + CsvLog.Quote("error: " + ex.Message));
				}
			}
		}

		private void Apply(List<(int Pid, string Title, Role Role)> wanted, bool frontGpu)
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
					if (client.IsEve)
					{
						this.Adopt(pid, client);
					}
				}
				client.Title = entry.Value.Title;

				if (client.IsEve)
				{
					Role role = entry.Value.Role;
					this.Set(pid, client, role, role != Role.None, frontGpu && role == Role.Front);
				}
			}

			// Clients that closed or are no longer shown
			foreach (int pid in this._clients.Keys.Where(p => !byPid.ContainsKey(p)).ToList())
			{
				ClientState client = this._clients[pid];
				if (client.IsEve && (client.Cpu || client.Gpu))
				{
					this.Set(pid, client, Role.None, false, false);
				}
				this._clients.Remove(pid);
			}
		}

		// A client already raised when first seen was left behind by an earlier EVE-O run (or raised by another tool):
		// take it over, so it goes back to Normal when it is not wanted.
		private void Adopt(int pid, ClientState client)
		{
			IntPtr handle = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
			if (handle == IntPtr.Zero)
			{
				return;
			}
			try
			{
				client.Cpu = GetPriorityClass(handle) == ABOVE_NORMAL_PRIORITY_CLASS;
				client.Gpu = D3DKMTGetProcessSchedulingPriorityClass(handle, out int gpu) == 0 && gpu == GPU_ABOVE_NORMAL;
				if (client.Cpu || client.Gpu)
				{
					Log.Write(string.Join(",", Now(), CsvLog.Quote(client.Title), pid, "", client.Cpu ? "AboveNormal" : "", client.Gpu ? "3" : "", "found raised, taken over"));
				}
			}
			finally
			{
				CloseHandle(handle);
			}
		}

		private void Set(int pid, ClientState client, Role role, bool wantCpu, bool wantGpu)
		{
			if (client.Cpu == wantCpu && client.Gpu == wantGpu)
			{
				return;
			}

			IntPtr handle = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
			if (handle == IntPtr.Zero)
			{
				int error = Marshal.GetLastWin32Error();
				client.Cpu = client.Gpu = false;
				Log.Write(string.Join(",", Now(), CsvLog.Quote(client.Title), pid, role, "", "", "open failed " + error));
				return;
			}

			string cpu = "", gpu = "", note = "";
			try
			{
				if (client.Cpu != wantCpu)
				{
					uint from = wantCpu ? NORMAL_PRIORITY_CLASS : ABOVE_NORMAL_PRIORITY_CLASS;
					uint to = wantCpu ? ABOVE_NORMAL_PRIORITY_CLASS : NORMAL_PRIORITY_CLASS;
					uint current = GetPriorityClass(handle);
					if (current != from)
					{
						// Changed by someone else: not ours to touch
						client.Cpu = false;
						if (wantCpu)
						{
							note += "cpu left at " + ClassName(current) + "; ";
						}
					}
					else if (SetPriorityClass(handle, to))
					{
						client.Cpu = wantCpu;
						cpu = ClassName(from) + "->" + ClassName(GetPriorityClass(handle));
					}
					else
					{
						note += "cpu set failed " + Marshal.GetLastWin32Error() + "; ";
					}
				}

				if (client.Gpu != wantGpu)
				{
					int from = wantGpu ? GPU_NORMAL : GPU_ABOVE_NORMAL;
					int to = wantGpu ? GPU_ABOVE_NORMAL : GPU_NORMAL;
					int status = D3DKMTGetProcessSchedulingPriorityClass(handle, out int current);
					if (status != 0)
					{
						client.Gpu = false;
						note += "gpu get failed 0x" + status.ToString("X") + "; ";
					}
					else if (current != from)
					{
						client.Gpu = false;
						if (wantGpu)
						{
							note += "gpu left at " + current + "; ";
						}
					}
					else if ((status = D3DKMTSetProcessSchedulingPriorityClass(handle, to)) == 0)
					{
						client.Gpu = wantGpu;
						D3DKMTGetProcessSchedulingPriorityClass(handle, out int now);
						gpu = from + "->" + now;
					}
					else
					{
						note += "gpu set failed 0x" + status.ToString("X") + "; ";
					}
				}
			}
			finally
			{
				CloseHandle(handle);
			}

			if (cpu != "" || gpu != "" || note != "")
			{
				Log.Write(string.Join(",", Now(), CsvLog.Quote(client.Title), pid, role, cpu, gpu, CsvLog.Quote(note.TrimEnd(' ', ';'))));
			}
		}

		private void RestoreAll()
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
			}
		}

		private static bool IsEveClient(int pid)
		{
			// Process name from the system process list, the same way EVE-O's process monitor finds clients
			try
			{
				using (var process = System.Diagnostics.Process.GetProcessById(pid))
				{
					return Implementation.ProcessMonitor.IsEveProcessName(process.ProcessName);
				}
			}
			catch
			{
				return false;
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
