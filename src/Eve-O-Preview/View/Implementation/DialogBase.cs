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

			// Momentarily toggle TopMost then activate so a dialog opened from a tray-shown window comes cleanly to the front. Over a window
			// that stays on top (the settings window with Always on top) it stays on top too: one that leaves the top takes that window with it
			this.TopMost = true;
			this.TopMost = this.Owner?.TopMost ?? false;
			this.Activate();
		}
	}
}
