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
			this.View.GameLogChoicesChanged = this.UserEdit<GameLogChoices>(this.SaveGameLogChoices);
			this.View.CharacterGameLogOptOutChanged = this.UserEdit<string, bool>(this.SaveCharacterGameLogOptOut);
			this.View.WizardGameLogChosen = this.UserEdit<bool>(this.WizardChooseGameLog);
			this.View.WizardGameLogFolderChosen = this.UserEdit<string>(this.WizardChooseGameLogFolder);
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
				EnergyOnYou = profile.GameLogEnergyOnYou,
				EnergyByYou = profile.GameLogEnergyByYou,
				StatusBleed = profile.GameLogStatusBleed
			};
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
			profile.GameLogEnergyOnYou = choices.EnergyOnYou;
			profile.GameLogEnergyByYou = choices.EnergyByYou;
			profile.GameLogStatusBleed = choices.StatusBleed;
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

		// The wizard's step: the main switch, as the card's box writes it
		private void WizardChooseGameLog(bool on)
		{
			GameLogChoices choices = this.View.GameLogChoices;
			choices.Enabled = on;
			this.View.GameLogChoices = choices;
			this.SaveGameLogChoices(choices);
		}

		// The wizard's step: the default folder (empty) or the player's own, as the window's box writes it
		private void WizardChooseGameLogFolder(string folder)
		{
			GameLogChoices choices = this.View.GameLogChoices;
			choices.Folder = (folder ?? string.Empty).Trim();
			this.View.GameLogChoices = choices;
			this.SaveGameLogChoices(choices);
		}
	}
}
