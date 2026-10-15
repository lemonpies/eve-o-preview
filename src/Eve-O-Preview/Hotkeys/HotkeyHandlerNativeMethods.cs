using System;
using System.Runtime.InteropServices;

namespace EveOPreview.UI.Hotkeys
{
	static partial class HotkeyHandlerNativeMethods
	{

		public const uint WM_HOTKEY = 0x0312;

		public const uint MOD_ALT = 0x1;
		public const uint MOD_CONTROL = 0x2;
		public const uint MOD_SHIFT = 0x4;
	}
}