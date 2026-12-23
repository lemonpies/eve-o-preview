using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	// Which hotkey acts on a key or mouse button pressed with Ctrl, Shift or Alt, when a switching hotkey also takes the modifiers
	// it doesn't name. The keyboard (HotkeyHandler) and the mouse (MouseButtonGate) both ask here, so the two can't differ. No
	// Windows calls. Keys has no Win modifier: no Win combination is registered, and MouseButtonGate matches nothing while Win is down
	static class HeldModifierRule
	{
		private const Keys MASK = Keys.KeyCode | Keys.Modifiers;

		// The index in bindings of the hotkey that acts on this combination, or -1. A hotkey that names the combination exactly has
		// it. Otherwise it goes to the switching hotkey on that key whose own modifiers are all among the combination's: the one with
		// the most modifiers, among as many the one with Ctrl, then the one with Shift. A reserved combination (one the profile gives
		// a hotkey that isn't registered now), Windows' own shortcuts and Ctrl+Alt on a key that types a character (AltGr) go only
		// to a hotkey that names them
		public static int OwnerOf(Keys combination, IReadOnlyList<(Keys Key, bool TakesHeldModifiers)> bindings, IReadOnlySet<Keys> reserved = null)
		{
			return HeldModifierRule.OwnerOf(combination, bindings, static binding => binding, reserved);
		}

		// The same over a list of any kind, read by a static lambda, so the mouse hook's callback allocates nothing per event
		public static int OwnerOf<T>(Keys combination, IReadOnlyList<T> bindings, Func<T, (Keys Key, bool TakesHeldModifiers)> read, IReadOnlySet<Keys> reserved = null)
		{
			Keys pressed = combination & HeldModifierRule.MASK;
			for (int i = 0; i < bindings.Count; i++)
			{
				if ((read(bindings[i]).Key & HeldModifierRule.MASK) == pressed)
				{
					return i;
				}
			}

			if (!HeldModifierRule.MayBeExtra(pressed, reserved))
			{
				return -1;
			}

			int owner = -1;
			int ownerRank = -1;
			for (int i = 0; i < bindings.Count; i++)
			{
				(Keys key, bool takesHeldModifiers) = read(bindings[i]);
				if (!takesHeldModifiers || ((key & Keys.KeyCode) != (pressed & Keys.KeyCode)) || ((key & Keys.Modifiers & ~pressed) != Keys.None))
				{
					continue;
				}

				int rank = HeldModifierRule.RankOf(key);
				if (rank > ownerRank)
				{
					owner = i;
					ownerRank = rank;
				}
			}

			return owner;
		}

		// Whether a hotkey that doesn't name this combination may take it
		private static bool MayBeExtra(Keys combination, IReadOnlySet<Keys> reserved)
		{
			Keys keyCode = combination & Keys.KeyCode;
			if (HeldModifierRule.IsWindowsShortcut(combination)
				// Windows reports AltGr as Ctrl+Alt: an extra here would swallow @, the euro sign or a bracket as it is typed
				|| (((combination & (Keys.Control | Keys.Alt)) == (Keys.Control | Keys.Alt)) && HeldModifierRule.TypesACharacter(keyCode)))
			{
				return false;
			}

			// A modifier or Win key as the key itself, and a code that is no virtual key (a hand-edited profile), take exact matches only
			if ((keyCode == Keys.None) || (keyCode > Keys.OemClear)
				|| (keyCode == Keys.ShiftKey) || (keyCode == Keys.ControlKey) || (keyCode == Keys.Menu)
				|| ((keyCode >= Keys.LShiftKey) && (keyCode <= Keys.RMenu))
				|| (keyCode == Keys.LWin) || (keyCode == Keys.RWin))
			{
				return false;
			}

			return (reserved == null) || !reserved.Contains(combination);
		}

		private static bool IsWindowsShortcut(Keys combination)
		{
			switch (combination)
			{
				case Keys.Alt | Keys.F4:
				case Keys.Alt | Keys.Tab:
				case Keys.Alt | Keys.Shift | Keys.Tab:
				case Keys.Control | Keys.Alt | Keys.Tab:
				case Keys.Alt | Keys.Escape:
				case Keys.Control | Keys.Escape:
				case Keys.Control | Keys.Shift | Keys.Escape:
				case Keys.Alt | Keys.Space:
					return true;
				default:
					return false;
			}
		}

		// The letters, the digit row, Space and the punctuation keys, which keyboard layouts give AltGr characters
		private static bool TypesACharacter(Keys keyCode)
		{
			return (keyCode == Keys.Space)
				|| ((keyCode >= Keys.D0) && (keyCode <= Keys.D9))
				|| ((keyCode >= Keys.A) && (keyCode <= Keys.Z))
				|| ((keyCode >= Keys.OemSemicolon) && (keyCode <= Keys.Oemtilde))
				|| ((keyCode >= Keys.OemOpenBrackets) && (keyCode <= Keys.Oem8))
				|| (keyCode == Keys.OemBackslash);
		}

		// The number of modifiers first, then Ctrl 4, Shift 2, Alt 1
		private static int RankOf(Keys key)
		{
			int control = ((key & Keys.Control) != Keys.None) ? 1 : 0;
			int shift = ((key & Keys.Shift) != Keys.None) ? 1 : 0;
			int alt = ((key & Keys.Alt) != Keys.None) ? 1 : 0;

			return ((control + shift + alt) * 8) + (control * 4) + (shift * 2) + alt;
		}
	}
}
