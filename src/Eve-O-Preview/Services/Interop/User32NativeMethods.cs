using System;
using System.Drawing;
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
		public const uint SMTO_BLOCK = 0x0001;
		public const uint SMTO_ABORTIFHUNG = 0x0002;

		// Read-only window icon query for another program's window (never EVE)
		public const uint WM_GETICON = 0x007F;
		public static readonly IntPtr ICON_SMALL = new IntPtr(0);
		public static readonly IntPtr ICON_BIG = new IntPtr(1);
		public static readonly IntPtr ICON_SMALL2 = new IntPtr(2);
		public const int GCLP_HICON = -14;
		public const int GCLP_HICONSM = -34;
		public const uint WINDOW_ICON_TIMEOUT_MS = 100;

		// Read-only icon handle lookup for another program's window (never EVE). The returned handle
		// belongs to the other program and is never destroyed by EVE-O.
		public static IntPtr GetWindowIconHandle(IntPtr window, int processId, string programName, Func<int, bool> isKnownEveClient = null)
		{
			if ((window == IntPtr.Zero) || (processId <= 0) || string.IsNullOrWhiteSpace(programName)
				|| Implementation.ProcessMonitor.IsEveProcessName(programName.Trim()))
			{
				return IntPtr.Zero;
			}

			User32NativeMethods.GetWindowThreadProcessId(window, out uint owner);
			if (owner != (uint)processId)
			{
				return IntPtr.Zero;
			}

			// Right before the read: never a window of an EVE client EVE-O knows, should Windows have reused the process id
			if ((isKnownEveClient != null) && isKnownEveClient((int)owner))
			{
				return IntPtr.Zero;
			}

			const uint flags = User32NativeMethods.SMTO_ABORTIFHUNG | User32NativeMethods.SMTO_BLOCK;
			IntPtr[] sizes = { User32NativeMethods.ICON_SMALL2, User32NativeMethods.ICON_SMALL, User32NativeMethods.ICON_BIG };
			foreach (IntPtr size in sizes)
			{
				IntPtr sent = User32NativeMethods.SendMessageTimeout(window, User32NativeMethods.WM_GETICON, size, IntPtr.Zero, flags, User32NativeMethods.WINDOW_ICON_TIMEOUT_MS, out IntPtr icon);
				if (sent == IntPtr.Zero)
				{
					// Hung window (timed out) or window gone: stop at once so we wait at most 100 ms and fall back to the generic icon
					return IntPtr.Zero;
				}

				if (icon != IntPtr.Zero)
				{
					return icon;
				}
			}

			IntPtr smallClassIcon = User32NativeMethods.GetClassLongPtr(window, User32NativeMethods.GCLP_HICONSM);
			if (smallClassIcon != IntPtr.Zero)
			{
				return smallClassIcon;
			}

			return User32NativeMethods.GetClassLongPtr(window, User32NativeMethods.GCLP_HICON);
		}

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

		// The status-effect glow's own window (BleedGlowWindow), and the status symbols' (MarkerSymbolWindow) the same way: its picture, place and constant alpha, or its constant alpha alone (the
		// pulse), through UpdateLayeredWindow, and its place in the z-order right under the preview's overlay. Only on EVE-O's own window,
		// and nothing is read from the screen. The bodies are in User32NativeMethods.Imports.cs, beside the import; the test builds leave
		// that file out (L1.Tests, RealWindow.Tests, Layout.Tests), and the compiler the calls with it, so there the glow keeps its state and nothing
		// reaches Windows. Each sets done when it ran
		static partial void PushLayeredPicture(IntPtr window, Bitmap picture, Rectangle bounds, byte constantAlpha, ref bool done);
		static partial void PushLayeredAlpha(IntPtr window, byte constantAlpha, ref bool done);
		static partial void PlaceLayeredUnder(IntPtr window, IntPtr above, ref bool done);

		// Whether the call reached Windows: false in the test builds
		public static bool UpdateGlowPicture(IntPtr window, Bitmap picture, Rectangle bounds, byte constantAlpha)
		{
			bool done = false;
			User32NativeMethods.PushLayeredPicture(window, picture, bounds, constantAlpha, ref done);
			return done;
		}

		public static bool UpdateGlowAlpha(IntPtr window, byte constantAlpha)
		{
			bool done = false;
			User32NativeMethods.PushLayeredAlpha(window, constantAlpha, ref done);
			return done;
		}

		public static bool PlaceGlowUnder(IntPtr window, IntPtr above)
		{
			bool done = false;
			User32NativeMethods.PlaceLayeredUnder(window, above, ref done);
			return done;
		}

		// The glow window's own extended styles; the others it has are InteropConstants'
		public const uint WS_EX_TRANSPARENT = 0x00000020;
		public const uint WS_EX_LAYERED = 0x00080000;

		public const uint ULW_ALPHA = 0x00000002;
		public const byte AC_SRC_OVER = 0x00;
		public const byte AC_SRC_ALPHA = 0x01;

		[StructLayout(LayoutKind.Sequential)]
		public struct POINT
		{
			public int X;
			public int Y;
		}

		[StructLayout(LayoutKind.Sequential)]
		public struct SIZE
		{
			public int CX;
			public int CY;
		}

		[StructLayout(LayoutKind.Sequential, Pack = 1)]
		public struct BLENDFUNCTION
		{
			public byte BlendOp;
			public byte BlendFlags;
			public byte SourceConstantAlpha;
			public byte AlphaFormat;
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
