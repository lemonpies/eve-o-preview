using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// What the small windows on top of the settings window share (SettingsPopup: the "Other…" window of a character and the Cores… and
	// Login screens… windows of the Characters page, plus modal prompts and editors): their theme fallback and how they are run, with
	// the search's focus request for a setting inside one of them
	public partial class MainForm : ICommonDialogHost
	{
		private readonly List<Form> _openPopups = new List<Form>();
		private readonly List<IWin32Window> _openCommonDialogs = new List<IWin32Window>();
		private int _closePopupsGeneration;

		// Test seam for Win32 CommonDialogs (ColorDialog, FontDialog, OpenFileDialog, SaveFileDialog, FolderBrowserDialog)
		internal Func<CommonDialog, DialogResult> CommonDialogSeam = null;
		internal int OpenCommonDialogCount => this._openCommonDialogs.Count;
		// The windows the open common dialogs are shown over (a test reads it from inside CommonDialogSeam)
		internal IReadOnlyList<IWin32Window> OpenCommonDialogOwners => this._openCommonDialogs;

		// The currently open modal prompt or popup (most recently opened), or null
		internal DialogBase OpenModalPrompt => this._openPopups.OfType<DialogBase>().LastOrDefault();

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

		// Runs an action that opens a modal prompt or dialog on the next message-loop turn when the settings window is shown,
		// so a UI Automation InvokePattern.Invoke() on the control that triggered it returns before ShowDialog enters its modal
		// loop (holding IInvokeProvider.Invoke on the UI thread stack during ShowDialog blocks UI Automation's FromHandle and
		// property queries against the modal window until it closes; lab r145, r153, r155). On an unshown window (unit tests)
		// the action runs synchronously.
		internal void RunAfterClick(Action action)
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
				}));
			}
			else
			{
				action();
			}
		}

		// Test seam: says whether the files and logs window counts as shown (null: its handle is created and it is visible). The window is
		// never shown in a test
		internal Func<FilesAndLogsForm, bool> FilesWindowShownCheck = null;

		// Test seam: takes the place of ShowDialog, with the dialog and the window it was to open over. null: ShowDialog
		internal Func<DialogBase, Form, DialogResult> ModalDialogSeam = null;

		// The modal window a dialog (not that window itself) is to open over while one is up, else null: the setup wizard, or the EVE-O
		// files and logs window once it is shown. Both are modal over the settings window, so a dialog owned by the window would open
		// behind them, out of the player's reach; a dialog owned by them stays over them and closes with them
		private Form ModalWindowToOpenOver(Form dialog)
		{
			WizardForm wizard = this._wizard;
			if ((wizard != null) && !this._wizardAwaitingShow && !wizard.IsDisposed && !ReferenceEquals(wizard, dialog))
			{
				return wizard;
			}

			FilesAndLogsForm files = this._filesAndLogsWindow;
			return ((files != null) && !files.IsDisposed && !ReferenceEquals(files, dialog)
				&& ((this.FilesWindowShownCheck != null) ? this.FilesWindowShownCheck(files) : (files.IsHandleCreated && files.Visible))) ? files : null;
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
			if (ReferenceEquals(dialog, this._wizard))
			{
				this._wizardAwaitingShow = false;
			}

			try
			{
				Form parent = owner ?? this.ModalWindowToOpenOver(dialog) ?? this;
				return (this.ModalDialogSeam != null) ? this.ModalDialogSeam(dialog, parent) : dialog.ShowDialog(parent);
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

		// The message of a hotkey box whose capture ended at its time limit with nothing detected (HotkeyInputControl.TimeLimit.cs): a notice
		// like ShowMessage's, over the window the box is in, this one or one it runs (the Keys… window, the Cycle groups window, the setup
		// wizard), which gets the focus back when it closes. This window and each one it runs are registered as the box's host (the
		// constructor, RunPopup, ShowModalDialog)
		internal void ShowHotkeyNoKeyDetected(Form window)
		{
			using (DialogBase dialog = this.BuildMessageDialog(HotkeyInputControl.NoKeyDetectedText, "EVE-O Preview"))
			{
				this.ShowModalDialog(dialog, ReferenceEquals(window, this) ? null : window);
			}
		}

		// A modal Yes/No confirmation dialog in the settings window's theme (replaces MessageBox.Show for confirmations)
		internal DialogBase BuildConfirmDialog(string message, string title, bool defaultNo = false)
		{
			string body = message ?? string.Empty;
			int textHeight = Math.Max(40, TextRenderer.MeasureText(body, MainForm.BodyFont, new Size(356, int.MaxValue), TextFormatFlags.WordBreak).Height + 8);
			int buttonTop = 14 + textHeight + 12;
			DialogBase dialog = this.CreateDialog(title, new Size(380, buttonTop + 40));

			Label label = new Label
			{
				Name = "PromptMessageLabel",
				Text = body,
				Location = new Point(12, 14),
				Size = new Size(356, textHeight),
				AutoSize = false
			};
			Button yesButton = new Button
			{
				Name = "YesButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogYesButton", "Yes"),
				DialogResult = DialogResult.Yes,
				Location = new Point(380 - 166, buttonTop),
				Size = new Size(75, 26)
			};
			Button noButton = new Button
			{
				Name = "NoButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogNoButton", "No"),
				DialogResult = DialogResult.No,
				Location = new Point(380 - 87, buttonTop),
				Size = new Size(75, 26)
			};

			dialog.Controls.Add(label);
			dialog.Controls.Add(yesButton);
			dialog.Controls.Add(noButton);
			dialog.AcceptButton = defaultNo ? noButton : yesButton;
			dialog.CancelButton = noButton;
			if (defaultNo)
			{
				dialog.Shown += (s, e) => noButton.Focus();
			}

			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);
			return dialog;
		}

		// the text prompt in the borderless look of the mock-up (MockupDialog), for a page rebuilt from one (Profiles): a prompt line only
		// when one is given, the box showing the placeholder while it is empty, OK (primary, at least 74 wide) and Cancel. Every other caller
		// keeps BuildTextInputDialog's dialog
		internal MockupDialog BuildMockupTextInputDialog(string prompt, string title, string currentValue, string placeholder, out TextBox textBox)
		{
			MockupDialog dialog = new MockupDialog(title, MockupDialogIcon.Profile);
			if (!string.IsNullOrEmpty(prompt))
			{
				dialog.AddBodyText(prompt);
			}

			textBox = dialog.AddBodyTextBox(currentValue, placeholder);
			MockupButton ok = dialog.AddFooterButton("OkButton", LocalizationExtensions.GetString("MainForm.DialogOkButton", "OK"), DialogResult.OK,
				MockupButtonKind.Primary, UiTokens.PrimaryButtonMinWidth);
			MockupButton cancel = dialog.AddFooterButton("CancelButton", LocalizationExtensions.GetString("MainForm.DialogCancelButton", "Cancel"), DialogResult.Cancel,
				MockupButtonKind.Standard, 0);
			dialog.Finish(ok, cancel);
			return dialog;
		}

		// the Yes/No question in the mock-ups' borderless look: the warning icon and Yes in the danger style for a question about something that
		// cannot be undone (danger), the profile icon and a primary Yes otherwise. Yes is at least 74 wide, No as wide as its text
		internal MockupDialog BuildMockupConfirmDialog(string message, string title, bool danger)
		{
			MockupDialog dialog = new MockupDialog(title, danger ? MockupDialogIcon.Warning : MockupDialogIcon.Profile);
			dialog.AddBodyText(message ?? string.Empty);
			MockupButton yes = dialog.AddFooterButton("YesButton", LocalizationExtensions.GetString("MainForm.DialogYesButton", "Yes"), DialogResult.Yes,
				danger ? MockupButtonKind.Danger : MockupButtonKind.Primary, UiTokens.PrimaryButtonMinWidth);
			MockupButton no = dialog.AddFooterButton("NoButton", LocalizationExtensions.GetString("MainForm.DialogNoButton", "No"), DialogResult.No,
				MockupButtonKind.Standard, 0);
			dialog.Finish(yes, no);
			return dialog;
		}

		// The mock-up text prompt, modal; the test seam (TextInputDialogSeam) takes its place as it does ShowTextInputDialog's, with an empty
		// prompt when the dialog has none. The trimmed text on OK, else null
		internal string ShowMockupTextInputDialog(string prompt, string title, string currentValue, string placeholder)
		{
			if (this.TextInputDialogSeam != null)
			{
				return this.TextInputDialogSeam(prompt ?? string.Empty, title, currentValue);
			}

			using (MockupDialog dialog = this.BuildMockupTextInputDialog(prompt, title, currentValue, placeholder, out TextBox textBox))
			{
				dialog.Shown += (s, e) => textBox.Focus();
				return this.ShowModalDialog(dialog) == DialogResult.OK ? textBox.Text.Trim() : null;
			}
		}

		// The mock-up question, modal; the test seam (ConfirmDialogSeam) takes its place as it does ShowConfirmDialog's
		internal bool ShowMockupConfirmDialog(string message, string title, bool danger)
		{
			if (this.ConfirmDialogSeam != null)
			{
				bool? seamResult = this.ConfirmDialogSeam(message, title, false);
				if (seamResult.HasValue)
				{
					return seamResult.Value;
				}
			}

			using (MockupDialog dialog = this.BuildMockupConfirmDialog(message, title, danger))
			{
				return this.ShowModalDialog(dialog) == DialogResult.Yes;
			}
		}

		internal Func<string, string, bool, bool?> ConfirmDialogSeam = null;

		internal bool ShowConfirmDialog(string message, string title, bool defaultNo = false)
		{
			if (this.ConfirmDialogSeam != null)
			{
				bool? seamResult = this.ConfirmDialogSeam(message, title, defaultNo);
				if (seamResult.HasValue)
				{
					return seamResult.Value;
				}
			}

			using (DialogBase dialog = this.BuildConfirmDialog(message, title, defaultNo))
			{
				return this.ShowModalDialog(dialog) == DialogResult.Yes;
			}
		}

		// Shows the window modally on top of the settings window, or hands it to the test seam in place of that, and disposes it when
		// it closes. The search wants a control of it focused: the request is noted at once (an unshown window cannot give a control
		// the focus, so the tests read the request, as for a page) and carried out when the window is shown
		internal void RunPopup(DialogBase popup, Action<DialogBase> seam, string focusControl)
		{
			this.NoteSearchFocus(popup, focusControl);
			HotkeyInputControl.SetNoKeyMessageHost(popup, this.ShowHotkeyNoKeyDetected);

			bool deferred = (seam == null) && this.IsHandleCreated && this.Visible;
			if (deferred)
			{
				this._openPopups.Add(popup);
			}

			void RunAndDispose()
			{
				try
				{
					if (seam != null)
					{
						seam(popup);
					}
					else if (!this.IsDisposed && (!deferred || (this.IsHandleCreated && this.Visible)) && !popup.IsDisposed && !popup.CloseRequestedBeforeShown)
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

			// On a shown window with no test seam, ShowDialog runs on the next message-loop turn so a UI Automation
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

		// The search wants a control of the popup focused: the request is noted at once and carried out when the popup is shown
		internal void NoteSearchFocus(DialogBase popup, string focusControl)
		{
			if (focusControl == null)
			{
				return;
			}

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
				popup.Shown += (sender, e) => MainForm.FocusForSearch(target);
			}
		}

		// A window the settings window keeps as a field until it is disposed, and what it must be told: the theme and language
		// hooks, the reset menus of its settings, and the close with the main window. Null means the window needs no such call
		internal sealed class KeptOpenWindow
		{
			// When a language change puts a window's look right again. The language change is InitializeLanguageControls, and SetLanguage
			// runs it before the rest
			internal enum LanguageLook
			{
				// Only a theme change does
				Never,
				// With the main window's own language hook, inside InitializeLanguageControls
				WithLanguageHook,
				// After InitializeLanguageControls has run, in SetLanguage
				AfterLanguageControls
			}

			public KeptOpenWindow(Func<Form> window, string resetMenuName = null, Action reapplyLook = null, LanguageLook reapplyLookOnLanguage = LanguageLook.Never, Action takeTypedSizes = null)
			{
				this.Window = window;
				this.ResetMenuName = resetMenuName;
				this.ReapplyLook = reapplyLook;
				this.ReapplyLookOnLanguage = reapplyLookOnLanguage;
				this.TakeTypedSizes = takeTypedSizes;
			}

			// The open window, or null while there is none
			public Func<Form> Window { get; }
			// The SettingControlEntry window name of its settings, for their reset menus
			public string ResetMenuName { get; }
			// Puts the window's look right again after a theme change
			public Action ReapplyLook { get; }
			// Whether and when a language change puts the look right again too
			public LanguageLook ReapplyLookOnLanguage { get; }
			// Takes in what is still being typed: a modeless window is disposed, not closed, so it is called before the close
			public Action TakeTypedSizes { get; }
		}

		private KeptOpenWindow[] _keptOpenWindows;

		// Every window kept open as a field until it is disposed. A new one goes here, and the theme, language, close and reset menu
		// hooks follow. The order is the order they close in. The theme and language hooks run in this order too; each re-themes only
		// its own window, so nothing depends on it. No hook names a window by hand: a language change reads ReapplyLookOnLanguage
		internal IReadOnlyList<KeptOpenWindow> KeptOpenWindows => this._keptOpenWindows ??= new[]
		{
			new KeptOpenWindow(() => this._coresWindow, SettingControlEntry.CoresWindow),
			new KeptOpenWindow(() => this._loginScreensWindow, SettingControlEntry.LoginScreensWindow),
			// The Preferences and look window shows the theme and takes its look from the palette
			new KeptOpenWindow(() => this._preferencesWindow, SettingControlEntry.PreferencesWindow, () => this._preferencesWindow?.ReapplyLook(), KeptOpenWindow.LanguageLook.WithLanguageHook),
			// The EVE-O files and logs window: its one setting, debug mode, has no registry setter, so the window attaches its reset menu
			// itself when it is made (AttachDebugModeResetMenu) and names no reset window here
			new KeptOpenWindow(() => this._filesAndLogsWindow, null, () => this._filesAndLogsWindow?.ReapplyLook(), KeptOpenWindow.LanguageLook.WithLanguageHook),
			// The Overlay page's Dummy preview window holds no setting of its own: no reset menus
			new KeptOpenWindow(() => this._dummyPreviewWindow, null, () => this._dummyPreviewWindow?.ReapplyLook(), KeptOpenWindow.LanguageLook.WithLanguageHook),
			new KeptOpenWindow(() => this._previewLayoutWindow, SettingControlEntry.PreviewLayoutWindow, () => this._previewLayoutWindow?.ReapplyLook(), KeptOpenWindow.LanguageLook.WithLanguageHook),
			// The per-character window is re-themed on a language change only after the main window's language controls are done
			new KeptOpenWindow(() => this._characterOther, null, () => this._characterOther?.ReapplyLook(), KeptOpenWindow.LanguageLook.AfterLanguageControls, () => this._characterOther?.TakeTypedSizes()),
			// The setup wizard's Start screen picks the theme, and the tray's toggle can change it under the open wizard
			new KeptOpenWindow(() => this._wizard, null, () => this._wizard?.ReapplyLook())
		};

		// Closes or cancels any open or pending popup or prompt of the settings window when the main window itself is closing
		internal void CloseOpenPopups()
		{
			this._closePopupsGeneration++;
			// With the test seam there is no native dialog to close (and the unit tests' window simulator has no desktop to ask)
			foreach (IWin32Window commonDialogOwner in (this.CommonDialogSeam == null) ? this._openCommonDialogs.ToArray() : Array.Empty<IWin32Window>())
			{
				MainForm.CloseNativeDialogOf(commonDialogOwner);
			}

			foreach (KeptOpenWindow kept in this.KeptOpenWindows)
			{
				// A modeless window is disposed, not closed, so a number still being typed is taken in first
				kept.TakeTypedSizes?.Invoke();
				MainForm.ClosePopup(kept.Window());
			}

			MainForm.ClosePopup(this._characterImportDialog);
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
