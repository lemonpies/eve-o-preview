using System;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	// What a hotkey may be, and its text in the profile and the settings. Keys and mouse buttons are written as
	// KeysConverter writes them ("F13", "Ctrl+XButton2"). The wheel has no Keys value, so it gets four virtual-key codes
	// Windows leaves unassigned (0x3A-0x3D, which RegisterHotKey never sees: see MouseHotkeyHook) and the names
	// "WheelUp", "WheelDown", "WheelLeft" (tilt left), "WheelRight" (tilt right) after the modifiers: "Ctrl+WheelUp"
	static class HotkeyText
	{
		public const Keys WheelUp = (Keys)0x3A;
		public const Keys WheelDown = (Keys)0x3B;
		public const Keys WheelLeft = (Keys)0x3C;
		public const Keys WheelRight = (Keys)0x3D;

		private static readonly KeysConverter Converter = new KeysConverter();

		// A mouse hotkey (see MouseHotkeyHook): the middle or a side button, or the wheel
		public static bool IsMouseHotkey(Keys keyCode)
		{
			return (keyCode == Keys.MButton) || (keyCode == Keys.XButton1) || (keyCode == Keys.XButton2) || HotkeyText.IsWheel(keyCode);
		}

		public static bool IsWheel(Keys keyCode)
		{
			return (keyCode >= HotkeyText.WheelUp) && (keyCode <= HotkeyText.WheelRight);
		}

		// Why this can't be a hotkey, or null. Left and right would break every click; the wheel turned without Ctrl,
		// Shift or Alt would stop scrolling (and EVE's camera zoom)
		public static string RefusalReason(Keys hotkey)
		{
			Keys keyCode = hotkey & Keys.KeyCode;
			if ((keyCode == Keys.LButton) || (keyCode == Keys.RButton))
			{
				return "the left and right mouse buttons can't be hotkeys";
			}

			if (((keyCode == HotkeyText.WheelUp) || (keyCode == HotkeyText.WheelDown)) && ((hotkey & Keys.Modifiers) == Keys.None))
			{
				return "the wheel turned up or down needs Ctrl, Shift or Alt";
			}

			return null;
		}

		public static string Format(Keys hotkey)
		{
			Keys keyCode = hotkey & Keys.KeyCode;
			string wheel = HotkeyText.WheelName(keyCode);
			if (wheel == null)
			{
				return HotkeyText.Converter.ConvertToInvariantString(hotkey);
			}

			// The modifiers as KeysConverter writes them, with the wheel in place of a key
			string withKey = HotkeyText.Converter.ConvertToInvariantString((hotkey & Keys.Modifiers) | Keys.F1);
			return withKey.Substring(0, withKey.Length - "F1".Length) + wheel;
		}

		// A wheel hotkey's text ("Ctrl+WheelUp", any case): true, with the hotkey (Keys.None if the modifiers don't
		// parse). Anything else: false, for parseKeys to read as keys. parseKeys reads the modifiers, with F1 in place of
		// the wheel, so they are read exactly as they are for keys
		public static bool TryParseWheel(string hotkey, Func<string, Keys> parseKeys, out Keys result)
		{
			result = Keys.None;
			if (string.IsNullOrWhiteSpace(hotkey))
			{
				return false;
			}

			int plus = hotkey.LastIndexOf('+');
			Keys wheel = HotkeyText.WheelByName(hotkey.Substring(plus + 1).Trim());
			if (wheel == Keys.None)
			{
				return false;
			}

			if (plus < 0)
			{
				result = wheel;
				return true;
			}

			Keys modifiers = parseKeys(hotkey.Substring(0, plus + 1) + "F1");
			if ((modifiers & Keys.KeyCode) == Keys.F1)
			{
				result = (modifiers & Keys.Modifiers) | wheel;
			}

			return true;
		}

		private static string WheelName(Keys keyCode)
		{
			switch (keyCode)
			{
				case HotkeyText.WheelUp:
					return "WheelUp";
				case HotkeyText.WheelDown:
					return "WheelDown";
				case HotkeyText.WheelLeft:
					return "WheelLeft";
				case HotkeyText.WheelRight:
					return "WheelRight";
				default:
					return null;
			}
		}

		private static Keys WheelByName(string name)
		{
			for (Keys keyCode = HotkeyText.WheelUp; keyCode <= HotkeyText.WheelRight; keyCode++)
			{
				if (string.Equals(name, HotkeyText.WheelName(keyCode), StringComparison.OrdinalIgnoreCase))
				{
					return keyCode;
				}
			}

			return Keys.None;
		}
	}
}
