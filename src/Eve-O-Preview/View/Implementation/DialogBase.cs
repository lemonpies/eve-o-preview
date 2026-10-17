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
			this.FormBorderStyle = FormBorderStyle.FixedDialog;
			this.StartPosition = FormStartPosition.CenterParent;
			this.MinimizeBox = false;
			this.MaximizeBox = false;
			this.ShowInTaskbar = false;
			this.AutoScaleMode = AutoScaleMode.Dpi;
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			this.TopMost = true;
			this.TopMost = false;
			this.Activate();
		}

		// Standard OK and Cancel button row at the dialog's bottom right
		public Button AddDialogButtons(int top)
		{
			Button okButton = new Button
			{
				Text = LocalizationExtensions.GetString($"{this.Name}.DialogOkButton", "OK"),
				DialogResult = DialogResult.OK
			};
			okButton.SetBounds(this.ClientSize.Width - 166, top, 75, 26);

			Button cancelButton = new Button
			{
				Text = LocalizationExtensions.GetString($"{this.Name}.DialogCancelButton", "Cancel"),
				DialogResult = DialogResult.Cancel
			};
			cancelButton.SetBounds(this.ClientSize.Width - 87, top, 75, 26);

			this.Controls.Add(okButton);
			this.Controls.Add(cancelButton);
			this.AcceptButton = okButton;
			this.CancelButton = cancelButton;

			return okButton;
		}
	}
}
