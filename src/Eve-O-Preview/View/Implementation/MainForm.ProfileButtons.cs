using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// (HP-02): Delete and Activate are off for a selection they can't act on, with a tooltip that says why, so the user is never
	// asked "cannot be undone" before a refusal
	public partial class MainForm
	{
		private Label _profileButtonsHint;

		public Button ProfileActivateButton => this._profileActivateButton;
		public Button ProfileDeleteButton => this._profileDeleteButton;

		internal void UpdateProfileActionButtons()
		{
			if ((this._profileActivateButton == null) || (this._profileDeleteButton == null) || (this._profilesList == null))
			{
				return;
			}

			string selected = this._profilesList.SelectedItem?.ToString();
			bool hasSelection = !string.IsNullOrEmpty(selected);
			bool isActive = hasSelection && string.Equals(selected, this._activeProfileName, System.StringComparison.OrdinalIgnoreCase);
			bool isLast = this._profilesList.Items.Count <= 1;

			string activateReason = isActive
				? this.TabText("ProfilesTabPage", "ActivateDisabledActive", "This profile is already the active one.")
				: null;
			string deleteReason = isActive
				? this.TabText("ProfilesTabPage", "DeleteDisabledActive", "The active profile can't be deleted. Activate another profile first.")
				: (hasSelection && isLast ? this.TabText("ProfilesTabPage", "DeleteDisabledLast", "The last remaining profile can't be deleted.") : null);

			ToolTip tip = FormToolTips.For(this);
			this._profileActivateButton.Enabled = hasSelection && !isActive;
			tip.SetToolTip(this._profileActivateButton, activateReason);

			this._profileDeleteButton.Enabled = hasSelection && !isActive && !isLast;
			tip.SetToolTip(this._profileDeleteButton, deleteReason);

			this.ShowProfileButtonsHint(activateReason, deleteReason);
		}

		// a disabled button gets no mouse messages, so its tooltip never shows; the same reasons are also shown as a label under the
		// buttons, which a screen reader can read too
		private void ShowProfileButtonsHint(string activateReason, string deleteReason)
		{
			string text = string.Join("\n", new[] { activateReason, deleteReason }.Where(reason => !string.IsNullOrEmpty(reason)));

			if (this._profileButtonsHint == null)
			{
				if (text.Length == 0 || !(this._profileActivateButton.Parent is FlowLayoutPanel buttons) || buttons.Controls.Count == 0)
				{
					return;
				}

				// Its own row after the last button
				buttons.SetFlowBreak(buttons.Controls[buttons.Controls.Count - 1], true);
				this._profileButtonsHint = new Label
				{
					Name = "ProfileButtonsHintLabel",
					AutoSize = true,
					MaximumSize = new Size(this.LogicalToDeviceUnits(420), 0),
					ForeColor = SystemColors.GrayText,
					Margin = new Padding(0, 3, 6, 3),
					Visible = false
				};
				buttons.Controls.Add(this._profileButtonsHint);
			}

			this._profileButtonsHint.Text = text;
			this._profileButtonsHint.Visible = text.Length > 0;
		}
	}
}
