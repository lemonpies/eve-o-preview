using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Import
{
	public static class AhkHotkeyReader
	{
		private const string WindowsKeyRefusal = "Windows key modifier is not supported";

		// AutoHotkey's names of keys that Windows Forms names otherwise. The punctuation keys stand at their US places, as EVE MultiPreview
		// reads and writes them. NumpadEnter has no Keys value of its own and is refused: read as Enter it would take the main Enter key
		private static readonly FrozenDictionary<string, string> AhkKeyNames = new Dictionary<string, Keys>
		{
			{ "NumpadAdd", Keys.Add },
			{ "NumpadSub", Keys.Subtract },
			{ "NumpadMult", Keys.Multiply },
			{ "NumpadDiv", Keys.Divide },
			{ "NumpadDot", Keys.Decimal },
			{ "ScrollLock", Keys.Scroll },
			{ "AppsKey", Keys.Apps },
			{ "`", Keys.Oemtilde },
			{ "=", Keys.Oemplus },
			{ "[", Keys.OemOpenBrackets },
			{ "]", Keys.OemCloseBrackets },
			{ "\\", Keys.OemPipe },
			{ ";", Keys.OemSemicolon },
			{ "'", Keys.OemQuotes },
			{ ",", Keys.Oemcomma },
			{ ".", Keys.OemPeriod },
			{ "/", Keys.OemQuestion },
			{ "OEM102", Keys.OemBackslash },
			{ "Volume_Mute", Keys.VolumeMute },
			{ "Volume_Down", Keys.VolumeDown },
			{ "Volume_Up", Keys.VolumeUp },
			{ "Media_Next", Keys.MediaNextTrack },
			{ "Media_Prev", Keys.MediaPreviousTrack },
			{ "Media_Stop", Keys.MediaStop },
			{ "Media_Play_Pause", Keys.MediaPlayPause },
			{ "Browser_Back", Keys.BrowserBack },
			{ "Browser_Forward", Keys.BrowserForward },
			{ "Browser_Refresh", Keys.BrowserRefresh },
			{ "Browser_Stop", Keys.BrowserStop },
			{ "Browser_Search", Keys.BrowserSearch },
			{ "Browser_Favorites", Keys.BrowserFavorites },
			{ "Browser_Home", Keys.BrowserHome }
		}.ToFrozenDictionary(name => name.Key, name => name.Value.ToString(), StringComparer.OrdinalIgnoreCase);

		// A leading '*' among the key's symbols: AutoHotkey's word for a key that also acts while modifiers it doesn't name are held.
		// TryRead leaves it off, as an EVE-O hotkey has no such part: SwitchKeysWithHeldModifiers says it for the cycle groups' keys
		internal static bool HasWildcard(string raw)
		{
			return ParseAhkSymbols((raw ?? string.Empty).Trim(), out _, out _, out _, out _, out bool hasWildcard, out _) && hasWildcard;
		}

		public static bool TryRead(string raw, out Keys keys, out string formatted, out string refusalReason)
		{
			keys = Keys.None;
			formatted = null;
			refusalReason = null;

			if (string.IsNullOrWhiteSpace(raw))
			{
				return false;
			}

			string trimmed = raw.Trim();

			// 1. Two-key combo syntax: "key1 & key2"
			if (trimmed.Contains("&"))
			{
				string[] parts = trimmed.Split(new[] { '&' }, 2);
				string first = parts[0].Trim();
				string second = parts[1].Trim();

				if (!IsAhkModifierKey(first, out string modName, out bool isWinKey))
				{
					refusalReason = $"non-modifier combo '{trimmed}' is not supported";
					return false;
				}

				if (isWinKey)
				{
					refusalReason = WindowsKeyRefusal;
					return false;
				}

				if (second.Contains("*"))
				{
					refusalReason = "wildcard '*' modifier is not supported";
					return false;
				}

				if (second.Contains("#"))
				{
					refusalReason = WindowsKeyRefusal;
					return false;
				}

				// Parse second part which may contain symbol modifiers (e.g. "shift & !1")
				ParseAhkSymbols(second, out bool c, out bool a, out bool s, out _, out _, out string keyName);

				bool hasCtrl = (modName == "Ctrl") || c;
				bool hasAlt = (modName == "Alt") || a;
				bool hasShift = (modName == "Shift") || s;

				return BuildAndValidate(hasCtrl, hasAlt, hasShift, keyName, raw, out keys, out formatted, out refusalReason);
			}

			// 2. The Windows key check. A leading '*' (the key acts with any modifier held too) is left off below: the key itself is taken (HasWildcard)
			if (trimmed.Contains("#"))
			{
				refusalReason = WindowsKeyRefusal;
				return false;
			}

			// 3. Leading AHK symbol modifiers (^, +, !) or standard key / token string
			bool hasLeading = ParseAhkSymbols(trimmed, out bool hasCtrl2, out bool hasAlt2, out bool hasShift2, out _, out _, out string keyName2);

			if (hasLeading)
			{
				return BuildAndValidate(hasCtrl2, hasAlt2, hasShift2, keyName2, raw, out keys, out formatted, out refusalReason);
			}

			// 4. Standard delimited key string (e.g. "Ctrl+1", "F1", "MButton", "WheelUp")
			return ParseStandardTokens(trimmed, raw, out keys, out formatted, out refusalReason);
		}

		private static bool ParseStandardTokens(string input, string rawOriginal, out Keys keys, out string formatted, out string refusalReason)
		{
			keys = Keys.None;
			formatted = null;
			refusalReason = null;

			List<string> normalizedTokens = new List<string>();

			if (input == "+")
			{
				normalizedTokens.Add(TranslateKeyAlias("+"));
			}
			else if (input.EndsWith("++"))
			{
				string prefix = input.Substring(0, input.Length - 2);
				string[] parts = prefix.Split('+');
				for (int i = 0; i < parts.Length; i++)
				{
					string token = parts[i].Trim();
					if (token.Length == 0)
					{
						return false;
					}

					normalizedTokens.Add(TranslateKeyAlias(token));
				}

				normalizedTokens.Add(TranslateKeyAlias("+"));
			}
			else
			{
				string[] parts = input.Split('+');
				for (int i = 0; i < parts.Length; i++)
				{
					string token = parts[i].Trim();
					if (token.Length == 0)
					{
						return false;
					}

					normalizedTokens.Add(TranslateKeyAlias(token));
				}
			}

			if (normalizedTokens.Exists(IsWindowsKey))
			{
				refusalReason = WindowsKeyRefusal;
				return false;
			}

			return ProfileImportHelpers.TryHotkeyOf(string.Join("+", normalizedTokens), _ => $"unparseable hotkey '{rawOriginal}'", out keys, out formatted, out refusalReason);
		}

		private static bool BuildAndValidate(bool hasCtrl, bool hasAlt, bool hasShift, string keyName, string rawOriginal, out Keys keys, out string formatted, out string refusalReason)
		{
			keys = Keys.None;
			formatted = null;
			refusalReason = null;

			if (string.IsNullOrWhiteSpace(keyName))
			{
				refusalReason = $"unparseable hotkey '{rawOriginal}'";
				return false;
			}

			if (IsWindowsKey(keyName.Trim()))
			{
				refusalReason = WindowsKeyRefusal;
				return false;
			}

			return ProfileImportHelpers.TryBuildHotkey(hasCtrl, hasAlt, hasShift, TranslateKeyAlias(keyName.Trim()), _ => $"unparseable hotkey '{rawOriginal}'",
				out keys, out formatted, out refusalReason);
		}

		private static bool ParseAhkSymbols(
			string input,
			out bool hasCtrl,
			out bool hasAlt,
			out bool hasShift,
			out bool hasWin,
			out bool hasWildcard,
			out string keyName)
		{
			hasCtrl = false;
			hasAlt = false;
			hasShift = false;
			hasWin = false;
			hasWildcard = false;
			keyName = input;

			if (string.IsNullOrWhiteSpace(input))
			{
				return false;
			}

			int i = 0;
			bool foundSymbol = false;

			while (i < input.Length)
			{
				char c = input[i];
				if (c == '^')
				{
					hasCtrl = true;
					foundSymbol = true;
					i++;
				}
				else if (c == '!')
				{
					hasAlt = true;
					foundSymbol = true;
					i++;
				}
				else if (c == '+')
				{
					// If '+' is the last character, it represents the literal '+' key, not a Shift modifier.
					if (i == input.Length - 1)
					{
						break;
					}

					hasShift = true;
					foundSymbol = true;
					i++;
				}
				else if (c == '#')
				{
					hasWin = true;
					foundSymbol = true;
					i++;
				}
				else if (c == '*')
				{
					hasWildcard = true;
					foundSymbol = true;
					i++;
				}
				else if (c == '~' || c == '$' || c == '<' || c == '>')
				{
					// AHK passthrough, hook, or left/right modifier variants
					foundSymbol = true;
					i++;
				}
				else if (char.IsWhiteSpace(c))
				{
					i++;
				}
				else
				{
					break;
				}
			}

			if (foundSymbol)
			{
				keyName = input.Substring(i).Trim();
				return true;
			}

			keyName = input;
			return false;
		}

		// The Windows key as the key itself (LWin, RWin), which no EVE-O hotkey can have
		private static bool IsWindowsKey(string token)
		{
			return IsAhkModifierKey(token, out _, out bool isWinKey) && isWinKey;
		}

		private static bool IsAhkModifierKey(string token, out string modifierName, out bool isWinKey)
		{
			modifierName = null;
			isWinKey = false;

			if (string.IsNullOrWhiteSpace(token))
			{
				return false;
			}

			string lower = token.ToLowerInvariant();

			switch (lower)
			{
				case "ctrl":
				case "control":
				case "lctrl":
				case "rctrl":
				case "lcontrol":
				case "rcontrol":
					modifierName = "Ctrl";
					return true;

				case "alt":
				case "lalt":
				case "ralt":
					modifierName = "Alt";
					return true;

				case "shift":
				case "lshift":
				case "rshift":
					modifierName = "Shift";
					return true;

				case "win":
				case "lwin":
				case "rwin":
					isWinKey = true;
					return true;

				default:
					return false;
			}
		}

		// AutoHotkey's vkNN (hex), as EVE MultiPreview writes a key it has no name for. Only a key Windows Forms names, and no mouse button or
		// modifier: EVE-O keeps its wheel hotkeys under codes Windows leaves without a name (HotkeyText)
		private static bool TryVirtualKeyName(string token, out string keysName)
		{
			keysName = null;
			if (token.Length != 4 || !token.StartsWith("vk", StringComparison.OrdinalIgnoreCase) ||
				!int.TryParse(token.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code))
			{
				return false;
			}

			bool isMouseOrModifier = code < 0x08 || (code >= 0x10 && code <= 0x12) || code == 0x5B || code == 0x5C || (code >= 0xA0 && code <= 0xA5);
			if (isMouseOrModifier || !Enum.IsDefined((Keys)code))
			{
				return false;
			}

			keysName = ((Keys)code).ToString();
			return true;
		}

		private static string TranslateKeyAlias(string token)
		{
			if (string.IsNullOrWhiteSpace(token))
			{
				return token;
			}

			if (AhkKeyNames.TryGetValue(token, out string keysName) || TryVirtualKeyName(token, out keysName))
			{
				return keysName;
			}

			string lower = token.ToLowerInvariant();

			switch (lower)
			{
				case "esc":
					return "Escape";
				case "del":
					return "Delete";
				case "ins":
					return "Insert";
				case "pgup":
					return "PageUp";
				case "pgdn":
					return "PageDown";
				case "bs":
				case "backspace":
					return "Back";
				case "control":
					return "Ctrl";
				case "return":
					return "Enter";
				case "+":
					return "Oemplus";
				case "-":
					return "OemMinus";
				default:
					return token;
			}
		}
	}
}
