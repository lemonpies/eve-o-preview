using EveOPreview.Services.Interop;
using System;

namespace EveOPreview.Services.Implementation
{
	// EVE-O's own preview and overlay windows only: where they stand in the stack. Never called with a window of another
	// program; nothing here activates a window or sends it input.
	public partial class WindowManager
	{
		public WindowLayerState GetLayerState(IntPtr handle)
		{
			bool topMost = (User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_EXSTYLE) & InteropConstants.WS_EX_TOPMOST) != 0;
			bool visible = User32NativeMethods.IsWindowVisible(handle);
			bool cloaked = (DwmNativeMethods.DwmGetWindowAttribute(handle, DwmNativeMethods.DWMWA_CLOAKED, out int cloakedValue, sizeof(int)) == 0) && (cloakedValue != 0);
			return new WindowLayerState(topMost, visible, cloaked);
		}

		public void SetTopMostNoActivate(IntPtr handle)
		{
			User32NativeMethods.SetWindowPos(handle, User32NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
				User32NativeMethods.SWP_NOMOVE | User32NativeMethods.SWP_NOSIZE | User32NativeMethods.SWP_NOACTIVATE);
		}
	}
}
