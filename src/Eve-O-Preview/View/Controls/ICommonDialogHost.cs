using System;
using System.Windows.Forms;

namespace EveOPreview.View.Controls
{
	// The settings window that shows the common dialogs of its controls (MainForm)
	internal interface ICommonDialogHost
	{
		DialogResult ShowCommonDialog(CommonDialog dialog, IWin32Window owner);
	}

	// Shows a control's common dialog through the settings window that hosts the control (so that closing the settings window closes
	// it), or with the control's own form when there is no settings window above the control
	internal static class CommonDialogOfControl
	{
		internal static DialogResult Show(Control control, CommonDialog dialog)
		{
			Form owner = control.FindForm();
			for (Form form = owner; form != null; form = form.Owner)
			{
				if (form is ICommonDialogHost host)
				{
					return host.ShowCommonDialog(dialog, owner);
				}
			}

			return dialog.ShowDialog(owner);
		}
	}

	// A common dialog that says when its window exists, before it is shown, so that the settings window that shows it (MainForm.ShowCommonDialog)
	// can put it over its owner: Windows opens the colour dialog in the middle of the screen whatever its owner is. The call on
	// the window is in CenteredCommonDialog
	internal interface ICenteredCommonDialog
	{
		/// <summary>Called with the dialog's window handle on WM_INITDIALOG, after the dialog's own set-up.</summary>
		Action<IntPtr> Opened { get; set; }
	}

	internal sealed class CenteredColorDialog : ColorDialog, ICenteredCommonDialog
	{
		private const int WM_INITDIALOG = 0x0110;

		public Action<IntPtr> Opened { get; set; }

		// After the base class: its WM_INITDIALOG puts the dialog in the middle of the screen, and the move has to come after that
		protected override IntPtr HookProc(IntPtr hWnd, int msg, IntPtr wparam, IntPtr lparam)
		{
			IntPtr result = base.HookProc(hWnd, msg, wparam, lparam);
			if (msg == WM_INITDIALOG)
			{
				this.Opened?.Invoke(hWnd);
			}

			return result;
		}
	}
}
