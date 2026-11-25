using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Services.Implementation.Intel;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		// The Intel page's Dotlan button card: the on/off box, the page box, an edit of each, and its "Reset its position" button
		bool DotlanButtonEnabled { get; set; }
		DotlanPage DotlanButtonPage { get; set; }
		Action<bool> DotlanButtonEnabledChanged { get; set; }
		Action<DotlanPage> DotlanButtonPageChanged { get; set; }
		Action DotlanButtonPositionResetRequested { get; set; }

		// The card's hide box, and an edit of it
		bool DotlanButtonHidden { get; set; }
		Action<bool> DotlanButtonHiddenChanged { get; set; }

		// The card's two action boxes and two key boxes: the main action (a click's), the side action (its key's only), the key of the
		// front system's action and the key of the clipboard's, and an edit of each. Keys.None: no key
		DotlanAction DotlanMainAction { get; set; }
		DotlanAction DotlanSideAction { get; set; }
		Keys DotlanSystemHotkey { get; set; }
		Keys DotlanClipboardHotkey { get; set; }
		Action<DotlanAction> DotlanMainActionChanged { get; set; }
		Action<DotlanAction> DotlanSideActionChanged { get; set; }
		Action<Keys> DotlanSystemHotkeyChanged { get; set; }
		Action<Keys> DotlanClipboardHotkeyChanged { get; set; }

		// The button's own window: a press (not a drag), and where a drag left it
		Action DotlanButtonPressed { get; set; }
		Action<Point> DotlanButtonMoved { get; set; }

		// Shows the button's window at the profile's place (moved onto a monitor when it is on none), or hides it: hidden while the feature
		// is off (enabled false), and while it is on but the player hid the button (hidden true). A window of its own, always on top: only
		// once EVE-O's message loop runs, which a test never starts
		void SetDotlanButton(bool enabled, bool hidden, Point location);

		// One line by the button saying why nothing opened
		void ShowDotlanMessage(DotlanOutcome outcome);

		// The button glows with what came of a press; None leaves it as it is. Nothing while its window was never made
		void GlowDotlanButton(ButtonGlow glow);
	}
}
