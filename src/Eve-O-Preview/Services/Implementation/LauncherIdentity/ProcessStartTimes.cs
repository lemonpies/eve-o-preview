using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	// Where a process's start time comes from. The one real source is ProcessStartTimeSource (Windows); tests use a fake, so
	// the matcher and the cache need no Windows.
	public interface IProcessStartTimeSource
	{
		// The time (UTC) the process started. false: it can't be told (the process is gone, or Windows refuses)
		bool TryGetStartTimeUtc(int processId, out DateTime startTimeUtc);
	}

	// The start times of EVE client processes (client-identity design 2.7), asked once per process: a process's start time
	// doesn't change, so the answer is kept for as long as the process is live. Windows reuses process ids, so the caller
	// tells the cache which processes are live (Retain): an id that was not live at some call is asked for again. A failed
	// ask isn't kept (the process may not be ready yet; the next call asks again). No Windows calls here.
	public sealed class ProcessStartTimes
	{
		private readonly IProcessStartTimeSource _source;
		private readonly Dictionary<int, DateTime> _known = new Dictionary<int, DateTime>();

		public ProcessStartTimes(IProcessStartTimeSource source)
		{
			this._source = source;
		}

		public int Count => this._known.Count;

		public bool TryGet(int processId, out DateTime startTimeUtc)
		{
			if (this._known.TryGetValue(processId, out startTimeUtc))
			{
				return true;
			}

			if (this._source.TryGetStartTimeUtc(processId, out startTimeUtc))
			{
				this._known[processId] = startTimeUtc;
				return true;
			}

			startTimeUtc = default;
			return false;
		}

		// Forgets the processes that are not in the live list (their ids may be reused by new processes)
		public void Retain(IEnumerable<int> liveProcessIds)
		{
			HashSet<int> live = new HashSet<int>(liveProcessIds ?? Enumerable.Empty<int>());
			foreach (int processId in this._known.Keys.Where(id => !live.Contains(id)).ToList())
			{
				this._known.Remove(processId);
			}
		}

		public void Forget(int processId)
		{
			this._known.Remove(processId);
		}
	}
}
