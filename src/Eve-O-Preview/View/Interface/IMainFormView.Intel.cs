using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		// The Intel page's Intel button card: the feature's switch (the mode bar's Off, 05 D9) and an edit of it, and its reset onto its spawn
		// slot (the shared bar's Reset positions while the card is On, 1263e)
		bool IntelButtonEnabled { get; set; }
		Action<bool> IntelButtonEnabledChanged { get; set; }
		Action IntelButtonPositionResetRequested { get; set; }

		// The shared bar's box under both cards (1263e), and an edit of it: both buttons drawn only while an EVE client or EVE-O has the focus
		bool IntelButtonsOnlyWhenFocused { get; set; }
		Action<bool> IntelButtonsOnlyWhenFocusedChanged { get; set; }

		// where the button goes when it is put on its card's spawn slot (its reset, and switching it on while it was never placed), at a size
		// in percent: its window's top-left, on a work area, saved as a drag's end is. Centred on the spawn slot of the open page that shows
		// one (05 D13); null while no open page shows the card
		Point? IntelButtonResetPlace(int scalePercent);

		// The card's hide box and paste hotkey box, and an edit of each. Keys.None: no key
		bool IntelButtonHidden { get; set; }
		Action<bool> IntelButtonHiddenChanged { get; set; }
		Keys IntelClipboardHotkey { get; set; }
		Action<Keys> IntelClipboardHotkeyChanged { get; set; }

		// The button's own window: a press (not a drag), and where a drag left it
		Action IntelButtonPressed { get; set; }
		Action<Point> IntelButtonMoved { get; set; }

		// The Intel card's Button size slider, in percent of 22 logical pixels, and an edit of it: the intel button's size (05 D17; the
		// Dotlan card has its own, DotlanButtonScalePercent)
		int IntelButtonScalePercent { get; set; }
		Action<int> IntelButtonScalePercentChanged { get; set; }

		// 05 D44: a key a box refused at its capture, and why, shown as the reason line under the box until a capture starts on a box of its
		// card, the page is left or the profile switches
		void ShowIntelHotkeyRefusal(IntelHotkeyBox box, HotkeyRefusal refusal);

		// 05 D45: the boxes whose key another program held at the last registration (none: every key registered): each takes the refused look,
		// and its card the reason line under its first held box
		void SetIntelHotkeysHeld(IReadOnlyCollection<IntelHotkeyBox> held);

		// Shows the button's window at the profile's place (moved onto a monitor when it is on none), at the profile's size in percent, or
		// hides it: hidden while the feature is off (enabled false), and while it is on but the player hid the button (hidden true). A window
		// of its own, always on top: only once EVE-O's message loop runs, which a test never starts. while the place is the spawn slot's of an
		// open page that shows it, the window is the drawn 26 px on the slot, whatever the size
		void SetIntelButton(bool enabled, bool hidden, Point location, int scalePercent);

		// The clipboard's text, read once for a press, never written; null when it holds no text or could not be read
		string ReadIntelClipboard();

		// 05 D52: a page the intel or Dotlan button opens could not be opened in the default browser: the drawn message dialog with the
		// approved rows (876fb24e0b, 8a8b13a1e1), naming the address
		void ShowLinkNotOpened(string url);
	}
}
