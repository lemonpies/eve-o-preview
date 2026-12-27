using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Implementation
{
	public partial class WindowManager
	{
		// Window z-order only: nothing below activates a window or sends it input. Moves are ASYNC, so each is carried
		// out by the moved window's own thread and EVE-O never waits for a busy client.
		private const uint STACK_FLAGS = User32NativeMethods.SWP_NOMOVE | User32NativeMethods.SWP_NOSIZE | User32NativeMethods.SWP_NOACTIVATE | User32NativeMethods.SWP_ASYNCWINDOWPOS;
		// EVE-O's own process, whose windows (previews, main window) the stack look leaves out. Settable as a test seam
		// only: L1's windows have simulated pids, so its tests set the pid their EVE-O windows have
		internal static uint OwnProcessId { get; set; } = (uint)Environment.ProcessId;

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
			return User32NativeMethods.IsWindowVisible(handle) && !WindowManager.IsCloaked(handle);
		}

		// Visible to Windows, but not on the screen: on another virtual desktop, or hidden by the shell or its app
		internal static bool IsCloaked(IntPtr handle)
		{
			return (DwmNativeMethods.DwmGetWindowAttribute(handle, DwmNativeMethods.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0) && (cloaked != 0);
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
			RECT handleFrame = VisibleFrame(handle);
			foreach (IntPtr w in WindowManager.WalkZOrder(handle, User32NativeMethods.GW_HWNDNEXT))
			{
				if (WindowManager.IsInStackBelow(w, handleFrame))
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
			RECT handleFrame = VisibleFrame(handle);
			foreach (IntPtr w in WindowManager.WalkZOrder(handle, User32NativeMethods.GW_HWNDNEXT))
			{
				if (!WindowManager.IsInStackBelow(w, handleFrame))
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
				foreach (IntPtr w in WindowManager.WalkZOrder(first, User32NativeMethods.GW_HWNDPREV))
				{
					zOrder.Add(WindowManager.ReadStackWindow(w));
					pending.Remove(w);
				}

				zOrder.Reverse();
				zOrder.Add(WindowManager.ReadStackWindow(first));
				pending.Remove(first);

				foreach (IntPtr w in WindowManager.WalkZOrder(first, User32NativeMethods.GW_HWNDNEXT))
				{
					if (pending.Count == 0)
					{
						break;
					}

					zOrder.Add(WindowManager.ReadStackWindow(w));
					pending.Remove(w);
				}
			}

			return new StackSnapshot(clients, zOrder, WindowManager.VisibleBounds);
		}

		internal static IEnumerable<IntPtr> WalkZOrder(IntPtr start, uint direction, int maxSteps = 20000)
		{
			return WindowManager.WalkZOrder(start, w => User32NativeMethods.GetWindow(w, direction), maxSteps);
		}

		// Walks the z-order from start using nextWindow until the end of the chain, a cycle (HashSet), or maxSteps (MSDN
		// GetWindow loop hazard). Stops before returning an already-seen window. If start itself moves ahead of the walk on
		// another thread (a client raising to the top of the normal band during an upward walk from it), meeting start once
		// at its new place steps past it rather than cutting the walk short there.
		internal static IEnumerable<IntPtr> WalkZOrder(IntPtr start, Func<IntPtr, IntPtr> nextWindow, int maxSteps = 20000)
		{
			if ((start == IntPtr.Zero) || (nextWindow == null))
			{
				yield break;
			}

			var seen = new HashSet<IntPtr>();
			IntPtr current = nextWindow(start);
			int steps = 0;

			while ((current != IntPtr.Zero) && (steps < maxSteps) && seen.Add(current))
			{
				if (current != start)
				{
					yield return current;
				}
				steps++;
				current = nextWindow(current);
			}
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
			if (processId == WindowManager.OwnProcessId)
			{
				return false;
			}

			return !WindowManager.IsCloaked(w);
		}

		// Could w be under the cursor where reference is: shown, and overlapping reference. The walks below one window read
		// its frame once (it doesn't move during the walk), not once per window they pass
		private static bool IsInStackBelow(IntPtr w, RECT referenceFrame)
		{
			return WindowManager.IsShownForStack(w) && WindowManager.Overlaps(referenceFrame, VisibleFrame(w));
		}

	}
}
