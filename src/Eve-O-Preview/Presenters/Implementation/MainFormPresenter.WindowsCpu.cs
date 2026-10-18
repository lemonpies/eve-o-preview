using EveOPreview.Mediator.Messages;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		private void InitWindowsCpu()
		{
			this.View.ThumbnailRefreshPeriodChanged = this.UserEdit<int>(this.SaveThumbnailRefreshPeriod);
			this.View.ThumbnailResizeTimeoutPeriodChanged = this.UserEdit<int>(this.SaveThumbnailResizeTimeoutPeriod);
			this.View.EnableWineCompatibilityModeChanged = this.UserEdit<bool>(this.SaveEnableWineCompatibilityMode);
		}

		private void PushWindowsCpuToView()
		{
			this.View.ThumbnailRefreshPeriod = this._configuration.ThumbnailRefreshPeriod;
			this.View.ThumbnailResizeTimeoutPeriod = this._configuration.ThumbnailResizeTimeoutPeriod;
			this.View.EnableWineCompatibilityMode = this._configuration.EnableWineCompatibilityMode;
		}

		private async void SaveThumbnailRefreshPeriod(int period)
		{
			this._configuration.ThumbnailRefreshPeriod = period;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveThumbnailResizeTimeoutPeriod(int period)
		{
			this._configuration.ThumbnailResizeTimeoutPeriod = period;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveEnableWineCompatibilityMode(bool enabled)
		{
			this._configuration.EnableWineCompatibilityMode = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
