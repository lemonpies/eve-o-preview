using System;
using System.Runtime.InteropServices;

namespace EveOPreview.UI.Hotkeys
{
	// The types of KeyboardReleaseHook's Windows calls; the calls are in KeyboardReleaseHookNativeMethods.Imports.cs (the unit
	// tests swap that file for their own, which never runs the hook)
	static partial class KeyboardReleaseHookNativeMethods
	{
		public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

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
