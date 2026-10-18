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
			this.View.HideThumbnailsDelayChanged = this.UserEdit<int>(this.SaveHideThumbnailsDelay);
		}

		private void PushPreviewsToView()
		{
			this.View.ThumbnailMinimumSize = this._configuration.ThumbnailMinimumSize;
			this.View.ThumbnailMaximumSize = this._configuration.ThumbnailMaximumSize;
			this.View.EnableThumbnailSnap = this._configuration.EnableThumbnailSnap;
			this.View.HideThumbnailsDelay = this._configuration.HideThumbnailsDelay;
		}

		private async void SaveThumbnailMinimumSize(Size size)
		{
			this._configuration.ThumbnailMinimumSize = size;
			this.View.SetThumbnailSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveThumbnailMaximumSize(Size size)
		{
			this._configuration.ThumbnailMaximumSize = size;
			this.View.SetThumbnailSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveEnableThumbnailSnap(bool enabled)
		{
			this._configuration.EnableThumbnailSnap = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveHideThumbnailsDelay(int delay)
		{
			this._configuration.HideThumbnailsDelay = delay;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
