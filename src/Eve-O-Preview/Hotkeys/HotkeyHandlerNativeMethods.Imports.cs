using System;
using System.Runtime.InteropServices;

namespace EveOPreview.UI.Hotkeys
{
	static partial class HotkeyHandlerNativeMethods
	{
		[DllImport("user32.dll")]
		public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

		[DllImport("user32.dll")]
		public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

		[DllImport("user32.dll")]
		public static extern int GetMessageTime();
	}
}
