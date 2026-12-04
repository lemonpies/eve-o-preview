using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Services.Implementation.Intel;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		// The Intel page's Intel button card: the on/off box and an edit of it, and its "Reset its position" button
		bool IntelButtonEnabled { get; set; }
		Action<bool> IntelButtonEnabledChanged { get; set; }
		Action IntelButtonPositionResetRequested { get; set; }

		// The card's hide box and paste hotkey box, and an edit of each. Keys.None: no key
		bool IntelButtonHidden { get; set; }
		Action<bool> IntelButtonHiddenChanged { get; set; }
		Keys IntelClipboardHotkey { get; set; }
		Action<Keys> IntelClipboardHotkeyChanged { get; set; }

		// The button's own window: a press (not a drag), and where a drag left it
		Action IntelButtonPressed { get; set; }
		Action<Point> IntelButtonMoved { get; set; }

		// The size slider of both buttons, in percent of 30 logical pixels, and an edit of it. The value is kept: the next
		// SetIntelButton and SetDotlanButton size their windows with it before they place them
		int IntelButtonScalePercent { get; set; }
		Action<int> IntelButtonScalePercentChanged { get; set; }

		// Shows the button's window at the profile's place (moved onto a monitor when it is on none), or hides it: hidden while the feature
		// is off (enabled false), and while it is on but the player hid the button (hidden true). A window of its own, always on top: only
		// once EVE-O's message loop runs, which a test never starts
		void SetIntelButton(bool enabled, bool hidden, Point location);

		// The clipboard's text, read once for a press, never written; null when it holds no text or could not be read
		string ReadIntelClipboard();

		// One line by the button saying why nothing opened
		void ShowIntelMessage(IntelOutcome outcome);

		// The button glows with what came of a press; None leaves it as it is. Nothing while its window was never made
		void GlowIntelButton(ButtonGlow glow);
	}

	// What a press of the intel or the Dotlan button shows on the button itself: Success, the page opened; Refusal, nothing opened
	// (the line by the button says why); None, nothing at all
	public enum ButtonGlow
	{
		None,
		Success,
		Refusal
	}
}
