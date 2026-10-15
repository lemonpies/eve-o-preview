using System;

namespace EveOPreview.Services
{
	public static class InteropConstants
	{
		public const int GWL_STYLE = (-16);
		public const int GWL_EXSTYLE = (-20);

		// Window Styles 
		public const UInt32 WS_POPUP = 0x80000000;
		public const UInt32 WS_MINIMIZE = 0x20000000;
		public const UInt32 WS_VISIBLE = 0x10000000;
		public const UInt32 WS_CLIPSIBLINGS = 0x4000000;
		public const UInt32 WS_MAXIMIZE = 0x1000000;
		public const UInt32 WS_CAPTION = 0xC00000;
		public const UInt32 WS_THICKFRAME = 0x40000;

		// Extended Window Styles 
		public const UInt32 WS_EX_TOPMOST = 0x0008;
		public const UInt32 WS_EX_TOOLWINDOW = 0x0080;
		public const UInt32 WS_EX_APPWINDOW = 0x40000;
		public const UInt32 WS_EX_LAYERED = 0x00080000;

		public const int WM_SIZE = 5;
		public const int WM_SYSCOMMAND = 0x0112;

		public const int SC_MINIMIZE = 0xf020;

		public const int SIZE_RESTORED = 0;
		public const int SIZE_MINIMIZED = 1;
		public const int SIZE_MAXIMIZED = 2;

		public const int SW_SHOWNORMAL = 1;
		public const int SW_SHOWMINIMIZED = 2;
		public const int SW_SHOWMAXIMIZED = 3;
		public const int SW_RESTORE = 9;

		public const int WM_DWMCOMPOSITIONCHANGED = 0x031E;
		public const int WM_MOUSEACTIVATE = 0x0021;
		public const int MA_NOACTIVATE = 3;
	}
}
