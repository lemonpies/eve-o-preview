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

			this.View.AlertColorSlotChanged = this.UserEdit<int, Color>(this.SaveAlertColorSlot);
			this.View.AgressionColorChanged = this.UserEdit<Color>(this.SaveAgressionColor);
			this.View.AgressionAnchorChanged = this.UserEdit<ZoomAnchor>(this.SaveAgressionAnchor);
			this.View.AlertSecondsChanged = this.UserEdit<int>(this.SaveAlertSeconds);
			this.View.AlertThicknessChanged = this.UserEdit<int>(this.SaveAlertThickness);
			this.View.AgressionSecondsChanged = this.UserEdit<int>(this.SaveAgressionSeconds);
			this.View.AgressionSizeChanged = this.UserEdit<int>(this.SaveAgressionSize);
		}

		private void PushOverlayToView()
		{
			this.View.ShowThumbnailOverlays = this._configuration.ShowThumbnailOverlays;
			this.View.ShowThumbnailFrames = this._configuration.ShowThumbnailFrames;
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

			this.View.AlertColors = this._configuration.AlertColors;
			this.View.AgressionColor = this._configuration.AgressionColor;
			this.View.AgressionAnchor = this._configuration.AgressionAnchor;
			this.View.AlertSeconds = this._configuration.AlertSeconds;
			this.View.AlertThickness = this._configuration.AlertThickness;
			this.View.AgressionSeconds = this._configuration.AgressionSeconds;
			this.View.AgressionSize = this._configuration.AgressionSize;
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

		private async void SaveAlertColorSlot(int slot, Color color)
		{
			if (slot < 0 || slot >= 5)
			{
				return;
			}

			if (this._configuration.AlertColors == null || this._configuration.AlertColors.Length != ThumbnailLimits.AlertColorsCount)
			{
				this._configuration.AlertColors = ThumbnailLimits.CreateDefaultAlertColors();
			}

			this._configuration.AlertColors[slot] = color;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveAgressionColor(Color color)
		{
			this._configuration.AgressionColor = color;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveAgressionAnchor(ZoomAnchor anchor)
		{
			this._configuration.AgressionAnchor = anchor;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}

		private void SaveAlertSeconds(int seconds)
		{
			this._configuration.AlertSeconds = seconds;
			this.UpdateAdvancedOptionsDifferenceCount();
			this.ScheduleCoalescedConfigurationSave();
		}

		private void SaveAlertThickness(int thickness)
		{
			this._configuration.AlertThickness = thickness;
			this.UpdateAdvancedOptionsDifferenceCount();
			this.ScheduleCoalescedConfigurationSave();
		}

		private void SaveAgressionSeconds(int seconds)
		{
			this._configuration.AgressionSeconds = seconds;
			this.UpdateAdvancedOptionsDifferenceCount();
			this.ScheduleCoalescedConfigurationSave();
		}

		private void SaveAgressionSize(int size)
		{
			this._configuration.AgressionSize = size;
			this.UpdateAdvancedOptionsDifferenceCount();
			this.ScheduleCoalescedConfigurationSave();
		}
	}
}
