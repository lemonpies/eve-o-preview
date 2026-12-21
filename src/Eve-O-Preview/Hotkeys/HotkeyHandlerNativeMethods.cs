namespace EveOPreview.UI.Hotkeys
{
	static partial class HotkeyHandlerNativeMethods
	{

		public const uint WM_HOTKEY = 0x0312;

		public const uint MOD_ALT = 0x1;
		public const uint MOD_CONTROL = 0x2;
		public const uint MOD_SHIFT = 0x4;
		// No WM_HOTKEY for the keyboard's repeats while the key is held: one per press. A flag of the registration, not part of the key
		public const uint MOD_NOREPEAT = 0x4000;
	}
}