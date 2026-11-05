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
	// Of what the hub knows only the system name reaches a preview, on the label the pipe's name uses (design 5); its markers reach no
	// view yet (design 8, step 7 on). The counts reach the settings window.
	sealed partial class ThumbnailManager
	{
		// Made at the first refresh that may read; it reads only while the settings say so
		private GameLogRunner _gameLog;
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

			this._gameLog ??= new GameLogRunner(folder => new GameLogReader(folder), this._clock, work => this._platform.Run(work),
				action => this._platform.Post(action), report => this._mediator.Publish(new GameLogReportUpdated(report)),
				this._platform.ProcessStartTimes, this.ShowGameLogSystem);
			if ((this._gameLogLogsFolder == null) || (this._configuration.GameLogFolder != this._gameLogFolderSetting))
			{
				this._gameLogFolderSetting = this._configuration.GameLogFolder;
				this._gameLogLogsFolder = GameLogReader.LogsFolder(this._gameLogFolderSetting);
			}

			GameLogHubSettings settings = ThumbnailManager.GameLogSettingsOf(this._configuration, this._configurationStorage.AppSettings);
			this._gameLog.Tick(settings, this._gameLogLogsFolder, this.GameLogWindows);
		}

		// The settings as the hub takes them: the tick boxes are the profile's, the opted out characters the app settings'
		internal static GameLogHubSettings GameLogSettingsOf(IThumbnailConfiguration configuration, AppSettings app)
		{
			List<GameLogFeature> features = new List<GameLogFeature>();
			ThumbnailManager.AddFeature(features, configuration.GameLogSystemName, GameLogFeature.SystemName);
			ThumbnailManager.AddFeature(features, configuration.GameLogDisconnected, GameLogFeature.Disconnected);
			ThumbnailManager.AddFeature(features, configuration.GameLogDecloak, GameLogFeature.Decloak);
			ThumbnailManager.AddFeature(features, configuration.GameLogAutopilotArrived, GameLogFeature.AutopilotArrived);
			ThumbnailManager.AddFeature(features, configuration.GameLogOutOfAmmo, GameLogFeature.OutOfAmmo);
			ThumbnailManager.AddFeature(features, configuration.GameLogInvites, GameLogFeature.Invites);
			ThumbnailManager.AddFeature(features, configuration.GameLogAggression, GameLogFeature.Aggression);
			ThumbnailManager.AddFeature(features, configuration.GameLogUnderFire, GameLogFeature.UnderFire);
			ThumbnailManager.AddFeature(features, configuration.GameLogBountyTicks, GameLogFeature.BountyTicks);
			return new GameLogHubSettings(configuration.GameLogEnabled, features, app.GameLogOptedOutCharacters, configuration.AlertSeconds, configuration.AgressionSeconds);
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

		// The windows as they are now; GameLogRunner picks the clients
		private IReadOnlyCollection<GameLogWindow> GameLogWindows()
		{
			return this._thumbnailViews.Values
				.Select(view => new GameLogWindow(view.Id, view.ProcessId, ThumbnailManager.CharacterOfTitle(view.WindowTitle), this.IsOtherProgramWindow(view)))
				.ToList();
		}

		// A system name for the window's preview, on the UI thread. The window may have gone since the read began
		private void ShowGameLogSystem(IntPtr window, string systemName)
		{
			if (this._thumbnailViews.TryGetValue(window, out IThumbnailView view))
			{
				view.PipeSystemUpdate(systemName);
			}
		}
	}
}
