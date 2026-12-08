using System;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The game log's settings (game-log design 4.1). The thumbnail manager takes them up at its next refresh: it starts the reader, stops
	// it or gives the hub the new switches (ThumbnailManager.GameLog.cs). The per-character opt out is the app settings', so it holds in
	// every profile and an imported or exported profile doesn't carry it
	public partial class MainFormPresenter
	{
		private void InitGameLog()
		{
			this.View.GameLogChoicesChanged = this.UserEdit<GameLogChoices>(this.EditGameLogChoices);
			this.View.CharacterGameLogOptOutChanged = this.UserEdit<string, bool>(this.SaveCharacterGameLogOptOut);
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
				Disconnected = profile.GameLogDisconnected,
				Decloak = profile.GameLogDecloak,
				AutopilotArrived = profile.GameLogAutopilotArrived,
				OutOfAmmo = profile.GameLogOutOfAmmo,
				Invites = profile.GameLogInvites,
				Aggression = profile.GameLogAggression,
				UnderFire = profile.GameLogUnderFire,
				BountyTicks = profile.GameLogBountyTicks,
				IskCounter = profile.GameLogIskCounter,
				RattingIdle = profile.GameLogRattingIdle,
				IconAnchor = profile.GameLogIconAnchor,
				IconSizePercent = profile.GameLogIconSizePercent,
				Folder = profile.GameLogFolder,
				WarpScramble = profile.GameLogWarpScramble,
				WarpDisruption = profile.GameLogWarpDisruption,
				DidntWarp = profile.GameLogDidntWarp,
				NeutralizerOnYou = profile.GameLogEnergyOnYou,
				NosferatuOnYou = profile.GameLogNosferatuOnYou,
				DecloakEffect = profile.GameLogDecloakEffect,
				StatusBleed = profile.GameLogStatusBleed,
				StatusBleedPulse = profile.GameLogStatusBleedPulse
			};
		}

		// The player's own edit of the card or its window. Switching on one of the three components that run the reader, Status events, System
		// name or Status effects (each its own switch), while the game log features are refused asks first, the same question for each; No
		// shows the profile's choices again and saves nothing
		private void EditGameLogChoices(GameLogChoices choices)
		{
			IThumbnailConfiguration profile = this._configuration;
			bool switchedOn = (choices.Enabled && !profile.GameLogEnabled) || (choices.SystemName && !profile.GameLogSystemName)
				|| (choices.StatusBleed && !profile.GameLogStatusBleed);
			if (switchedOn && !this.ConfirmGameLogFeaturesBack(GameLogFeatureDoor.StatusMarkers))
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
		private bool ConfirmGameLogFeaturesBack(GameLogFeatureDoor door)
		{
			return this.ConfirmGameLogFeaturesBack(() => this.View.PromptGameLogFeaturesBack(door));
		}

		// The same, for a door whose question a view of its own asks (Import launch groups, ILaunchGroupsView). ask: true to go on
		private bool ConfirmGameLogFeaturesBack(Func<bool> ask)
		{
			AppSettings app = this._configurationStorage.AppSettings;
			if (!app.DisableGameLogFeatures)
			{
				return true;
			}

			if (!ask())
			{
				return false;
			}

			app.DisableGameLogFeatures = false;
			this.SaveAppSettingsOrWarn();
			using (this.PushingToView())
			{
				this.ShowKeepCharacterAfterLift();
			}

			this.ShowWizardGameLogFeaturesDisabled();
			this.SyncCharacterImportLookup();
			return true;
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
		private bool AskGameLogFeaturesBack(GameLogFeatureDoor door)
		{
			return !this._configurationStorage.AppSettings.DisableGameLogFeatures || this.View.PromptGameLogFeaturesBack(door);
		}

		private async void SaveGameLogChoices(GameLogChoices choices)
		{
			IThumbnailConfiguration profile = this._configuration;
			profile.GameLogEnabled = choices.Enabled;
			profile.GameLogSystemName = choices.SystemName;
			profile.GameLogDisconnected = choices.Disconnected;
			profile.GameLogDecloak = choices.Decloak;
			profile.GameLogAutopilotArrived = choices.AutopilotArrived;
			profile.GameLogOutOfAmmo = choices.OutOfAmmo;
			profile.GameLogInvites = choices.Invites;
			profile.GameLogAggression = choices.Aggression;
			profile.GameLogUnderFire = choices.UnderFire;
			profile.GameLogBountyTicks = choices.BountyTicks;
			profile.GameLogIskCounter = choices.IskCounter;
			profile.GameLogRattingIdle = choices.RattingIdle;
			profile.GameLogIconAnchor = choices.IconAnchor;
			profile.GameLogIconSizePercent = choices.IconSizePercent;
			profile.GameLogFolder = choices.Folder;
			profile.GameLogWarpScramble = choices.WarpScramble;
			profile.GameLogWarpDisruption = choices.WarpDisruption;
			profile.GameLogDidntWarp = choices.DidntWarp;
			profile.GameLogEnergyOnYou = choices.NeutralizerOnYou;
			profile.GameLogNosferatuOnYou = choices.NosferatuOnYou;
			profile.GameLogDecloakEffect = choices.DecloakEffect;
			profile.GameLogStatusBleed = choices.StatusBleed;
			profile.GameLogStatusBleedPulse = choices.StatusBleedPulse;
			await this._mediator.Send(new SaveConfiguration());
		}

		// The counts of the reader, on the UI thread (GameLogReportUpdatedHandler)
		internal void ShowGameLogReport(GameLogReport report)
		{
			this.View.ShowGameLogReport(report);
		}

		private void SaveCharacterGameLogOptOut(string title, bool optedOut)
		{
			if (this._configurationStorage.AppSettings.SetGameLogOptedOut(KnownCharacters.NameOfTitle(title), optedOut))
			{
				this.SaveAppSettingsOrWarn();
			}

			this.PushCharactersToView();
		}
	}
}
