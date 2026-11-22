using System;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The start screen's "Check for a newer version when EVE-O starts", under the language and the theme, as the mockup of the
	// first page has it: the setting of the Preferences window. A tick is saved at once, as Hide advanced options is
	public sealed partial class WizardForm
	{
		public CheckBox CheckForUpdatesCheckBox { get; private set; }

		public Action<bool> CheckForUpdatesChosen { get; set; }

		private void BuildUpdateCheckRow(TableLayoutPanel screen, WizardState state)
		{
			this.CheckForUpdatesCheckBox = this.NewCheckBox("CheckForUpdatesCheckBox");
			this.CheckForUpdatesCheckBox.Checked = state.CheckForUpdates;
			this.CheckForUpdatesCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.CheckForUpdatesChosen?.Invoke(this.CheckForUpdatesCheckBox.Checked);
				}
			};

			WizardForm.AddRow(screen, this.CheckForUpdatesCheckBox);
		}

		private void RefreshUpdateCheckTexts()
		{
			this.CheckForUpdatesCheckBox.Text = WizardForm.WizardText("CheckForUpdatesCheckBox", "Check for a newer version when EVE-O starts");
			// The Preferences window's tooltip of the same setting, with its default
			FormToolTips.For(this).SetToolTip(this.CheckForUpdatesCheckBox, LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.CheckForUpdatesCheckBox.ToolTip",
				MainForm.CheckForUpdatesToolTip));
		}
	}
}
