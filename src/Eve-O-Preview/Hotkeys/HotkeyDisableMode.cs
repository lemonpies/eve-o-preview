using System;

namespace EveOPreview.UI.Hotkeys
{
	// What holds EVE-O's hotkeys back (see HotkeyHold)
	[Flags]
	public enum HotkeyDisableMode
	{
		None = 0,
		// The toggle-hotkeys hotkey turned every other hotkey off (off at launch)
		GlobalDisable = 1,
		// Every hotkey is off while a text caret shows in the window in front: text boxes outside EVE (setting, default on)
		CaretDisable = 2,
		// Every hotkey is off while the window in front belongs to neither a client nor EVE-O (setting, default on)
		ContextualDisable = 4
	}
}
