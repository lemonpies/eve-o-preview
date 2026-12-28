using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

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
	// clients, their start times, and the system names, which go to the previews' labels (GameLogSystemLabels). The hub's markers go
	// one way too, to the previews, on the markers' own path (design 4): a read hands a client's list over when it differs from the one
	// handed last (SameNews), and a client that had markers and has none now gets an empty list, which takes them off. The ISK
	// counter's text goes the same way: the total as text, and an empty text to take it off.
	//
	// While a client is open and a status marker is on, the bound Gamelogs are polled every FastPollEvery instead of every second; the
	// thumbnail manager then ticks the runner that often too (WantsFastTicks). A source that asks for a listing before its time (a log
	// file was created: IGameLogSource.ListWanted) is listed at the next tick. In that state a word of a write to a Gamelog, or of a client
	// that came to the front, also starts a read of its own between two polls (Wake); with no such word nothing more happens than before.
	public sealed class GameLogRunner
	{
		// The bound files, and the folder listing and binding of new files (design 1.5)
		public static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(1);
		public static readonly TimeSpan ListEvery = TimeSpan.FromSeconds(10);

		// The bound Gamelogs while a client is open and a status marker is on (GameLogHubSettings.AnyMarkerOn): a marker shows at most
		// about this late after its line, where a second was the most that is allowed. A quiet file costs one stat a poll; the Local
		// files keep PollEvery's pace (IGameLogSource.Poll's withLocal), as they tell only the system name
		public static readonly TimeSpan FastPollEvery = TimeSpan.FromMilliseconds(300);

		// A read asked for by Wake starts this long after the first word: EVE writes one event to several clients' files, and one file in
		// several writes, and one read takes them all
		public static readonly TimeSpan WakeDelay = TimeSpan.FromMilliseconds(25);

		// And no sooner than this after the last such read: in a fight many clients write all the time, and the reads must not follow each write
		public static readonly TimeSpan WakeGap = TimeSpan.FromMilliseconds(100);

		// A list whose markers are the same news as the one handed last, each ending within this of when that one said, is not handed
		// again: the preview ends an icon at its own time, and a renewed marker (a new line) moves its end by more
		public static readonly TimeSpan SameEndTolerance = TimeSpan.FromMilliseconds(250);

		// What a window's preview was handed last, and when (the runner's clock)
		private readonly struct HandedMarkers
		{
			public HandedMarkers(long atMs, IReadOnlyList<GameLogMarker> markers)
			{
				this.AtMs = atMs;
				this.Markers = markers;
			}

			public long AtMs { get; }

			public IReadOnlyList<GameLogMarker> Markers { get; }
		}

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
		private readonly Action<IntPtr, string, string> _showDamage;
		// The windows whose preview was last handed markers (and which), an ISK text or damage texts (and which): only they need an empty
		// one to take it off
		private readonly Dictionary<IntPtr, HandedMarkers> _withMarkers = new Dictionary<IntPtr, HandedMarkers>();
		private readonly HashSet<IntPtr> _withIsk = new HashSet<IntPtr>();
		private readonly Dictionary<IntPtr, (string Incoming, string Outgoing)> _withDamage = new Dictionary<IntPtr, (string Incoming, string Outgoing)>();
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
		// The last read found a client open and a status marker on, and something bound or running down: the polls come every FastPollEvery
		private bool _fast;
		private long _nextPollMs;
		// When a poll may take the Local files again: every PollEvery, kept to that pace whatever the polls' own
		private long _nextLocalMs;
		private long _nextListMs;
		// The windows as the last Tick asked for them, for a read between two ticks
		private Func<IReadOnlyCollection<GameLogWindow>> _windows;
		// 1 while a read asked for by Wake waits for its time; set on any thread
		private int _wakeWaits;
		// The runner's clock: no read by Wake starts before this (WakeGap). Written on the UI thread, read on any
		private long _nextWakeMs;
		// That read's time came while another was on its way, which may have passed the file already: asked for again when it ends
		private bool _wakeAfterRead;
		private GameLogReport _reported = GameLogReport.NotReading;

		public GameLogRunner(Func<string, IGameLogSource> sourceFor, IClock clock, Action<Action> runInBackground, Action<Action> postToUi, Action<GameLogReport> report,
			IProcessStartTimeSource startTimes, Func<IntPtr, string, bool> showSystem, Action<IntPtr, IReadOnlyList<GameLogMarker>> showMarkers, Action<IntPtr, string> showIsk,
			Action<IntPtr, string, string> showDamage)
		{
			this._showMarkers = showMarkers;
			this._showIsk = showIsk;
			this._showDamage = showDamage;
			this._sourceFor = sourceFor;
			this._clock = clock;
			this._runInBackground = runInBackground;
			this._postToUi = postToUi;
			this._report = report;
			this._starts = new ProcessStartTimes(startTimes);
			this._labels = new GameLogSystemLabels(showSystem);
		}

		public bool IsReading => this._hub != null;

		// True while the polls come every FastPollEvery: the caller ticks the runner that often as well as at its refresh, and only then
		public bool WantsFastTicks => this.IsReading && this._fast;

		// On the UI thread, at every refresh (and every FastPollEvery while WantsFastTicks): the settings as they are now, and the logs
		// folder they name. windows is asked on this thread, and only when a read starts
		public void Tick(GameLogHubSettings settings, string folder, Func<IReadOnlyCollection<GameLogWindow>> windows)
		{
			if (this.IsReading && (!settings.AnyOn || (folder != this._folder)))
			{
				this.End();
				// What the reader put on the previews goes first: the report goes to the settings window, and a failure there must not
				// leave a name or an icon behind, as nothing would take it off later
				this._labels.Clear();
				this.HandMarkers(new Dictionary<IntPtr, IReadOnlyList<GameLogMarker>>());
				this.HandIsk(new Dictionary<IntPtr, string>());
				this.HandDamage(new Dictionary<IntPtr, (string Incoming, string Outgoing)>());
				this.Report(GameLogReport.NotReading);
			}

			if (!settings.AnyOn)
			{
				return;
			}

			this._windows = windows;
			long nowMs = this._clock.Milliseconds;
			if (this._hub == null)
			{
				this._hub = new GameLogHub(this._sourceFor(folder), this._clock, settings);
				this._folder = folder;
				this._nextPollMs = nowMs;
				this._nextLocalMs = nowMs;
				this._nextListMs = nowMs;
			}

			if (this._reading || (nowMs < this._nextPollMs))
			{
				return;
			}

			bool list = (nowMs >= this._nextListMs) || this._hub.ListWanted;
			if (this._idle && !list && settings.SameAs(this._readSettings))
			{
				// Nothing bound and nothing running down: not even the windows are asked for until the listing (design 1.5)
				return;
			}

			// From the time it was due, so a timer tick a millisecond or two early doesn't double the gap
			this._nextPollMs = GameLogRunner.NextDue(this._nextPollMs, nowMs, this._fast ? GameLogRunner.FastPollEvery : GameLogRunner.PollEvery);
			bool withLocal = nowMs >= this._nextLocalMs;
			if (withLocal)
			{
				// From the time it was due too, so the fast polls' own pace doesn't stretch the Local files' second
				this._nextLocalMs = GameLogRunner.NextDue(this._nextLocalMs, nowMs, GameLogRunner.PollEvery);
			}

			this.StartRead(settings, nowMs, list, withLocal);
		}

		private void StartRead(GameLogHubSettings settings, long nowMs, bool list, bool withLocal)
		{
			if (list)
			{
				this._nextListMs = nowMs + (long)GameLogRunner.ListEvery.TotalMilliseconds;
			}

			this._reading = true;
			this._readSettings = settings;
			GameLogHub hub = this._hub;
			int generation = this._generation;
			IReadOnlyCollection<GameLogHubClient> clients = this.ClientsOf(this._windows());
			this._runInBackground(() => this.Read(hub, generation, settings, clients, list, withLocal));
		}

		// On any thread: something may be in the Gamelogs now (a write to one, or a client brought to the front whose last lines EVE may just
		// have written). The words of WakeDelay become one read of the Gamelogs, and the polls keep their own times. No timer runs for it:
		// without a word there is nothing
		public void Wake()
		{
			if (Interlocked.Exchange(ref this._wakeWaits, 1) != 0)
			{
				return;
			}

			long wait = Math.Max((long)GameLogRunner.WakeDelay.TotalMilliseconds, Volatile.Read(ref this._nextWakeMs) - this._clock.Milliseconds);
			this._clock.Delay((int)wait).ContinueWith(_ => this._postToUi(this.ReadAwake), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously,
				TaskScheduler.Default);
		}

		// On the UI thread, when the time of a Wake has come. Only while the polls are fast: with no client open, nothing bound or no status
		// marker on, the second's poll is soon enough
		private void ReadAwake()
		{
			// Before the read: a write from here on asks for the next one
			Volatile.Write(ref this._wakeWaits, 0);
			if (!this.WantsFastTicks)
			{
				return;
			}

			if (this._reading)
			{
				this._wakeAfterRead = true;
				return;
			}

			long nowMs = this._clock.Milliseconds;
			Volatile.Write(ref this._nextWakeMs, nowMs + (long)GameLogRunner.WakeGap.TotalMilliseconds);
			this.StartRead(this._readSettings, nowMs, this._hub.ListWanted, false);
		}

		// One period after the time that was due; one that fell far behind starts from now
		private static long NextDue(long dueMs, long nowMs, TimeSpan every)
		{
			long period = (long)every.TotalMilliseconds;
			return (nowMs - dueMs >= period) ? nowMs + period : dueMs + period;
		}

		// On the UI thread: nothing is read from here on, and a read on its way is not reported. The next Tick that finds the settings on
		// starts anew. The hub is closed (its source's folder watches go) now, or by the read on its way when it comes back
		public void End()
		{
			if ((this._hub != null) && !this._reading)
			{
				this._hub.Close();
			}

			this._hub = null;
			this._folder = null;
			this._reading = false;
			this._idle = false;
			this._fast = false;
			this._readSettings = null;
			this._wakeAfterRead = false;
			this._generation++;
			this._starts.Retain(Array.Empty<int>());
		}

		// On the UI thread: the window's preview is gone
		public void WindowGone(IntPtr window)
		{
			this._labels.Forget(window);
			this._withMarkers.Remove(window);
			this._withIsk.Remove(window);
			this._withDamage.Remove(window);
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

		// A listing wanted by the source (a client came in whose files no listing has looked for: GameLogReader.Rebind) is made in the
		// same read
		private void Read(GameLogHub hub, int generation, GameLogHubSettings settings, IReadOnlyCollection<GameLogHubClient> clients, bool list, bool withLocal)
		{
			GameLogReport report = null;
			Dictionary<IntPtr, string> systems = null;
			Dictionary<IntPtr, IReadOnlyList<GameLogMarker>> markers = null;
			Dictionary<IntPtr, string> isk = null;
			Dictionary<IntPtr, (string Incoming, string Outgoing)> damage = null;
			bool idle = false;
			bool fast = (clients.Count > 0) && settings.AnyMarkerOn;
			try
			{
				hub.Apply(settings);
				hub.SetClients(clients);
				if (list || hub.ListWanted)
				{
					hub.List();
				}

				hub.Poll(withLocal);
				report = new GameLogReport(hub.Status, hub.LinesRead, hub.Matched);
				systems = clients.ToDictionary(client => client.Window, client => hub.SystemOf(client.Window));
				markers = clients.ToDictionary(client => client.Window, client => hub.MarkersOf(client.Window));
				isk = clients.ToDictionary(client => client.Window, client => GameLogIskText.Format(hub.IskOf(client.Window)));
				damage = clients.ToDictionary(client => client.Window, client => hub.DamageOf(client.Window));
				idle = hub.IsIdle();
			}
			finally
			{
				// Also after a failure the reader's own catches let through: the next read tries again
				this._postToUi(() => this.ReadEnded(hub, generation, report, systems, markers, isk, damage, idle, fast));
			}
		}

		// On the UI thread: each client's markers go to its preview. A client that had markers and has none now, or is no client any
		// more, gets an empty list. The preview ends an icon by itself when its time is up, so a list is handed over only while there
		// is something to show or to take off, and not again while it is the same news (SameNews)
		private void HandMarkers(IReadOnlyDictionary<IntPtr, IReadOnlyList<GameLogMarker>> markers)
		{
			long nowMs = this._clock.Milliseconds;
			foreach (KeyValuePair<IntPtr, IReadOnlyList<GameLogMarker>> client in markers)
			{
				if (client.Value.Count > 0)
				{
					if (this._withMarkers.TryGetValue(client.Key, out HandedMarkers handed) && GameLogRunner.SameNews(handed, client.Value, nowMs))
					{
						continue;
					}

					this._withMarkers[client.Key] = new HandedMarkers(nowMs, client.Value);
					this._showMarkers(client.Key, client.Value);
				}
				else if (this._withMarkers.Remove(client.Key))
				{
					this._showMarkers(client.Key, client.Value);
				}
			}

			foreach (IntPtr window in this._withMarkers.Keys.Where(window => !markers.ContainsKey(window)).ToList())
			{
				this._withMarkers.Remove(window);
				this._showMarkers(window, new GameLogMarker[0]);
			}
		}

		// The same markers in the same order, each the same firing (Serial) with the same Life and until-focus rule, and each ending
		// within SameEndTolerance of when the list handed at handed.AtMs said: a list the preview already shows. A renewed timer, a
		// carrier the hub renews (Ratting idle, a marker waiting for its client) and any kind that came or went all differ
		private static bool SameNews(HandedMarkers handed, IReadOnlyList<GameLogMarker> markers, long nowMs)
		{
			IReadOnlyList<GameLogMarker> old = handed.Markers;
			if (old.Count != markers.Count)
			{
				return false;
			}

			long tolerance = (long)GameLogRunner.SameEndTolerance.TotalMilliseconds;
			for (int i = 0; i < old.Count; i++)
			{
				GameLogMarker before = old[i];
				GameLogMarker now = markers[i];
				if ((before.Kind != now.Kind) || (before.Serial != now.Serial) || (before.Life != now.Life) || (before.UntilFocus != now.UntilFocus))
				{
					return false;
				}

				// Until-focus markers carry a constant Remaining while waiting for their client, so only Kind/Serial/Life identify them
				if (before.UntilFocus)
				{
					continue;
				}

				long endBefore = handed.AtMs + (long)before.Remaining.TotalMilliseconds;
				long endNow = nowMs + (long)now.Remaining.TotalMilliseconds;
				if (Math.Abs(endNow - endBefore) > tolerance)
				{
					return false;
				}
			}

			return true;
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

		// On the UI thread: each client's damage texts go to its preview when they changed; a client that had texts and has none now, or
		// is no client any more, gets two empty ones
		private void HandDamage(IReadOnlyDictionary<IntPtr, (string Incoming, string Outgoing)> texts)
		{
			foreach (KeyValuePair<IntPtr, (string Incoming, string Outgoing)> client in texts)
			{
				(string incoming, string outgoing) = client.Value;
				if ((incoming.Length == 0) && (outgoing.Length == 0))
				{
					if (this._withDamage.Remove(client.Key))
					{
						this._showDamage(client.Key, string.Empty, string.Empty);
					}
				}
				else if (!this._withDamage.TryGetValue(client.Key, out (string Incoming, string Outgoing) handed) || (handed != client.Value))
				{
					this._withDamage[client.Key] = client.Value;
					this._showDamage(client.Key, incoming, outgoing);
				}
			}

			foreach (IntPtr window in this._withDamage.Keys.Where(window => !texts.ContainsKey(window)).ToList())
			{
				this._withDamage.Remove(window);
				this._showDamage(window, string.Empty, string.Empty);
			}
		}

		private void ReadEnded(GameLogHub hub, int generation, GameLogReport report, IReadOnlyDictionary<IntPtr, string> systems,
			IReadOnlyDictionary<IntPtr, IReadOnlyList<GameLogMarker>> markers, IReadOnlyDictionary<IntPtr, string> isk,
			IReadOnlyDictionary<IntPtr, (string Incoming, string Outgoing)> damage, bool idle, bool fast)
		{
			if (generation != this._generation)
			{
				// The hub was let go while this read was on its way (End): nothing reads it any more
				hub.Close();
				return;
			}

			this._reading = false;
			this._idle = idle;
			this._fast = fast && !idle;
			if (report != null)
			{
				this.Report(report);
			}

			if (systems != null)
			{
				this._labels.Show(systems);
			}

			if (markers != null)
			{
				this.HandMarkers(markers);
			}

			if (isk != null)
			{
				this.HandIsk(isk);
			}

			if (damage != null)
			{
				this.HandDamage(damage);
			}

			if (this._wakeAfterRead)
			{
				this._wakeAfterRead = false;
				this.Wake();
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
