using EveOPreview.Configuration;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;

namespace EveOPreview.Services.Implementation
{
	sealed class ProcessMonitor : IProcessMonitor
	{
		#region Private constants
		private const string CURRENT_PROCESS_NAME = "EVE-BridgeView";
		#endregion

		// EVE's process name, as the system process list gives it (the default ExecutablesToPreview names it too). A build
		// for the test suite replaces both with the test client's, so it treats the test clients as EVE clients here too
		internal const string EVE_PROCESS_NAME = EveProcess.Name;

		#region Private fields
		private readonly IDictionary<IntPtr, string> _processCache;
		// The process each cached window belonged to when it was last reported
		private readonly IDictionary<IntPtr, int> _processIds = new Dictionary<IntPtr, int>(512);
		// The cached windows that are EVE clients' (a removed one is told so, for the vanish grace)
		private readonly HashSet<IntPtr> _eveWindows = new HashSet<IntPtr>();
		private ProcessInfo _currentProcessInfo;
		private readonly IThumbnailConfiguration _configuration;
		private readonly Func<IReadOnlyList<string>, IEnumerable<Process>> _processesByNames;
		#endregion

		public ProcessMonitor(IThumbnailConfiguration configuration)
			: this(configuration, ProcessMonitor.GetProcessesForNames)
		{
		}

		internal ProcessMonitor(IThumbnailConfiguration configuration, Func<string, Process[]> processesByName)
			: this(configuration, names => ProcessMonitor.YieldProcesses(names, processesByName))
		{
		}

		internal ProcessMonitor(IThumbnailConfiguration configuration, Func<IReadOnlyList<string>, IEnumerable<Process>> processesByNames)
		{
			this._processCache = new Dictionary<IntPtr, string>(512);
			this._configuration = configuration;
			this._processesByNames = processesByNames;

			// This field cannot be initialized properly in constructor
			// At the moment this code is executed the main application window is not yet initialized
			this._currentProcessInfo = new ProcessInfo(IntPtr.Zero, "", 0);
		}

		private static IEnumerable<Process> YieldProcesses(IReadOnlyList<string> names, Func<string, Process[]> processesByName)
		{
			foreach (string name in names)
			{
				foreach (Process process in processesByName(name))
				{
					yield return process;
				}
			}
		}

		// Takes one process snapshot for all configured executable names, disposing all unneeded processes immediately
		private static IEnumerable<Process> GetProcessesForNames(IReadOnlyList<string> names)
		{
			if (names == null || names.Count == 0)
			{
				return Array.Empty<Process>();
			}

			Process[] all = Process.GetProcesses();
			List<Process> matches = new List<Process>();
			HashSet<string> targetNames = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);

			foreach (Process p in all)
			{
				try
				{
					if (targetNames.Contains(p.ProcessName))
					{
						matches.Add(p);
						continue;
					}
				}
				catch
				{
					// A process that exited while reading its name
				}

				p.Dispose();
			}

			return matches;
		}

		// Test seam: used by ProcessMonitorLookupTests to override EVE process name matching
		internal static Func<string, bool> IsEveProcessNameOverride { get; set; }

		// An EVE client, not another program's window previewed through ExecutablesToPreview (such as a browser)
		internal static bool IsEveProcessName(string processName)
		{
			if (ProcessMonitor.IsEveProcessNameOverride != null)
			{
				return ProcessMonitor.IsEveProcessNameOverride(processName);
			}

			return string.Equals(processName, ProcessMonitor.EVE_PROCESS_NAME, StringComparison.OrdinalIgnoreCase);
		}

		private bool IsMonitoredProcess(string processName)
		{
			// This is a possible extension point
			return _configuration.IsExecutableToPreview(processName);
		}

		// The names ExecutablesToPreview lists (EVE's among them: the default list names it, and a build for the test suite
		// replaces it with the test client's), each once. A name no process has, or one the list holds twice, adds nothing
		internal IReadOnlyList<string> GetExecutableNames()
		{
			List<string> names = new List<string>();
			foreach (string name in this._configuration.GetExecutablesToPreview())
			{
				if (!string.IsNullOrEmpty(name) && !names.Contains(name, StringComparer.OrdinalIgnoreCase))
				{
					names.Add(name);
				}
			}

			return names;
		}

		private static ProcessInfo GetCurrentProcessInfo()
		{
			using (var currentProcess = Process.GetCurrentProcess())
			{
				return new ProcessInfo(currentProcess.MainWindowHandle, currentProcess.MainWindowTitle, currentProcess.Id);
			}
		}

		// The EVE client processes that had no main window at the last GetUpdatedProcesses (they are still starting)
		public IReadOnlyCollection<int> EveProcessesWithoutWindow { get; private set; } = new List<int>();

		// See IProcessMonitor
		public IReadOnlyList<(IntPtr Handle, bool IsTopMost, bool IsCloaked)> OtherProgramWindows { get; private set; } = new List<(IntPtr Handle, bool IsTopMost, bool IsCloaked)>();

		public ProcessInfo GetMainProcess()
		{
			if (this._currentProcessInfo.Handle == IntPtr.Zero)
			{
				var processInfo = ProcessMonitor.GetCurrentProcessInfo();

				// Are we initialized yet?
				if (processInfo.Title != "")
				{
					this._currentProcessInfo = processInfo;
				}
			}

			return this._currentProcessInfo;
		}

		public ICollection<ProcessInfo> GetAllProcesses()
		{
			ICollection<ProcessInfo> result = new List<ProcessInfo>(this._processCache.Count);

			foreach (KeyValuePair<IntPtr, string> entry in this._processCache)
			{
				result.Add(new ProcessInfo(entry.Key, entry.Value, 0));
			}

			return result;
		}

		public void GetUpdatedProcesses(out ICollection<ProcessInfo> addedProcesses, out ICollection<ProcessInfo> updatedProcesses, out ICollection<ProcessInfo> removedProcesses)
		{
			addedProcesses = new List<ProcessInfo>(16);
			updatedProcesses = new List<ProcessInfo>(16);
			removedProcesses = new List<ProcessInfo>(16);

			IList<IntPtr> knownProcesses = new List<IntPtr>(this._processCache.Keys);
			List<int> withoutWindow = new List<int>();

			// The listed programs' processes, and their windows from one pass over the top-level windows (see
			// GetTopLevelWindows). An EVE client has one window (see EveWindowOf); of another program every window is reported
			List<(Process Process, string Name, bool IsEve)> monitored = new List<(Process Process, string Name, bool IsEve)>();
			HashSet<int> allMonitoredProcesses = new HashSet<int>();
			HashSet<int> eveProcessIds = new HashSet<int>();
			List<(IntPtr Handle, bool IsTopMost, bool IsCloaked)> otherWindows = new List<(IntPtr Handle, bool IsTopMost, bool IsCloaked)>();
			// Only the listed programs' processes are looked up, by name, not every process of the PC. Every process object
			// that comes back is disposed at the end, whether it is kept or not
			List<Process> found = new List<Process>();
			try
			{
				IReadOnlyList<string> executables = this.GetExecutableNames();
				foreach (Process process in this._processesByNames(executables))
				{
					found.Add(process);
					string processName = process.ProcessName;

					if (!this.IsMonitoredProcess(processName))
					{
						continue;
					}

					bool isEve = ProcessMonitor.IsEveProcessName(processName);
					monitored.Add((process, processName, isEve));
					allMonitoredProcesses.Add(process.Id);
					if (isEve)
					{
						eveProcessIds.Add(process.Id);
					}
				}

				Dictionary<int, List<(IntPtr Handle, string Title, bool IsOverlayStyle)>> windows = (allMonitoredProcesses.Count > 0)
					? ProcessMonitor.GetTopLevelWindows(allMonitoredProcesses, eveProcessIds, otherWindows, this.IsListed)
					: new Dictionary<int, List<(IntPtr Handle, string Title, bool IsOverlayStyle)>>();

				foreach ((Process process, string processName, bool isEve) in monitored)
				{
					int Id = process.Id;

					if (windows.TryGetValue(Id, out List<(IntPtr Handle, string Title, bool IsOverlayStyle)> list) && list.Count > 0)
					{
						foreach ((IntPtr handle, string title, _) in isEve ? new List<(IntPtr Handle, string Title, bool IsOverlayStyle)> { this.EveWindowOf(list) } : list)
						{
							this.Report(handle, ProcessMonitor.PlainTitle(title), Id, isEve, processName, addedProcesses, updatedProcesses, knownProcesses);
						}
					}
					else if (isEve)
					{
						// Only the id, from the process object already at hand (nothing is asked of Windows for it): the
						// launch-line route counts these processes in a burst of launches (see EveProcessesWithoutWindow)
						withoutWindow.Add(Id);
					}
				}
			}
			finally
			{
				foreach (Process process in found)
				{
					process.Dispose();
				}
			}

			this.OtherProgramWindows = otherWindows;
			this.EveProcessesWithoutWindow = withoutWindow;
			this.CollectRemoved(knownProcesses, new HashSet<int>(withoutWindow), removedProcesses);
		}

		// A window the last scan reported, still of the same process (Windows gives a closed window's handle to others)
		private bool IsListed(IntPtr window, int processId)
		{
			return this._processIds.TryGetValue(window, out int listedProcessId) && (listedProcessId == processId);
		}

		// An EVE client's window among its process's candidates (top of the z-order first). An overlay drawing from inside
		// that process can put a window over the client's, so the top one is taken only when no other rule finds one, as
		// for a client still starting, with no title yet
		private (IntPtr Handle, string Title, bool IsOverlayStyle) EveWindowOf(List<(IntPtr Handle, string Title, bool IsOverlayStyle)> windows)
		{
			// OrderBy is stable: the top one of the best rank
			return windows.OrderBy(this.EveWindowRank).First();
		}

		// Lower is better: a client's title, then a window already known; in each, a plain window before an overlay-styled one
		private int EveWindowRank((IntPtr Handle, string Title, bool IsOverlayStyle) window)
		{
			int overlay = window.IsOverlayStyle ? 1 : 0;
			if (WindowIdentity.LooksLikeEve(ProcessMonitor.PlainTitle(window.Title)))
			{
				return overlay;
			}

			return this._eveWindows.Contains(window.Handle) ? 2 + overlay : 4;
		}

		// The cached windows that were not found this round are closed. An EVE client window whose process is still running
		// but had no main window at this scan (withoutWindow) is told so (MainWindowLost): the consumer gives it a moment to
		// come back (see VanishGrace). Another program's window, and an EVE window whose process is gone or has another main
		// window, are closed
		internal void CollectRemoved(IList<IntPtr> knownProcesses, ISet<int> withoutWindow, ICollection<ProcessInfo> removedProcesses)
		{
			foreach (IntPtr index in knownProcesses)
			{
				string title = this._processCache[index];
				this._processIds.TryGetValue(index, out int processId);
				bool isEve = this._eveWindows.Contains(index);
				bool lost = isEve && (processId != 0) && withoutWindow.Contains(processId);
				removedProcesses.Add(new ProcessInfo(index, title, processId, isEve, null, lost));
				this._processCache.Remove(index);
				this._processIds.Remove(index);
				this._eveWindows.Remove(index);
			}
		}

		// A window seen this round: new, retitled, or known as it was
		internal void Report(IntPtr handle, string title, int processId, bool isEve, string processName,
			ICollection<ProcessInfo> addedProcesses, ICollection<ProcessInfo> updatedProcesses, IList<IntPtr> knownProcesses)
		{
			this._processCache.TryGetValue(handle, out string cachedTitle);

			if (cachedTitle == null)
			{
				// This is a new process in the list
				this._processCache.Add(handle, title);
				this._processIds[handle] = processId;
				this.NoteKind(handle, isEve);
				addedProcesses.Add(new ProcessInfo(handle, title, processId, isEve, processName));
			}
			else
			{
				// This is an already known process. Reported as updated when its title changed, or when Windows gave the
				// handle to a window of another process (a closed window's handle, recycled within one refresh) that
				// happens to carry the same title: the consumer takes that as a new window
				this._processIds.TryGetValue(handle, out int cachedProcessId);
				bool otherProcess = (processId != 0) && (cachedProcessId != 0) && (cachedProcessId != processId);
				if ((cachedTitle != title) || otherProcess)
				{
					this._processCache[handle] = title;
					updatedProcesses.Add(new ProcessInfo(handle, title, processId, isEve, processName));
				}

				if (processId != 0)
				{
					this._processIds[handle] = processId;
				}

				this.NoteKind(handle, isEve);
				knownProcesses.Remove(handle);
			}
		}

		private void NoteKind(IntPtr handle, bool isEve)
		{
			if (isEve)
			{
				this._eveWindows.Add(handle);
			}
			else
			{
				this._eveWindows.Remove(handle);
			}
		}

		// The windows of a running program other than EVE's, as the scan above finds them, top first, with their
		// AppUserModelID where they have one; empty for EVE's program (the Other programs tab's "New entry from window…")
		public IReadOnlyList<(IntPtr Handle, string Title, string AppId)> GetProgramWindows(string processName)
		{
			if (string.IsNullOrWhiteSpace(processName) || ProcessMonitor.IsEveProcessName(processName.Trim()))
			{
				return new List<(IntPtr Handle, string Title, string AppId)>();
			}

			HashSet<int> ids = new HashSet<int>();
			foreach (KeyValuePair<int, string> process in this.ProcessList())
			{
				if (string.Equals(process.Value, processName.Trim(), StringComparison.OrdinalIgnoreCase))
				{
					ids.Add(process.Key);
				}
			}

			if (ids.Count == 0)
			{
				return new List<(IntPtr Handle, string Title, string AppId)>();
			}

			// The app ID read passes no known-EVE-client check (ThumbnailManager's caller does): every pid here is named by the list
			// just read as this program's, not EVE's, and GetAppUserModelId reads only while the window still belongs to that pid.
			// For it to be an EVE client's, this program's process would have to exit and an EVE client start under its pid within
			// this one call. Such a client is new: the EVE windows this monitor knows (_eveWindows) change in GetUpdatedProcesses
			// (at ThumbnailManager's refresh tick, on the UI thread), and the caller may be a pool thread
			// (MainFormPresenter.ReadOpenWindows, run by its OpenWindowsRunner) that overlaps that tick. So this read does not use
			// them: the pid check in GetAppUserModelId holds on any thread, and a check from them would refuse nothing more
			return ProcessMonitor.GetTopLevelWindows(ids)
				.SelectMany(process => process.Value.Select(window => (window.Handle, ProcessMonitor.PlainTitle(window.Title), Shell32NativeMethods.GetAppUserModelId(window.Handle, process.Key))))
				.ToList();
		}

		// The running programs that have a window a user sees, by process name; EVE's and EVE-O's own left out (the Other
		// programs tab's "Add running program…")
		public IReadOnlyList<string> GetProgramsWithWindows()
		{
			Dictionary<int, string> names = new Dictionary<int, string>();
			foreach (KeyValuePair<int, string> process in this.ProcessList())
			{
				string processName = process.Value;
				if (!ProcessMonitor.IsEveProcessName(processName) && !string.Equals(processName, ProcessMonitor.CURRENT_PROCESS_NAME, StringComparison.OrdinalIgnoreCase))
				{
					names[process.Key] = processName;
				}
			}

			return ProcessMonitor.GetTopLevelWindows(names.Keys).Keys
				.Select(id => names[id])
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
				.ToList();
		}

		// The icon of a window the Add application dialog lists, while it is open, off the UI thread. A read may come seconds after
		// the window was listed (an earlier program hung), so the window's process is named afresh from Windows' list of processes: it must
		// be this program's, and not EVE's, or nothing is asked. GetWindowIconHandle checks the window's process again right before it asks
		public Bitmap ReadProgramWindowIcon(IntPtr window, string program)
		{
			if ((window == IntPtr.Zero) || string.IsNullOrWhiteSpace(program) || ProcessMonitor.IsEveProcessName(program.Trim()))
			{
				return null;
			}

			User32NativeMethods.GetWindowThreadProcessId(window, out uint owner);
			int processId = (int)owner;
			if ((processId <= 0) || !this.ProcessList().TryGetValue(processId, out string name) || ProcessMonitor.IsEveProcessName(name)
				|| !string.Equals(name, program.Trim(), StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}

			return WindowsPlatform.CopyIconHandleToBitmap(User32NativeMethods.GetWindowIconHandle(window, processId, name));
		}

		// The names by process id from Windows' list of processes, for the Other programs tab's two lists above (test seam:
		// ProcessMonitor tests give a made-up list instead of the PC's)
		internal Func<IReadOnlyDictionary<int, string>> ProcessList { get; set; } = ProcessMonitor.ReadProcessList;

		// One read of the list, no handle opened per process: every Process is disposed at the end of the read, and only its id and
		// name are used. Also the priority booster's read (PriorityBooster, the ledger prune at start)
		internal static IReadOnlyDictionary<int, string> ReadProcessList()
		{
			Dictionary<int, string> names = new Dictionary<int, string>();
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

		// The top-level windows of these processes. For EVE processes, every visible unowned window (EveWindowOf picks
		// one). For other programs, takes windows that a user sees as windows of their own: visible, not owned by another
		// window, not tool windows, titled, and not cloaked. isListed: a window EVE-O lists already stays while it is cloaked, as
		// Windows cloaks it on another virtual desktop, where its hotkey still brings it up. By process id, top of the z-order
		// first; otherWindows takes the other programs' in one order for all their processes.
		private static Dictionary<int, List<(IntPtr Handle, string Title, bool IsOverlayStyle)>> GetTopLevelWindows(ICollection<int> processIds, ISet<int> eveProcessIds = null,
			List<(IntPtr Handle, bool IsTopMost, bool IsCloaked)> otherWindows = null, Func<IntPtr, int, bool> isListed = null)
		{
			const uint overlayStyles = InteropConstants.WS_EX_TOOLWINDOW | InteropConstants.WS_EX_NOACTIVATE | InteropConstants.WS_EX_TRANSPARENT;
			Dictionary<int, List<(IntPtr Handle, string Title, bool IsOverlayStyle)>> result = new Dictionary<int, List<(IntPtr Handle, string Title, bool IsOverlayStyle)>>();
			User32NativeMethods.EnumWindows((window, parameter) =>
			{
				User32NativeMethods.GetWindowThreadProcessId(window, out uint processId);
				int pid = (int)processId;
				if (!processIds.Contains(pid))
				{
					return true;
				}

				if (!User32NativeMethods.IsWindowVisible(window)
					|| (User32NativeMethods.GetWindow(window, User32NativeMethods.GW_OWNER) != IntPtr.Zero))
				{
					return true;
				}

				string title = ProcessMonitor.GetWindowTitle(window);
				bool isEve = eveProcessIds != null && eveProcessIds.Contains(pid);
				uint exStyle = User32NativeMethods.GetWindowLong(window, InteropConstants.GWL_EXSTYLE);
				if (!isEve)
				{
					if ((exStyle & InteropConstants.WS_EX_TOOLWINDOW) != 0)
					{
						return true;
					}

					if (string.IsNullOrEmpty(title))
					{
						return true;
					}

					bool isCloaked = WindowManager.IsCloaked(window);
					if (isCloaked && !(isListed?.Invoke(window, pid) ?? false))
					{
						return true;
					}

					otherWindows?.Add((window, (exStyle & InteropConstants.WS_EX_TOPMOST) != 0, isCloaked));
				}

				if (!result.TryGetValue(pid, out List<(IntPtr Handle, string Title, bool IsOverlayStyle)> list))
				{
					list = new List<(IntPtr Handle, string Title, bool IsOverlayStyle)>();
					result[pid] = list;
				}

				list.Add((window, title, (exStyle & overlayStyles) != 0));
				return true;
			}, IntPtr.Zero);

			return result;
		}

		// A title with the long dash as a plain one, as the names and the entries' texts have it
		private static string PlainTitle(string title)
		{
			return title.Replace("—", "-");
		}

		// The title another program's window shows now, as a scan would report it. Windows answers it itself: a program that hangs isn't waited for
		internal static string GetLiveTitle(IntPtr window)
		{
			return ProcessMonitor.PlainTitle(ProcessMonitor.GetWindowTitle(window));
		}

		private static string GetWindowTitle(IntPtr window)
		{
			int length = User32NativeMethods.GetWindowTextLength(window);
			if (length <= 0)
			{
				return "";
			}

			StringBuilder text = new StringBuilder(length + 1);
			User32NativeMethods.GetWindowText(window, text, text.Capacity);
			return text.ToString();
		}
	}
}
