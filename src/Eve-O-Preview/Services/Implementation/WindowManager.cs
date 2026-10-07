using EveOPreview.Configuration;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Input;
using System.Windows.Media.Media3D;

namespace EveOPreview.Services.Implementation
{
	public class WindowManager : IWindowManager
	{
		#region Private constants
		private const int WINDOW_SIZE_THRESHOLD = 300;
		private const int NO_ANIMATION = 0;
		#endregion

		#region Private fields
		private readonly bool _enableWineCompatabilityMode;
		private string _bashLocation;
		private string _wmctrlLocation;
		private const string EXCEPTION_DUMP_FILE_NAME = "EVE-O-Preview.log";
		#endregion


		public WindowManager(IThumbnailConfiguration configuration)
		{
#if LINUX
			this._enableWineCompatabilityMode = configuration.EnableWineCompatibilityMode;
			this._bashLocation = FindLinuxBinLocation("bash");
			this._wmctrlLocation = FindLinuxBinLocation("wmctrl");
#endif
			// Composition is always enabled for Windows 8+
			this.IsCompositionEnabled = 
				((Environment.OSVersion.Version.Major == 6) && (Environment.OSVersion.Version.Minor >= 2)) // Win 8 and Win 8.1
				|| (Environment.OSVersion.Version.Major >= 10) // Win 10
				|| DwmNativeMethods.DwmIsCompositionEnabled(); // In case of Win 7 an API call is requiredWin 7
			_animationParam.cbSize = (System.UInt32)Marshal.SizeOf(typeof(ANIMATIONINFO));
		}
#if LINUX
		private string FindLinuxBinLocation(string command)
		{
			// Check common paths for command
			string[] paths = { "/run/host/usr/bin", "/bin", "/usr/bin" };
			foreach (var path in paths)
			{
			    string locationToCheck = $"{path}/{command}";
				if (System.IO.File.Exists(locationToCheck))
				{
					string binLocation = System.IO.Path.GetDirectoryName(locationToCheck);
					string binLocationUnixStyle = binLocation.Replace("\\", "/");

					return binLocationUnixStyle;
				}
			}

			WriteToLog($"[{DateTime.Now}] Error: {command} not found in expected locations.");
			return null;
		}
#endif

		private void WriteToLog(string message)
		{
			try
			{
				System.IO.File.AppendAllText(EXCEPTION_DUMP_FILE_NAME, message + Environment.NewLine);
			}
			catch (Exception ex)
			{
				Console.WriteLine($"Failed to write to log file: {ex.Message}");
			}
		}

		private int? _currentAnimationSetting = null;
		private ANIMATIONINFO _animationParam = new ANIMATIONINFO();

		public bool IsCompositionEnabled { get; }

		public IntPtr GetForegroundWindowHandle()
		{
			return User32NativeMethods.GetForegroundWindow();
		}

		public void TurnOffAnimation()
		{
			var currentAnimationSetup = User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_GETANIMATION, (System.Int32)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
			if (_currentAnimationSetting == null)
			{
				// Store the current Animation Setting
				_currentAnimationSetting = _animationParam.iMinAnimate;
			}

			if (currentAnimationSetup != NO_ANIMATION)
			{
				// Turn off Animation
				_animationParam.iMinAnimate = NO_ANIMATION;
				var animationOffReturn = User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_SETANIMATION, (System.Int32)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
			}
		}

		public void RestoreAnimation()
		{
			var currentAnimationSetup = User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_GETANIMATION, (System.Int32)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
			// Restore current Animation Settings
			if (_animationParam.iMinAnimate != (int)_currentAnimationSetting)
			{
				_animationParam.iMinAnimate = (int)_currentAnimationSetting;
				var animationResetReturn = User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_SETANIMATION, (System.Int32)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
			}
		}

		// if building for LINUX the window handling is slightly different
#if LINUX
		private void WindowsActivateWindow(IntPtr handle, bool focus)
		{
		    if ( focus) {
				User32NativeMethods.SetForegroundWindow(handle);
				User32NativeMethods.SetFocus(handle);
            }
			uint style = User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_STYLE);

			if ((style & InteropConstants.WS_MINIMIZE) == InteropConstants.WS_MINIMIZE)
			{
				User32NativeMethods.ShowWindowAsync(handle, InteropConstants.SW_RESTORE);
			}
		}

		private void WineActivateWindow(string windowName)
		{
			// On Wine it is not possible to manipulate windows directly.
			// They are managed by native Window Manager
			// So a separate command-line utility is used
			if (string.IsNullOrEmpty(windowName))
			{
				return;
			}

            string cmd = "";
			try
			{
                // If we are in a flatpak, then use flatpak-spawn to run wmctrl outside the sandbox
                if (Environment.GetEnvironmentVariable("container") == "flatpak")
                {
                    cmd = $"-c \"flatpak-spawn --host wmctrl -a \"\"" + windowName + "\"\"\"";
                } 
                else 
                {
                    cmd = $"-c \"{this._wmctrlLocation}/wmctrl -a \"\"" + windowName + "\"\"\"";
                }

				// Configure and start the process
				var processStartInfo = new System.Diagnostics.ProcessStartInfo
				{
					FileName = $"{this._bashLocation}/bash",
					Arguments = cmd,
					UseShellExecute = false,
					CreateNoWindow = false
				};

				using (var process = System.Diagnostics.Process.Start(processStartInfo))
				{
					process.WaitForExit();
				}
			}
			catch (Exception ex)
			{
				WriteToLog($"[{DateTime.Now}] executing wmctrl - Exception: {ex.Message}");
			}
		}

        public void ActivateWindow(IntPtr handle, string windowName, bool focus)
        {
            if (this._enableWineCompatabilityMode)
            {
                this.WineActivateWindow(windowName);
            }
            else
            {
                this.WindowsActivateWindow(handle, focus);
            }
        }

        public void MinimizeWindow(IntPtr handle, bool enableAnimation)
		{
			if (enableAnimation)
			{
				User32NativeMethods.SendMessage(handle, InteropConstants.WM_SYSCOMMAND, InteropConstants.SC_MINIMIZE, 0);
			}
			else
			{
				WINDOWPLACEMENT param = new WINDOWPLACEMENT();
				param.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
				User32NativeMethods.GetWindowPlacement(handle, ref param);
				param.showCmd = WINDOWPLACEMENT.SW_MINIMIZE;
				User32NativeMethods.SetWindowPlacement(handle, ref param);
			}
		}

#endif

		public void ShowWindowNoActivate(IntPtr handle)
		{
			if (User32NativeMethods.IsIconic(handle))
			{
				User32NativeMethods.ShowWindowAsync(handle,User32NativeMethods.SW_SHOWNOACTIVATE);
			}
		}

		// The restore ActivateWindow posts at a switch (SW_RESTORE), whether or not the window is minimized now: queued
		// behind whatever is queued for it already
		public void RestoreWindowAsync(IntPtr handle)
		{
			User32NativeMethods.ShowWindowAsync(handle, WindowManager.RestoreCommand(handle));
		}

		// SW_RESTORE, or SW_SHOWMAXIMIZED for a window that is maximized or restores to maximized. For a minimized window
		// both show it as it was. But a restore can be posted twice for one switch (the thumbnail path activates on a pool
		// thread and again in SwitchActiveClient, and a busy client still minimized at the second carries out both), and a
		// second SW_RESTORE would take a maximized window out of maximized, where a second SW_SHOWMAXIMIZED changes nothing
		private static int RestoreCommand(IntPtr handle)
		{
			WINDOWPLACEMENT placement = new WINDOWPLACEMENT();
			placement.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
			if (User32NativeMethods.GetWindowPlacement(handle, ref placement)
				&& (((placement.flags & User32NativeMethods.WPF_RESTORETOMAXIMIZED) != 0) || (placement.showCmd == WINDOWPLACEMENT.SW_SHOWMAXIMIZED)))
			{
				return InteropConstants.SW_SHOWMAXIMIZED;
			}

			return InteropConstants.SW_RESTORE;
		}

		public bool LastForegroundRefused { get; set; }

		// Did the last ActivateWindow on this thread post a restore (the window was minimized)
		[ThreadStatic]
		private static bool _lastActivateRestored;
		public bool LastActivateRestored => WindowManager._lastActivateRestored;

		// Window z-order only: nothing below activates a window or sends it input. Moves are ASYNC, so each is carried
		// out by the moved window's own thread and EVE-O never waits for a busy client.
		private const uint STACK_FLAGS = User32NativeMethods.SWP_NOMOVE | User32NativeMethods.SWP_NOSIZE | User32NativeMethods.SWP_NOACTIVATE | User32NativeMethods.SWP_ASYNCWINDOWPOS;
		private static readonly uint OwnProcessId = (uint)Environment.ProcessId;

		public void RaiseNoActivate(IntPtr handle)
		{
			User32NativeMethods.SetWindowPos(handle, User32NativeMethods.HWND_TOP, 0, 0, 0, 0, STACK_FLAGS);
		}

		// Puts handle directly below insertAfter
		public void PlaceBelowNoActivate(IntPtr handle, IntPtr insertAfter)
		{
			User32NativeMethods.SetWindowPos(handle, insertAfter, 0, 0, 0, 0, STACK_FLAGS);
		}

		// Windows cover each other where their visible frames overlap enough (the stack rule, see ClientStacks.Overlaps)
		public bool Overlaps(IntPtr a, IntPtr b)
		{
			return WindowManager.Overlaps(VisibleFrame(a), VisibleFrame(b));
		}

		// Overlaps, with a minimized window taken where it would be once restored
		public bool OverlapsWhenRestored(IntPtr a, IntPtr b)
		{
			return WindowManager.Overlaps(RestoredFrame(a), RestoredFrame(b));
		}

		private static bool Overlaps(RECT ra, RECT rb)
		{
			return ClientStacks.Overlaps(Rectangle.FromLTRB(ra.Left, ra.Top, ra.Right, ra.Bottom), Rectangle.FromLTRB(rb.Left, rb.Top, rb.Right, rb.Bottom));
		}

		// Where a minimized window will be once restored: GetWindowPlacement's rcNormalPosition, which is in workspace
		// coordinates (relative to the work area of the window's monitor, so a taskbar at the top or left shifts it), or
		// that monitor's work area if the window restores to maximized. This is the window rect, invisible resize borders
		// included, which the overlap rule allows for. A window that isn't minimized: its visible frame.
		private static RECT RestoredFrame(IntPtr handle)
		{
			if (!User32NativeMethods.IsIconic(handle))
			{
				return VisibleFrame(handle);
			}

			WINDOWPLACEMENT placement = new WINDOWPLACEMENT();
			placement.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
			if (!User32NativeMethods.GetWindowPlacement(handle, ref placement))
			{
				return new RECT();
			}

			RECT frame = placement.rcNormalPosition;
			User32NativeMethods.MONITORINFO monitor = new User32NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf(typeof(User32NativeMethods.MONITORINFO)) };
			if (!User32NativeMethods.GetMonitorInfo(User32NativeMethods.MonitorFromWindow(handle, User32NativeMethods.MONITOR_DEFAULTTONEAREST), ref monitor))
			{
				return frame;
			}

			if ((placement.flags & User32NativeMethods.WPF_RESTORETOMAXIMIZED) != 0)
			{
				return monitor.rcWork;
			}

			if ((User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_EXSTYLE) & InteropConstants.WS_EX_TOOLWINDOW) == 0)
			{
				int dx = monitor.rcWork.Left - monitor.rcMonitor.Left;
				int dy = monitor.rcWork.Top - monitor.rcMonitor.Top;
				frame = new RECT(frame.Left + dx, frame.Top + dy, frame.Right + dx, frame.Bottom + dy);
			}

			return frame;
		}

		// Shown (visible) and not cloaked (on another virtual desktop, or hidden by the shell); a minimized window counts
		// as shown
		public bool IsShownAndNotCloaked(IntPtr handle)
		{
			if (!User32NativeMethods.IsWindowVisible(handle))
			{
				return false;
			}

			return !((DwmNativeMethods.DwmGetWindowAttribute(handle, DwmNativeMethods.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0) && (cloaked != 0));
		}

		private static RECT VisibleFrame(IntPtr handle)
		{
			if (DwmNativeMethods.DwmGetWindowAttribute(handle, DwmNativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS, out RECT frame, Marshal.SizeOf(typeof(RECT))) == 0)
			{
				return frame;
			}

			User32NativeMethods.GetWindowRect(handle, out RECT rect);
			return rect;
		}

		// The first window below handle that a click would land on if handle moved out of the way
		public IntPtr GetFirstVisibleWindowBelow(IntPtr handle)
		{
			for (IntPtr w = User32NativeMethods.GetWindow(handle, User32NativeMethods.GW_HWNDNEXT); w != IntPtr.Zero; w = User32NativeMethods.GetWindow(w, User32NativeMethods.GW_HWNDNEXT))
			{
				if (this.IsInStackBelow(w, handle))
				{
					return w;
				}
			}

			return IntPtr.Zero;
		}

		// The lowest window of the unbroken run of clients directly below handle. The walk stops at the first other
		// window in the way, so a client never sinks past a window that isn't a client (which would then float up to the
		// top). A previewed window of another program counts as a client here (isClient).
		public IntPtr GetLowestClientInRunBelow(IntPtr handle, Func<IntPtr, bool> isClient)
		{
			IntPtr lowest = IntPtr.Zero;
			for (IntPtr w = User32NativeMethods.GetWindow(handle, User32NativeMethods.GW_HWNDNEXT); w != IntPtr.Zero; w = User32NativeMethods.GetWindow(w, User32NativeMethods.GW_HWNDNEXT))
			{
				if (!this.IsInStackBelow(w, handle))
				{
					continue;
				}

				if (!isClient(w))
				{
					break;
				}

				lowest = w;
			}

			return lowest;
		}

		// The windows over handle that a click on it could land on instead, topmost first: shown, overlapping handle, not
		// EVE-O's own and not "always on top" (taskbar, overlays). The first one is the window on top of handle's stack.
		public IntPtr[] GetWindowsAbove(IntPtr handle)
		{
			return this.CaptureStackSnapshot(new[] { handle }).GetWindowsAbove(handle);
		}

		// One look at the z-order for several clients at once (see StackSnapshot): the windows from the top down to the
		// lowest of the clients, each read once. GetWindowsAbove of the look gives what GetWindowsAbove gives, per client.
		// A client that is gone is left out of the look (it has no windows above it to tell), so it doesn't keep the walk
		// going to the bottom of the z-order
		public StackSnapshot CaptureStackSnapshot(IReadOnlyList<IntPtr> clients)
		{
			var zOrder = new List<StackSnapshot.Window>();

			// The clients still to be found, and the first of them that exists, which the walk starts from
			var pending = new HashSet<IntPtr>();
			IntPtr first = IntPtr.Zero;
			foreach (IntPtr client in clients)
			{
				if (User32NativeMethods.GetWindowThreadProcessId(client, out uint _) != 0)
				{
					pending.Add(client);
					if (first == IntPtr.Zero)
					{
						first = client;
					}
				}
			}

			if (first != IntPtr.Zero)
			{
				// Up from the first client to the top, then down from it to the lowest client. A client met on the way up
				// is found already
				for (IntPtr w = User32NativeMethods.GetWindow(first, User32NativeMethods.GW_HWNDPREV); w != IntPtr.Zero; w = User32NativeMethods.GetWindow(w, User32NativeMethods.GW_HWNDPREV))
				{
					zOrder.Add(WindowManager.ReadStackWindow(w));
					pending.Remove(w);
				}

				zOrder.Reverse();
				zOrder.Add(WindowManager.ReadStackWindow(first));
				pending.Remove(first);

				for (IntPtr w = User32NativeMethods.GetWindow(first, User32NativeMethods.GW_HWNDNEXT); (w != IntPtr.Zero) && (pending.Count > 0); w = User32NativeMethods.GetWindow(w, User32NativeMethods.GW_HWNDNEXT))
				{
					zOrder.Add(WindowManager.ReadStackWindow(w));
					pending.Remove(w);
				}
			}

			return new StackSnapshot(clients, zOrder, WindowManager.VisibleBounds);
		}

		private static StackSnapshot.Window ReadStackWindow(IntPtr w)
		{
			if (!WindowManager.IsShownForStack(w))
			{
				return new StackSnapshot.Window(w, false, false, Rectangle.Empty);
			}

			User32NativeMethods.GetWindowRect(w, out RECT rect);
			bool topMost = (User32NativeMethods.GetWindowLong(w, InteropConstants.GWL_EXSTYLE) & InteropConstants.WS_EX_TOPMOST) != 0;
			return new StackSnapshot.Window(w, true, topMost, Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom));
		}

		private static Rectangle VisibleBounds(IntPtr w)
		{
			RECT frame = VisibleFrame(w);
			return Rectangle.FromLTRB(frame.Left, frame.Top, frame.Right, frame.Bottom);
		}

		// Shown (visible, not minimized, not cloaked) and not one of EVE-O's own windows (thumbnails, main window)
		private static bool IsShownForStack(IntPtr w)
		{
			if (!User32NativeMethods.IsWindowVisible(w) || User32NativeMethods.IsIconic(w))
			{
				return false;
			}

			User32NativeMethods.GetWindowThreadProcessId(w, out uint processId);
			if (processId == OwnProcessId)
			{
				return false;
			}

			return !((DwmNativeMethods.DwmGetWindowAttribute(w, DwmNativeMethods.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0) && (cloaked != 0));
		}

		// Could w be under the cursor where reference is: shown, and overlapping reference
		private bool IsInStackBelow(IntPtr w, IntPtr reference)
		{
			return WindowManager.IsShownForStack(w) && this.Overlaps(reference, w);
		}

#if WINDOWS
		public void ActivateWindow(IntPtr handle, AnimationStyle animation, bool focus)
		{
			if (focus)
			{
				this.LastForegroundRefused = !User32NativeMethods.SetForegroundWindow(handle);
				User32NativeMethods.SetFocus(handle);
			}

			uint style = User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_STYLE);

			WindowManager._lastActivateRestored = (style & InteropConstants.WS_MINIMIZE) == InteropConstants.WS_MINIMIZE;
			if ((style & InteropConstants.WS_MINIMIZE) == InteropConstants.WS_MINIMIZE)
			{
				int restore = WindowManager.RestoreCommand(handle);
				switch (animation)
				{
					case AnimationStyle.OriginalAnimation:
						User32NativeMethods.ShowWindowAsync(handle, restore);
						break;
					case AnimationStyle.NoAnimationGlobal:
						TurnOffAnimation();
						User32NativeMethods.ShowWindowAsync(handle, restore);
						RestoreAnimation();
						break;
					case AnimationStyle.NoAnimationEve:
						// The client window's own no-transitions flag covers it (see ClientTransitions)
						User32NativeMethods.ShowWindowAsync(handle, restore);
						break;
				}
			}
		}

		// false: the minimize message wasn't carried out within MINIMIZE_TIMEOUT_MS (see SendMinimize)
		public bool MinimizeWindow(IntPtr handle, AnimationStyle animation, bool enableAnimation, uint timeoutMs = WindowManager.MINIMIZE_TIMEOUT_MS)
		{
			System.Diagnostics.Debug.WriteLine($"MinimizeWindow");
			if (enableAnimation)
			{
				switch (animation)
				{
					case AnimationStyle.OriginalAnimation:
						return WindowManager.SendMinimize(handle, timeoutMs);
					case AnimationStyle.NoAnimationGlobal:
						// The system-wide animation is off only while EVE-O waits, and back on however that ends
						TurnOffAnimation();
						try
						{
							return WindowManager.SendMinimize(handle, timeoutMs);
						}
						finally
						{
							RestoreAnimation();
						}
					case AnimationStyle.NoAnimationEve:
						return WindowManager.SendMinimize(handle, timeoutMs);
				}
			}
			else
			{
				switch (animation)
				{
					case AnimationStyle.OriginalAnimation:
					case AnimationStyle.NoAnimationGlobal:
						TurnOffAnimation();
						try
						{
							return WindowManager.SendMinimize(handle, timeoutMs);
						}
						finally
						{
							RestoreAnimation();
						}
					case AnimationStyle.NoAnimationEve:
						return WindowManager.SendMinimize(handle, timeoutMs);
				}
			}
			return true;
		}

		// How long EVE-O waits for a client to carry out the minimize message it sends (defect 6, SW-05: a Ctrl+click on a
		// frozen client blocked EVE-O for as long as the client was frozen). Ordinary hitches (a first frame after a restore,
		// about 500 ms) stay under it and are waited out as before
		public const uint MINIMIZE_TIMEOUT_MS = IWindowManager.MINIMIZE_TIMEOUT_MS;

		// The minimize message (WM_SYSCOMMAND, SC_MINIMIZE), as SendMessage sent it, waited for timeoutMs at most (by default
		// MINIMIZE_TIMEOUT_MS; less when a Minimize all has spent most of its budget, see MinimizeBudget).
		// false: not carried out within that time; a message the wait timed out on stays queued, so the client may carry it
		// out when it next reads its queue. Not SMTO_ABORTIFHUNG: for a client Windows takes as hung (not reading its queue
		// for 5 s, a long load) it returns at once without sending, and the minimize would be lost, not late
		private static bool SendMinimize(IntPtr handle, uint timeoutMs)
		{
			return User32NativeMethods.SendMessageTimeout(handle, (uint)InteropConstants.WM_SYSCOMMAND, new IntPtr(InteropConstants.SC_MINIMIZE), IntPtr.Zero,
				User32NativeMethods.SMTO_NORMAL, timeoutMs, out IntPtr _) != IntPtr.Zero;
		}
#endif

		public void MinimizeWindowNoActivate(IntPtr handle, AnimationStyle animation)
		{
#if WINDOWS
			if (animation == AnimationStyle.NoAnimationEve)
			{
				// The client window's own no-transitions flag covers it; the system-wide setting stays untouched
				User32NativeMethods.ShowWindowAsync(handle, User32NativeMethods.SW_SHOWMINNOACTIVE);
				return;
			}
			TurnOffAnimation();
			User32NativeMethods.ShowWindowAsync(handle, User32NativeMethods.SW_SHOWMINNOACTIVE);
			RestoreAnimation();
#else
			User32NativeMethods.ShowWindowAsync(handle, User32NativeMethods.SW_SHOWMINNOACTIVE);
#endif
		}

		private const int WPF_ASYNCWINDOWPLACEMENT = 0x0004;

		// Where a minimized window comes back when it's restored, without restoring or activating it: its placement's
		// rcNormalPosition and restore-to-maximized flag, with SW_SHOWMINNOACTIVE, so it stays minimized and inactive.
		// Nothing when it isn't minimized. Not for a window whose restore may be in flight (see ApplyClientLayoutInPlace).
		public void SetRestoredPlacement(IntPtr handle, int left, int top, int width, int height, bool maximized)
		{
			WINDOWPLACEMENT placement = new WINDOWPLACEMENT();
			placement.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
			if (!User32NativeMethods.IsIconic(handle) || !User32NativeMethods.GetWindowPlacement(handle, ref placement))
			{
				return;
			}

			placement.rcNormalPosition = WindowManager.WorkspaceRect(handle, left, top, width, height);
			placement.flags = maximized ? (placement.flags | User32NativeMethods.WPF_RESTORETOMAXIMIZED) : (placement.flags & ~User32NativeMethods.WPF_RESTORETOMAXIMIZED);
			placement.showCmd = WINDOWPLACEMENT.SW_SHOWMINNOACTIVE;
			User32NativeMethods.SetWindowPlacement(handle, ref placement);
		}

		// A window that is up, shown at a place, normal there or then maximized there (SW_SHOWNORMAL at the place first, so a
		// window maximized on another monitor moves). These activate it: only for the client EVE-O has in front already.
		// Posted (WPF_ASYNCWINDOWPLACEMENT), so they are carried out after any restore still queued for the window, and EVE-O
		// never waits for a busy client
		public void ShowPlaced(IntPtr handle, int left, int top, int width, int height, bool maximized)
		{
			WINDOWPLACEMENT placement = new WINDOWPLACEMENT();
			placement.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
			if (User32NativeMethods.IsIconic(handle) || !User32NativeMethods.GetWindowPlacement(handle, ref placement))
			{
				return;
			}

			placement.rcNormalPosition = WindowManager.WorkspaceRect(handle, left, top, width, height);
			placement.flags = (placement.flags & ~User32NativeMethods.WPF_RESTORETOMAXIMIZED) | WPF_ASYNCWINDOWPLACEMENT;
			// The maximized position computed for the place's monitor, not the one the window was maximized on before
			placement.ptMaxPosition = new Point(-1, -1);
			placement.showCmd = WINDOWPLACEMENT.SW_SHOWNORMAL;
			User32NativeMethods.SetWindowPlacement(handle, ref placement);
			if (maximized)
			{
				placement.showCmd = WINDOWPLACEMENT.SW_SHOWMAXIMIZED;
				User32NativeMethods.SetWindowPlacement(handle, ref placement);
			}
		}

		// A place in screen coordinates as a placement's rcNormalPosition: in workspace coordinates for a window that isn't
		// a tool window, i.e. less the offset of the work area on the monitor the place is on (a taskbar at the top or left)
		private static RECT WorkspaceRect(IntPtr handle, int left, int top, int width, int height)
		{
			int dx = 0, dy = 0;
			if ((User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_EXSTYLE) & InteropConstants.WS_EX_TOOLWINDOW) == 0)
			{
				RECT rect = new RECT(left, top, left + width, top + height);
				IntPtr hMonitor = User32NativeMethods.MonitorFromRect(ref rect, User32NativeMethods.MONITOR_DEFAULTTONEAREST);
				User32NativeMethods.MONITORINFO monitor = new User32NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf(typeof(User32NativeMethods.MONITORINFO)) };
				if (User32NativeMethods.GetMonitorInfo(hMonitor, ref monitor))
				{
					dx = monitor.rcWork.Left - monitor.rcMonitor.Left;
					dy = monitor.rcWork.Top - monitor.rcMonitor.Top;
				}
			}

			return new RECT(left - dx, top - dy, left - dx + width, top - dy + height);
		}

		public void MoveWindow(IntPtr handle, int left, int top, int width, int height)
		{
			User32NativeMethods.MoveWindow(handle, left, top, width, height, true);
		}

		// A window moved and sized without activating it or changing its z-order, posted (SWP_ASYNCWINDOWPOS) like the stack
		// moves: carried out by the window's own thread, so EVE-O never waits for a busy client
		public void MoveWindowNoActivateAsync(IntPtr handle, int left, int top, int width, int height)
		{
			User32NativeMethods.SetWindowPos(handle, IntPtr.Zero, left, top, width, height,
				User32NativeMethods.SWP_NOZORDER | User32NativeMethods.SWP_NOACTIVATE | User32NativeMethods.SWP_ASYNCWINDOWPOS);
		}

		public void MaximizeWindow(IntPtr handle)
		{
			User32NativeMethods.ShowWindowAsync(handle, InteropConstants.SW_SHOWMAXIMIZED);
        }

		public (int Left, int Top, int Right, int Bottom) GetWindowPosition(IntPtr handle)
		{
			User32NativeMethods.GetWindowRect(handle, out RECT windowRectangle);

			return (windowRectangle.Left, windowRectangle.Top, windowRectangle.Right, windowRectangle.Bottom);
		}

		public bool GetWindowPlacement(IntPtr handle, out (int Left, int Top, int Right, int Bottom) position, out bool isMaximized)
		{
			position = (0, 0, 0, 0);
			isMaximized = false;

			WINDOWPLACEMENT placement = new WINDOWPLACEMENT();
			placement.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
			if (!User32NativeMethods.GetWindowPlacement(handle, ref placement))
			{
				return false;
			}

			isMaximized = (placement.showCmd == WINDOWPLACEMENT.SW_SHOWMAXIMIZED)
				|| ((placement.flags & User32NativeMethods.WPF_RESTORETOMAXIMIZED) != 0);

			RECT frame = placement.rcNormalPosition;
			User32NativeMethods.MONITORINFO monitor = new User32NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf(typeof(User32NativeMethods.MONITORINFO)) };
			if (User32NativeMethods.GetMonitorInfo(User32NativeMethods.MonitorFromWindow(handle, User32NativeMethods.MONITOR_DEFAULTTONEAREST), ref monitor))
			{
				if ((User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_EXSTYLE) & InteropConstants.WS_EX_TOOLWINDOW) == 0)
				{
					int dx = monitor.rcWork.Left - monitor.rcMonitor.Left;
					int dy = monitor.rcWork.Top - monitor.rcMonitor.Top;
					frame = new RECT(frame.Left + dx, frame.Top + dy, frame.Right + dx, frame.Bottom + dy);
				}
			}

			position = (frame.Left, frame.Top, frame.Right, frame.Bottom);
			return true;
		}

		public bool IsWindowMaximized(IntPtr handle)
		{
			return User32NativeMethods.IsZoomed(handle);
		}

		public bool IsWindowMinimized(IntPtr handle)
		{
			return User32NativeMethods.IsIconic(handle);
		}

		public bool IsOnMonitorOf(IntPtr handle, Rectangle place)
		{
			IntPtr hMonitorWindow = User32NativeMethods.MonitorFromWindow(handle, User32NativeMethods.MONITOR_DEFAULTTONEAREST);
			RECT rect = new RECT(place.Left, place.Top, place.Right, place.Bottom);
			IntPtr hMonitorRect = User32NativeMethods.MonitorFromRect(ref rect, User32NativeMethods.MONITOR_DEFAULTTONEAREST);

			if (hMonitorWindow == hMonitorRect && hMonitorWindow != IntPtr.Zero)
			{
				return true;
			}

			User32NativeMethods.MONITORINFOEX infoWindow = new User32NativeMethods.MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(User32NativeMethods.MONITORINFOEX)) };
			User32NativeMethods.MONITORINFOEX infoRect = new User32NativeMethods.MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(User32NativeMethods.MONITORINFOEX)) };

			if (User32NativeMethods.GetMonitorInfo(hMonitorWindow, ref infoWindow) && User32NativeMethods.GetMonitorInfo(hMonitorRect, ref infoRect))
			{
				return string.Equals(infoWindow.szDevice, infoRect.szDevice, StringComparison.OrdinalIgnoreCase);
			}

			return false;
		}

		public (Rectangle MonitorBounds, Rectangle WorkArea) GetNearestMonitor(Rectangle rect)
		{
			RECT r = new RECT(rect.Left, rect.Top, rect.Right, rect.Bottom);
			IntPtr hMonitor = User32NativeMethods.MonitorFromRect(ref r, User32NativeMethods.MONITOR_DEFAULTTONEAREST);
			User32NativeMethods.MONITORINFO info = new User32NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf(typeof(User32NativeMethods.MONITORINFO)) };
			if (User32NativeMethods.GetMonitorInfo(hMonitor, ref info))
			{
				Rectangle monitorBounds = new Rectangle(info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right - info.rcMonitor.Left, info.rcMonitor.Bottom - info.rcMonitor.Top);
				Rectangle workArea = new Rectangle(info.rcWork.Left, info.rcWork.Top, info.rcWork.Right - info.rcWork.Left, info.rcWork.Bottom - info.rcWork.Top);
				return (monitorBounds, workArea);
			}

			return (Rectangle.Empty, Rectangle.Empty);
		}

		public IReadOnlyList<Rectangle> GetAllMonitorBounds()
		{
			List<Rectangle> monitors = new List<Rectangle>();
			User32NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr hdcMonitor, ref RECT bounds, IntPtr data) =>
			{
				monitors.Add(new Rectangle(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top));
				return true;
			}, IntPtr.Zero);
			return monitors;
		}

		public Rectangle GetNearestWorkArea(Rectangle rect)
		{
			return this.GetNearestMonitor(rect).WorkArea;
		}

		// Is the window the active window of its own thread's input queue, whether or not that thread is in the foreground.
		// A window's thread normally has no active window while another thread is in the foreground: it is deactivated
		// (WM_ACTIVATE, WA_INACTIVE) when the foreground moves away. A minimized window that still is (Windows activated it
		// while it carried out a minimize during a switch, and it was never deactivated after) takes the foreground when it
		// is restored, even with SW_SHOWNOACTIVATE (see PrewarmStealGuard). Reads window-manager state only, as HotkeyHold's
		// caret check does (GetGUIThreadInfo); nothing inside the client is touched
		public bool IsActiveInOwnThread(IntPtr handle)
		{
			uint thread = User32NativeMethods.GetWindowThreadProcessId(handle, out uint _);
			if (thread == 0)
			{
				return false;
			}

			User32NativeMethods.GUITHREADINFO info = new User32NativeMethods.GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(User32NativeMethods.GUITHREADINFO)) };
			return User32NativeMethods.GetGUIThreadInfo(thread, ref info) && (info.hwndActive == handle);
		}

		public IDwmThumbnail GetLiveThumbnail(IntPtr destination, IntPtr source)
		{
			IDwmThumbnail thumbnail = new DwmThumbnail(this);
			thumbnail.Register(destination, source);

			return thumbnail;
		}

		public Image GetStaticThumbnail(IntPtr source)
		{
			var sourceContext = User32NativeMethods.GetDC(source);

			User32NativeMethods.GetClientRect(source, out RECT windowRect);

			var width = windowRect.Right - windowRect.Left;
			var height = windowRect.Bottom - windowRect.Top;

			// Check if there is anything to make thumbnail of
			if ((width < WINDOW_SIZE_THRESHOLD) || (height < WINDOW_SIZE_THRESHOLD))
			{
                User32NativeMethods.ReleaseDC(source, sourceContext);

                return null;
			}

			var destContext = Gdi32NativeMethods.CreateCompatibleDC(sourceContext);
			var bitmap = Gdi32NativeMethods.CreateCompatibleBitmap(sourceContext, width, height);

			var oldBitmap = Gdi32NativeMethods.SelectObject(destContext, bitmap);
			Gdi32NativeMethods.BitBlt(destContext, 0, 0, width, height, sourceContext, 0, 0, Gdi32NativeMethods.SRCCOPY);
			Gdi32NativeMethods.SelectObject(destContext, oldBitmap);
			Gdi32NativeMethods.DeleteDC(destContext);
			User32NativeMethods.ReleaseDC(source, sourceContext);

			Image image = Image.FromHbitmap(bitmap);
			Gdi32NativeMethods.DeleteObject(bitmap);

			return image;
		}
	}
}