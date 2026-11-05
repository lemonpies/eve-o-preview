using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Implementation;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// The game log in the thumbnail manager (game-log design 1.5 and 6): every refresh hands the settings and the EVE clients to the
	// GameLogRunner, which starts the reader, stops it or reads off the UI thread. A change of the settings is taken up here, once per
	// refresh, as SyncLaunchRoute does for its own.
	//
	// Nothing here touches a preview: the hub's markers and system name reach no view yet (design 8, step 6 on), only the counts reach
	// the settings window.
	sealed partial class ThumbnailManager
	{
		// Made at the first refresh that may read; it reads only while the settings say so
		private GameLogRunner _gameLog;
		// The start times of the clients, by process: asked once for each while the reader runs
		private readonly Dictionary<int, DateTime> _gameLogStarts = new Dictionary<int, DateTime>();
		// The folder setting as of the last refresh and the logs folder it names: worked out when the setting changes, not at every refresh
		private string _gameLogFolderSetting;
		private string _gameLogLogsFolder;

		// Test seam: what reads a logs folder. null: GameLogReader on the real platform, and nothing on the simulated desktop, whose tests
		// must never read the files of the PC they run on
		internal Func<string, IGameLogSource> GameLogSourceFor { get; set; }

		private void TickGameLog()
		{
			if ((this.GameLogSourceFor == null) && !(this._platform is WindowsPlatform))
			{
				return;
			}

			this._gameLog ??= new GameLogRunner(this.GameLogSourceFor ?? (folder => new GameLogReader(folder)), this._clock, work => this._platform.Run(work),
				action => this._platform.Post(action), report => this._mediator.Publish(new GameLogReportUpdated(report)));
			if ((this._gameLogLogsFolder == null) || (this._configuration.GameLogFolder != this._gameLogFolderSetting))
			{
				this._gameLogFolderSetting = this._configuration.GameLogFolder;
				this._gameLogLogsFolder = GameLogReader.LogsFolder(this._gameLogFolderSetting);
			}

			GameLogHubSettings settings = ThumbnailManager.GameLogSettingsOf(this._configuration, this._configurationStorage.AppSettings);
			this._gameLog.Tick(settings, this._gameLogLogsFolder, this.GameLogClients);
			if (!this._gameLog.IsReading)
			{
				this._gameLogStarts.Clear();
			}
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

		// The EVE clients as they are now. A window that has no character yet has an empty name: its start still counts for which files
		// are recent. One whose start can't be read is left out: no file is bound by guess
		private IReadOnlyCollection<GameLogHubClient> GameLogClients()
		{
			List<GameLogHubClient> clients = new List<GameLogHubClient>();
			HashSet<int> processes = new HashSet<int>();
			foreach (IThumbnailView view in this._thumbnailViews.Values.Where(view => !this.IsOtherProgramWindow(view)))
			{
				processes.Add(view.ProcessId);
				if (this.TryGetGameLogStart(view.ProcessId, out DateTime startUtc))
				{
					clients.Add(new GameLogHubClient(view.Id, ThumbnailManager.CharacterOfTitle(view.WindowTitle) ?? string.Empty, startUtc));
				}
			}

			foreach (int gone in this._gameLogStarts.Keys.Where(process => !processes.Contains(process)).ToList())
			{
				this._gameLogStarts.Remove(gone);
			}

			return clients;
		}

		private bool TryGetGameLogStart(int processId, out DateTime startUtc)
		{
			if (this._gameLogStarts.TryGetValue(processId, out startUtc))
			{
				return true;
			}

			if (!this._platform.ProcessStartTimes.TryGetStartTimeUtc(processId, out startUtc))
			{
				return false;
			}

			this._gameLogStarts[processId] = startUtc;
			return true;
		}
	}
}
