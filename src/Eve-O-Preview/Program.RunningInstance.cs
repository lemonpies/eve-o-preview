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

		public WindowInfo(IntPtr handle, string title, string processName, uint processId = 0)
		{
			this.Handle = handle;
			this.Title = title ?? "";
			this.ProcessName = processName ?? "";
			this.ProcessId = processId;
		}
	}

	// What a second start's restore post came to: no window of a running copy found, at least one post taken, or every post refused.
	// Windows refuses a post to a window of a process with a higher integrity level (a copy run as administrator, UIPI)
	internal enum RestorePostResult
	{
		NoWindow,
		Delivered,
		Refused
	}

	static partial class Program
	{
		public const string MAIN_WINDOW_TITLE = "EVE-BridgeView";

		// The title up to 9.0.0: a copy of that version still running is found by it, as the single-instance name is the same
		internal const string LEGACY_MAIN_WINDOW_TITLE = "EVE-O-Preview";

		// Finds the running EVE-O main window and posts the restore message there.
		// Never broadcasts (no HWND_BROADCAST), and never posts to exefile (EVE).
		public static RestorePostResult NotifyRunningInstance(uint message)
		{
			if (message == 0)
			{
				return RestorePostResult.NoWindow;
			}

			int found = 0;
			int delivered = 0;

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

			// 1. Keep the targeted path that worked: windows of another process with EVE-O's own exe name, as before
			HashSet<uint> sameExeProcessIds = new HashSet<uint>();
			if (Program.LooksForSameExe(currentProcessName))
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
					if (Program.IsSameExeWindow(window, processId, currentProcessId, sameExeProcessIds))
					{
						found++;
						bool taken = User32NativeMethods.PostMessage(window, message, IntPtr.Zero, IntPtr.Zero);
						if (taken)
						{
							delivered++;
						}
					}

					return true;
				}, IntPtr.Zero);
				return Program.PostResult(found, delivered);
			}

			// 2. Only when there is none (a copy under another exe name), look for EVE-O's main window
			User32NativeMethods.EnumWindows((window, parameter) =>
			{
				// 3. Skip windows of an exefile process before any call on them (check the process id first)
				User32NativeMethods.GetWindowThreadProcessId(window, out uint processId);
				if (!Program.IsOtherProcessWindow(window, processId, currentProcessId))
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
				if (Program.IsEveOMainWindow(new WindowInfo(window, title, processName, processId), currentProcessId))
				{
					found++;
					bool taken = User32NativeMethods.PostMessage(window, message, IntPtr.Zero, IntPtr.Zero);
					if (taken)
					{
						delivered++;
					}
				}

				return true;
			}, IntPtr.Zero);
			return Program.PostResult(found, delivered);
		}

		// The posts to the windows found: refused only when there was a window and Windows took none of the posts
		internal static RestorePostResult PostResult(int found, int delivered)
		{
			if (found == 0)
			{
				return RestorePostResult.NoWindow;
			}

			return (delivered > 0) ? RestorePostResult.Delivered : RestorePostResult.Refused;
		}

		// The same two paths over a given window list, for the tests: the processes with this copy's exe name are taken
		// from the list instead of Process.GetProcessesByName, and each window goes through the rules the native path uses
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

			// 1. Keep the targeted path that worked: windows of another process with EVE-O's own exe name, as before
			HashSet<uint> sameExeProcessIds = new HashSet<uint>();
			if (Program.LooksForSameExe(currentProcessName))
			{
				foreach (WindowInfo window in windows)
				{
					if (window.ProcessId != currentProcessId && string.Equals(window.ProcessName, currentProcessName, StringComparison.OrdinalIgnoreCase))
					{
						sameExeProcessIds.Add(window.ProcessId);
					}
				}
			}

			if (sameExeProcessIds.Count > 0)
			{
				foreach (WindowInfo window in windows)
				{
					if (Program.IsSameExeWindow(window.Handle, window.ProcessId, currentProcessId, sameExeProcessIds))
					{
						post(window.Handle, message);
						postedCount++;
					}
				}

				return postedCount;
			}

			// 2. Only when there is none (a copy under another exe name), look for EVE-O's main window
			foreach (WindowInfo window in windows)
			{
				if (Program.IsEveOMainWindow(window, currentProcessId))
				{
					post(window.Handle, message);
					postedCount++;
				}
			}

			return postedCount;
		}

		// The same-exe path runs only for a copy whose own exe name is known and isn't EVE's
		internal static bool LooksForSameExe(string currentProcessName)
		{
			return !string.IsNullOrEmpty(currentProcessName) && !ProcessMonitor.IsEveProcessName(currentProcessName);
		}

		// A real window of another process: never handle 0 or HWND_BROADCAST, never process id 0 or this copy's own.
		// Checked before any call on the window's process
		internal static bool IsOtherProcessWindow(IntPtr window, uint processId, uint currentProcessId)
		{
			if (window == IntPtr.Zero || window == User32NativeMethods.HWND_BROADCAST)
			{
				return false;
			}

			return processId != 0 && processId != currentProcessId;
		}

		// The same-exe path's rule: every window of another process with this copy's exe name
		internal static bool IsSameExeWindow(IntPtr window, uint processId, uint currentProcessId, HashSet<uint> sameExeProcessIds)
		{
			return Program.IsOtherProcessWindow(window, processId, currentProcessId) && sameExeProcessIds.Contains(processId);
		}

		// The fallback's rule: a window of another process that isn't EVE's, titled as EVE-O's main window
		internal static bool IsEveOMainWindow(WindowInfo window, uint currentProcessId)
		{
			if (!Program.IsOtherProcessWindow(window.Handle, window.ProcessId, currentProcessId))
			{
				return false;
			}

			if (ProcessMonitor.IsEveProcessName(window.ProcessName))
			{
				return false;
			}

			return Program.IsEveOMainWindowTitle(window.Title);
		}

		internal static bool IsEveOMainWindowTitle(string title)
		{
			if (string.IsNullOrEmpty(title))
			{
				return false;
			}

			return title.StartsWith(Program.MAIN_WINDOW_TITLE, StringComparison.Ordinal)
				|| title.StartsWith(Program.LEGACY_MAIN_WINDOW_TITLE, StringComparison.Ordinal);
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
