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
			this.View.ClientLabelAnchorChanged = this.UserEdit<ZoomAnchor>(this.SaveClientLabelAnchor);
			this.View.SystemNameLabelAnchorChanged = this.UserEdit<ZoomAnchor>(this.SaveSystemNameLabelAnchor);
			this.View.SystemNameLabelColorChanged = this.UserEdit<Color>(this.SaveSystemNameLabelColor);
			this.View.SystemNameLabelOutlineColorChanged = this.UserEdit<Color>(this.SaveSystemNameLabelOutlineColor);
			this.View.SystemNameLabelOutlineSizeChanged = this.UserEdit<int>(this.SaveSystemNameLabelOutlineSize);
			this.View.SystemNameLabelFontChanged = this.UserEdit<Font>(this.SaveSystemNameLabelFont);
			this.View.ClientLabelEnabledChanged = this.UserEdit<bool>(this.SaveClientLabelEnabled);
			this.View.ClientLabelColorChanged = this.UserEdit<Color>(this.SaveClientLabelColor);
			this.View.ClientLabelOutlineColorChanged = this.UserEdit<Color>(this.SaveClientLabelOutlineColor);
			this.View.ClientLabelOutlineSizeChanged = this.UserEdit<int>(this.SaveClientLabelOutlineSize);
			this.View.ClientLabelFontChanged = this.UserEdit<Font>(this.SaveClientLabelFont);
			this.View.StatusEffectBleedChanged = this.UserEdit<GameLogMarkerKind, StatusEffectBleed>(this.SaveStatusEffectBleed);
			this.View.StatusEffectOrderChanged = this.UserEdit<IReadOnlyList<GameLogMarkerKind>>(this.SaveStatusEffectOrder);
		}

		// The order of the bleeds: the profile keeps it, left out again when it is the default order (BleedOrder.SettingOf), and the
		// previews set their overlays up again, which takes the order into the bleed's choice (ThumbnailView.MarkerStyleNow)
		private async void SaveStatusEffectOrder(IReadOnlyList<GameLogMarkerKind> order)
		{
			this._configuration.GameLogStatusEffectOrder = BleedOrder.SettingOf(order);
			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		// Each status effect's three bleed settings as the Overlay page shows them
		private Dictionary<GameLogMarkerKind, StatusEffectBleed> StatusEffectBleedsOfProfile()
		{
			IThumbnailConfiguration c = this._configuration;
			return new Dictionary<GameLogMarkerKind, StatusEffectBleed>
			{
				[GameLogMarkerKind.UnderFire] = new StatusEffectBleed { Reach = c.GameLogUnderFireBleedReach, Strength = c.GameLogUnderFireBleedStrength, Colour = c.GameLogUnderFireBleedColor },
				[GameLogMarkerKind.WarpScramble] = new StatusEffectBleed { Reach = c.GameLogWarpScrambleBleedReach, Strength = c.GameLogWarpScrambleBleedStrength, Colour = c.GameLogWarpScrambleBleedColor },
				[GameLogMarkerKind.WarpDisruption] = new StatusEffectBleed { Reach = c.GameLogWarpDisruptionBleedReach, Strength = c.GameLogWarpDisruptionBleedStrength, Colour = c.GameLogWarpDisruptionBleedColor },
				[GameLogMarkerKind.DidntWarp] = new StatusEffectBleed { Reach = c.GameLogDidntWarpBleedReach, Strength = c.GameLogDidntWarpBleedStrength, Colour = c.GameLogDidntWarpBleedColor },
				[GameLogMarkerKind.NeutralizerOnYou] = new StatusEffectBleed { Reach = c.GameLogNeutralizerOnYouBleedReach, Strength = c.GameLogNeutralizerOnYouBleedStrength, Colour = c.GameLogNeutralizerOnYouBleedColor },
				[GameLogMarkerKind.NosferatuOnYou] = new StatusEffectBleed { Reach = c.GameLogNosferatuOnYouBleedReach, Strength = c.GameLogNosferatuOnYouBleedStrength, Colour = c.GameLogNosferatuOnYouBleedColor },
				[GameLogMarkerKind.DecloakEffect] = new StatusEffectBleed { Reach = c.GameLogDecloakEffectBleedReach, Strength = c.GameLogDecloakEffectBleedStrength, Colour = c.GameLogDecloakEffectBleedColor }
			};
		}

		// A slider or the colour of one effect: the profile takes the effect's three values, saved when the sliders rest, and the previews
		// set their overlays up again
		private async void SaveStatusEffectBleed(GameLogMarkerKind kind, StatusEffectBleed bleed)
		{
			IThumbnailConfiguration c = this._configuration;
			switch (kind)
			{
				case GameLogMarkerKind.UnderFire:
					(c.GameLogUnderFireBleedReach, c.GameLogUnderFireBleedStrength, c.GameLogUnderFireBleedColor) = (bleed.Reach, bleed.Strength, bleed.Colour);
					break;
				case GameLogMarkerKind.WarpScramble:
					(c.GameLogWarpScrambleBleedReach, c.GameLogWarpScrambleBleedStrength, c.GameLogWarpScrambleBleedColor) = (bleed.Reach, bleed.Strength, bleed.Colour);
					break;
				case GameLogMarkerKind.WarpDisruption:
					(c.GameLogWarpDisruptionBleedReach, c.GameLogWarpDisruptionBleedStrength, c.GameLogWarpDisruptionBleedColor) = (bleed.Reach, bleed.Strength, bleed.Colour);
					break;
				case GameLogMarkerKind.DidntWarp:
					(c.GameLogDidntWarpBleedReach, c.GameLogDidntWarpBleedStrength, c.GameLogDidntWarpBleedColor) = (bleed.Reach, bleed.Strength, bleed.Colour);
					break;
				case GameLogMarkerKind.NeutralizerOnYou:
					(c.GameLogNeutralizerOnYouBleedReach, c.GameLogNeutralizerOnYouBleedStrength, c.GameLogNeutralizerOnYouBleedColor) = (bleed.Reach, bleed.Strength, bleed.Colour);
					break;
				case GameLogMarkerKind.NosferatuOnYou:
					(c.GameLogNosferatuOnYouBleedReach, c.GameLogNosferatuOnYouBleedStrength, c.GameLogNosferatuOnYouBleedColor) = (bleed.Reach, bleed.Strength, bleed.Colour);
					break;
				case GameLogMarkerKind.DecloakEffect:
					(c.GameLogDecloakEffectBleedReach, c.GameLogDecloakEffectBleedStrength, c.GameLogDecloakEffectBleedColor) = (bleed.Reach, bleed.Strength, bleed.Colour);
					break;
				default:
					return;
			}

			this.ScheduleCoalescedConfigurationSave();
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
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
			this.View.ClientLabelEnabled = this._configuration.ClientLabelEnabled;
			this.View.ClientLabelColor = this._configuration.ClientLabelColor;
			this.View.ClientLabelOutlineColor = this._configuration.ClientLabelOutlineColor;
			this.View.ClientLabelOutlineSize = this._configuration.ClientLabelOutlineSize;
			this.View.ClientLabelFont = this._configuration.ClientLabelFont;
			this.View.StatusEffectBleeds = this.StatusEffectBleedsOfProfile();
			this.View.StatusEffectOrder = BleedOrder.KindsOf(this._configuration.GameLogStatusEffectOrder);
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

		// The custom label's switch and look reach the open previews as its place does: the profile is saved and every preview sets its
		// overlay up again (the text is applied there, ThumbnailView.ApplyClientLabel)
		private async void SaveClientLabelEnabled(bool enabled)
		{
			this._configuration.ClientLabelEnabled = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		private async void SaveClientLabelColor(Color color)
		{
			this._configuration.ClientLabelColor = color;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		private async void SaveClientLabelOutlineColor(Color color)
		{
			this._configuration.ClientLabelOutlineColor = color;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		private async void SaveClientLabelOutlineSize(int size)
		{
			this._configuration.ClientLabelOutlineSize = size;
			this.UpdateAdvancedOptionsDifferenceCount();
			this.ScheduleCoalescedConfigurationSave();
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
		}

		private async void SaveClientLabelFont(Font font)
		{
			this._configuration.ClientLabelFont = font;
			this.UpdateAdvancedOptionsDifferenceCount();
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
