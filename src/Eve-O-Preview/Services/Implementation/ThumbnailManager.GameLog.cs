using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Implementation;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// The game log in the thumbnail manager (game-log design 1.5 and 6): every refresh hands the settings and the windows to the
	// GameLogRunner, which starts the reader, stops it or reads off the UI thread. A change of the settings is taken up here, once per
	// refresh, as SyncLaunchRoute does for its own.
	//
	// Of what the hub knows the system name reaches a preview on the label the pipe's name uses (design 5), and its markers on the
	// markers' own path (design 4), and the ISK counter's text beside them. The counts reach the settings window.
	sealed partial class ThumbnailManager
	{
		// Made at the first refresh that may read; it reads only while the settings say so
		private GameLogRunner _gameLog;
		// Which previews are clients and the calls that reach them (vanished windows included): GameLogViews, tested without this class
		private GameLogViews _gameLogViews;
		// The folder setting as of the last refresh and the logs folder it names: worked out when the setting changes, not at every refresh
		private string _gameLogFolderSetting;
		private string _gameLogLogsFolder;

		private void TickGameLog()
		{
			// Only on the real platform: the tests of the simulated desktop must never read the files of the PC they run on
			if (!(this._platform is WindowsPlatform))
			{
				return;
			}

			this._gameLogViews ??= new GameLogViews(() => this._thumbnailViews.Values.OfType<IGameLogPreview>(), () => this._vanishedViews.Values.OfType<IGameLogPreview>(),
				preview => (preview is IThumbnailView view) && this.IsOtherProgramWindow(view), ThumbnailManager.CharacterOfTitle);
			this._gameLog ??= new GameLogRunner(folder => new GameLogReader(folder), this._clock, work => this._platform.Run(work),
				action => this._platform.Post(action), report => this._mediator.Publish(new GameLogReportUpdated(report)),
				this._platform.ProcessStartTimes, this._gameLogViews.ShowSystem, this._gameLogViews.ShowMarkers, this._gameLogViews.ShowIsk);
			if ((this._gameLogLogsFolder == null) || (this._configuration.GameLogFolder != this._gameLogFolderSetting))
			{
				this._gameLogFolderSetting = this._configuration.GameLogFolder;
				this._gameLogLogsFolder = GameLogReader.LogsFolder(this._gameLogFolderSetting);
			}

			GameLogHubSettings settings = ThumbnailManager.GameLogSettingsOf(this._configuration, this._configurationStorage.AppSettings);
			this._gameLog.Tick(settings, this._gameLogLogsFolder, this._gameLogViews.Windows);
		}

		// The settings as the hub takes them: the tick boxes are the profile's, the opted out characters the app settings'. The markers'
		// lives are the hub's own constants (GameLogHub.AggressionLife and the others); no setting changes them. GameLogEnergyOnYou is the
		// neutralizer's box: its key is the one the box for both had earlier, so a profile keeps its choice.
		// the Overlay page's three components of the game log are each their own switch, and the reader runs while any of them is on. Status
		// events (GameLogEnabled) asks for the events of its list and Ratting idle, System name (GameLogSystemName) for the system name, and
		// Status effects (GameLogStatusBleed) for the effects of its list; a component that is off asks for nothing, whatever its list's
		// boxes say. While the player has refused the game log features (AppSettings.DisableGameLogFeatures) the main switch is off whatever
		// the profile says: the runner then starts no reader, so no game log is read, and it takes off the system names and markers a reader
		// showed. The profile's own boxes are left as they are, so lifting the refusal gives exactly what the profile says
		internal static GameLogHubSettings GameLogSettingsOf(IThumbnailConfiguration configuration, AppSettings app)
		{
			bool events = configuration.GameLogEnabled;
			bool effects = configuration.GameLogStatusBleed;
			List<GameLogFeature> features = new List<GameLogFeature>();
			ThumbnailManager.AddFeature(features, configuration.GameLogSystemName, GameLogFeature.SystemName);
			ThumbnailManager.AddFeature(features, events && configuration.GameLogDisconnected, GameLogFeature.Disconnected);
			ThumbnailManager.AddFeature(features, events && configuration.GameLogDecloak, GameLogFeature.Decloak);
			ThumbnailManager.AddFeature(features, events && configuration.GameLogAutopilotArrived, GameLogFeature.AutopilotArrived);
			ThumbnailManager.AddFeature(features, events && configuration.GameLogOutOfAmmo, GameLogFeature.OutOfAmmo);
			ThumbnailManager.AddFeature(features, events && configuration.GameLogInvites, GameLogFeature.Invites);
			ThumbnailManager.AddFeature(features, events && configuration.GameLogAggression, GameLogFeature.Aggression);
			ThumbnailManager.AddFeature(features, events && configuration.GameLogBountyTicks, GameLogFeature.BountyTicks);
			ThumbnailManager.AddFeature(features, events && configuration.GameLogIskCounter, GameLogFeature.IskCounter);
			ThumbnailManager.AddFeature(features, events && configuration.GameLogRattingIdle, GameLogFeature.RattingIdle);
			ThumbnailManager.AddFeature(features, effects && configuration.GameLogUnderFire, GameLogFeature.UnderFire);
			ThumbnailManager.AddFeature(features, effects && configuration.GameLogWarpScramble, GameLogFeature.WarpScramble);
			ThumbnailManager.AddFeature(features, effects && configuration.GameLogWarpDisruption, GameLogFeature.WarpDisruption);
			ThumbnailManager.AddFeature(features, effects && configuration.GameLogDidntWarp, GameLogFeature.DidntWarp);
			ThumbnailManager.AddFeature(features, effects && configuration.GameLogEnergyOnYou, GameLogFeature.NeutralizerOnYou);
			ThumbnailManager.AddFeature(features, effects && configuration.GameLogNosferatuOnYou, GameLogFeature.NosferatuOnYou);
			ThumbnailManager.AddFeature(features, effects && configuration.GameLogDecloakEffect, GameLogFeature.DecloakEffect);
			bool anyComponent = events || configuration.GameLogSystemName || effects;
			return new GameLogHubSettings(anyComponent && !app.DisableGameLogFeatures, features, app.GameLogOptedOutCharacters);
		}

		private static void AddFeature(List<GameLogFeature> features, bool on, GameLogFeature feature)
		{
			if (on)
			{
				features.Add(feature);
			}
		}

		// EVE-O stops: a read still on its way is dropped
		private void EndGameLog()
		{
			this._gameLog?.End();
		}
	}
}
