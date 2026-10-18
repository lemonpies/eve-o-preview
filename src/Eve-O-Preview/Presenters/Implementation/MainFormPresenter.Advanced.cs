using EveOPreview.Configuration;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		private void InitAdvancedOptions()
		{
			this.View.ShowAdvancedOptionsChanged = this.UserEdit<bool>(this.ShowAdvancedOptionsChanged_Handler);
		}

		private void PushAdvancedOptionsToView()
		{
			this.View.ShowAdvancedOptions = this._configurationStorage.AppSettings.ShowAdvancedOptions;
			this.UpdateAdvancedOptionsDifferenceCount();
		}

		public void UpdateAdvancedOptionsDifferenceCount()
		{
			int count = SettingControls.CountDifferingAdvancedSettings(this._configuration);
			this.View.SetAdvancedOptionsDifferenceCount(count);
		}

		private void ShowAdvancedOptionsChanged_Handler(bool showAdvanced)
		{
			this._configurationStorage.AppSettings.ShowAdvancedOptions = showAdvanced;
			this._configurationStorage.SaveAppSettings();
			this.UpdateAdvancedOptionsDifferenceCount();
		}
	}
}
