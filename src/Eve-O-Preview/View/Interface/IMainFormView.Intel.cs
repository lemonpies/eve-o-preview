using System;
using System.Drawing;
using EveOPreview.Services.Implementation.Intel;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		// The Intel page's Intel button card: the on/off box and an edit of it, and its "Reset its position" button
		bool IntelButtonEnabled { get; set; }
		Action<bool> IntelButtonEnabledChanged { get; set; }
		Action IntelButtonPositionResetRequested { get; set; }

		// The button's own window: a press (not a drag), and where a drag left it
		Action IntelButtonPressed { get; set; }
		Action<Point> IntelButtonMoved { get; set; }

		// Shows the button's window at the profile's place (moved onto a monitor when it is on none), or hides it. A window of its own,
		// always on top: only once EVE-O's message loop runs, which a test never starts
		void SetIntelButton(bool shown, Point location);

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
