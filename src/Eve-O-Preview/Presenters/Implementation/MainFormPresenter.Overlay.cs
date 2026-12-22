using System;
using System.Collections.Generic;
using System.Drawing;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters.Implementation;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		private void InitOverlay()
		{
			this.View.ActiveClientHighlightThicknessChanged = this.UserEdit<int>(this.SaveActiveClientHighlightThickness);
			this.View.ClientLabelPlaceChanged = this.UserEdit<PartPlace>(this.SaveClientLabelPlace);
			this.View.SystemNameLabelPlaceChanged = this.UserEdit<PartPlace>(this.SaveSystemNameLabelPlace);
			this.View.SystemNameLabelColorChanged = this.UserEdit<Color>(this.SaveSystemNameLabelColor);
			this.View.SystemNameLabelOutlineColorChanged = this.UserEdit<Color>(this.SaveSystemNameLabelOutlineColor);
			this.View.SystemNameLabelOutlineSizeChanged = this.UserEdit<int>(this.SaveSystemNameLabelOutlineSize);
			this.View.SystemNameLabelFontChanged = this.UserEdit<Font>(this.SaveSystemNameLabelFont);
			this.View.ClientLabelEnabledChanged = this.UserEdit<bool>(this.SaveClientLabelEnabled);
			this.View.ClientLabelColorChanged = this.UserEdit<Color>(this.SaveClientLabelColor);
			this.View.ClientLabelOutlineColorChanged = this.UserEdit<Color>(this.SaveClientLabelOutlineColor);
			this.View.ClientLabelOutlineSizeChanged = this.UserEdit<int>(this.SaveClientLabelOutlineSize);
			this.View.ClientLabelFontChanged = this.UserEdit<Font>(this.SaveClientLabelFont);
		}

		private void PushOverlayToView()
		{
			this.View.ShowThumbnailOverlays = this._configuration.ShowThumbnailOverlays;
			this.View.OverlayLabelPlace = ThumbnailConfiguration.PlaceOf(this._configuration.OverlayLabelPlace, this._configuration.OverlayLabelAnchor);
			this.View.ClientLabelPlace = ThumbnailConfiguration.PlaceOf(this._configuration.ClientLabelPlace, this._configuration.ClientLabelAnchor);
			this.View.EnableActiveClientHighlight = this._configuration.EnableActiveClientHighlight;
			this.View.ActiveClientHighlightColor = this._configuration.ActiveClientHighlightColor;
			this.View.ActiveClientOutlineStyle = ViewOutlineStyleConverter.Convert(this._configuration.ActiveClientHighlightDashStyle);

			this.View.OverlayLabelColor = this._configuration.OverlayLabelColor;
			this.View.OverlayLabelFont = this._configuration.OverlayLabelFont;
			this.View.OverlayLabelOutlineColor = this._configuration.OverlayLabelOutlineColor;
			this.View.OverlayLabelOutlineSize = this._configuration.OverlayLabelOutlineSize;

			this.View.ActiveClientHighlightThickness = this._configuration.ActiveClientHighlightThickness;
			this.View.SystemNameLabelPlace = ThumbnailConfiguration.PlaceOf(this._configuration.SystemNameLabelPlace, this._configuration.SystemNameLabelAnchor);
			this.View.SystemNameLabelColor = this._configuration.SystemNameLabelColor;
			this.View.SystemNameLabelOutlineColor = this._configuration.SystemNameLabelOutlineColor;
			this.View.SystemNameLabelOutlineSize = this._configuration.SystemNameLabelOutlineSize;
			this.View.SystemNameLabelFont = this._configuration.SystemNameLabelFont;
			this.View.ClientLabelEnabled = this._configuration.ClientLabelEnabled;
			this.View.ClientLabelColor = this._configuration.ClientLabelColor;
			this.View.ClientLabelOutlineColor = this._configuration.ClientLabelOutlineColor;
			this.View.ClientLabelOutlineSize = this._configuration.ClientLabelOutlineSize;
			this.View.ClientLabelFont = this._configuration.ClientLabelFont;
		}

		private async void SaveActiveClientHighlightThickness(int thickness)
		{
			this._configuration.ActiveClientHighlightThickness = thickness;
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			this.ScheduleCoalescedConfigurationSave();
		}

		// The label's place reaches the open previews the way the profile reload's does: every preview sets its overlay up again
		private async void SaveClientLabelPlace(PartPlace place)
		{
			(this._configuration.ClientLabelAnchor, this._configuration.ClientLabelPlace) = ThumbnailConfiguration.Stored(place, this._configuration.ClientLabelAnchor);
			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		// The custom label's switch and look reach the open previews as its place does: the profile is saved and every preview sets its
		// overlay up again (the text is applied there, ThumbnailView.ApplyClientLabel)
		private async void SaveClientLabelEnabled(bool enabled)
		{
			this._configuration.ClientLabelEnabled = enabled;
			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		private async void SaveClientLabelColor(Color color)
		{
			this._configuration.ClientLabelColor = color;
			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		private async void SaveClientLabelOutlineColor(Color color)
		{
			this._configuration.ClientLabelOutlineColor = color;
			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		private async void SaveClientLabelOutlineSize(int size)
		{
			this._configuration.ClientLabelOutlineSize = size;
			this.ScheduleCoalescedConfigurationSave();
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		// The Size slider reaches it at every drag step: the preview updates at once, the save waits for the drag to rest
		private async void SaveClientLabelFont(Font font)
		{
			this._configuration.ClientLabelFont = font;
			this.ScheduleCoalescedConfigurationSave();
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		// The system name's place reaches the open previews at their next refresh, which sets each label up again (ThumbnailView.IsOverlayStale)
		private async void SaveSystemNameLabelPlace(PartPlace place)
		{
			(this._configuration.SystemNameLabelAnchor, this._configuration.SystemNameLabelPlace) = ThumbnailConfiguration.Stored(place, this._configuration.SystemNameLabelAnchor);
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveSystemNameLabelColor(Color color)
		{
			this._configuration.SystemNameLabelColor = color;
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveSystemNameLabelOutlineColor(Color color)
		{
			this._configuration.SystemNameLabelOutlineColor = color;
			await this._mediator.Send(new SaveConfiguration());
		}

		private void SaveSystemNameLabelOutlineSize(int size)
		{
			this._configuration.SystemNameLabelOutlineSize = size;
			this.ScheduleCoalescedConfigurationSave();
		}

		// The Size slider reaches it at every drag step, so the save waits for the drag to rest, as the Edge sliders' do
		private void SaveSystemNameLabelFont(Font font)
		{
			this._configuration.SystemNameLabelFont = font;
			this.ScheduleCoalescedConfigurationSave();
		}
	}
}
