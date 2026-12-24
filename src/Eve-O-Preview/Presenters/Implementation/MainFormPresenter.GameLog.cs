using System;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The game log's settings (game-log design 4.1). The thumbnail manager takes them up at its next refresh: it starts the reader, stops
	// it or gives the hub the new switches (ThumbnailManager.GameLog.cs)
	public partial class MainFormPresenter
	{
		private void InitGameLog()
		{
			this.View.GameLogChoicesChanged = this.UserEdit<GameLogChoices>(this.EditGameLogChoices);
			// The window starts from the settings, also before the first load
			this.PushGameLogToView();
		}

		private void PushGameLogToView()
		{
			IThumbnailConfiguration profile = this._configuration;
			this.View.GameLogChoices = new GameLogChoices
			{
				Enabled = profile.GameLogEnabled,
				SystemName = profile.GameLogSystemName,
				IconPlace = ThumbnailConfiguration.PlaceOf(profile.GameLogIconPlace, profile.GameLogIconAnchor),
				IconSizePercent = profile.GameLogIconSizePercent,
				DamageMeter = profile.GameLogDamageMeterEnabled,
				DamagePlace = ThumbnailConfiguration.PlaceOf(profile.GameLogDamagePlace, ThumbnailLimits.GameLogDamageAnchorDefault),
				DamageIncomingColor = profile.GameLogDamageIncomingColor ?? ThumbnailLimits.GameLogDamageIncomingColorDefault,
				DamageOutgoingColor = profile.GameLogDamageOutgoingColor ?? ThumbnailLimits.GameLogDamageOutgoingColorDefault,
				WormholeClass = profile.GameLogWormholeClass,
				WormholeClassPlace = ThumbnailConfiguration.PlaceOf(profile.WormholeClassPlace, ThumbnailLimits.WormholeClassAnchorDefault),
				WormholeClassFont = profile.WormholeClassFont,
				LimitSymbols = profile.GameLogLimitSimultaneousSymbols,
				MaxSymbols = profile.GameLogMaxSimultaneousSymbols,
				Folder = profile.GameLogFolder,
				Statuses = StatusOrder.Read(profile.GameLogStatusOrder).Select(name => StatusMarkerRows.Named(name)).Select(row => new StatusChoice
				{
					Name = row.Name,
					Symbol = row.SymbolOf(profile),
					Bleed = row.BleedOf(profile),
					SymbolColor = row.SymbolColorOf(profile),
					BleedColor = row.BleedColorOf(profile),
				}).ToList(),
				BleedReach = profile.GameLogBleedReach,
				BleedStrength = profile.GameLogBleedStrength,
				StatusBleedPulse = profile.GameLogStatusBleedPulse,
				StatusSymbolPulse = profile.GameLogStatusSymbolPulse,
			};
		}

		// The player's own edit of the page or its dialog. Switching on one of the three components that run the reader, Status markers,
		// System name or DPS meter (each its own switch), while the game log features are refused asks first, the same question at each door; No shows
		// the profile's choices again and saves nothing
		private void EditGameLogChoices(GameLogChoices choices)
		{
			IThumbnailConfiguration profile = this._configuration;
			bool switchedOn = (choices.Enabled && !profile.GameLogEnabled) || (choices.SystemName && !profile.GameLogSystemName)
				|| (choices.DamageMeter && !profile.GameLogDamageMeterEnabled);
			if (switchedOn && !this.ConfirmGameLogFeaturesBack())
			{
				using (this.PushingToView())
				{
					this.PushGameLogToView();
				}

				return;
			}

			this.SaveGameLogChoices(choices);
		}

		// the one helper every door asks through. While the player has refused the game log features (the wizard's first page,
		// AppSettings.DisableGameLogFeatures) it asks with the view's one question; Yes is the player allowing them again, so the refusal is
		// cleared and saved, and the name lookup, which has no switch of its own, comes on with them (an open import's panel asks at once);
		// nothing else is switched on. Not refused: nothing is asked. true: go on. Only the player's own clicks reach it (UserEdit handlers),
		// so a profile switch, a push or EVE-O's own writes never ask. A lift shows the Keep box with the profile's value at once. the
		// wizard's first page asks nothing any more; its Characters page's import buttons are the doors, the same as on the page in the
		// settings window, and a lift while the wizard is open shows its first page's box unticked
		private bool ConfirmGameLogFeaturesBack()
		{
			AppSettings app = this._configurationStorage.AppSettings;
			if (!app.DisableGameLogFeatures)
			{
				return true;
			}

			if (!this.View.PromptGameLogFeaturesBack())
			{
				return false;
			}

			app.DisableGameLogFeatures = false;
			this.SaveAppSettingsOrWarn();
			using (this.PushingToView())
			{
				this.ShowKeepCharacterAfterLift();
			}

			this.FollowGameLogRefusalChange();
			return true;
		}

		// The refusal changed at a door or by an imported configuration, behind the wizard's first page: its box shows the refusal as it is
		// now, and the name lookup, which has no switch of its own, follows it
		private void FollowGameLogRefusalChange()
		{
			this.ShowWizardGameLogFeaturesDisabled();
			this.SyncCharacterImportLookup();
		}

		// While the wizard is open its first page's "Disable all game log related features" shows the refusal as it is now, after a door or an
		// imported configuration changed it behind the box
		private void ShowWizardGameLogFeaturesDisabled()
		{
			if (this._wizardOpen)
			{
				this.View.SetWizardGameLogFeaturesDisabled(this._configurationStorage.AppSettings.DisableGameLogFeatures);
			}
		}

		// The question alone, for the profile import, whose own answers lift the refusal once a profile came over (ApplyImportedPermissions)
		private bool AskGameLogFeaturesBack()
		{
			return !this._configurationStorage.AppSettings.DisableGameLogFeatures || this.View.PromptGameLogFeaturesBack();
		}

		private async void SaveGameLogChoices(GameLogChoices choices)
		{
			IThumbnailConfiguration profile = this._configuration;
			// the four sliders (Status markers Size, Wormhole class Size, Bleed reach, Bleed strength) reach here at every drag step: their save
			// waits for the drag to rest, the previews still update at once
			bool classFontChanged = (choices.WormholeClassFont != null) && !choices.WormholeClassFont.Equals(profile.WormholeClassFont);
			bool dragging = classFontChanged || profile.GameLogIconSizePercent != choices.IconSizePercent
				|| profile.GameLogBleedReach != ThumbnailLimits.BleedReachOf(choices.BleedReach)
				|| profile.GameLogBleedStrength != ThumbnailLimits.BleedStrengthOf(choices.BleedStrength);
			profile.GameLogEnabled = choices.Enabled;
			profile.GameLogSystemName = choices.SystemName;
			(profile.GameLogIconAnchor, profile.GameLogIconPlace) = ThumbnailConfiguration.Stored(choices.IconPlace, profile.GameLogIconAnchor);
			profile.GameLogIconSizePercent = choices.IconSizePercent;
			profile.GameLogDamageMeterEnabled = choices.DamageMeter;
			profile.GameLogDamagePlace = (choices.DamagePlace == PartPlace.FromAnchor(ThumbnailLimits.GameLogDamageAnchorDefault)) ? (PartPlace?)null : choices.DamagePlace;
			// a colour picked back to its default is kept as none, so the profile leaves the key out
			profile.GameLogDamageIncomingColor = ThumbnailLimits.UnlessDefault(choices.DamageIncomingColor, ThumbnailLimits.GameLogDamageIncomingColorDefault);
			profile.GameLogDamageOutgoingColor = ThumbnailLimits.UnlessDefault(choices.DamageOutgoingColor, ThumbnailLimits.GameLogDamageOutgoingColorDefault);
			profile.GameLogWormholeClass = choices.WormholeClass;
			profile.WormholeClassPlace = (choices.WormholeClassPlace == PartPlace.FromAnchor(ThumbnailLimits.WormholeClassAnchorDefault)) ? (PartPlace?)null : choices.WormholeClassPlace;
			// an unchanged default font stays unset, so the profile leaves the key out
			if (classFontChanged)
			{
				profile.WormholeClassFont = choices.WormholeClassFont;
			}

			profile.GameLogLimitSimultaneousSymbols = choices.LimitSymbols;
			profile.GameLogMaxSimultaneousSymbols = choices.MaxSymbols;
			bool cycleGroupIndicatorWas = profile.CycleGroupIndicatorEnabled;
			profile.GameLogFolder = choices.Folder;
			foreach (StatusChoice status in choices.Statuses ?? new System.Collections.Generic.List<StatusChoice>())
			{
				StatusMarkerRow row = StatusMarkerRows.Named(status.Name);
				if (row == null)
				{
					continue;
				}

				row.SetSymbol(profile, status.Symbol);
				row.SetBleed(profile, status.Bleed);
				row.SetSymbolColor(profile, status.SymbolColor);
				row.SetBleedColor(profile, status.BleedColor);
			}

			profile.GameLogStatusOrder = StatusOrder.SettingOf((choices.Statuses ?? new System.Collections.Generic.List<StatusChoice>()).Select(status => status.Name));
			profile.GameLogBleedReach = ThumbnailLimits.BleedReachOf(choices.BleedReach);
			profile.GameLogBleedStrength = ThumbnailLimits.BleedStrengthOf(choices.BleedStrength);
			profile.GameLogStatusBleedPulse = choices.StatusBleedPulse;
			profile.GameLogStatusSymbolPulse = choices.StatusSymbolPulse;
			if (dragging)
			{
				this.ScheduleCoalescedConfigurationSave();
			}
			else
			{
				await this._mediator.Send(new SaveConfiguration());
			}

			// the previews set their overlays up again: the symbols' colours, the bleeds and the order are their style's
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			// the cycle group mark switched on or off (its row's Symbol box): each preview left out of its group shows it again, or hides it
			if (profile.CycleGroupIndicatorEnabled != cycleGroupIndicatorWas)
			{
				await this._mediator.Publish(new ThumbnailCycleGroupIndicatorUpdated());
			}
		}

		// The counts of the reader, on the UI thread (GameLogReportUpdatedHandler)
		internal void ShowGameLogReport(GameLogReport report)
		{
			this.View.ShowGameLogReport(report);
		}
	}
}
