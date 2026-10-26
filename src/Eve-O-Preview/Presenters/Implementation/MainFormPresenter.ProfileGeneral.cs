using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The "General" page: what it holds that is built with the page (the check boxes of Start that moved to it are read in
	// SaveApplicationSettings with the rest). The settings that came from the Windows and CPU page keep their save paths
	public partial class MainFormPresenter
	{
		private void InitProfileGeneral()
		{
			this.View.ThumbnailRefreshPeriodChanged = this.UserEdit<int>(this.SaveThumbnailRefreshPeriod);
			this.View.ThumbnailResizeTimeoutPeriodChanged = this.UserEdit<int>(this.SaveThumbnailResizeTimeoutPeriod);
			this.View.EnableWineCompatibilityModeChanged = this.UserEdit<bool>(this.SaveEnableWineCompatibilityMode);
			this.View.PriorityBoostEnabledChanged = this.UserEdit<bool>(this.SavePriorityBoostEnabled);
			this.View.PriorityBoostNextInCycleChanged = this.UserEdit<bool>(this.SavePriorityBoostNextInCycle);
			this.View.EveOPriorityHighChanged = this.UserEdit<bool>(this.SaveEveOPriorityHigh);
			this.View.CycleKeepStackOrderChanged = this.UserEdit<bool>(this.SaveCycleKeepStackOrder);
		}

		private void PushProfileGeneralToView()
		{
			this.View.CaptionOnClientsStyle = ViewCaptionBarStyleConverter.Convert(this._configuration.CaptionOnClientsStyle);
			this.ShowWindowsAnimationStyle();
			this.View.PriorityBoostFrontGpu = this._configuration.PriorityBoostFrontGpu;
			this.View.ThumbnailRefreshPeriod = this._configuration.ThumbnailRefreshPeriod;
			this.View.ThumbnailResizeTimeoutPeriod = this._configuration.ThumbnailResizeTimeoutPeriod;
			this.View.EnableWineCompatibilityMode = this._configuration.EnableWineCompatibilityMode;
			this.View.PriorityBoostEnabled = this._configuration.PriorityBoostEnabled;
			this.View.PriorityBoostNextInCycle = this._configuration.PriorityBoostNextInCycle;
			this.View.EveOPriorityHigh = this._configuration.EveOPriorityHigh;
			this.View.CycleKeepStackOrder = this._configuration.CycleKeepStackOrder;
			this.PushFirstHotkeysToView();
			this.View.SetHotkeysOffSettings(this._configuration.CaretDisable, this._configuration.ContextualDisable);
		}

		private void SaveThumbnailRefreshPeriod(int period)
		{
			this._configuration.ThumbnailRefreshPeriod = period;
			this.UpdateAdvancedOptionsDifferenceCount();
			this.ScheduleCoalescedConfigurationSave();
		}

		private void SaveThumbnailResizeTimeoutPeriod(int period)
		{
			this._configuration.ThumbnailResizeTimeoutPeriod = period;
			this.UpdateAdvancedOptionsDifferenceCount();
			this.ScheduleCoalescedConfigurationSave();
		}

		private async void SaveEnableWineCompatibilityMode(bool enabled)
		{
			this._configuration.EnableWineCompatibilityMode = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SavePriorityBoostEnabled(bool enabled)
		{
			this._configuration.PriorityBoostEnabled = enabled;
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SavePriorityBoostNextInCycle(bool enabled)
		{
			this._configuration.PriorityBoostNextInCycle = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveEveOPriorityHigh(bool enabled)
		{
			this._configuration.EveOPriorityHigh = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveCycleKeepStackOrder(bool enabled)
		{
			this._configuration.CycleKeepStackOrder = enabled;
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
