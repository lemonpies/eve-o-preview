using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using EveOPreview.View.Controls;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// What the small windows on top of the settings window share (modal prompts and editors): their theme fallback and how they are run,
	// with the search's focus for a setting inside one of them
	public partial class MainForm : ICommonDialogHost
	{
		private readonly List<Form> _openPopups = new List<Form>();
		private readonly List<IWin32Window> _openCommonDialogs = new List<IWin32Window>();
		private int _closePopupsGeneration;

		// Test seam for Win32 CommonDialogs (ColorDialog, FontDialog, OpenFileDialog, SaveFileDialog, FolderBrowserDialog)
		internal Func<CommonDialog, DialogResult> CommonDialogSeam = null;
		internal int OpenCommonDialogCount => this._openCommonDialogs.Count;

		// A window modal over the settings window (the setup wizard, a dialog, prompt or common dialog of it, an engine dialog shown with
		// DialogWindow.ShowOver): a profile switch from the tray menu or a profile hotkey waits until it is closed
		public bool ModalWindowOpen => this._wizard != null || this.ModalWindowToOpenOver(null) != null || this._openPopups.Count > 0 || this._openCommonDialogs.Count > 0
			|| DialogWindow.OpenModalCount > 0;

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

		// Runs an action that opens a modal prompt or dialog on the next message-loop turn when the settings window is shown,
		// so a UI Automation InvokePattern.Invoke() on the control that triggered it returns before ShowDialog enters its modal
		// loop (holding IInvokeProvider.Invoke on the UI thread stack during ShowDialog blocks UI Automation's FromHandle and
		// property queries against the modal window until it closes; lab r145, r153, r155). On an unshown window (unit tests)
		// the action runs synchronously.
		internal void RunAfterClick(Action action)
		{
			this.RunAfterClick(action, null);
		}

		// The same, with what to do instead when the turn comes and the window is hidden or gone by then (the action is dropped): what the
		// action would have let go is let go there
		internal void RunAfterClick(Action action, Action dropped)
		{
			if (action == null)
			{
				return;
			}

			if (this.IsHandleCreated && this.Visible)
			{
				this.BeginInvoke((Action)(() =>
				{
					if (!this.IsDisposed && this.IsHandleCreated && this.Visible)
					{
						action();
					}
					else
					{
						dropped?.Invoke();
					}
				}));
			}
			else
			{
				action();
			}
		}

		// The modal window a dialog (not that window itself) is to open over while one is up, else null: a row's More settings window (its
		// colour and font pickers open over it), the Add character window, the Add application window (its Remove application? and first
		// entry questions open over it), the Import cycle groups window while it is open (Scan Launcher's game log question opens over it),
		// the setup wizard, or the EVE-O files and logs window once it is shown. All are modal over the settings window, so a dialog owned by
		// the window would open behind them, out of the player's reach; a dialog owned by them stays over them and closes with them. More
		// settings, Add character and Add application may open over the others, so they come first
		private Form ModalWindowToOpenOver(Form dialog)
		{
			foreach (Form open in new Form[] { this._moreSettingsDialog, this._addCharacter?.Dialog, this._addApplication?.Dialog })
			{
				if ((open != null) && !open.IsDisposed && !ReferenceEquals(open, dialog))
				{
					return open;
				}
			}

			Form import = this.OpenCycleGroupsImportWindow?.Dialog;
			if ((import != null) && !import.IsDisposed && !ReferenceEquals(import, dialog))
			{
				return import;
			}

			Form wizard = this._wizard?.Dialog;
			if ((wizard != null) && !this._wizardAwaitingShow && !wizard.IsDisposed && !ReferenceEquals(wizard, dialog))
			{
				return wizard;
			}

			Form files = this._filesAndLogsWindow?.Dialog;
			return ((files != null) && !files.IsDisposed && !ReferenceEquals(files, dialog)
				&& files.IsHandleCreated && files.Visible) ? files : null;
		}

		// Shows a DialogBase modally, tracking it while open so CloseOpenPopups can cancel and close it when the main window closes
		internal DialogResult ShowModalDialog(DialogBase dialog, Form owner = null)
		{
			if ((dialog == null) || dialog.IsDisposed || this.IsDisposed || dialog.CloseRequestedBeforeShown)
			{
				return DialogResult.Cancel;
			}

			if (!this._openPopups.Contains(dialog))
			{
				this._openPopups.Add(dialog);
			}

			HotkeyInputControl.SetNoKeyMessageHost(dialog, this.ShowHotkeyNoKeyDetected);

			try
			{
				Form parent = owner ?? this.ModalWindowToOpenOver(dialog) ?? this;
				return dialog.ShowDialog(parent);
			}
			finally
			{
				this._openPopups.Remove(dialog);
			}
		}

		// Shows a Win32 CommonDialog (ColorDialog, FontDialog, OpenFileDialog, SaveFileDialog, FolderBrowserDialog) with its real owner
		// (the window that opened it, which Windows disables while the dialog is open). CloseOpenPopups closes an open one by posting
		// WM_CLOSE to it (see CloseNativeDialogOf), and the result is Cancel when that ran while the dialog was open.
		public DialogResult ShowCommonDialog(CommonDialog dialog, IWin32Window owner = null)
		{
			if ((dialog == null) || this.IsDisposed)
			{
				return DialogResult.Cancel;
			}

			if ((owner is Control ownerControl) && ownerControl.IsDisposed)
			{
				return DialogResult.Cancel;
			}

			IWin32Window parent = owner ?? (IWin32Window)this.ModalWindowToOpenOver(null) ?? this;
			int closeGenBefore = this._closePopupsGeneration;
			DialogResult result;
			if (dialog is ICenteredCommonDialog centred)
			{
				centred.Opened = CenteredCommonDialog.CenterOnOwner;
			}

			this._openCommonDialogs.Add(parent);
			try
			{
				result = (this.CommonDialogSeam != null) ? this.CommonDialogSeam(dialog) : dialog.ShowDialog(parent);
			}
			finally
			{
				this._openCommonDialogs.Remove(parent);
			}

			if (this.IsDisposed || (this._closePopupsGeneration != closeGenBefore))
			{
				return DialogResult.Cancel;
			}

			if ((owner is Control afterOwner) && afterOwner.IsDisposed)
			{
				return DialogResult.Cancel;
			}

			return result;
		}

		// Posts WM_CLOSE to the common dialog that an owner window (EVE-O's own) has open. GW_ENABLEDPOPUP is the enabled popup window
		// owned by it: the dialog (its own window, which the dialog's close answers with Cancel), or itself when there is none
		private static void CloseNativeDialogOf(IWin32Window owner)
		{
			if (!(owner is Control control) || !control.IsHandleCreated)
			{
				return;
			}

			const uint GW_ENABLEDPOPUP = 6;
			const uint WM_CLOSE = 0x0010;
			IntPtr dialog = User32NativeMethods.GetWindow(control.Handle, GW_ENABLEDPOPUP);
			if ((dialog != IntPtr.Zero) && (dialog != control.Handle))
			{
				User32NativeMethods.PostMessage(dialog, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
			}
		}

		// A modal notice/refusal dialog in the settings window's theme (replaces MessageBox.Show for ShowMessage)
		internal DialogBase BuildMessageDialog(string message, string title)
		{
			string body = message ?? string.Empty;
			int textHeight = Math.Max(36, TextRenderer.MeasureText(body, MainForm.BodyFont, new Size(336, int.MaxValue), TextFormatFlags.WordBreak).Height + 8);
			int buttonTop = 14 + textHeight + 12;
			DialogBase dialog = this.CreateDialog(title, new Size(360, buttonTop + 40));

			Label label = new Label
			{
				Name = "PromptMessageLabel",
				Text = body,
				Location = new Point(12, 14),
				Size = new Size(336, textHeight),
				AutoSize = false
			};
			Button okButton = new Button
			{
				Name = "OkButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogOkButton", "OK"),
				DialogResult = DialogResult.OK,
				Location = new Point(360 - 87, buttonTop),
				Size = new Size(75, 26)
			};

			dialog.Controls.Add(label);
			dialog.Controls.Add(okButton);
			dialog.AcceptButton = okButton;
			dialog.CancelButton = okButton;

			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);
			return dialog;
		}

		// The message of a hotkey box whose capture ended at its time limit with nothing detected (HotkeyInputControl.TimeLimit.cs): the drawn
		// message (README section 6) with shared-4's approved rows (06 B41), over the window the box is in, this one or one it runs (the Keys…
		// window, the Cycle groups window, the setup wizard), which gets the focus back when it closes. Its title-bar icon is the side-menu
		// icon of the item this window shows (a page's dialog; the windows it runs draw no icon of their own). This window and each one it
		// runs are registered as the box's host (the constructor, RunPopup, ShowModalDialog)
		internal void ShowHotkeyNoKeyDetected(Form window)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			IReadOnlyList<MenuItemElement> items = this.ShownShell?.Menu?.Items;
			Windowless.IconName icon = (items != null && this._shownMenuItem >= 0 && this._shownMenuItem < items.Count) ? items[this._shownMenuItem].Icon : Windowless.IconName.MenuGeneral;
			EngineMessages.Show(EngineMessages.BuildMessage(ProfilesPage.Row("3f27c80594", language), HotkeyInputControl.NoKeyDetectedText,
				ProfilesPage.Row("9ce3bd4224", language), icon), window);
		}

		// Shows the window modally on top of the settings window, and disposes it when it closes
		internal void RunPopup(DialogBase popup)
		{
			HotkeyInputControl.SetNoKeyMessageHost(popup, this.ShowHotkeyNoKeyDetected);

			bool deferred = this.IsHandleCreated && this.Visible;
			if (deferred)
			{
				this._openPopups.Add(popup);
			}

			void RunAndDispose()
			{
				try
				{
					if (!this.IsDisposed && (!deferred || (this.IsHandleCreated && this.Visible)) && !popup.IsDisposed && !popup.CloseRequestedBeforeShown)
					{
						this.ShowModalDialog(popup);
					}
				}
				finally
				{
					this._openPopups.Remove(popup);
					popup.Dispose();
				}
			}

			// On a shown window, ShowDialog runs on the next message-loop turn so a UI Automation
			// InvokePattern.Invoke() on the button that opened the popup returns before ShowDialog enters its modal loop
			// (holding IInvokeProvider.Invoke on the UI thread stack during ShowDialog blocks UI Automation's FromHandle
			// and property queries against the popup until the popup closes; lab r145, r153)
			if (deferred)
			{
				this.BeginInvoke((Action)RunAndDispose);
			}
			else
			{
				RunAndDispose();
			}
		}

		// Every window kept open as a field until it is disposed, each as the function that gives the open window (or null while there is
		// none). A new one goes here; the order is the order they close in with the main window
		internal IReadOnlyList<Func<Form>> KeptOpenWindows => this._keptOpenWindows ??= new Func<Form>[]
		{
			// The Setup page's Eve-O-Preview files and logs window, a drawn dialog
			() => this._filesAndLogsWindow?.Dialog,
			// The setup wizard, a drawn window
			() => this._wizard?.Dialog
		};

		private Func<Form>[] _keptOpenWindows;

		// Closes or cancels any open or pending popup or prompt of the settings window when the main window itself is closing
		internal void CloseOpenPopups()
		{
			this._closePopupsGeneration++;
			// A group name still typed on the wizard's Step 3 is taken while the wizard, closed below, still holds its page
			this._wizardGroups?.CommitActiveName();
			// With the test seam there is no native dialog to close (and the unit tests' window simulator has no desktop to ask)
			foreach (IWin32Window commonDialogOwner in (this.CommonDialogSeam == null) ? this._openCommonDialogs.ToArray() : Array.Empty<IWin32Window>())
			{
				MainForm.CloseNativeDialogOf(commonDialogOwner);
			}

			foreach (Func<Form> kept in this.KeptOpenWindows)
			{
				MainForm.ClosePopup(kept());
			}

			MainForm.ClosePopup(this._hotkeyListDialog);
			foreach (Form popup in this._openPopups.ToArray())
			{
				MainForm.ClosePopup(popup);
			}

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
