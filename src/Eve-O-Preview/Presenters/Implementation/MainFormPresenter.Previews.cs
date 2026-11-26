using System.Drawing;
using EveOPreview.Mediator.Messages;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		private void InitPreviews()
		{
			this.View.ThumbnailMinimumSizeChanged = this.UserEdit<Size>(this.SaveThumbnailMinimumSize);
			this.View.ThumbnailMaximumSizeChanged = this.UserEdit<Size>(this.SaveThumbnailMaximumSize);
			this.View.EnableThumbnailSnapChanged = this.UserEdit<bool>(this.SaveEnableThumbnailSnap);
		}

		private void PushPreviewsToView()
		{
			this.View.ThumbnailOpacity = this._configuration.ThumbnailOpacity;
			this.View.SetThumbnailSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
			this.View.ThumbnailSizeMonitor = this._configuration.ThumbnailSizeMonitor ?? "";
			this.View.ThumbnailSize = this._configuration.ThumbnailSize;
			this.View.EnableThumbnailSnap = this._configuration.EnableThumbnailSnap;
			this.View.ThumbnailSnapToGrid = this._configuration.ThumbnailSnapToGrid;
			this.View.ThumbnailSnapToGridSizeX = this._configuration.ThumbnailSnapToGridSizeX;
			this.View.ThumbnailSnapToGridSizeY = this._configuration.ThumbnailSnapToGridSizeY;
			this.View.PreventPreviewColor = this._configuration.PreventPreviewColor;
			this.View.PreventPreviewImage = this._configuration.PreventPreviewImage ?? string.Empty;
			this.View.EnableThumbnailZoom = this._configuration.ThumbnailZoomEnabled;
			this.View.ThumbnailZoomFactor = this._configuration.ThumbnailZoomFactor;
			this.View.ThumbnailZoomAnchor = ViewZoomAnchorConverter.Convert(this._configuration.ThumbnailZoomAnchor);
			this.View.ShowThumbnailFrames = this._configuration.ShowThumbnailFrames;
			this.View.LockThumbnailSizeRatio = this._configuration.LockThumbnailSizeRatio;
		}

		private void SaveThumbnailMinimumSize(Size size)
		{
			this._configuration.ThumbnailMinimumSize = size;
			this.View.SetThumbnailSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
			this.ScheduleCoalescedConfigurationSave();
		}

		private void SaveThumbnailMaximumSize(Size size)
		{
			this._configuration.ThumbnailMaximumSize = size;
			this.View.SetThumbnailSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
			this.ScheduleCoalescedConfigurationSave();
		}

		private async void SaveEnableThumbnailSnap(bool enabled)
		{
			this._configuration.EnableThumbnailSnap = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
