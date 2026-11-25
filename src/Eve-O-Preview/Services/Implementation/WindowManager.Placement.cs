using EveOPreview.Configuration;
using EveOPreview.Services.Interop;
using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Implementation
{
	public partial class WindowManager
	{
		// A minimized window shown again without activating it, as it was before. SW_SHOWNOACTIVATE shows it at its restored
		// size, and a window that restores to maximized it leaves minimized (the lab, r309: a maximized test client was not
		// restored, still 160x28 at -32000,-32000), so that one is restored maximized by a posted placement instead. Posted
		// (WPF_ASYNCWINDOWPLACEMENT), as ShowPlaced, so EVE-O never waits for a busy client
		public void ShowWindowNoActivate(IntPtr handle)
		{
			if (!User32NativeMethods.IsIconic(handle))
			{
				return;
			}

			if (WindowManager.RestoreCommand(handle, out WINDOWPLACEMENT placement) == User32NativeMethods.SW_SHOWMAXIMIZED)
			{
				placement.flags |= WPF_ASYNCWINDOWPLACEMENT;
				placement.showCmd = User32NativeMethods.SW_SHOWMAXIMIZED;
				User32NativeMethods.SetWindowPlacement(handle, ref placement);
				return;
			}

			User32NativeMethods.ShowWindowAsync(handle, User32NativeMethods.SW_SHOWNOACTIVATE);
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
			return WindowManager.RestoreCommand(handle, out _);
		}

		// The same, with the placement it read (its length set, the rest empty when the read failed)
		private static int RestoreCommand(IntPtr handle, out WINDOWPLACEMENT placement)
		{
			placement = new WINDOWPLACEMENT();
			placement.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
			if (User32NativeMethods.GetWindowPlacement(handle, ref placement)
				&& (((placement.flags & User32NativeMethods.WPF_RESTORETOMAXIMIZED) != 0) || (placement.showCmd == User32NativeMethods.SW_SHOWMAXIMIZED)))
			{
				return User32NativeMethods.SW_SHOWMAXIMIZED;
			}

			return User32NativeMethods.SW_RESTORE;
		}

		public void MinimizeWindowNoActivate(IntPtr handle, AnimationStyle animation)
		{
			// Posted (ShowWindowAsync), carried out later by the client's thread. A system-wide animation
			// toggle here would restore before the client acts on it (review P2-08); the client window's
			// own no-transitions flag covers it when set (NoAnimationEve and NoAnimationGlobal / ClientTransitions)
			User32NativeMethods.ShowWindowAsync(handle, User32NativeMethods.SW_SHOWMINNOACTIVE);
		}

		public void MinimizeWindowAsync(IntPtr handle)
		{
			// Posted (ShowWindowAsync SW_MINIMIZE), carried out later by the client's thread.
			// Minimizes the window and activates the next top-level window in Z-order,
			// ensuring a client whose late restore lands after Minimize all does not keep the foreground.
			User32NativeMethods.ShowWindowAsync(handle, User32NativeMethods.SW_MINIMIZE);
		}

		private const int WPF_ASYNCWINDOWPLACEMENT = 0x0004;

		// Where a minimized window comes back when it's restored, without restoring or activating it: its placement's
		// rcNormalPosition and restore-to-maximized flag, with SW_SHOWMINNOACTIVE, so it stays minimized and inactive. Nothing
		// when it isn't minimized. Not for a window whose restore may be in flight (see ApplyClientLayoutInPlace). Posted
		// (WPF_ASYNCWINDOWPLACEMENT), as ShowPlaced, so EVE-O never waits for a busy or hung minimized client (a profile
		// switch, a pick); it goes into the client's queue ahead of a restore EVE-O posts later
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
			placement.flags |= WPF_ASYNCWINDOWPLACEMENT;
			// The maximized position computed for the place's monitor, not the one the window was maximized on before (as
			// ShowPlaced)
			placement.ptMaxPosition = new Point(-1, -1);
			placement.showCmd = User32NativeMethods.SW_SHOWMINNOACTIVE;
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
			placement.showCmd = User32NativeMethods.SW_SHOWNORMAL;
			User32NativeMethods.SetWindowPlacement(handle, ref placement);
			if (maximized)
			{
				placement.showCmd = User32NativeMethods.SW_SHOWMAXIMIZED;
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

		// A window moved and sized without activating it or changing its z-order, posted (SWP_ASYNCWINDOWPOS) like the stack
		// moves: carried out by the window's own thread, so EVE-O never waits for a busy client
		public void MoveWindowNoActivateAsync(IntPtr handle, int left, int top, int width, int height)
		{
			User32NativeMethods.SetWindowPos(handle, IntPtr.Zero, left, top, width, height,
				User32NativeMethods.SWP_NOZORDER | User32NativeMethods.SWP_NOACTIVATE | User32NativeMethods.SWP_ASYNCWINDOWPOS);
		}
	}
}
