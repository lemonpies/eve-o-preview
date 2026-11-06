using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	// Starts the game log hub and its source when the settings say so and stops them when they go off (game-log design 1.5 and 6). With
	// the main switch or all tick boxes off nothing exists: no source, no listing. No timer of its own: Tick comes with the thumbnail
	// manager's refresh, and it asks for the windows only when a read is due.
	//
	// While the last read found nothing bound and nothing running down (GameLogHub.IsIdle: no folder, no files of an open client), the
	// second's polls are left out: no window is asked for and no read starts, until the next listing (every ListEvery) or a change of
	// the settings. A player with no logs pays only the folder check of design 1.2.
	//
	// One read at a time, off the UI thread: the hub and the source are not thread-safe, so a read starts only when the one before it
	// has handed back its report, and only the read touches them. What a read found comes back on the UI thread. A stop leaves the
	// hub to the read on its way, which ends by itself: a start makes a new hub and source, so nothing is shared with it, and the new
	// source's first listing gives every file a tail read, so the lines in between are not replayed (design 1.4).
	//
	// This is also the wiring to the previews, kept out of the thumbnail manager so that it needs no window to test: which windows are
	// clients, their start times, and the system names, which go both ways (GameLogSystemLabels). The hub's markers go one way, to the
	// previews, on the markers' own path (design 4): every read hands each client's list over, and a client that had markers and has
	// none now gets an empty list, which takes them off. The ISK counter's text goes the same way: the total as text, and an empty
	// text to take it off.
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
		// The start times of the clients, by process: asked once for each while the reader runs
		private readonly ProcessStartTimes _starts;
		private readonly GameLogSystemLabels _labels;
		private readonly Action<IntPtr, IReadOnlyList<GameLogMarker>> _showMarkers;
		private readonly Action<IntPtr, string> _showIsk;
		// The windows whose preview was last handed markers, or an ISK text: only they need an empty one to take it off
		private readonly HashSet<IntPtr> _withMarkers = new HashSet<IntPtr>();
		private readonly HashSet<IntPtr> _withIsk = new HashSet<IntPtr>();
		// The hub of the folder it reads; null while nothing is read
		private GameLogHub _hub;
		private string _folder;
		// Counts the starts and stops: what a read of an earlier hub found is not reported
		private int _generation;
		private bool _reading;
		// The last read found nothing bound and nothing running down (GameLogHub.IsIdle): only the listing comes round until that changes
		private bool _idle;
		// The settings of the last read asked for: a change reads at once, idle or not
		private GameLogHubSettings _readSettings;
		private long _nextPollMs;
		private long _nextListMs;
		private GameLogReport _reported = GameLogReport.NotReading;

		public GameLogRunner(Func<string, IGameLogSource> sourceFor, IClock clock, Action<Action> runInBackground, Action<Action> postToUi, Action<GameLogReport> report,
			IProcessStartTimeSource startTimes, Func<IntPtr, string, bool> showSystem, Action<IntPtr, IReadOnlyList<GameLogMarker>> showMarkers, Action<IntPtr, string> showIsk)
		{
			this._showMarkers = showMarkers;
			this._showIsk = showIsk;
			this._sourceFor = sourceFor;
			this._clock = clock;
			this._runInBackground = runInBackground;
			this._postToUi = postToUi;
			this._report = report;
			this._starts = new ProcessStartTimes(startTimes);
			this._labels = new GameLogSystemLabels(showSystem);
		}

		public bool IsReading => this._hub != null;

		// On the UI thread, at every refresh: the settings as they are now, and the logs folder they name. windows is asked on this thread,
		// and only when a read starts
		public void Tick(GameLogHubSettings settings, string folder, Func<IReadOnlyCollection<GameLogWindow>> windows)
		{
			if (this.IsReading && (!settings.AnyOn || (folder != this._folder)))
			{
				this.End();
				// What the reader put on the previews goes first: the report goes to the settings window, and a failure there must not
				// leave a name or an icon behind, as nothing would take it off later
				this._labels.ShowPipeNames();
				this.HandMarkers(new Dictionary<IntPtr, IReadOnlyList<GameLogMarker>>());
				this.HandIsk(new Dictionary<IntPtr, string>());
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
			if (this._idle && !list && settings.SameAs(this._readSettings))
			{
				// Nothing bound and nothing running down: not even the windows are asked for until the listing (design 1.5)
				return;
			}

			this._nextPollMs = nowMs + (long)GameLogRunner.PollEvery.TotalMilliseconds;
			if (list)
			{
				this._nextListMs = nowMs + (long)GameLogRunner.ListEvery.TotalMilliseconds;
			}

			this._reading = true;
			this._readSettings = settings;
			GameLogHub hub = this._hub;
			int generation = this._generation;
			IReadOnlyCollection<GameLogHubClient> clients = this.ClientsOf(windows());
			IReadOnlyList<GameLogPipeName> pipeNames = this._labels.PipeNames();
			this._runInBackground(() => this.Read(hub, generation, settings, clients, pipeNames, list, nowMs));
		}

		// On the UI thread: nothing is read from here on, and a read on its way is not reported. The next Tick that finds the settings on
		// starts anew
		public void End()
		{
			this._hub = null;
			this._folder = null;
			this._reading = false;
			this._idle = false;
			this._readSettings = null;
			this._generation++;
			this._starts.Retain(Array.Empty<int>());
		}

		// On the UI thread: a pipe message put this name on the window's label. The hub hears of it at the next read, by the time it came
		public void PipeSystem(IntPtr window, string systemName)
		{
			this._labels.Pipe(window, systemName, this._clock.Milliseconds);
		}

		// On the UI thread: the window's preview is gone
		public void WindowGone(IntPtr window)
		{
			this._labels.Forget(window);
			this._withMarkers.Remove(window);
			this._withIsk.Remove(window);
		}

		// The EVE clients among the windows. A window that has no character yet has an empty name: its start still counts for which files
		// are recent. One whose start can't be read is left out: no file is bound by guess
		private List<GameLogHubClient> ClientsOf(IReadOnlyCollection<GameLogWindow> windows)
		{
			List<GameLogWindow> eveWindows = windows.Where(window => !window.IsOtherProgram).ToList();
			List<GameLogHubClient> clients = new List<GameLogHubClient>();
			foreach (GameLogWindow window in eveWindows)
			{
				if (this._starts.TryGet(window.ProcessId, out DateTime startUtc))
				{
					clients.Add(new GameLogHubClient(window.Window, window.Character, startUtc));
				}
			}

			this._starts.Retain(eveWindows.Select(window => window.ProcessId));
			return clients;
		}

		private void Read(GameLogHub hub, int generation, GameLogHubSettings settings, IReadOnlyCollection<GameLogHubClient> clients, IReadOnlyList<GameLogPipeName> pipeNames, bool list, long askedMs)
		{
			GameLogReport report = null;
			Dictionary<IntPtr, string> systems = null;
			Dictionary<IntPtr, IReadOnlyList<GameLogMarker>> markers = null;
			Dictionary<IntPtr, string> isk = null;
			bool idle = false;
			try
			{
				hub.Apply(settings);
				hub.SetClients(clients);
				foreach (GameLogPipeName pipeName in pipeNames)
				{
					hub.PipeSystem(pipeName.Window, pipeName.Name, pipeName.ReceivedMs);
				}

				if (list)
				{
					hub.List();
				}

				hub.Poll();
				report = new GameLogReport(hub.Status, hub.LinesRead, hub.Matched);
				systems = clients.ToDictionary(client => client.Window, client => hub.SystemOf(client.Window));
				markers = clients.ToDictionary(client => client.Window, client => hub.MarkersOf(client.Window));
				isk = clients.ToDictionary(client => client.Window, client => GameLogIskText.Format(hub.IskOf(client.Window)));
				idle = hub.IsIdle();
			}
			finally
			{
				// Also after a failure the reader's own catches let through: the next read tries again
				this._postToUi(() => this.ReadEnded(generation, report, systems, markers, isk, idle, askedMs));
			}
		}

		// On the UI thread: each client's markers go to its preview. A client that had markers and has none now, or is no client any
		// more, gets an empty list. The preview ends an icon by itself when its time is up, so a list is handed over only while there
		// is something to show or to take off
		private void HandMarkers(IReadOnlyDictionary<IntPtr, IReadOnlyList<GameLogMarker>> markers)
		{
			foreach (KeyValuePair<IntPtr, IReadOnlyList<GameLogMarker>> client in markers)
			{
				if (client.Value.Count > 0)
				{
					this._withMarkers.Add(client.Key);
					this._showMarkers(client.Key, client.Value);
				}
				else if (this._withMarkers.Remove(client.Key))
				{
					this._showMarkers(client.Key, client.Value);
				}
			}

			foreach (IntPtr window in this._withMarkers.Where(window => !markers.ContainsKey(window)).ToList())
			{
				this._withMarkers.Remove(window);
				this._showMarkers(window, new GameLogMarker[0]);
			}
		}

		// On the UI thread: each client's ISK text goes to its preview while there is one; a client that had one and has none now, or is
		// no client any more, gets an empty text
		private void HandIsk(IReadOnlyDictionary<IntPtr, string> texts)
		{
			foreach (KeyValuePair<IntPtr, string> client in texts)
			{
				if (client.Value.Length > 0)
				{
					this._withIsk.Add(client.Key);
					this._showIsk(client.Key, client.Value);
				}
				else if (this._withIsk.Remove(client.Key))
				{
					this._showIsk(client.Key, string.Empty);
				}
			}

			foreach (IntPtr window in this._withIsk.Where(window => !texts.ContainsKey(window)).ToList())
			{
				this._withIsk.Remove(window);
				this._showIsk(window, string.Empty);
			}
		}

		private void ReadEnded(int generation, GameLogReport report, IReadOnlyDictionary<IntPtr, string> systems, IReadOnlyDictionary<IntPtr, IReadOnlyList<GameLogMarker>> markers,
			IReadOnlyDictionary<IntPtr, string> isk, bool idle, long askedMs)
		{
			if (generation != this._generation)
			{
				return;
			}

			this._reading = false;
			this._idle = idle;
			if (report != null)
			{
				this.Report(report);
			}

			if (systems != null)
			{
				this._labels.Show(systems, askedMs);
			}

			if (markers != null)
			{
				this.HandMarkers(markers);
			}

			if (isk != null)
			{
				this.HandIsk(isk);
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
