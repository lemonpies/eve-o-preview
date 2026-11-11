using EveOPreview.Services.Interop;
using System;

namespace EveOPreview.Services.Implementation
{
	// The caption bar setting's calls on an EVE window: GetWindowLong reads GWL_STYLE, SetWindowLong writes back the word it
	// read with only WS_CAPTION and WS_THICKFRAME changed, then SetWindowPos with SWP_FRAMECHANGED. SetWindowLong waits for
	// the window's thread (Windows sends it WM_STYLECHANGING and WM_STYLECHANGED) and has no posted form, so these run on the
	// client worker (ClientWindowWorker), never on the UI thread: a hung client stopped EVE-O's UI for 3.16 s at a title
	// change (seed 0x372110931). The style is read when the call runs, so the write keeps every other bit as the window has it
	// then
	public partial class WindowManager
	{
		internal const uint CaptionMask = InteropConstants.WS_CAPTION | InteropConstants.WS_THICKFRAME;

		// The window's caption bits made targetBits; nothing when they are already, or the window is gone
		internal static void SetCaptionBits(IntPtr handle, uint targetBits)
		{
			uint style = User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_STYLE);
			if ((style == 0) || ((style & WindowManager.CaptionMask) == targetBits))
			{
				return;
			}

			WindowManager.SetStyleAndRefreshFrame(handle, (style & ~WindowManager.CaptionMask) | targetBits);
		}

		// The caption bits put back to originalBits, only while they are still the ones EVE-O set (setBits): bits the game
		// changed since are left as they are
		internal static void RestoreCaptionBits(IntPtr handle, uint setBits, uint originalBits)
		{
			uint style = User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_STYLE);
			if ((style == 0) || ((style & WindowManager.CaptionMask) != setBits) || (setBits == originalBits))
			{
				return;
			}

			WindowManager.SetStyleAndRefreshFrame(handle, (style & ~WindowManager.CaptionMask) | originalBits);
		}

		// The style write first, then the frame refresh that makes Windows draw the new frame: one after the other on the
		// client worker, so the refresh never comes before the write
		private static void SetStyleAndRefreshFrame(IntPtr handle, uint newStyle)
		{
			User32NativeMethods.SetWindowLong(handle, InteropConstants.GWL_STYLE, newStyle);
			User32NativeMethods.SetWindowPos(
				handle,
				IntPtr.Zero,
				0,
				0,
				0,
				0,
				User32NativeMethods.SWP_FRAMECHANGED |
				User32NativeMethods.SWP_NOMOVE |
				User32NativeMethods.SWP_NOSIZE |
				User32NativeMethods.SWP_NOZORDER |
				User32NativeMethods.SWP_NOACTIVATE);
		}
	}
}
