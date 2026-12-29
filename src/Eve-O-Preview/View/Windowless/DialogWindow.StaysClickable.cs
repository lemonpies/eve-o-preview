using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	// The windows that stay clickable while a dialog is open modally: the live previews with their overlays, and the floating intel and Dotlan
	// buttons. The settings window and a dialog this one opened over stay blocked
	public sealed partial class DialogWindow
	{
		// What ShowOver found just before its show, for OnShown; empty while the dialog isn't open modally
		private IReadOnlyList<Form> _staysClickable = Array.Empty<Form>();

		/// <summary>Of the open windows, those a modal dialog leaves clickable: previews, their overlays and the floating buttons, unless one was off itself.</summary>
		internal static IReadOnlyList<Form> StaysClickable(IEnumerable<Form> open)
		{
			return open.Where(form => (form is ThumbnailView || form is ThumbnailOverlay || form is IntelButtonForm) && !form.IsDisposed && form.Enabled).ToList();
		}

		/// <summary>
		/// Lets the mouse reach the windows again that ShowDialog blocked. ShowDialog switches every window of the thread off in Windows alone and
		/// leaves Control.Enabled true, so setting it to true does nothing: only a change of it reaches Windows, hence off and on. As the dialog
		/// closes, WinForms switches on what it switched off, which leaves these as they are
		/// </summary>
		internal static void EnableAgain(IEnumerable<Form> windows)
		{
			// One closed since (its client went while the dialog opened) is left alone
			foreach (Form window in windows.Where(w => !w.IsDisposed && w.IsHandleCreated))
			{
				window.Enabled = false;
				window.Enabled = true;
			}
		}
	}
}
