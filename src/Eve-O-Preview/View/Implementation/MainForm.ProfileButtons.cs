using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// (HP-02): Delete and Activate are off for a selection they can't act on, with a tooltip that says why, so the user is never asked
	// "cannot be undone" before a refusal. with nothing selected Activate, Duplicate, Rename and Delete are off too. A button that is off
	// is drawn as disabled (MockupButton.DrawnDisabled): it still gets the mouse, so its tooltip shows (line under the buttons went), and
	// a screen reader hears it as unavailable with the reason as its description
	public partial class MainForm
	{
		public Button ProfileActivateButton => this._profileActivateButton;
		public Button ProfileDeleteButton => this._profileDeleteButton;

		internal void UpdateProfileActionButtons()
		{
			if ((this._profileActivateButton == null) || (this._profileDeleteButton == null) || (this._profilesList == null))
			{
				return;
			}

			string selected = this.SelectedProfileName;
			bool hasSelection = !string.IsNullOrEmpty(selected);
			bool isActive = hasSelection && string.Equals(selected, this._activeProfileName, StringComparison.OrdinalIgnoreCase);
			bool isLast = this._profilesList.Items.Count <= 1;

			this._profileActivateButton.DrawnDisabled = !hasSelection || isActive;
			this.SetProfileButtonReason(this._profileActivateButton, isActive ? this.ProfileActivateReason() : null);
			this._profileDuplicateButton.DrawnDisabled = !hasSelection;
			this._profileRenameButton.DrawnDisabled = !hasSelection;

			this._profileDeleteButton.DrawnDisabled = !hasSelection || isActive || isLast;
			string deleteReason = isActive ? this.ProfileDeleteActiveReason() : (hasSelection && isLast ? this.ProfileDeleteLastReason() : null);
			this.SetProfileButtonReason(this._profileDeleteButton, deleteReason);
		}

		// The reason a button is off: its tooltip, and its accessible description
		private void SetProfileButtonReason(Button button, string reason)
		{
			FormToolTips.For(this).SetToolTip(button, reason);
			button.AccessibleDescription = reason;
		}

		private string ProfileActivateReason()
		{
			return this.TabText("ProfilesTabPage", "ActivateDisabledActive", "This profile is already the active one.");
		}

		private string ProfileDeleteActiveReason()
		{
			return this.TabText("ProfilesTabPage", "DeleteDisabledActive", "The active profile can't be deleted. Activate another profile first.");
		}

		private string ProfileDeleteLastReason()
		{
			return this.TabText("ProfilesTabPage", "DeleteDisabledLast", "The last remaining profile can't be deleted.");
		}
	}
}
