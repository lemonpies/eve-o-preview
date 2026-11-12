using System;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	// What a hotkey may be, and its text in the profile and the settings. Keys and mouse buttons are written as
	// KeysConverter writes them ("F13", "Ctrl+XButton2"). The wheel has no Keys value, so it gets four virtual-key codes
	// Windows leaves unassigned (0x3A-0x3D, which RegisterHotKey never sees: see MouseHotkeyHook) and the names
	// "WheelUp", "WheelDown", "WheelLeft" (tilt left), "WheelRight" (tilt right) after the modifiers: "Ctrl+WheelUp"
	public static class HotkeyText
	{
		public const Keys WheelUp = (Keys)0x3A;
		public const Keys WheelDown = (Keys)0x3B;
		public const Keys WheelLeft = (Keys)0x3C;
		public const Keys WheelRight = (Keys)0x3D;

		private static readonly KeysConverter Converter = new KeysConverter();
		private static readonly string[] KeysNames = Enum.GetNames(typeof(Keys));

		// Exception-safe + case-tolerant hotkey parsing (issue #15).
		// Parses exact string first, then tries wheel hotkey ("Ctrl+WheelUp"), then recovers bad casing ("f1" -> "F1").
		// Never throws, returns Keys.None if unparseable. Does not check RefusalReason.
		public static Keys Parse(string hotkey)
		{
			if (string.IsNullOrWhiteSpace(hotkey))
			{
				return Keys.None;
			}

			if (HotkeyText.TryParseWheel(hotkey, ParseKeysText, out Keys wheelKeys))
			{
				return wheelKeys;
			}

			return ParseKeysText(hotkey);
		}

		public static Keys ParseKeysText(string hotkey)
		{
			if (string.IsNullOrWhiteSpace(hotkey))
			{
				return Keys.None;
			}

			// 1) Honor the exact string first (preserves every existing valid config verbatim).
			if (TryConvert(hotkey, out Keys keys))
			{
				return keys;
			}

			// 2) Recover bad casing by canonicalizing each token against the Keys enum ("f1" -> "F1").
			string normalized = NormalizeHotkey(hotkey);
			if ((normalized != null) && TryConvert(normalized, out keys))
			{
				return keys;
			}

			// 3) Give up gracefully instead of throwing.
			return Keys.None;
		}

		private static bool TryConvert(string hotkey, out Keys keys)
		{
			try
			{
				object raw = Converter.ConvertFromInvariantString(hotkey);
				keys = raw != null ? (Keys)raw : Keys.None;
				return raw != null;
			}
			// Catch protects against invalid, unparseable, or unrecognized key strings that KeysConverter throws on
			catch (Exception)
			{
				keys = Keys.None;
				return false;
			}
		}

		private static string NormalizeHotkey(string hotkey)
		{
			string[] parts = hotkey.Split('+');
			for (int i = 0; i < parts.Length; i++)
			{
				string token = parts[i].Trim();
				if (token.Length == 0)
				{
					return null;
				}

				// Canonicalize a Keys name in any case; leave modifier words (Ctrl/Alt/Shift) and digits untouched for
				// KeysConverter to interpret. Names only: Enum.TryParse alone would also take "4" as the value 4 (MButton)
				parts[i] = HotkeyText.IsKeysName(token) && Enum.TryParse(token, ignoreCase: true, out Keys k)
					? k.ToString()
					: token;
			}

			return string.Join("+", parts);
		}

		// A token that is one of the Keys enum's names, ignoring case: never a number or a comma list
		private static bool IsKeysName(string token)
		{
			return Array.Exists(HotkeyText.KeysNames, name => string.Equals(name, token, StringComparison.OrdinalIgnoreCase));
		}

		// A mouse hotkey (see MouseHotkeyHook): the middle or a side button, or the wheel
		public static bool IsMouseHotkey(Keys keyCode)
		{
			return (keyCode == Keys.MButton) || (keyCode == Keys.XButton1) || (keyCode == Keys.XButton2) || HotkeyText.IsWheel(keyCode);
		}

		public static bool IsWheel(Keys keyCode)
		{
			return (keyCode >= HotkeyText.WheelUp) && (keyCode <= HotkeyText.WheelRight);
		}

		// Why this can't be a hotkey, or null. Left and right would break every click. The wheel turned up or down alone
		// may be one: it is the user's choice, and EVE-O then takes every turn that way while its hotkeys are active
		public static string RefusalReason(Keys hotkey)
		{
			Keys keyCode = hotkey & Keys.KeyCode;
			if ((keyCode == Keys.LButton) || (keyCode == Keys.RButton))
			{
				return "the left and right mouse buttons can't be hotkeys";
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
