using System;

namespace EveOPreview.UI.Hotkeys
{
	// What holds EVE-O's hotkeys back (see HotkeyHold); each has its own hotkey that turns it on and off
	[Flags]
	public enum HotkeyDisableMode
	{
		None = 0,
		// The toggle-hotkeys hotkey turned every other hotkey off (off at launch)
		GlobalDisable = 1,
		// Every hotkey is off while a text caret shows in the window in front (on at launch by default)
		CaretDisable = 2,
		// Every hotkey is off while the window in front belongs to neither a client nor EVE-O (on at launch by default)
		ContextualDisable = 4
	}
}
