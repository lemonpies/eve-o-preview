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

		protected override void OnShown(EventArgs e)
		{
			this.ResumeLayout(false);
			this.PerformLayout();
			base.OnShown(e);
			this.TopMost = true;
			this.TopMost = false;
			this.Activate();
		}

		// Standard OK and Cancel button row at the dialog's bottom right
		public Button AddDialogButtons(int top)
		{
			int btnW = this.LogicalToDeviceUnits(75);
			int btnH = this.LogicalToDeviceUnits(26);
			int cancelX = this.ClientSize.Width - this.LogicalToDeviceUnits(87);
			int okX = this.ClientSize.Width - this.LogicalToDeviceUnits(166);

			Button okButton = new Button
			{
				Text = LocalizationExtensions.GetString("MainForm.DialogOkButton", "OK"),
				DialogResult = DialogResult.OK
			};
			okButton.SetBounds(okX, top, btnW, btnH);

			Button cancelButton = new Button
			{
				Text = LocalizationExtensions.GetString("MainForm.DialogCancelButton", "Cancel"),
				DialogResult = DialogResult.Cancel
			};
			cancelButton.SetBounds(cancelX, top, btnW, btnH);

			this.Controls.Add(okButton);
			this.Controls.Add(cancelButton);
			this.AcceptButton = okButton;
			this.CancelButton = cancelButton;

			return okButton;
		}
	}
}
