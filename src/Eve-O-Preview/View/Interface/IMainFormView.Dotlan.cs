using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		// The Intel page's Dotlan button card: the feature's switch (the mode bar's Off, 05 D20), the Page list, an edit of each, and its reset
		// onto its spawn slot (the shared bar's Reset positions while the card is On, 1263e)
		bool DotlanButtonEnabled { get; set; }
		DotlanPage DotlanButtonPage { get; set; }
		Action<bool> DotlanButtonEnabledChanged { get; set; }
		Action<DotlanPage> DotlanButtonPageChanged { get; set; }
		Action DotlanButtonPositionResetRequested { get; set; }

		// where the button goes when it is put on the Dotlan card's spawn slot (05 D26), as IntelButtonResetPlace
		Point? DotlanButtonResetPlace(int scalePercent);

		// The card's hide box, and an edit of it
		bool DotlanButtonHidden { get; set; }
		Action<bool> DotlanButtonHiddenChanged { get; set; }

		// The card's two key boxes: the key of the front system's action and the key of the clipboard's, and an edit of each. Keys.None:
		// no key
		Keys DotlanSystemHotkey { get; set; }
		Keys DotlanClipboardHotkey { get; set; }
		Action<Keys> DotlanSystemHotkeyChanged { get; set; }
		Action<Keys> DotlanClipboardHotkeyChanged { get; set; }

		// The Dotlan card's Button size slider (05 D28), in percent as IntelButtonScalePercent, and an edit of it: the Dotlan button's
		// size
		int DotlanButtonScalePercent { get; set; }
		Action<int> DotlanButtonScalePercentChanged { get; set; }

		// The button's own window: a press (not a drag), true when Ctrl was held, and where a drag left it
		Action<bool> DotlanButtonPressed { get; set; }
		Action<Point> DotlanButtonMoved { get; set; }

		// Shows the button's window at the profile's place and size, or hides it, as SetIntelButton (its own size)
		void SetDotlanButton(bool enabled, bool hidden, Point location, int scalePercent);
	}
}
