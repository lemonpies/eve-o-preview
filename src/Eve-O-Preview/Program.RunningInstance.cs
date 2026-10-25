using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using EveOPreview.Services.Implementation;
using EveOPreview.Services.Interop;

namespace EveOPreview
{
	internal readonly struct WindowInfo
	{
		public IntPtr Handle { get; }
		public string Title { get; }
		public string ProcessName { get; }
		public uint ProcessId { get; }
		public string ClassName { get; }

		public WindowInfo(IntPtr handle, string title, string processName, uint processId = 0, string className = "")
		{
			this.Handle = handle;
			this.Title = title ?? "";
			this.ProcessName = processName ?? "";
			this.ProcessId = processId;
			this.ClassName = className ?? "";
		}
	}

	static partial class Program
	{
		public const string MAIN_WINDOW_TITLE = "EVE-O-Preview";

		// Finds the running EVE-O main window and posts the restore message there.
		// Never broadcasts (no HWND_BROADCAST), and never posts to exefile (EVE).
		public static void NotifyRunningInstance(uint message)
		{
			if (message == 0)
			{
				return;
			}

			uint currentProcessId = 0;
			string currentProcessName = "";
			try
			{
				using (Process current = Process.GetCurrentProcess())
				{
					currentProcessId = (uint)current.Id;
					currentProcessName = current.ProcessName;
				}
			}
			catch (Exception)
			{
				// Process query failure: GetCurrentProcess may fail in restricted environments or during process shutdown
			}

			// 1. Keep the targeted path that worked: windows of another process with EVE-O's own exe name, as on heavy
			HashSet<uint> sameExeProcessIds = new HashSet<uint>();
			if (!string.IsNullOrEmpty(currentProcessName) && !ProcessMonitor.IsEveProcessName(currentProcessName))
			{
				try
				{
					foreach (Process other in Process.GetProcessesByName(currentProcessName))
					{
						using (other)
						{
							if (other.Id != currentProcessId)
							{
								sameExeProcessIds.Add((uint)other.Id);
							}
						}
					}
				}
				catch (Exception)
				{
					// Protects against ArgumentException/InvalidOperationException if a process exits during enumeration,
					// or Win32Exception if access is denied (e.g. elevated or different user session).
				}
			}

			if (sameExeProcessIds.Count > 0)
			{
				User32NativeMethods.EnumWindows((window, parameter) =>
				{
					User32NativeMethods.GetWindowThreadProcessId(window, out uint processId);
					if (sameExeProcessIds.Contains(processId))
					{
						User32NativeMethods.PostMessage(window, message, IntPtr.Zero, IntPtr.Zero);
					}

					return true;
				}, IntPtr.Zero);
				return;
			}

			// 2. Only when there is none (a copy under another exe name), look for EVE-O's main window
			User32NativeMethods.EnumWindows((window, parameter) =>
			{
				// 3. Skip windows of an exefile process before any call on them (check the process id first)
				User32NativeMethods.GetWindowThreadProcessId(window, out uint processId);
				if (processId == 0 || processId == currentProcessId)
				{
					return true;
				}

				string processName = "";
				try
				{
					using (Process process = Process.GetProcessById((int)processId))
					{
						processName = process.ProcessName;
					}
				}
				catch (Exception)
				{
					// Protects against ArgumentException/InvalidOperationException if the process exits before opening,
					// or Win32Exception if access is denied to a process in another session.
					return true;
				}

				if (ProcessMonitor.IsEveProcessName(processName))
				{
					return true;
				}

				string title = Program.GetWindowTitle(window);
				if (Program.IsEveOMainWindowTitle(title))
				{
					User32NativeMethods.PostMessage(window, message, IntPtr.Zero, IntPtr.Zero);
				}

				return true;
			}, IntPtr.Zero);
		}

		internal static int NotifyRunningInstance(
			uint message,
			IEnumerable<WindowInfo> windows,
			uint currentProcessId = 0,
			string currentProcessName = "",
			Action<IntPtr, uint> postMessage = null)
		{
			if (windows == null || message == 0)
			{
				return 0;
			}

			Action<IntPtr, uint> post = postMessage ?? ((hWnd, msg) => User32NativeMethods.PostMessage(hWnd, msg, IntPtr.Zero, IntPtr.Zero));
			int postedCount = 0;

			// 1. Keep the targeted path that worked: windows of another process with EVE-O's own exe name, as on heavy
			bool hasSameExe = false;
			if (!string.IsNullOrEmpty(currentProcessName) && !ProcessMonitor.IsEveProcessName(currentProcessName))
			{
				foreach (WindowInfo window in windows)
				{
					if (window.Handle == IntPtr.Zero || window.Handle == User32NativeMethods.HWND_BROADCAST)
					{
						continue;
					}

					if (currentProcessId != 0 && window.ProcessId == currentProcessId)
					{
						continue;
					}

					if (string.Equals(window.ProcessName, currentProcessName, StringComparison.OrdinalIgnoreCase))
					{
						hasSameExe = true;
						post(window.Handle, message);
						postedCount++;
					}
				}
			}

			if (hasSameExe)
			{
				return postedCount;
			}

			// 2. Only when there is none (a copy under another exe name), look for EVE-O's main window
			foreach (WindowInfo window in windows)
			{
				if (window.Handle == IntPtr.Zero || window.Handle == User32NativeMethods.HWND_BROADCAST)
				{
					continue;
				}

				if (currentProcessId != 0 && window.ProcessId == currentProcessId)
				{
					continue;
				}

				// 3. Skip windows of an exefile process before any call on them (check the process id first)
				if (ProcessMonitor.IsEveProcessName(window.ProcessName))
				{
					continue;
				}

				if (!Program.IsEveOMainWindow(window))
				{
					continue;
				}

				post(window.Handle, message);
				postedCount++;
			}

			return postedCount;
		}

		internal static bool IsEveOMainWindow(WindowInfo window)
		{
			if (window.Handle == IntPtr.Zero || window.Handle == User32NativeMethods.HWND_BROADCAST)
			{
				return false;
			}

			if (ProcessMonitor.IsEveProcessName(window.ProcessName))
			{
				return false;
			}

			if (!Program.IsEveOMainWindowTitle(window.Title))
			{
				return false;
			}

			if (!Program.IsEveOClassName(window.ClassName))
			{
				return false;
			}

			return true;
		}

		internal static bool IsEveOMainWindowTitle(string title)
		{
			if (string.IsNullOrEmpty(title))
			{
				return false;
			}

			return title.StartsWith(Program.MAIN_WINDOW_TITLE, StringComparison.Ordinal);
		}

		internal static bool IsEveOClassName(string className)
		{
			if (string.IsNullOrEmpty(className))
			{
				return true;
			}

			return className.StartsWith("WindowsForms10.Window.", StringComparison.Ordinal)
				|| string.Equals(className, "MainForm", StringComparison.Ordinal);
		}

		private static string GetWindowTitle(IntPtr window)
		{
			try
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
			catch (Exception)
			{
				// Protects against unexpected Interop failures if the window handle is destroyed mid-enumeration.
				return "";
			}
		}
	}
}
