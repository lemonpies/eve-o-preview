using System.Text;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.UI.Hotkeys
{
	// A hotkey as a drawn page shows it: the modifiers as Ctrl+Shift+Alt, the number pad's keys with "Numpad " in front,
	// the two side mouse buttons as "Thumb 1" and "Thumb 2" in the window's language, every other key as HotkeyText.Format writes it. Only for
	// display: the stored text, and what Parse reads, stay HotkeyText.Format's.
	public static class HotkeyDisplay
	{
		public static string Format(Keys hotkey)
		{
			Keys keyCode = hotkey & Keys.KeyCode;
			if (keyCode == Keys.None)
			{
				return HotkeyText.Format(hotkey);
			}

			StringBuilder text = new StringBuilder();
			if ((hotkey & Keys.Control) != 0)
			{
				text.Append("Ctrl+");
			}

			if ((hotkey & Keys.Shift) != 0)
			{
				text.Append("Shift+");
			}

			if ((hotkey & Keys.Alt) != 0)
			{
				text.Append("Alt+");
			}

			text.Append(HotkeyDisplay.KeyName(keyCode));
			return text.ToString();
		}

		// A stored key as a drawn page shows it; text that is no key stays as written
		public static string OfStored(string stored)
		{
			Keys key = HotkeyText.Parse(stored);
			return key == Keys.None ? stored : HotkeyDisplay.Format(key);
		}

		private static string KeyName(Keys keyCode)
		{
			switch (keyCode)
			{
				case Keys.XButton1:
					return LocalizationExtensions.GetString("Windowless.t.bc53b137b4", "Thumb 1");
				case Keys.XButton2:
					return LocalizationExtensions.GetString("Windowless.t.fa95d3f88b", "Thumb 2");
				case Keys.Multiply:
				case Keys.Add:
				case Keys.Subtract:
				case Keys.Divide:
				case Keys.Decimal:
					return "Numpad " + HotkeyText.Format(keyCode);
				default:
					if ((keyCode >= Keys.NumPad0) && (keyCode <= Keys.NumPad9))
					{
						return "Numpad " + (char)('0' + (keyCode - Keys.NumPad0));
					}

					return HotkeyText.Format(keyCode);
			}
		}
	}
}
