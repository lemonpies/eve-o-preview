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
		// The settings of the last refresh, and the timer that ticks the runner between two refreshes while it polls the Gamelogs every
		// GameLogRunner.FastPollEvery (GameLogRunner.WantsFastTicks: a client open and a status marker on). Made at the first such poll; it
		// stands still otherwise, so with no client open nothing ticks
		private GameLogHubSettings _gameLogSettings;
		private IUiTimer _gameLogPollTimer;

		// A client came to the front: what EVE wrote for it just before is read while the player is there, not at the next poll. Off the
		// switch's own time (GameLogRunner.Wake), and nothing while the fast polls stand still
		private void WakeGameLogForSwitch()
		{
			if (this._gameLog?.WantsFastTicks == true)
			{
				this._gameLog.Wake();
			}
		}

		private void TickGameLog()
		{
			// Only on the real platform: the tests of the simulated desktop must never read the files of the PC they run on
			if (!(this._platform is WindowsPlatform))
			{
				return;
			}

			this._gameLogViews ??= new GameLogViews(() => this._thumbnailViews.Values.OfType<IGameLogPreview>(), () => this._vanishedViews.Values.OfType<IGameLogPreview>(),
				preview => (preview is IThumbnailView view) && this.IsOtherProgramWindow(view), ThumbnailManager.CharacterOfTitle);
			this._gameLog ??= new GameLogRunner(folder => new GameLogReader(folder) { Written = () => this._gameLog.Wake() }, this._clock, work => this._platform.Run(work),
				action => this._platform.Post(action), report => this._mediator.Publish(new GameLogReportUpdated(report)).GetAwaiter().GetResult(),
				this._platform.ProcessStartTimes, this._gameLogViews.ShowSystem, this._gameLogViews.ShowMarkers, this._gameLogViews.ShowIsk,
				this._gameLogViews.ShowDamage);
			if ((this._gameLogLogsFolder == null) || (this._configuration.GameLogFolder != this._gameLogFolderSetting))
			{
				this._gameLogFolderSetting = this._configuration.GameLogFolder;
				this._gameLogLogsFolder = GameLogReader.LogsFolder(this._gameLogFolderSetting);
			}

			GameLogHubSettings settings = ThumbnailManager.GameLogSettingsOf(this._configuration, this._configurationStorage.AppSettings);
			this._gameLogSettings = settings;
			this._gameLog.Tick(settings, this._gameLogLogsFolder, this._gameLogViews.Windows);
			this.SyncGameLogPollTimer();
		}

		// Between two refreshes: the runner with the settings of the last one, which polls when a fast poll is due
		private void GameLogPollTimerTick(object sender, EventArgs e)
		{
			this._gameLog.Tick(this._gameLogSettings, this._gameLogLogsFolder, this._gameLogViews.Windows);
			this.SyncGameLogPollTimer();
		}

		private void InitGameLogPollTimer()
		{
			this._gameLogPollTimer = this._platform.CreateTimer();
			this._gameLogPollTimer.Interval = GameLogRunner.FastPollEvery;
			this._gameLogPollTimer.Tick += this.GameLogPollTimerTick;
		}

		private void SyncGameLogPollTimer()
		{
			bool wanted = this._gameLog?.WantsFastTicks == true;
			if ((this._gameLogPollTimer != null) && (this._gameLogPollTimer.IsEnabled != wanted))
			{
				if (wanted)
				{
					this._gameLogPollTimer.Start();
				}
				else
				{
					this._gameLogPollTimer.Stop();
				}
			}
		}

		// The settings as the hub takes them: the boxes are the profile's, the refusal the app settings'. The markers' lives
		// are the hub's own constants (GameLogHub.UnderFireLife and the others); no setting changes them. The three components of the
		// Previews page that run the reader are each their own switch: Status markers (GameLogEnabled) asks for the features of every status
		// whose Symbol or Bleed box is ticked (GameLogStatusRows), System name (GameLogSystemName) for the system name, DPS meter
		// (GameLogDamageMeterEnabled) for the damage; a component that is off asks for nothing, whatever its boxes say. While the player has
		// refused the game log features (AppSettings.DisableGameLogFeatures) the main switch is off whatever the profile says: the runner
		// then starts no reader, so no game log is read, and it takes off the system names and markers a reader showed. A refusal the player
		// gave also switches these components off in the profile, when it is raised and in every profile loaded or made while it stands
		// (ConfigurationStorage.TurnGameLogFeaturesOff), so lifting it leaves them off for the player to tick again; settings that could not be read
		// only count as a refusal here, and the profile keeps its boxes
		internal static GameLogHubSettings GameLogSettingsOf(IThumbnailConfiguration configuration, AppSettings app)
		{
			bool markers = configuration.GameLogEnabled;
			List<GameLogFeature> features = new List<GameLogFeature>();
			ThumbnailManager.AddFeature(features, configuration.GameLogSystemName, GameLogFeature.SystemName);
			ThumbnailManager.AddFeature(features, configuration.GameLogDamageMeterEnabled, GameLogFeature.DamageMeter);
			foreach (StatusMarkerRow row in StatusMarkerRows.All)
			{
				foreach (GameLogFeature feature in GameLogStatusRows.FeaturesOf(row.Name))
				{
					ThumbnailManager.AddFeature(features, markers && (row.SymbolOf(configuration) || row.BleedOf(configuration)), feature);
				}
			}

			bool anyComponent = markers || configuration.GameLogSystemName || configuration.GameLogDamageMeterEnabled;
			return new GameLogHubSettings(anyComponent && !app.DisableGameLogFeatures, features);
		}

		private static void AddFeature(List<GameLogFeature> features, bool on, GameLogFeature feature)
		{
			if (on)
			{
				features.Add(feature);
			}
		}

		// EVE-O stops: a read still on its way is dropped, and the fast polls stop
		private void EndGameLog()
		{
			this._gameLog?.End();
			this._gameLogPollTimer?.Stop();
		}
	}
}
