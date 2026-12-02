using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	public class DialogBase : Form
	{
		public DialogBase()
		{
			this.SuspendLayout();
			this.FormBorderStyle = FormBorderStyle.FixedDialog;
			this.StartPosition = FormStartPosition.CenterParent;
			this.MinimizeBox = false;
			this.MaximizeBox = false;
			this.ShowInTaskbar = false;
			this.AutoScaleMode = AutoScaleMode.Dpi;
			this.AutoScaleDimensions = new SizeF(96F, 96F);
		}

		private const int DwmUseImmersiveDarkMode = 20;

		internal bool CloseRequestedBeforeShown { get; private set; }

		// Hides Form.Close: if Close is called before the handle is created (e.g. MainForm.CloseOpenPopups on a
		// dialog requested but not yet shown), record the request so OnShown immediately cancels and closes
		// without racing handle creation or leaving an unclosable window.
		public new void Close()
		{
			if (!this.IsHandleCreated)
			{
				this.CloseRequestedBeforeShown = true;
				this.DialogResult = DialogResult.Cancel;
				return;
			}

			base.Close();
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			this.ApplyCaptionTheme();
		}

		// The dark or light caption of the current theme; again when the theme changes while the window is open
		internal void ApplyCaptionTheme()
		{
			if (!this.IsHandleCreated)
			{
				return;
			}

			// The caption in the settings window's look, for the wizard, the import dialog, the prompts and the popups alike (XC-09): the
			// main window's own DWM call, on this window's own handle only (Windows 10 before 20H1, Wine and the unit tests' simulated DWM
			// ignore or refuse it)
			try
			{
				int dark = ReferenceEquals(Ui.CurrentPalette, Ui.DarkPalette) ? 1 : 0;
				EveOPreview.Services.Interop.DwmNativeMethods.DwmSetWindowAttribute(this.Handle, DialogBase.DwmUseImmersiveDarkMode, ref dark, sizeof(int));
			}
			catch
			{
				// DwmNativeMethods.Sim throws when no simulated desktop is active in unit tests, and dwmapi.dll is missing off Windows
			}
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			if (this.CloseRequestedBeforeShown)
			{
				this.DialogResult = DialogResult.Cancel;
				base.Close();
				return;
			}

			// Momentarily toggle TopMost then activate so a dialog opened from a tray-shown window comes cleanly to the front.
			this.TopMost = true;
			this.TopMost = false;
			this.Activate();
		}

		// Standard OK and Cancel button row at the dialog's bottom right
		public Button AddDialogButtons(int top)
		{
			// MinimumSize and Padding in plain logical px: this dialog's AutoScaleMode.Dpi scales every control added to it once (R4, R6); the
			// side padding is the room a text needs beyond its own width, and it grows with the scale as the H4 rule's does
			Button okButton = new Button
			{
				Name = "OkButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogOkButton", "OK"),
				DialogResult = DialogResult.OK,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(3, 0, 3, 0),
				MinimumSize = new Size(75, 26)
			};
			okButton.SetBounds(this.ClientSize.Width - 166, top, 75, 26);

			Button cancelButton = new Button
			{
				Name = "CancelButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogCancelButton", "Cancel"),
				DialogResult = DialogResult.Cancel,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(3, 0, 3, 0),
				MinimumSize = new Size(75, 26)
			};
			cancelButton.SetBounds(this.ClientSize.Width - 87, top, 75, 26);

			this.Controls.Add(okButton);
			this.Controls.Add(cancelButton);
			this.AcceptButton = okButton;
			this.CancelButton = cancelButton;
			this._okButton = okButton;
			this._cancelButton = cancelButton;

			return okButton;
		}

		private Button _okButton;
		private Button _cancelButton;

		// The one row of the two buttons keeps its place when a button's text or the dialog's width changes: the right edge 12 logical px inside
		// the client width, 4 between the buttons, each at the Top the caller gave it. The height (OPEN-B: 26 logical px, 39 at 150 %) is the
		// minimum the dialog's scale gives the buttons
		protected override void OnLayout(LayoutEventArgs levent)
		{
			base.OnLayout(levent);
			if (this._okButton == null || this._cancelButton == null)
			{
				return;
			}

			this._cancelButton.Left = this.ClientSize.Width - this.LogicalToDeviceUnits(12) - this._cancelButton.Width;
			this._okButton.Left = this._cancelButton.Left - this.LogicalToDeviceUnits(4) - this._okButton.Width;
		}

		// A window whose content was built in device units by its owner (the Files and logs card): nothing it holds is scaled a second time
		protected void BuildInDeviceUnits()
		{
			this.AutoScaleMode = AutoScaleMode.None;
		}
	}
}
