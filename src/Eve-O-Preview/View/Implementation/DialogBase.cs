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

		internal bool CloseRequestedBeforeShown { get; private set; }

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

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			if (this.CloseRequestedBeforeShown)
			{
				this.DialogResult = DialogResult.Cancel;
				base.Close();
				return;
			}

			this.TopMost = true;
			this.TopMost = false;
			this.Activate();
		}

		// Standard OK and Cancel button row at the dialog's bottom right
		public Button AddDialogButtons(int top)
		{
			int btnW = 75;
			int btnH = 26;
			int cancelX = this.ClientSize.Width - 87;
			int okX = this.ClientSize.Width - 166;

			Button okButton = new Button
			{
				Name = "OkButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogOkButton", "OK"),
				DialogResult = DialogResult.OK
			};
			okButton.SetBounds(okX, top, btnW, btnH);

			Button cancelButton = new Button
			{
				Name = "CancelButton",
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
