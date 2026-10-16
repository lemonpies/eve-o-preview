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
			try
			{
				using (Process current = Process.GetCurrentProcess())
				{
					currentProcessId = (uint)current.Id;
				}
			}
			catch (Exception)
			{
				// Process query failure: treat as 0
			}

			List<WindowInfo> windows = new List<WindowInfo>();
			User32NativeMethods.EnumWindows((window, parameter) =>
			{
				string title = Program.GetWindowTitle(window);
				if (string.Equals(title, Program.MAIN_WINDOW_TITLE, StringComparison.Ordinal))
				{
					User32NativeMethods.GetWindowThreadProcessId(window, out uint processId);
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
						// Process exited between enumeration and lookup
					}

					windows.Add(new WindowInfo(window, title, processName, processId));
				}

				return true;
			}, IntPtr.Zero);

			Program.NotifyRunningInstance(message, windows, currentProcessId);
		}

		internal static int NotifyRunningInstance(uint message, IEnumerable<WindowInfo> windows, uint currentProcessId = 0, Action<IntPtr, uint> postMessage = null)
		{
			if (windows == null || message == 0)
			{
				return 0;
			}

			Action<IntPtr, uint> post = postMessage ?? ((hWnd, msg) => User32NativeMethods.PostMessage(hWnd, msg, IntPtr.Zero, IntPtr.Zero));
			int postedCount = 0;

			foreach (WindowInfo window in windows)
			{
				if (currentProcessId != 0 && window.ProcessId == currentProcessId)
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

			if (!string.Equals(window.Title, Program.MAIN_WINDOW_TITLE, StringComparison.Ordinal))
			{
				return false;
			}

			if (ProcessMonitor.IsEveProcessName(window.ProcessName))
			{
				return false;
			}

			if (!string.IsNullOrEmpty(window.ClassName))
			{
				if (!window.ClassName.StartsWith("WindowsForms10.Window.", StringComparison.Ordinal)
					&& !string.Equals(window.ClassName, "MainForm", StringComparison.Ordinal))
				{
					return false;
				}
			}

			return true;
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
