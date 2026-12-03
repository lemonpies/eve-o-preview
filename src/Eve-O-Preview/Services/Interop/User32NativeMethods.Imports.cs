using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace EveOPreview.Services.Interop
{
	static partial class User32NativeMethods
	{
		[DllImport("user32.dll")]
		public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

		[DllImport("user32.dll")]
		public static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);

		[DllImport("user32.dll")]
		public static extern bool IsWindowVisible(IntPtr hWnd);

		// Asks for a WM_MOUSEHOVER on one of EVE-O's own windows (the settings window's page list)
		[DllImport("user32.dll")]
		public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT data);

		[DllImport("user32.dll")]
		public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		public static extern int GetWindowTextLength(IntPtr hWnd);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		public static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);

#if LINUX
		// Read only, one named property of an EVE window (GetWineX11WindowId); never SetProp or RemoveProp
		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		public static extern IntPtr GetProp(IntPtr hWnd, string name);
#endif

		[DllImport("user32.dll")]
		public static extern IntPtr GetForegroundWindow();

		[DllImport("user32.dll")]
		public static extern bool SetForegroundWindow(IntPtr window);

		[DllImport("user32.dll")]
		public static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

		[DllImport("User32.dll")]
		public static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

		[DllImport("user32.dll", SetLastError = true)]
		public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

		// Read only, on another program's window (never EVE): class icon fallback when WM_GETICON gives none
		[DllImport("user32.dll", EntryPoint = "GetClassLongPtrW", CharSet = CharSet.Unicode, SetLastError = true)]
		public static extern IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex);

		[DllImport("user32.dll", SetLastError = true)]
		public static extern UInt32 GetWindowLong(IntPtr hWnd, int nIndex);

		[DllImport("user32.dll")]
		public static extern int SetWindowLong(IntPtr hWnd, int nIndex, UInt32 dwNewLong);

		[DllImport("user32.dll")]
		public static extern int GetWindowRect(IntPtr hWnd, out RECT rect);

		[DllImport("user32.dll")]
		public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

		[DllImport("user32.dll")]
		public static extern bool SetWindowPlacement(IntPtr hWnd, [In] ref WINDOWPLACEMENT lpwndpl);

		[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		public static extern uint RegisterWindowMessage(string message);

		[DllImport("user32.dll", SetLastError = true)]
		public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool IsIconic(IntPtr hWnd);

		[DllImport("user32.dll")]
		public static extern bool IsZoomed(IntPtr hWnd);

		[DllImport("user32.dll")]
		public static extern IntPtr GetDC(IntPtr hWnd);

		[DllImport("user32.dll")]
		public static extern IntPtr ReleaseDC(IntPtr hWnd, IntPtr hdc);

		[DllImport("user32.dll")]
		public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

		[DllImport("user32.dll")]
		public static extern IntPtr MonitorFromRect(ref RECT lprc, uint dwFlags);

		[DllImport("user32.dll")]
		public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

		[DllImport("user32.dll")]
		public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);

		[DllImport("user32.dll")]
		public static extern long SystemParametersInfo(long uAction, int lpvParam, ref ANIMATIONINFO uParam, int fuWinIni);

		[DllImport("user32.dll")]
		public static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO info);

		[DllImport("user32.dll")]
		public static extern short GetAsyncKeyState(int vKey);

		// The status-effect glow's own layered window (BleedGlowWindow): per-pixel alpha from EVE-O's own bitmap, on EVE-O's own window
		// only. The first form gives the picture, the place and the constant alpha; the second the constant alpha alone (no place, no size
		// and no source: the window keeps its picture), which is how the pulse changes the glow without painting it again
		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, IntPtr psize, IntPtr hdcSrc, IntPtr pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);

		// The glow's picture into its window: a memory DC of EVE-O's own (no screen or window DC: hdcDst is null, the default palette)
		// holding a bitmap made from the premultiplied picture, given to UpdateLayeredWindow with the place, the size and the constant
		// alpha, then let go of again
		static partial void PushLayeredPicture(IntPtr window, Bitmap picture, Rectangle bounds, byte constantAlpha, ref bool done)
		{
			IntPtr memory = Gdi32NativeMethods.CreateCompatibleDC(IntPtr.Zero);
			if (memory == IntPtr.Zero)
			{
				return;
			}

			IntPtr bitmap = IntPtr.Zero;
			IntPtr old = IntPtr.Zero;
			try
			{
				bitmap = picture.GetHbitmap(Color.FromArgb(0));
				old = Gdi32NativeMethods.SelectObject(memory, bitmap);
				POINT place = new POINT { X = bounds.X, Y = bounds.Y };
				SIZE size = new SIZE { CX = bounds.Width, CY = bounds.Height };
				POINT source = new POINT();
				BLENDFUNCTION blend = User32NativeMethods.GlowBlend(constantAlpha);
				done = User32NativeMethods.UpdateLayeredWindow(window, IntPtr.Zero, ref place, ref size, memory, ref source, 0, ref blend, User32NativeMethods.ULW_ALPHA);
			}
			finally
			{
				if (old != IntPtr.Zero)
				{
					Gdi32NativeMethods.SelectObject(memory, old);
				}

				if (bitmap != IntPtr.Zero)
				{
					Gdi32NativeMethods.DeleteObject(bitmap);
				}

				Gdi32NativeMethods.DeleteDC(memory);
			}
		}

		static partial void PushLayeredAlpha(IntPtr window, byte constantAlpha, ref bool done)
		{
			BLENDFUNCTION blend = User32NativeMethods.GlowBlend(constantAlpha);
			done = User32NativeMethods.UpdateLayeredWindow(window, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref blend, User32NativeMethods.ULW_ALPHA);
		}

		// Right under the overlay, so the labels, the border and the icons stay over the glow; no move, no size and no activation
		static partial void PlaceLayeredUnder(IntPtr window, IntPtr above, ref bool done)
		{
			done = User32NativeMethods.SetWindowPos(window, above, 0, 0, 0, 0,
				User32NativeMethods.SWP_NOMOVE | User32NativeMethods.SWP_NOSIZE | User32NativeMethods.SWP_NOACTIVATE);
		}

		// The picture's own alpha per pixel (it is premultiplied), times the constant alpha
		private static BLENDFUNCTION GlowBlend(byte constantAlpha)
		{
			return new BLENDFUNCTION
			{
				BlendOp = User32NativeMethods.AC_SRC_OVER,
				BlendFlags = 0,
				SourceConstantAlpha = constantAlpha,
				AlphaFormat = User32NativeMethods.AC_SRC_ALPHA
			};
		}
	}
}
