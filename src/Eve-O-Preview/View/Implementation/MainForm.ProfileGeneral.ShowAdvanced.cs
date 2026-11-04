using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "General" page, the second "Show advanced options" box. It is the same app-wide setting as the box on Setup: both boxes
	// always show the same state (SyncShowAdvancedCheckBoxes in MainForm.Advanced.cs), and the page takes the current state when it is
	// first built, also when the setting was changed on Setup before. The search entry and the "N advanced settings differ" line stay
	// on Setup
	public partial class MainForm
	{
		public CheckBox ProfileGeneralShowAdvancedCheckBox { get; private set; }

		// A line under the Switching card in the left column (the shorter column), so it never makes the page taller
		private void BuildShowAdvancedLine(FlowLayoutPanel column)
		{
			this.ProfileGeneralShowAdvancedCheckBox = new CheckBox
			{
				Name = "ProfileGeneralShowAdvancedCheckBox",
				Text = this.ProfileGeneralText("ProfileGeneralShowAdvancedCheckBox", "Hide advanced options"),
				AutoSize = true,
				Checked = !this.ShowAdvancedOptions,
				// as far from the column's edge as the cards (their margin), so its left edge is the cards'
				Margin = new System.Windows.Forms.Padding(this.LogicalToDeviceUnits(Ui.PageContentInset), this.LogicalToDeviceUnits(Ui.RowGap + 2), 2, 0)
			};
			this.ProfileGeneralShowAdvancedCheckBox.CheckedChanged += (s, e) =>
			{
				if (this._suppressEvents)
				{
					return;
				}

				bool value = !this.ProfileGeneralShowAdvancedCheckBox.Checked;
				this.SyncShowAdvancedCheckBoxes(value);
				this.ShowAdvancedOptionsChanged?.Invoke(value);
				this.UpdateAdvancedOptionsUi();
			};
			column.Controls.Add(this.ProfileGeneralShowAdvancedCheckBox);
		}
	}
}
