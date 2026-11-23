using System;
using System.Drawing;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		private void InitOverlay()
		{
			this.View.ActiveClientHighlightThicknessChanged = this.UserEdit<int>(this.SaveActiveClientHighlightThickness);
			this.View.ClientLabelAnchorChanged = this.UserEdit<ZoomAnchor>(this.SaveClientLabelAnchor);
			this.View.SystemNameLabelAnchorChanged = this.UserEdit<ZoomAnchor>(this.SaveSystemNameLabelAnchor);
			this.View.SystemNameLabelColorChanged = this.UserEdit<Color>(this.SaveSystemNameLabelColor);
			this.View.SystemNameLabelOutlineColorChanged = this.UserEdit<Color>(this.SaveSystemNameLabelOutlineColor);
			this.View.SystemNameLabelOutlineSizeChanged = this.UserEdit<int>(this.SaveSystemNameLabelOutlineSize);
			this.View.SystemNameLabelFontChanged = this.UserEdit<Font>(this.SaveSystemNameLabelFont);
		}

		private void PushOverlayToView()
		{
			this.View.ShowThumbnailOverlays = this._configuration.ShowThumbnailOverlays;
			this.View.OverlayLabelAnchor = ViewZoomAnchorConverter.Convert(this._configuration.OverlayLabelAnchor);
			this.View.CycleGroupIndicatorAnchor = ViewZoomAnchorConverter.Convert(this._configuration.CycleGroupIndicatorAnchor);
			this.View.ClientLabelAnchor = this._configuration.ClientLabelAnchor;
			this.View.EnableActiveClientHighlight = this._configuration.EnableActiveClientHighlight;
			this.View.ActiveClientHighlightColor = this._configuration.ActiveClientHighlightColor;
			this.View.ActiveClientOutlineStyle = ViewOutlineStyleConverter.Convert(this._configuration.ActiveClientHighlightDashStyle);

			this.View.OverlayLabelColor = this._configuration.OverlayLabelColor;
			this.View.OverlayLabelFont = this._configuration.OverlayLabelFont;
			this.View.OverlayLabelOutlineColor = this._configuration.OverlayLabelOutlineColor;
			this.View.OverlayLabelOutlineSize = this._configuration.OverlayLabelOutlineSize;

			this.View.ActiveClientHighlightThickness = this._configuration.ActiveClientHighlightThickness;
			this.View.SystemNameLabelAnchor = this._configuration.SystemNameLabelAnchor;
			this.View.SystemNameLabelColor = this._configuration.SystemNameLabelColor;
			this.View.SystemNameLabelOutlineColor = this._configuration.SystemNameLabelOutlineColor;
			this.View.SystemNameLabelOutlineSize = this._configuration.SystemNameLabelOutlineSize;
			this.View.SystemNameLabelFont = this._configuration.SystemNameLabelFont;
		}

		private async void SaveActiveClientHighlightThickness(int thickness)
		{
			this._configuration.ActiveClientHighlightThickness = thickness;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			this.ScheduleCoalescedConfigurationSave();
		}

		// The label's place reaches the open previews the way the profile reload's does: every preview sets its overlay up again
		private async void SaveClientLabelAnchor(ZoomAnchor anchor)
		{
			this._configuration.ClientLabelAnchor = anchor;
			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		private async void SaveSystemNameLabelAnchor(ZoomAnchor anchor)
		{
			this._configuration.SystemNameLabelAnchor = anchor;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveSystemNameLabelColor(Color color)
		{
			this._configuration.SystemNameLabelColor = color;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveSystemNameLabelOutlineColor(Color color)
		{
			this._configuration.SystemNameLabelOutlineColor = color;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private void SaveSystemNameLabelOutlineSize(int size)
		{
			this._configuration.SystemNameLabelOutlineSize = size;
			this.UpdateAdvancedOptionsDifferenceCount();
			this.ScheduleCoalescedConfigurationSave();
		}

		private async void SaveSystemNameLabelFont(Font font)
		{
			this._configuration.SystemNameLabelFont = font;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
