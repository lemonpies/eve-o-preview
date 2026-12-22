using System;
using EveOPreview.Services.Interop;

namespace EveOPreview.UI.Hotkeys
{
	// A key box records a key (HotkeyInputControl, also behind the windowless key box): EVE-O's own hotkeys stand aside meanwhile, so a key,
	// button or wheel that is already bound reaches the box and is recorded again, or refused there as another hotkey's, instead of acting.
	// The mouse hook lets every button through (MouseHotkeyHook.BeginCapture), and the hotkey hold holds every key hotkey back, the
	// toggle-hotkeys one included (HotkeyHold, HotkeyDisableMode.Capturing), from the moment the capture begins: RegisterHotKey would
	// otherwise take the key before the box sees it. Begin and End come in pairs, on the UI thread, as the hold reads the count there
	static class HotkeyCapture
	{
		private const int VK_LWIN = 0x5B;
		private const int VK_RWIN = 0x5C;

		private static int _boxes;

		// A Win key is held: Keys has no Win modifier, and RegisterHotKey here takes Alt, Control and Shift only, so a box refuses a key, button
		// or wheel with Win held (HotkeyInputControl.ModifierKeysSource), as the mouse hook never matches a binding then (MouseButtonGate.Match). The
		// keyboard's state, as MouseReleaseGate reads the buttons: nothing of another window is read
		public static bool IsWinDown()
		{
			return ((User32NativeMethods.GetAsyncKeyState(HotkeyCapture.VK_LWIN) & 0x8000) != 0)
				|| ((User32NativeMethods.GetAsyncKeyState(HotkeyCapture.VK_RWIN) & 0x8000) != 0);
		}

		// A box records a key now
		public static bool IsActive => HotkeyCapture._boxes > 0;

		// The first capture began, or the last one ended: the hotkey hold brings itself up to date at once (HotkeyHold sets it)
		public static Action Changed { get; set; }

		public static void Begin()
		{
			MouseHotkeyHook.BeginCapture();
			if (++HotkeyCapture._boxes == 1)
			{
				HotkeyCapture.Changed?.Invoke();
			}
		}

		public static void End()
		{
			// An End with no Begin changes nothing, the mouse hook's count included
			if (HotkeyCapture._boxes <= 0)
			{
				HotkeyCapture._boxes = 0;
				return;
			}

			MouseHotkeyHook.EndCapture();

			if (--HotkeyCapture._boxes == 0)
			{
				HotkeyCapture.Changed?.Invoke();
			}
		}

		internal static void ResetForTesting()
		{
			HotkeyCapture._boxes = 0;
		}
	}
}
