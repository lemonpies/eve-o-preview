using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Implementation
{
	public partial class WindowManager
	{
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

			isMaximized = (placement.showCmd == User32NativeMethods.SW_SHOWMAXIMIZED)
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

		public Size GetClientAreaSize(IntPtr handle)
		{
			if (!User32NativeMethods.GetClientRect(handle, out RECT clientRectangle))
			{
				return Size.Empty;
			}

			return new Size(clientRectangle.Right - clientRectangle.Left, clientRectangle.Bottom - clientRectangle.Top);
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
			if (sourceContext == IntPtr.Zero)
			{
				return null;
			}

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
			if (destContext == IntPtr.Zero)
			{
				User32NativeMethods.ReleaseDC(source, sourceContext);

				return null;
			}

			var bitmap = Gdi32NativeMethods.CreateCompatibleBitmap(sourceContext, width, height);
			if (bitmap == IntPtr.Zero)
			{
				Gdi32NativeMethods.DeleteDC(destContext);
				User32NativeMethods.ReleaseDC(source, sourceContext);

				return null;
			}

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
