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
		private bool _showAdvancedOptionsFallback;
		private bool _userResizedWindow;
		private bool _updatingAutomaticWindowSize;
		private bool _initialized;

		public bool UserResizedWindow
		{
			get => this._userResizedWindow;
			set => this._userResizedWindow = value;
		}

		public bool ShowAdvancedOptions
		{
			get => this._showAdvancedCheckBox?.Checked ?? this._showAdvancedOptionsFallback;
			set
			{
				this._showAdvancedOptionsFallback = value;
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
				this.ApplyAutomaticWindowSize(value);
				this.UpdateAdvancedOptionsUi();
			}
		}

		private void ApplyAutomaticWindowSize(bool advanced)
		{
			if (this._userResizedWindow)
			{
				return;
			}

			System.Drawing.Size target = advanced
				? new System.Drawing.Size(this.LogicalToDeviceUnits(Ui.AdvancedWindowWidth), this.LogicalToDeviceUnits(Ui.AdvancedWindowHeight))
				: new System.Drawing.Size(this.LogicalToDeviceUnits(Ui.CompactWindowWidth), this.LogicalToDeviceUnits(Ui.CompactWindowHeight));

			this._updatingAutomaticWindowSize = true;
			try
			{
				this.ClientSize = target;
			}
			finally
			{
				this._updatingAutomaticWindowSize = false;
			}
		}

		protected override void OnClientSizeChanged(EventArgs e)
		{
			base.OnClientSizeChanged(e);
			if (!this._initialized || this._updatingAutomaticWindowSize)
			{
				return;
			}
			System.Drawing.Size compact = new System.Drawing.Size(this.LogicalToDeviceUnits(Ui.CompactWindowWidth), this.LogicalToDeviceUnits(Ui.CompactWindowHeight));
			System.Drawing.Size advanced = new System.Drawing.Size(this.LogicalToDeviceUnits(Ui.AdvancedWindowWidth), this.LogicalToDeviceUnits(Ui.AdvancedWindowHeight));
			if (this.ClientSize != compact && this.ClientSize != advanced)
			{
				this._userResizedWindow = true;
			}
		}

		protected override void OnResizeEnd(EventArgs e)
		{
			base.OnResizeEnd(e);
			if (!this._initialized || this._updatingAutomaticWindowSize)
			{
				return;
			}
			System.Drawing.Size compact = new System.Drawing.Size(this.LogicalToDeviceUnits(Ui.CompactWindowWidth), this.LogicalToDeviceUnits(Ui.CompactWindowHeight));
			System.Drawing.Size advanced = new System.Drawing.Size(this.LogicalToDeviceUnits(Ui.AdvancedWindowWidth), this.LogicalToDeviceUnits(Ui.AdvancedWindowHeight));
			if (this.ClientSize != compact && this.ClientSize != advanced)
			{
				this._userResizedWindow = true;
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
