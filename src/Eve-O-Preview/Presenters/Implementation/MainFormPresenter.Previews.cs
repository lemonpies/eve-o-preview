using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		private void InitPreviews()
		{
			this.View.EnableThumbnailSnapChanged = this.UserEdit<bool>(this.SaveEnableThumbnailSnap);
			this.View.ThumbnailRefreshPeriodChanged = this.UserEdit<int>(this.SaveThumbnailRefreshPeriod);
			this.View.ThumbnailResizeTimeoutPeriodChanged = this.UserEdit<int>(this.SaveThumbnailResizeTimeoutPeriod);
			this.View.EnableWineCompatibilityModeChanged = this.UserEdit<bool>(this.SaveEnableWineCompatibilityMode);
		}

		private void PushPreviewsToView()
		{
			this.View.ThumbnailOpacity = this._configuration.ThumbnailOpacity;
			this.View.SetThumbnailSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
			this.View.ThumbnailSizeMonitor = this._configuration.ThumbnailSizeMonitor ?? "";
			this.View.ThumbnailSize = this._configuration.ThumbnailSize;
			this.View.EnableThumbnailSnap = this._configuration.EnableThumbnailSnap;
			this.View.ThumbnailSnapToGrid = this._configuration.ThumbnailSnapToGrid;
			this.View.PreventPreviewColor = this._configuration.PreventPreviewColor;
			this.View.PreventPreviewImage = this._configuration.PreventPreviewImage ?? string.Empty;
			this.View.EnableThumbnailZoom = this._configuration.ThumbnailZoomEnabled;
			this.View.ThumbnailZoomFactor = this._configuration.ThumbnailZoomFactor;
			this.View.ThumbnailZoomAnchor = ViewZoomAnchorConverter.Convert(this._configuration.ThumbnailZoomAnchor);
			this.View.ShowThumbnailFrames = this._configuration.ShowThumbnailFrames;
			this.View.LockThumbnailSizeRatio = this._configuration.LockThumbnailSizeRatio;
			this.View.ThumbnailRefreshPeriod = this._configuration.ThumbnailRefreshPeriod;
			this.View.ThumbnailResizeTimeoutPeriod = this._configuration.ThumbnailResizeTimeoutPeriod;
			this.View.EnableWineCompatibilityMode = this._configuration.EnableWineCompatibilityMode;
		}

		private async void SaveEnableThumbnailSnap(bool enabled)
		{
			this._configuration.EnableThumbnailSnap = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		// The Other settings dialog's values, held to their ranges as a profile's are on load (ApplyRestrictions). The resize timeout holds
		// from the next resize (ThumbnailView); the refresh period and the Wine mode from EVE-O's next start (ThumbnailManager's timer,
		// ThumbnailViewFactory), as when they were set on the General page
		private void SaveThumbnailRefreshPeriod(int period)
		{
			this._configuration.ThumbnailRefreshPeriod = System.Math.Max(ThumbnailLimits.RefreshPeriodMin, System.Math.Min(ThumbnailLimits.RefreshPeriodMax, period));
			this.ScheduleCoalescedConfigurationSave();
		}

		private void SaveThumbnailResizeTimeoutPeriod(int period)
		{
			this._configuration.ThumbnailResizeTimeoutPeriod = System.Math.Max(ThumbnailLimits.ResizeTimeoutPeriodMin, System.Math.Min(ThumbnailLimits.ResizeTimeoutPeriodMax, period));
			this.ScheduleCoalescedConfigurationSave();
		}

		private async void SaveEnableWineCompatibilityMode(bool enabled)
		{
			this._configuration.EnableWineCompatibilityMode = enabled;
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
