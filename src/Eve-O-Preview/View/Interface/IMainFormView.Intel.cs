using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		// The Intel page's Intel button card: the on/off box and an edit of it, and its "Reset its position" button
		bool IntelButtonEnabled { get; set; }
		Action<bool> IntelButtonEnabledChanged { get; set; }
		Action IntelButtonPositionResetRequested { get; set; }

		// where the button goes when it is put next to Reset position (its reset, and switching it on while it was never placed), at a size
		// in percent: its window's top-left, on a work area, saved as a drag's end is. Centred on the spawn slot of the open page that shows
		// one; next to the reset button of the Intel page the settings window shows. null while no open page shows the card
		Point? IntelButtonResetPlace(int scalePercent);

		// The card's hide box and paste hotkey box, and an edit of each. Keys.None: no key
		bool IntelButtonHidden { get; set; }
		Action<bool> IntelButtonHiddenChanged { get; set; }
		Keys IntelClipboardHotkey { get; set; }
		Action<Keys> IntelClipboardHotkeyChanged { get; set; }

		// The button's own window: a press (not a drag), and where a drag left it
		Action IntelButtonPressed { get; set; }
		Action<Point> IntelButtonMoved { get; set; }

		// The Intel card's size slider, in percent of 22 logical pixels, and an edit of it. It sets the sizes of both buttons until the
		// Dotlan card has its own
		int IntelButtonScalePercent { get; set; }
		Action<int> IntelButtonScalePercentChanged { get; set; }

		// Shows the button's window at the profile's place (moved onto a monitor when it is on none), at the profile's size in percent, or
		// hides it: hidden while the feature is off (enabled false), and while it is on but the player hid the button (hidden true). A window
		// of its own, always on top: only once EVE-O's message loop runs, which a test never starts. while the place is the spawn slot's of an
		// open page that shows it, the window is the drawn 26 px on the slot, whatever the size
		void SetIntelButton(bool enabled, bool hidden, Point location, int scalePercent);

		// The clipboard's text, read once for a press, never written; null when it holds no text or could not be read
		string ReadIntelClipboard();
	}
}
