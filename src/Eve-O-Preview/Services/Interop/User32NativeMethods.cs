using System;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
	static partial class User32NativeMethods
	{
		public const int SW_SHOWNORMAL = 1;
		public const int SW_SHOWMAXIMIZED = 3;
		public const int SW_SHOWNOACTIVATE = 4;
		public const int SW_MINIMIZE = 6;
		public const int SW_SHOWMINNOACTIVE = 7;
		public const int SW_RESTORE = 9;

		public const uint SPI_SETANIMATION = 0x0049;
		public const uint SPI_GETANIMATION = 0x0048;

		public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

		public static readonly IntPtr HWND_TOP = new IntPtr(0);
		public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
		public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

		public const uint SWP_NOSIZE = 0x0001;
		public const uint SWP_NOMOVE = 0x0002;
		public const uint SWP_NOZORDER = 0x0004;
		public const uint SWP_NOACTIVATE = 0x0010;
		public const uint SWP_FRAMECHANGED = 0x0020;
		public const uint SWP_ASYNCWINDOWPOS = 0x4000;

		public const uint GW_HWNDNEXT = 2;
		public const uint GW_HWNDPREV = 3;

		public const uint GW_OWNER = 4;

#if LINUX
		// The client's X11 window id, which Wine's X11 driver keeps on the window (WmctrlCommand.WINE_X11_WINDOW_PROPERTY), or
		// zero when it keeps none: read only, for wmctrl -i -a (WindowManager.WineActivateWindow)
		public static IntPtr GetWineX11WindowId(IntPtr hWnd)
		{
			return User32NativeMethods.GetProp(hWnd, WmctrlCommand.WINE_X11_WINDOW_PROPERTY);
		}
#endif

		public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
		public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

		// SendMessage that waits uTimeout ms at most; 0 if it failed or timed out
		public const uint SMTO_NORMAL = 0x0000;

		public const uint MONITOR_DEFAULTTONEAREST = 2;
		public const int WPF_RESTORETOMAXIMIZED = 0x0002;
		public const int CCHDEVICENAME = 32;

		[StructLayout(LayoutKind.Sequential)]
		public struct MONITORINFO
		{
			public int cbSize;
			public RECT rcMonitor;
			public RECT rcWork;
			public uint dwFlags;
		}

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		public struct MONITORINFOEX
		{
			public int cbSize;
			public RECT rcMonitor;
			public RECT rcWork;
			public uint dwFlags;
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCHDEVICENAME)]
			public string szDevice;
		}

		[StructLayout(LayoutKind.Sequential)]
		public struct GUITHREADINFO
		{
			public int cbSize;
			public uint flags;
			public IntPtr hwndActive;
			public IntPtr hwndFocus;
			public IntPtr hwndCapture;
			public IntPtr hwndMenuOwner;
			public IntPtr hwndMoveSize;
			public IntPtr hwndCaret;
			public RECT rcCaret;
		}
	}
}