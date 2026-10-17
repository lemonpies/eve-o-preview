using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Import
{
	public static class AhkHotkeyReader
	{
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
				if (parts.Length != 2)
				{
					return false;
				}

				string first = parts[0].Trim();
				string second = parts[1].Trim();

				if (!IsAhkModifierKey(first, out string modName, out bool isWinKey))
				{
					refusalReason = $"non-modifier combo '{trimmed}' is not supported";
					return false;
				}

				if (isWinKey)
				{
					refusalReason = "Windows key modifier is not supported";
					return false;
				}

				if (second.Contains("*"))
				{
					refusalReason = "wildcard '*' modifier is not supported";
					return false;
				}

				if (second.Contains("#"))
				{
					refusalReason = "Windows key modifier is not supported";
					return false;
				}

				// Parse second part which may contain symbol modifiers (e.g. "shift & !1")
				ParseAhkSymbols(second, out bool c, out bool a, out bool s, out bool w, out bool wc, out string keyName);
				if (wc)
				{
					refusalReason = "wildcard '*' modifier is not supported";
					return false;
				}
				if (w)
				{
					refusalReason = "Windows key modifier is not supported";
					return false;
				}

				bool hasCtrl = (modName == "Ctrl") || c;
				bool hasAlt = (modName == "Alt") || a;
				bool hasShift = (modName == "Shift") || s;

				return BuildAndValidate(hasCtrl, hasAlt, hasShift, keyName, raw, out keys, out formatted, out refusalReason);
			}

			// 2. Wildcard or Windows key checks
			if (trimmed.Contains("*"))
			{
				refusalReason = "wildcard '*' modifier is not supported";
				return false;
			}

			if (trimmed.Contains("#"))
			{
				refusalReason = "Windows key modifier is not supported";
				return false;
			}

			// 3. Leading AHK symbol modifiers (^, +, !) or standard key / token string
			bool hasLeading = ParseAhkSymbols(trimmed, out bool hasCtrl2, out bool hasAlt2, out bool hasShift2, out bool hasWin2, out bool hasWildcard2, out string keyName2);

			if (hasWildcard2)
			{
				refusalReason = "wildcard '*' modifier is not supported";
				return false;
			}

			if (hasWin2)
			{
				refusalReason = "Windows key modifier is not supported";
				return false;
			}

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

			string candidate = string.Join("+", normalizedTokens);
			keys = HotkeyText.Parse(candidate);

			if (keys == Keys.None)
			{
				refusalReason = $"unparseable hotkey '{rawOriginal}'";
				return false;
			}

			string refusal = HotkeyText.RefusalReason(keys);
			if (refusal != null)
			{
				keys = Keys.None;
				refusalReason = refusal;
				return false;
			}

			formatted = HotkeyText.Format(keys);
			return true;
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

			string translatedKey = TranslateKeyAlias(keyName.Trim());

			List<string> tokens = new List<string>(4);
			if (hasCtrl) tokens.Add("Ctrl");
			if (hasAlt) tokens.Add("Alt");
			if (hasShift) tokens.Add("Shift");
			tokens.Add(translatedKey);

			string candidate = string.Join("+", tokens);
			keys = HotkeyText.Parse(candidate);

			if (keys == Keys.None)
			{
				refusalReason = $"unparseable hotkey '{rawOriginal}'";
				return false;
			}

			string refusal = HotkeyText.RefusalReason(keys);
			if (refusal != null)
			{
				keys = Keys.None;
				refusalReason = refusal;
				return false;
			}

			formatted = HotkeyText.Format(keys);
			return true;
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

		private static string TranslateKeyAlias(string token)
		{
			if (string.IsNullOrWhiteSpace(token))
			{
				return token;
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
