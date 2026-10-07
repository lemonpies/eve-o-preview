using System;
using System.Runtime.InteropServices;

namespace EveOPreview.UI.Hotkeys
{
	// The types of MouseHotkeyHook's Windows calls; the calls are in MouseHotkeyHookNativeMethods.Imports.cs (L1 swaps that
	// file for its own, which never runs the hook)
	static partial class MouseHotkeyHookNativeMethods
	{
		public delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

		[StructLayout(LayoutKind.Sequential)]
		public struct MSG
		{
			public IntPtr hwnd;
			public uint message;
			public IntPtr wParam;
			public IntPtr lParam;
			public uint time;
			public int ptX;
			public int ptY;
		}
	}
}
