using System;
using System.Drawing;
using System.Runtime.InteropServices;
using EveOPreview.Services.Interop;

namespace EveOPreview.View.Controls
{
	// Puts a colour or font dialog of EVE-O's own over the window that owns it (the settings window, or the small window a picker sits in):
	// Windows opens these dialogs in the middle of the screen whatever their owner is. MainForm.ShowCommonDialog hands CenterOnOwner to the
	// dialog (ICenteredCommonDialog), which calls it on WM_INITDIALOG, before the dialog is shown. Only the dialog's own window is moved
	internal static class CenteredCommonDialog
	{
		// The dialog's top-left corner: its middle on the middle, then moved into the working area (the screen less the taskbar) of the
		// monitor. A dialog bigger than the area has its top-left corner on the area's. All in screen coordinates, so a second monitor's
		// rectangle (negative or beyond the first one's width) works as it is
		internal static Point Place(Rectangle owner, Size dialog, Rectangle workArea)
		{
			int x = owner.Left + ((owner.Width - dialog.Width) / 2);
			int y = owner.Top + ((owner.Height - dialog.Height) / 2);
			x = Math.Max(workArea.Left, Math.Min(x, workArea.Right - dialog.Width));
			y = Math.Max(workArea.Top, Math.Min(y, workArea.Bottom - dialog.Height));
			return new Point(x, y);
		}

		// Moves the dialog window over its owner. Nothing changes when the dialog has no owner, is minimized (its rectangle is then far off
		// the screen) or a read fails: the dialog stays where Windows put it
		internal static void CenterOnOwner(IntPtr dialog)
		{
			IntPtr owner = User32NativeMethods.GetWindow(dialog, User32NativeMethods.GW_OWNER);
			if ((owner == IntPtr.Zero) || User32NativeMethods.IsIconic(owner))
			{
				return;
			}

			RECT dialogRect;
			RECT ownerRect;
			if ((User32NativeMethods.GetWindowRect(dialog, out dialogRect) == 0) || (User32NativeMethods.GetWindowRect(owner, out ownerRect) == 0))
			{
				return;
			}

			User32NativeMethods.MONITORINFO monitor = new User32NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf(typeof(User32NativeMethods.MONITORINFO)) };
			if (!User32NativeMethods.GetMonitorInfo(User32NativeMethods.MonitorFromWindow(owner, User32NativeMethods.MONITOR_DEFAULTTONEAREST), ref monitor))
			{
				return;
			}

			Point corner = CenteredCommonDialog.Place(
				Rectangle.FromLTRB(ownerRect.Left, ownerRect.Top, ownerRect.Right, ownerRect.Bottom),
				new Size(dialogRect.Right - dialogRect.Left, dialogRect.Bottom - dialogRect.Top),
				Rectangle.FromLTRB(monitor.rcWork.Left, monitor.rcWork.Top, monitor.rcWork.Right, monitor.rcWork.Bottom));
			User32NativeMethods.SetWindowPos(dialog, IntPtr.Zero, corner.X, corner.Y, 0, 0,
				User32NativeMethods.SWP_NOSIZE | User32NativeMethods.SWP_NOZORDER | User32NativeMethods.SWP_NOACTIVATE);
		}
	}
}
