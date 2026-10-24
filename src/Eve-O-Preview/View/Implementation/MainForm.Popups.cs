using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// What the small windows on top of the settings window share (SettingsPopup: the "Other…" window of a character and the Cores… and
	// Login screens… windows of the Characters page): their theme fallback and how they are run, with the search's focus request for
	// a setting inside one of them
	public partial class MainForm
	{
		// The window in the dark or light fallback look, where the system colors cannot give it (the same as a page)
		internal void ThemeSettingsPopup(Form popup)
		{
			if (!MainForm.NeedsDarkThemeFallback())
			{
				return;
			}

			if (this.IsEffectiveDarkTheme())
			{
				this.ApplyDarkFallbackTheme(popup);
			}
			else
			{
				this.ApplyLightFallbackTheme(popup);
			}
		}

		// The control the search last asked a popup to focus, by name: the request itself is cleared when the popup is disposed, so the
		// main window keeps nothing of a closed popup
		private string _searchPopupFocusName;
		internal string SearchFocusRequestName => this._searchFocusRequest?.Name ?? this._searchPopupFocusName;

		// Shows the window modally on top of the settings window, or hands it to the test seam in place of that, and disposes it when
		// it closes. The search wants a control of it focused: the request is noted at once (an unshown window cannot give a control
		// the focus, so the tests read the request, as for a page) and carried out when the window is shown
		internal void RunPopup(DialogBase popup, Action<DialogBase> seam, string focusControl)
		{
			if (focusControl != null)
			{
				Control[] found = popup.Controls.Find(focusControl, true);
				if (found.Length > 0)
				{
					Control target = MainForm.SearchFocusTarget(found[0]);
					this._searchFocusRequest = target;
					this._searchPopupFocusName = target.Name;
					popup.Disposed += (sender, e) =>
					{
						if (ReferenceEquals(this._searchFocusRequest, target))
						{
							this._searchFocusRequest = null;
						}
					};
					popup.Shown += (sender, e) => target.Focus();
				}
			}

			void RunAndDispose()
			{
				try
				{
					if (seam != null)
					{
						seam(popup);
					}
					else if (!this.IsDisposed && !popup.IsDisposed)
					{
						popup.ShowDialog(this);
					}
				}
				finally
				{
					popup.Dispose();
				}
			}

			// On a shown window with no test seam, ShowDialog runs on the next message-loop turn so a UI Automation
			// InvokePattern.Invoke() on the button that opened the popup returns before ShowDialog enters its modal loop
			// (holding IInvokeProvider.Invoke on the UI thread stack during ShowDialog blocks UI Automation's FromHandle
			// and property queries against the popup until the popup closes; lab r145, r153)
			if ((seam == null) && this.IsHandleCreated && this.Visible)
			{
				this.BeginInvoke((Action)RunAndDispose);
			}
			else
			{
				RunAndDispose();
			}
		}

		// Closes or cancels any open or pending popup of the settings window when the main window itself is closing
		internal void CloseOpenPopups()
		{
			MainForm.ClosePopup(this._coresWindow);
			MainForm.ClosePopup(this._loginScreensWindow);
			MainForm.ClosePopup(this._characterOther);
			MainForm.ClosePopup(this._wizard);
			MainForm.ClosePopup(this._characterImportDialog);
			MainForm.ClosePopup(this._hotkeyListDialog);
			foreach (Form owned in this.OwnedForms)
			{
				MainForm.ClosePopup(owned);
			}
		}

		private static void ClosePopup(Form popup)
		{
			if ((popup == null) || popup.IsDisposed)
			{
				return;
			}

			if (popup.Modal)
			{
				popup.DialogResult = DialogResult.Cancel;
				popup.Close();
			}
			else
			{
				popup.Dispose();
			}
		}
	}
}
