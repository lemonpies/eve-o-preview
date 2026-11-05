using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation
{
	// Starts the game log hub and its source when the settings say so and stops them when they go off (game-log design 1.5 and 6). With
	// the main switch or all tick boxes off nothing exists: no source, no listing. No timer of its own: Tick comes with the thumbnail
	// manager's refresh, and it asks for the clients only when a read is due.
	//
	// One read at a time, off the UI thread: the hub and the source are not thread-safe, so a read starts only when the one before it
	// has handed back its report, and only the read touches them. What a read found comes back on the UI thread. A stop leaves the
	// hub to the read on its way, which ends by itself: a start makes a new hub and source, so nothing is shared with it, and the new
	// source's first listing gives every file a tail read, so the lines in between are not replayed (design 1.4).
	public sealed class GameLogRunner
	{
		// The bound files, and the folder listing and binding of new files (design 1.5)
		public static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(1);
		public static readonly TimeSpan ListEvery = TimeSpan.FromSeconds(10);

		private readonly Func<string, IGameLogSource> _sourceFor;
		private readonly IClock _clock;
		private readonly Action<Action> _runInBackground;
		private readonly Action<Action> _postToUi;
		private readonly Action<GameLogReport> _report;
		// The hub of the folder it reads; null while nothing is read
		private GameLogHub _hub;
		private string _folder;
		// Counts the starts and stops: what a read of an earlier hub found is not reported
		private int _generation;
		private bool _reading;
		private long _nextPollMs;
		private long _nextListMs;
		private GameLogReport _reported = GameLogReport.NotReading;

		public GameLogRunner(Func<string, IGameLogSource> sourceFor, IClock clock, Action<Action> runInBackground, Action<Action> postToUi, Action<GameLogReport> report)
		{
			this._sourceFor = sourceFor;
			this._clock = clock;
			this._runInBackground = runInBackground;
			this._postToUi = postToUi;
			this._report = report;
		}

		public bool IsReading => this._hub != null;

		// On the UI thread, at every refresh: the settings as they are now, and the logs folder they name. clients is asked on this thread,
		// and only when a read starts
		public void Tick(GameLogHubSettings settings, string folder, Func<IReadOnlyCollection<GameLogHubClient>> clients)
		{
			if (this.IsReading && (!settings.AnyOn || (folder != this._folder)))
			{
				this.End();
				this.Report(GameLogReport.NotReading);
			}

			if (!settings.AnyOn)
			{
				return;
			}

			long nowMs = this._clock.Milliseconds;
			if (this._hub == null)
			{
				this._hub = new GameLogHub(this._sourceFor(folder), this._clock, settings);
				this._folder = folder;
				this._nextPollMs = nowMs;
				this._nextListMs = nowMs;
			}

			if (this._reading || (nowMs < this._nextPollMs))
			{
				return;
			}

			bool list = nowMs >= this._nextListMs;
			this._nextPollMs = nowMs + (long)GameLogRunner.PollEvery.TotalMilliseconds;
			if (list)
			{
				this._nextListMs = nowMs + (long)GameLogRunner.ListEvery.TotalMilliseconds;
			}

			this._reading = true;
			GameLogHub hub = this._hub;
			int generation = this._generation;
			IReadOnlyCollection<GameLogHubClient> now = clients();
			this._runInBackground(() => this.Read(hub, generation, settings, now, list));
		}

		// On the UI thread: nothing is read from here on, and a read on its way is not reported. The next Tick that finds the settings on
		// starts anew
		public void End()
		{
			this._hub = null;
			this._folder = null;
			this._reading = false;
			this._generation++;
		}

		private void Read(GameLogHub hub, int generation, GameLogHubSettings settings, IReadOnlyCollection<GameLogHubClient> clients, bool list)
		{
			GameLogReport report = null;
			try
			{
				hub.Apply(settings);
				hub.SetClients(clients);
				if (list)
				{
					hub.List();
				}

				hub.Poll();
				report = new GameLogReport(hub.Status, hub.LinesRead, hub.Matched);
			}
			finally
			{
				// Also after a failure the reader's own catches let through: the next read tries again
				this._postToUi(() => this.ReadEnded(generation, report));
			}
		}

		private void ReadEnded(int generation, GameLogReport report)
		{
			if (generation != this._generation)
			{
				return;
			}

			this._reading = false;
			if (report != null)
			{
				this.Report(report);
			}
		}

		private void Report(GameLogReport report)
		{
			if (!report.Same(this._reported))
			{
				this._reported = report;
				this._report(report);
			}
		}
	}
}
