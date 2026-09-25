using System;

namespace EveOPreview.Configuration
{
	// What turns EVE-O's hotkeys off (see HotkeyHold). The flags combine; in the profile for example
	// "HotkeyDisableMode": "GlobalDisable, CaretDisable"
	[Flags]
	public enum HotkeyDisableMode
	{
		None = 0,
		// The toggle-hotkeys hotkey turns every other hotkey off and on again (how it always worked)
		GlobalDisable = 1,
		// Every hotkey is off while a text caret shows in the window in front (a text box has the focus)
		CaretDisable = 2,
		// Every hotkey is off while the window in front belongs to neither a client nor EVE-O
		ContextualDisable = 4
	}
}
