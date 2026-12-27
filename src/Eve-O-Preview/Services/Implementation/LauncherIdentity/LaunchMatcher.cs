using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	// An EVE client process, as the matcher knows it: its id and start time together (Windows reuses process ids, so a new
	// client with an old id is another key), and when its window appeared
	public readonly struct ProcessKey : IEquatable<ProcessKey>
	{
		public ProcessKey(int processId, DateTime startUtc)
		{
			this.ProcessId = processId;
			this.StartTicks = startUtc.ToUniversalTime().Ticks;
		}

		public int ProcessId { get; }
		public long StartTicks { get; }

		public bool Equals(ProcessKey other)
		{
			return (this.ProcessId == other.ProcessId) && (this.StartTicks == other.StartTicks);
		}

		public override bool Equals(object other)
		{
			return (other is ProcessKey key) && this.Equals(key);
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(this.ProcessId, this.StartTicks);
		}
	}

	// A process to match (see LaunchMatcher.Resolve)
	public readonly struct MatchProcess
	{
		public MatchProcess(int processId, DateTime startUtc, DateTime? windowAppearedUtc)
		{
			this.ProcessId = processId;
			this.StartUtc = startUtc.ToUniversalTime();
			this.WindowAppearedUtc = windowAppearedUtc?.ToUniversalTime();
		}

		public int ProcessId { get; }
		// The process's start time (UTC), from ProcessStartTimes
		public DateTime StartUtc { get; }
		// When its window appeared; null for a process that has no window yet (the process list shows it before its window,
		// and a burst needs all its processes). The 30 s wait runs from here; for a process with no window it runs from when the
		// matcher first saw it (or from its start, if later).
		public DateTime? WindowAppearedUtc { get; }

		public ProcessKey Key => new ProcessKey(this.ProcessId, this.StartUtc);
	}

	public enum MatchState
	{
		// No line (yet): look again at the next refresh tick, and handle the window by the other routes meanwhile
		Waiting,
		// The window's launch is known (MatchResult.Launch) and holds for the window's life
		Matched,
		// 30 s after the window appeared there is still no line: stop looking
		GaveUp
	}

	public readonly struct MatchResult
	{
		public MatchResult(MatchState state, LauncherLaunch launch, bool burstFellBack)
		{
			this.State = state;
			this.Launch = launch;
			this.BurstFellBack = burstFellBack;
		}

		public MatchState State { get; }
		// Only for MatchState.Matched
		public LauncherLaunch Launch { get; }
		// The process is in a burst of launches whose order doesn't add up (design 2.7): the whole burst waits for titles
		public bool BurstFellBack { get; }
	}

	// Matches EVE client processes to the launcher's launch lines (client-identity design 2.7). Pure logic: the lines and the
	// processes' start times come in, the time is passed in, and nothing here reads a file or asks Windows.
	//
	// The rule (the lab's, r029): for each process, the latest launch line at or before its start, with a margin after the
	// start for the lines whose time is a few ms later than the process's (offsets of -3 ms were seen); accepted only when
	// the process started within the limit of that line; and a line that no other live window has taken. A match holds
	// for the window's life.
	// Launches close together are paired in time order (design section 7): lines each less than BurstGap after the one
	// before form a burst, and the processes that start among them (among = the latest line at their start is in the burst,
	// and they start before the burst's last line plus BurstTail) are paired with its lines in start order, the Nth process
	// with the Nth line. The safeguard: the burst is paired only when it adds up (as many processes as lines, each process
	// started within [-Margin, Limit] of its line); if not, the whole burst falls back to waiting for titles
	// (MatchResult.BurstFellBack) and is looked at again at each call until the processes' deadline.
	//
	// When: a process is decided once it is MinAge old (a burst: once its processes and its last line are), so the lines of a
	// whole burst are on disk and its processes have started. Until then, and while no line fits, it is Waiting; the caller
	// reads the launcher's files again at each tick (LaunchMatcher.NeedsLines) until Deadline after the window appeared (a process with
	// no window: after it was first seen); then
	// GaveUp.
	//
	// Constants chosen here, not given by the design: BurstGap and BurstTail (see their comments).
	public sealed class LaunchMatcher
	{
		// The margin after a process's start for a line whose time is later (design 2.7: about 20 ms)
		public static readonly TimeSpan Margin = TimeSpan.FromMilliseconds(20);
		// A process started more than this after its line isn't that line's (design 2.7: 2 s)
		public static readonly TimeSpan Limit = TimeSpan.FromSeconds(2);
		// A process is decided when it is this old
		public static readonly TimeSpan MinAge = TimeSpan.FromSeconds(2);
		// Looked for until this long after the window appeared
		public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);
		// Lines less than this after the one before are one burst. It lies between the two spacings the launcher writes: a real
		// launch group of 14 clients had two lines 65 ms apart, and its usual spacing is about 200 ms. Of two lines 65 ms apart
		// the margin rule alone gives a process that started more than 45 ms after the first line (the start of a process lags
		// under the load of many clients) the second line, which is the other process's, and one of the two stays without a
		// line; in a burst the two are paired in start order. Lines at the usual spacing are each decided on their own.
		public static readonly TimeSpan BurstGap = TimeSpan.FromMilliseconds(100);
		// A process belongs to a burst when it started no later than this after the burst's last line: twice the lag of a start
		// under load (55 to 75 ms), and still short of the next launch at the usual spacing. A later one is not a member; the
		// burst's lines are never given to it.
		public static readonly TimeSpan BurstTail = TimeSpan.FromMilliseconds(150);

		private sealed class Entry
		{
			public MatchProcess Process;
			public MatchState State = MatchState.Waiting;
			public LauncherLaunch Launch;
			public bool FellBack;
			// When the matcher first saw the process (the wait of a process that has no window runs from here)
			public DateTime FirstSeenUtc;
			// Gave up while the process had no window: it waits again when a window appears
			public bool GaveUpWithoutWindow;
			// Index into the lines of the line this process's start points at (the latest at or before start + Margin), or -1
			public int LineIndex = -1;
		}

		private List<LauncherLaunch> _lines = new List<LauncherLaunch>();
		private readonly HashSet<LauncherLaunch> _known = new HashSet<LauncherLaunch>();
		private readonly Dictionary<ProcessKey, Entry> _entries = new Dictionary<ProcessKey, Entry>();
		private readonly HashSet<string> _fallbacks = new HashSet<string>();

		// How many different bursts fell back (for EVE-O's identity log: "a burst's order didn't hold")
		public int BurstFallbacks => this._fallbacks.Count;

		public int LineCount => this._lines.Count;

		// More launch lines. A line already known (the same launch read again) is ignored
		public void AddLaunches(IEnumerable<LauncherLaunch> launches)
		{
			foreach (LauncherLaunch launch in launches ?? Enumerable.Empty<LauncherLaunch>())
			{
				if (this._known.Add(launch))
				{
					this.InsertInOrder(launch);
				}
			}
		}

		private void InsertInOrder(LauncherLaunch launch)
		{
			// Binary search: lines with the same time stay in the order they were read
			int low = 0;
			int high = this._lines.Count;
			while (low < high)
			{
				int middle = low + ((high - low) / 2);
				if (this._lines[middle].UtcTime <= launch.UtcTime)
				{
					low = middle + 1;
				}
				else
				{
					high = middle;
				}
			}

			this._lines.Insert(low, launch);
		}

		// Some process is held (in any state): a Resolve with no live process has something to forget
		public bool HasProcesses => this._entries.Count > 0;

		// true while some process is Waiting: the launcher's files should be read again at the next tick
		public bool NeedsLines => this._entries.Values.Any(entry => entry.State == MatchState.Waiting);

		// The start time of the oldest process that is still Waiting (the reader's file rule, design 2.5), or null
		public DateTime? OldestWaitingStart
		{
			get
			{
				DateTime? oldest = null;
				foreach (Entry entry in this._entries.Values.Where(entry => entry.State == MatchState.Waiting))
				{
					if (!oldest.HasValue || (entry.Process.StartUtc < oldest.Value))
					{
						oldest = entry.Process.StartUtc;
					}
				}

				return oldest;
			}
		}

		// Decides what can be decided at nowUtc. processes: all live EVE client processes, with and without a window; one
		// that isn't in the list any more is forgotten (its line is free). Returns the state of each process given.
		public Dictionary<ProcessKey, MatchResult> Resolve(DateTime nowUtc, IEnumerable<MatchProcess> processes)
		{
			nowUtc = nowUtc.ToUniversalTime();
			List<MatchProcess> live = (processes ?? Enumerable.Empty<MatchProcess>()).ToList();

			HashSet<ProcessKey> liveKeys = new HashSet<ProcessKey>(live.Select(process => process.Key));
			foreach (ProcessKey gone in this._entries.Keys.Where(key => !liveKeys.Contains(key)).ToList())
			{
				this._entries.Remove(gone);
			}

			if (live.Count == 0)
			{
				// No process to decide (every one held is forgotten above): the bursts of the lines read, an array as long as all
				// the lines of the session, are not worked out
				return new Dictionary<ProcessKey, MatchResult>();
			}

			foreach (MatchProcess process in live)
			{
				if (!this._entries.TryGetValue(process.Key, out Entry entry))
				{
					entry = new Entry { FirstSeenUtc = nowUtc };
					this._entries[process.Key] = entry;
				}

				// The window may have appeared since the process was first listed
				if (!entry.Process.WindowAppearedUtc.HasValue || process.WindowAppearedUtc.HasValue)
				{
					entry.Process = process;
				}

				if (entry.GaveUpWithoutWindow && process.WindowAppearedUtc.HasValue)
				{
					// The window it was waiting for has come: the 30 s run from here
					entry.GaveUpWithoutWindow = false;
					entry.State = MatchState.Waiting;
				}

				entry.FellBack = false;
				entry.LineIndex = this.FindLine(process.StartUtc);
			}

			HashSet<LauncherLaunch> taken = new HashSet<LauncherLaunch>(
				this._entries.Values.Where(entry => entry.State == MatchState.Matched).Select(entry => entry.Launch));

			// Bursts: runs of lines, each less than BurstGap after the one before
			List<int> groupStarts = new List<int>();
			int[] groupOfLine = new int[this._lines.Count];
			for (int index = 0; index < this._lines.Count; index++)
			{
				if ((index == 0) || (this._lines[index].UtcTime - this._lines[index - 1].UtcTime >= LaunchMatcher.BurstGap))
				{
					groupStarts.Add(index);
				}

				groupOfLine[index] = groupStarts.Count - 1;
			}

			List<Entry> byStart = this._entries.Values
				.OrderBy(entry => entry.Process.StartUtc)
				.ThenBy(entry => entry.Process.ProcessId)
				.ToList();

			for (int group = 0; group < groupStarts.Count; group++)
			{
				int first = groupStarts[group];
				int last = (group + 1 < groupStarts.Count ? groupStarts[group + 1] : this._lines.Count) - 1;
				if (last > first)
				{
					this.ResolveBurst(nowUtc, first, last, byStart, taken);
				}
			}

			foreach (Entry entry in byStart)
			{
				if ((entry.State != MatchState.Waiting) || (entry.LineIndex < 0))
				{
					continue;
				}

				int group = groupOfLine[entry.LineIndex];
				int groupEnd = (group + 1 < groupStarts.Count ? groupStarts[group + 1] : this._lines.Count) - 1;
				if (groupEnd > groupStarts[group])
				{
					// A line of a burst goes only to the burst's pairing
					continue;
				}

				LauncherLaunch line = this._lines[entry.LineIndex];
				if ((nowUtc - entry.Process.StartUtc >= LaunchMatcher.MinAge) && !taken.Contains(line))
				{
					entry.State = MatchState.Matched;
					entry.Launch = line;
					taken.Add(line);
				}
			}

			foreach (Entry entry in byStart)
			{
				// The 30 s run from the window's appearance; a process that has no window yet runs them from when it was first seen
				// (or from its start, if that is later), so a process that never gets a window stops being waited for too
				DateTime since = entry.Process.WindowAppearedUtc ?? (entry.FirstSeenUtc > entry.Process.StartUtc ? entry.FirstSeenUtc : entry.Process.StartUtc);
				if ((entry.State == MatchState.Waiting) && (nowUtc - since >= LaunchMatcher.Deadline))
				{
					entry.State = MatchState.GaveUp;
					entry.GaveUpWithoutWindow = !entry.Process.WindowAppearedUtc.HasValue;
				}
			}

			Dictionary<ProcessKey, MatchResult> results = new Dictionary<ProcessKey, MatchResult>();
			foreach (MatchProcess process in live)
			{
				Entry entry = this._entries[process.Key];
				results[process.Key] = new MatchResult(entry.State, entry.State == MatchState.Matched ? entry.Launch : default, entry.FellBack);
			}

			return results;
		}

		// One burst: the lines first..last. Pairs its processes with its lines in start order, when it adds up
		private void ResolveBurst(DateTime nowUtc, int first, int last, List<Entry> byStart, HashSet<LauncherLaunch> taken)
		{
			for (int index = first; index <= last; index++)
			{
				if (taken.Contains(this._lines[index]))
				{
					// Paired before (a process that appeared late finds no line of it)
					return;
				}
			}

			DateTime lastLine = this._lines[last].UtcTime;
			List<Entry> members = byStart
				.Where(entry => (entry.LineIndex >= first) && (entry.LineIndex <= last) && (entry.Process.StartUtc <= lastLine + LaunchMatcher.BurstTail))
				.ToList();
			if (members.Count == 0)
			{
				return;
			}

			// The burst is decided when it is over: its last line and all its processes are MinAge old
			if ((nowUtc - lastLine < LaunchMatcher.MinAge) || members.Any(entry => nowUtc - entry.Process.StartUtc < LaunchMatcher.MinAge))
			{
				return;
			}

			bool addsUp = members.Count == (last - first + 1);
			for (int index = 0; addsUp && (index < members.Count); index++)
			{
				TimeSpan offset = members[index].Process.StartUtc - this._lines[first + index].UtcTime;
				addsUp = (offset >= -LaunchMatcher.Margin) && (offset <= LaunchMatcher.Limit);
			}

			if (!addsUp)
			{
				string signature = this._lines[first].UtcTime.Ticks + ":" + (last - first + 1) + ":" + string.Join(",", members.Select(entry => entry.Process.ProcessId));
				this._fallbacks.Add(signature);
				foreach (Entry member in members)
				{
					member.FellBack = true;
				}

				return;
			}

			for (int index = 0; index < members.Count; index++)
			{
				LauncherLaunch line = this._lines[first + index];
				taken.Add(line);
				if (members[index].State == MatchState.Waiting)
				{
					members[index].State = MatchState.Matched;
					members[index].Launch = line;
				}
			}
		}

		// The index of the latest line at or before start + Margin that is within Limit of start, or -1
		private int FindLine(DateTime startUtc)
		{
			DateTime latest = startUtc + LaunchMatcher.Margin;
			int low = 0;
			int high = this._lines.Count - 1;
			int found = -1;
			while (low <= high)
			{
				int middle = low + ((high - low) / 2);
				if (this._lines[middle].UtcTime <= latest)
				{
					found = middle;
					low = middle + 1;
				}
				else
				{
					high = middle - 1;
				}
			}

			return (found >= 0) && (startUtc - this._lines[found].UtcTime <= LaunchMatcher.Limit) ? found : -1;
		}
	}
}
