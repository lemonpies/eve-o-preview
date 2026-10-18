using System;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private CheckBox _showAdvancedCheckBox;
		private Label _advancedSettingsDiffLabel;
		private int _advancedDiffCount;

		public bool ShowAdvancedOptions
		{
			get => this._showAdvancedCheckBox?.Checked ?? false;
			set
			{
				if (this._showAdvancedCheckBox != null && this._showAdvancedCheckBox.Checked != value)
				{
					bool suppress = this._suppressEvents;
					this._suppressEvents = true;
					try
					{
						this._showAdvancedCheckBox.Checked = value;
					}
					finally
					{
						this._suppressEvents = suppress;
					}
				}
				this.UpdateAdvancedOptionsUi();
			}
		}

		public Action<bool> ShowAdvancedOptionsChanged { get; set; }

		public void SetAdvancedOptionsDifferenceCount(int count)
		{
			this._advancedDiffCount = count;
			this.UpdateAdvancedOptionsUi();
		}

		private void UpdateAdvancedOptionsUi()
		{
			this.UpdatePreviewsAdvancedOptions();
			this.UpdateOverlayAdvancedOptions();
			this.UpdateWindowsCpuAdvancedOptions();
			this.UpdateLoginScreensAdvancedOptions();
			this.UpdateCharactersAdvancedOptions();
			this.UpdatePageHostLayout();

			if (this._advancedSettingsDiffLabel == null)
			{
				return;
			}

			// A hint, not a trap. With the switch off, Start shows one line "N advanced settings differ from their defaults"
			// when the profile holds non-default Advanced values, shown only when N > 0 and the switch is off.
			if (this._advancedDiffCount > 0 && !this.ShowAdvancedOptions)
			{
				string text;
				if (this._advancedDiffCount == 1)
				{
					text = LocalizationExtensions.GetString(
						"MainForm.AdvancedSettingsDifferenceCountSingle",
						"1 advanced setting differs from its default");
				}
				else
				{
					string pattern = LocalizationExtensions.GetString(
						"MainForm.AdvancedSettingsDifferenceCount",
						"{0} advanced settings differ from their defaults");
					text = LocalizationExtensions.Format(pattern, "{0} advanced settings differ from their defaults", this._advancedDiffCount);
				}

				this._advancedSettingsDiffLabel.Text = text;
				this._advancedSettingsDiffLabel.Visible = true;
			}
			else
			{
				this._advancedSettingsDiffLabel.Visible = false;
			}
		}

		public CheckBox ShowAdvancedCheckBox => this._showAdvancedCheckBox;
		public Label AdvancedSettingsDiffLabel => this._advancedSettingsDiffLabel;

		public bool IsAdvancedDiffLabelVisible =>
			this._advancedSettingsDiffLabel != null &&
			(bool)typeof(Control).GetMethod("GetState", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
				.Invoke(this._advancedSettingsDiffLabel, new object[] { 2 });
	}
}
