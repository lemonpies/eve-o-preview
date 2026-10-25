using EveOPreview.Configuration;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		private void InitAdvancedOptions()
		{
			this.View.ShowAdvancedOptionsChanged = this.UserEdit<bool>(this.ShowAdvancedOptionsChanged_Handler);
			this.View.KeepMenuOpenChanged = this.UserEdit<bool>(this.KeepMenuOpenChanged_Handler);
		}

		private void PushAdvancedOptionsToView()
		{
			// Before the Advanced switch: it sizes the window, and the window is wider with the menu kept open
			this.View.KeepMenuOpen = this._configurationStorage.AppSettings.KeepMenuOpen;
			this.View.ShowAdvancedOptions = this._configurationStorage.AppSettings.ShowAdvancedOptions;
			this.UpdateAdvancedOptionsDifferenceCount();
		}

		public void UpdateAdvancedOptionsDifferenceCount()
		{
			int count = SettingControls.CountDifferingAdvancedSettings(this._configuration);
			this.View.SetAdvancedOptionsDifferenceCount(count);
		}

		private void KeepMenuOpenChanged_Handler(bool keepOpen)
		{
			this._configurationStorage.AppSettings.KeepMenuOpen = keepOpen;
			this._configurationStorage.SaveAppSettings();
		}

		private void ShowAdvancedOptionsChanged_Handler(bool showAdvanced)
		{
			this._configurationStorage.AppSettings.ShowAdvancedOptions = showAdvanced;
			this._configurationStorage.SaveAppSettings();
			this.UpdateAdvancedOptionsDifferenceCount();
		}
	}
}
