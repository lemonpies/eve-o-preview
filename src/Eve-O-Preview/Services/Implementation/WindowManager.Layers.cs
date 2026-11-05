using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation
{
	// EVE-O's own preview and overlay windows: where they stand in the stack. Nothing here activates a window or sends it
	// input. The only reads of a client are the z-order walk and the topmost bit that the stack order makes already.
	public partial class WindowManager
	{
		public WindowLayerState GetLayerState(IntPtr handle)
		{
			bool visible = User32NativeMethods.IsWindowVisible(handle);
			int cloaked = (DwmNativeMethods.DwmGetWindowAttribute(handle, DwmNativeMethods.DWMWA_CLOAKED, out int cloakedValue, sizeof(int)) == 0) ? cloakedValue : 0;
			return new WindowLayerState(this.IsTopMost(handle), visible, cloaked);
		}

		public bool IsTopMost(IntPtr handle)
		{
			return WindowManager.ReadTopMost(handle);
		}

		// Static for the view's read-back of its own windows (ThumbnailView.ReadTopMost), which is behind a static test seam
		internal static bool ReadTopMost(IntPtr handle)
		{
			return (User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_EXSTYLE) & InteropConstants.WS_EX_TOPMOST) != 0;
		}

		// Every window above handle in the z-order, EVE-O's own included (GetWindowsAbove leaves those out). null: handle is gone
		public HashSet<IntPtr> GetZOrderAbove(IntPtr handle)
		{
			if (User32NativeMethods.GetWindowThreadProcessId(handle, out uint _) == 0)
			{
				return null;
			}

			return new HashSet<IntPtr>(WindowManager.WalkZOrder(handle, User32NativeMethods.GW_HWNDPREV));
		}

		public void SetTopMostNoActivate(IntPtr handle)
		{
			User32NativeMethods.SetWindowPos(handle, User32NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
				User32NativeMethods.SWP_NOMOVE | User32NativeMethods.SWP_NOSIZE | User32NativeMethods.SWP_NOACTIVATE);
		}
	}
}
