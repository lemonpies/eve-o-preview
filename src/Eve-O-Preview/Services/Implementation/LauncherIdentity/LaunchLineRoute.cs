using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	// An EVE client window as the route sees it (see LaunchLineRoute.Tick): its window handle (0: a process that has no window
	// yet) and its process
	public readonly struct RouteWindow
	{
		public RouteWindow(long handle, int processId)
		{
			this.Handle = handle;
			this.ProcessId = processId;
		}

		public long Handle { get; }
		public int ProcessId { get; }
	}

	// A window whose launch line was found just now
	public readonly struct RouteMatch
	{
		public RouteMatch(long handle, int processId, long startTicks, LauncherLaunch launch)
		{
			this.Handle = handle;
			this.ProcessId = processId;
			this.StartTicks = startTicks;
			this.Launch = launch;
		}

		public long Handle { get; }
		public int ProcessId { get; }
		// The process's start time (UTC ticks)
		public long StartTicks { get; }
		public LauncherLaunch Launch { get; }
	}

	// The launch-line route (client-identity design 2.5 to 2.8), the parts of it that are neither pure logic nor Windows: it
	// holds the matcher and the start-time cache, asks for the launcher's log to be read when a client waits for its line, and
	// hands what was read to the matcher and to the identity store. ThumbnailManager creates one only while the route is on
	// ("Tell login screens apart by character IDs found in the launcher log"), so with the setting off no launcher file is opened and no start
	// time is asked for.
	//
	// - Tick (the UI thread, at each refresh while the route is on): the start time of each EVE client process, once per
	//   process (ProcessStartTimes); the matcher decides what it can; the new matches are returned. While some client waits for
	//   its line (and for 30 s after its window appeared) the launcher's files are read again, on a background thread
	//   (runInBackground), one read at a time; what a read found goes back to the UI thread (postToUi) and is used at the
	//   next Tick. No polling while no client waits.
	// - The route logs (log: event, detail) what it does, with names only: never a user id or a character id.
	// No WinForms and no Windows: the log source and the start-time source are interfaces.
	public sealed class LaunchLineRoute
	{
		private readonly ILauncherLogSource _logs;
		private readonly ProcessStartTimes _times;
		private readonly LauncherIdentityStore _store;
		private readonly Action<Action> _runInBackground;
		private readonly Action<Action> _postToUi;
		private readonly Action<string, string> _log;
		private readonly Func<IReadOnlyList<string>> _loginScreenCharacters;
		private readonly LaunchMatcher _matcher = new LaunchMatcher();

		// A process first seen by the route within this time of its start was watched from its start: its window's first
		// character title is the one the launcher asked for (see WatchedFromStart)
		public static readonly TimeSpan WatchedFromStartBound = TimeSpan.FromSeconds(60);

		// When each window was first seen by the route (the 30 s wait runs from here), with the process it was seen for: a handle
		// Windows gives to another process starts again
		private readonly Dictionary<long, (int ProcessId, DateTime First)> _appeared = new Dictionary<long, (int ProcessId, DateTime First)>();
		// The launch of each matched window, with the process it was matched for
		private readonly Dictionary<long, (int ProcessId, LauncherLaunch Launch)> _launchOf = new Dictionary<long, (int ProcessId, LauncherLaunch Launch)>();
		private readonly Dictionary<int, long> _startOf = new Dictionary<int, long>();
		// When the route first saw each process (with or without a window), by process id with its start time (UTC ticks)
		private readonly Dictionary<int, (long StartTicks, DateTime FirstSeen)> _firstSeenOf = new Dictionary<int, (long StartTicks, DateTime FirstSeen)>();
		private readonly HashSet<(ProcessKey Key, long Handle)> _reported = new HashSet<(ProcessKey Key, long Handle)>();
		private readonly HashSet<ProcessKey> _seen = new HashSet<ProcessKey>();
		private readonly HashSet<ProcessKey> _gaveUp = new HashSet<ProcessKey>();
		private int _loggedFallbacks;
		private bool _layoutLogged;
		private DateTime _now;
		private bool _reading;
		private int _generation;
		private bool _stopped;

		// How many reads were started (for tests and the log)
		public int ReadsStarted { get; private set; }

		public LaunchLineRoute(ILauncherLogSource logs, IProcessStartTimeSource startTimes, LauncherIdentityStore store,
			Action<Action> runInBackground, Action<Action> postToUi, Action<string, string> log,
			Func<IReadOnlyList<string>> loginScreenCharacters = null)
		{
			this._loginScreenCharacters = loginScreenCharacters;
			this._logs = logs;
			this._times = new ProcessStartTimes(startTimes);
			this._store = store;
			this._runInBackground = runInBackground;
			this._postToUi = postToUi;
			this._log = log ?? ((eventName, detail) => { });
			// The lines read by an earlier route went to its matcher, which is gone: this one reads them again
			this._logs.Reset();
		}

		public LauncherIdentityStore Store => this._store;

		// What a launch stands for now: a login launch goes by the active profile's list of characters (asked at each call, so
		// a profile switch is seen), see LauncherIdentityStore.Lookup
		public LaunchIdentity Lookup(LauncherLaunch launch)
		{
			return this._store.Lookup(launch, this._loginScreenCharacters?.Invoke());
		}

		// The matched windows whose launch was to a login screen (no character named), with that launch
		public IReadOnlyList<KeyValuePair<long, LauncherLaunch>> LoginLaunches()
		{
			return this._launchOf.Where(pair => !pair.Value.Launch.HasCharacter)
				.Select(pair => new KeyValuePair<long, LauncherLaunch>(pair.Key, pair.Value.Launch)).ToList();
		}

		// The launch a window was matched to, if it was
		public bool TryGetLaunch(long handle, out LauncherLaunch launch)
		{
			if (this._launchOf.TryGetValue(handle, out var entry))
			{
				launch = entry.Launch;
				return true;
			}

			launch = default;
			return false;
		}

		// Whether the route saw the matched window's process from its start (first seen within WatchedFromStartBound of it): only
		// then is the window's first character title the character its launch asked for. A client started while EVE-O or the
		// route was off may have been logged in as someone else since
		public bool WatchedFromStart(long handle)
		{
			return this._launchOf.TryGetValue(handle, out var entry)
				&& this._firstSeenOf.TryGetValue(entry.ProcessId, out var seen)
				&& ((seen.FirstSeen.Ticks - seen.StartTicks) <= WatchedFromStartBound.Ticks);
		}

		// The window's handle now belongs to another window (ThumbnailManager saw a new process on it): what the route held for
		// the handle is dropped at once, so a title on it never reads the old window's launch
		public void Forget(long handle)
		{
			this._appeared.Remove(handle);
			this._launchOf.Remove(handle);
			this._reported.RemoveWhere(pair => pair.Handle == handle);
		}

		// The start time of a process (UTC ticks); asked for (once per process) when the route has not got it yet, so a window
		// found for the first time is known with its start time. 0: it can't be told
		public long StartTicksOf(int processId)
		{
			if (this._stopped || (processId <= 0))
			{
				return 0;
			}

			if (this._startOf.TryGetValue(processId, out long ticks))
			{
				return ticks;
			}

			if (this._times.TryGet(processId, out DateTime start))
			{
				this._startOf[processId] = start.Ticks;
				return start.Ticks;
			}

			return 0;
		}

		// The route is switched off: a read still on its way is dropped when it comes back
		public void Stop()
		{
			this._stopped = true;
			this._generation++;
			this._reading = false;
		}

		// windows: every EVE client process EVE-O knows, with its window handle, or 0 for one that has no window yet (design
		// 2.7: so all processes of a burst are known). Returns the windows whose launch line was found by this call.
		public IReadOnlyList<RouteMatch> Tick(DateTime nowUtc, IReadOnlyList<RouteWindow> windows)
		{
			if (this._stopped)
			{
				return new List<RouteMatch>();
			}

			this._now = nowUtc.ToUniversalTime();
			if (!LaunchLineRoute.AnyProcess(windows) && this.HoldsNothing)
			{
				// No EVE client process, and nothing held of an earlier one to forget: the full pass below would find nothing to
				// match, prune or read, so a refresh with no clients allocates nothing here
				return Array.Empty<RouteMatch>();
			}

			List<RouteMatch> found = new List<RouteMatch>();
			List<RouteWindow> list = (windows ?? new List<RouteWindow>()).Where(window => window.ProcessId > 0).ToList();
			HashSet<int> pids = new HashSet<int>(list.Select(window => window.ProcessId));
			this._times.Retain(pids);
			foreach (int gone in this._startOf.Keys.Where(pid => !pids.Contains(pid)).ToList())
			{
				this._startOf.Remove(gone);
			}

			foreach (int gone in this._firstSeenOf.Keys.Where(pid => !pids.Contains(pid)).ToList())
			{
				this._firstSeenOf.Remove(gone);
			}

			// Each window's process now: what is held for a handle that is gone, or that Windows gave to another process (in one
			// refresh), is dropped
			Dictionary<long, int> processOf = new Dictionary<long, int>();
			foreach (RouteWindow window in list.Where(window => window.Handle != 0))
			{
				processOf[window.Handle] = window.ProcessId;
			}

			foreach (long gone in this._appeared.Where(pair => !IsSameWindow(processOf, pair.Key, pair.Value.ProcessId)).Select(pair => pair.Key).ToList())
			{
				this._appeared.Remove(gone);
			}

			foreach (long gone in this._launchOf.Where(pair => !IsSameWindow(processOf, pair.Key, pair.Value.ProcessId)).Select(pair => pair.Key).ToList())
			{
				this._launchOf.Remove(gone);
			}

			this._reported.RemoveWhere(pair => !IsSameWindow(processOf, pair.Handle, pair.Key.ProcessId));

			// The processes to match: one per process id, its window's appearance (the earliest) as the start of the wait
			Dictionary<int, MatchProcess> processes = new Dictionary<int, MatchProcess>();
			foreach (RouteWindow window in list)
			{
				if (!this._times.TryGet(window.ProcessId, out DateTime start))
				{
					continue;
				}

				this._startOf[window.ProcessId] = start.Ticks;
				if (!this._firstSeenOf.TryGetValue(window.ProcessId, out var seen) || (seen.StartTicks != start.Ticks))
				{
					this._firstSeenOf[window.ProcessId] = (start.Ticks, this._now);
				}

				DateTime? appeared = null;
				if (window.Handle != 0)
				{
					if (!this._appeared.TryGetValue(window.Handle, out var first))
					{
						first = (window.ProcessId, this._now);
						this._appeared[window.Handle] = first;
					}

					appeared = first.First;
				}

				if (!processes.TryGetValue(window.ProcessId, out MatchProcess known) || (appeared.HasValue && (!known.WindowAppearedUtc.HasValue || (appeared.Value < known.WindowAppearedUtc.Value))))
				{
					processes[window.ProcessId] = new MatchProcess(window.ProcessId, start, appeared);
				}
			}

			Dictionary<ProcessKey, MatchResult> results = this._matcher.Resolve(this._now, processes.Values.ToList());
			foreach (KeyValuePair<int, MatchProcess> process in processes)
			{
				ProcessKey key = process.Value.Key;
				if (this._seen.Add(key))
				{
					this._log("seen", "new EVE client process; looking for its launch line");
				}

				MatchResult result = results[key];
				if (result.State == MatchState.GaveUp)
				{
					if (this._gaveUp.Add(key))
					{
						this._log("gave up", process.Value.WindowAppearedUtc.HasValue
							? "no launch line for a client within 30 s of its window"
							: "no launch line for a client process that still has no window, 30 s after it was first seen");
					}

					continue;
				}

				if (result.State != MatchState.Matched)
				{
					continue;
				}

				foreach (RouteWindow window in list.Where(window => (window.ProcessId == process.Key) && (window.Handle != 0)))
				{
					if (!this._reported.Add((key, window.Handle)))
					{
						continue;
					}

					this._launchOf[window.Handle] = (window.ProcessId, result.Launch);
					found.Add(new RouteMatch(window.Handle, window.ProcessId, key.StartTicks, result.Launch));
					this._log("match", this.Describe(result.Launch));
				}
			}

			if (this._matcher.BurstFallbacks > this._loggedFallbacks)
			{
				this._loggedFallbacks = this._matcher.BurstFallbacks;
				this._log("burst fallback", "launches close together did not add up; those clients wait for their titles (" + this._loggedFallbacks + " so far)");
			}

			this.StartReadIfWaiting();
			return found;
		}

		// Nothing is held of any process or window: no start time, no first sighting, no window's wait or match, and no process in
		// the matcher. What only grows (_seen, _gaveUp, the lines read) is not pruned by a pass anyway
		public bool HoldsNothing => (this._times.Count == 0) && (this._startOf.Count == 0) && (this._firstSeenOf.Count == 0) && (this._appeared.Count == 0)
			&& (this._launchOf.Count == 0) && (this._reported.Count == 0) && !this._matcher.HasProcesses;

		// Some window of the list is an EVE client process the route looks at (a process id above 0)
		private static bool AnyProcess(IReadOnlyList<RouteWindow> windows)
		{
			if (windows == null)
			{
				return false;
			}

			for (int index = 0; index < windows.Count; index++)
			{
				if (windows[index].ProcessId > 0)
				{
					return true;
				}
			}

			return false;
		}

		// Whether the handle is listed now, for the same process
		private static bool IsSameWindow(Dictionary<long, int> processOf, long handle, int processId)
		{
			return processOf.TryGetValue(handle, out int now) && (now == processId);
		}

		// What the match says, with names only
		private string Describe(LauncherLaunch launch)
		{
			LaunchIdentity identity = this.Lookup(launch);
			switch (identity.Kind)
			{
				case LaunchIdentityKind.Character:
					return "character launch of " + identity.CharacterName;
				case LaunchIdentityKind.Account:
					return "login launch of the account of " + identity.CharacterName;
				default:
					if (launch.HasCharacter)
					{
						return "character launch of a character not seen before";
					}

					if (!this._store.IsAccountKnown(launch.Tenant, launch.UserId))
					{
						return "login launch of an account not seen before";
					}

					// A known account that names no character: say why, so a missing login-screen character in the profile isn't
					// taken for an unknown account
					int characters = this._store.AccountCharacterCount(launch.Tenant, launch.UserId);
					if ((characters == 1) && (this._store.AccountCharacters(launch.Tenant, launch.UserId).Count == 0))
					{
						return "login launch of a known account: its only character has no name yet";
					}

					return "login launch of a known account: none of its " + characters + " characters is on the profile's login screen list";
			}
		}

		private void StartReadIfWaiting()
		{
			if (this._reading || !this._matcher.NeedsLines)
			{
				return;
			}

			this._reading = true;
			this.ReadsStarted++;
			int generation = this._generation;
			DateTime oldest = this._matcher.OldestWaitingStart ?? this._now;
			this._runInBackground(() =>
			{
				LauncherLogResult result = null;
				string error = null;
				try
				{
					result = this._logs.Read(oldest);
				}
				catch (Exception ex)
				{
					// Any failure reading the launcher logs ends that read as an error delivered to the UI, instead of escaping the background run
					// Only the kind of exception: its text may carry a path with the user's name
					error = ex.GetType().Name;
				}

				this._postToUi(() => this.Deliver(generation, result, error));
			});
		}

		// A read came back (on the UI thread): its launches go to the matcher, its "gone" entries to the store
		private void Deliver(int generation, LauncherLogResult result, string error)
		{
			if (this._stopped || (generation != this._generation))
			{
				return;
			}

			this._reading = false;
			if (error != null)
			{
				this._log("error", "reading the launcher's log failed: " + error);
				return;
			}

			if (result == null)
			{
				return;
			}

			this._matcher.AddLaunches(result.Launches);
			// The "no longer running" entries, the characters of the launches and the accounts' character lists (the [esi] pairs)
			this._store.LearnFromLog(result, this._now);

			if (!result.IsEmpty)
			{
				this._log("read", result.Launches.Count + " launches, " + result.Gone.Count + " gone clients, " + result.Accounts.Count + " account lists; " + result.DescribeSkipped()
					+ (result.FilesUnreadable > 0 ? "; " + result.FilesUnreadable + " files unreadable" : ""));
			}

			if ((result.Events > 0) && (result.Recognised == 0) && !this._layoutLogged)
			{
				this._layoutLogged = true;
				this._log("layout", result.Events + " events in the launcher's log and none recognised: its layout may have changed");
			}
		}
	}
}
