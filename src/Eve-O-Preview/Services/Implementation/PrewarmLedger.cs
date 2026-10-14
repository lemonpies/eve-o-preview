using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// One client restored or kept restored by the prewarm, from its prewarm line to its kept or wasted line
	sealed class PrewarmEpisode
	{
		public IntPtr Handle;
		public string Title;
		public DateTime At;
		// restored (the prewarm posted the restore) or kept_restored (it was not minimized; only kept from being minimized)
		public string How;
		// Its restore has been seen carried out
		public bool SeenRestored;
		// When its restore was first seen carried out (null: not seen yet, or kept restored)
		public DateTime? SeenRestoredAt;
		// In the grace period: when it ends
		public DateTime GraceDue;

		// Seen not minimized now
		public void SeenUp(DateTime now)
		{
			if (!this.SeenRestored)
			{
				this.SeenRestored = true;
				this.SeenRestoredAt = now;
			}
		}

		// When the first frame after the prewarm's restore is over, if that restore was seen carried out; null otherwise (kept
		// restored, or not seen)
		public DateTime? FirstFrameDue => ((this.How == "restored") && this.SeenRestoredAt.HasValue)
			? this.SeenRestoredAt.Value.AddMilliseconds(PrewarmTiming.FIRST_FRAME_MS) : (DateTime?)null;

		// Lag from when the prewarm restore was posted to when it was first seen carried out; null if not seen or kept restored
		public int? SeenLagMs => ((this.How == "restored") && this.SeenRestoredAt.HasValue)
			? (int?)Math.Max(0, (int)(this.SeenRestoredAt.Value - this.At).TotalMilliseconds) : null;
	}

	// The prewarmed clients (the ones the most likely cycle key reaches next, nearest first) and the ones in their grace
	// period (oldest first). They change only through Begin, Release, Resume and End, each writing one log line, so every
	// prewarm line is followed, for that client, by exactly one kept or wasted line:
	//   prewarm (Begin) [released (Release) [resumed (Resume)]...] then kept or wasted (End)
	// With one client ahead (UnminimizeNextInCycleDepth 1) there is at most one of each.
	sealed class PrewarmLedger
	{
		// client, action, reason, detail (key=value pairs; a title, if any, last)
		private readonly Action<string, string, string, string> _write;
		private readonly List<PrewarmEpisode> _prewarmed = new List<PrewarmEpisode>();
		private readonly List<PrewarmEpisode> _grace = new List<PrewarmEpisode>();

		public PrewarmLedger(Action<string, string, string, string> write)
		{
			this._write = write;
		}

		// Copies, safe to change the ledger while going through them
		public List<PrewarmEpisode> Prewarmed => this._prewarmed.ToList();
		public List<PrewarmEpisode> Grace => this._grace.ToList();
		// Every episode: the prewarmed clients, then the ones in their grace period
		public List<PrewarmEpisode> All => this._prewarmed.Concat(this._grace).ToList();

		public int PrewarmedCount => this._prewarmed.Count;
		public int GraceCount => this._grace.Count;

		// Clients up because of the prewarm: the prewarmed ones plus the ones in their grace period
		public int Restored => this._prewarmed.Count + this._grace.Count;

		public bool IsEmpty => (this._prewarmed.Count == 0) && (this._grace.Count == 0);

		public bool IsPrewarmed(IntPtr handle)
		{
			return this._prewarmed.Any(e => e.Handle == handle);
		}

		public bool IsGrace(PrewarmEpisode episode)
		{
			return this._grace.Contains(episode);
		}

		// The episode of this client, prewarmed or in its grace period; null if none
		public PrewarmEpisode Find(IntPtr handle)
		{
			if (handle == IntPtr.Zero)
			{
				return null;
			}
			return this._prewarmed.FirstOrDefault(e => e.Handle == handle) ?? this._grace.FirstOrDefault(e => e.Handle == handle);
		}

		// A new prewarm (reason restored or kept restored). Should this client already have an episode (prewarmed, or in its
		// grace period), that one is closed first, so none is left open
		public PrewarmEpisode Begin(IntPtr handle, string title, bool restored, bool seenRestored, string detail, DateTime now)
		{
			PrewarmEpisode open;
			while ((open = this.Find(handle)) != null)
			{
				this.End(open, false, "superseded", "", now);
			}

			var episode = new PrewarmEpisode
			{
				Handle = handle, Title = title, At = now, How = restored ? "restored" : "kept_restored",
				SeenRestored = seenRestored, SeenRestoredAt = (restored && seenRestored) ? now : (DateTime?)null
			};
			this._prewarmed.Add(episode);
			this._write(title, "prewarm", restored ? "restored" : "kept restored", detail);
			return episode;
		}

		// A prewarmed client is no longer wanted ahead: into its grace period, until due. The caller has ended the oldest in
		// their grace period before, if there were graceCap of them already (minimized again: replaced); should there still be,
		// the oldest are closed here, so the grace period never holds more than graceCap
		public void Release(PrewarmEpisode episode, string reason, string detail, DateTime due, DateTime now, int graceCap = 1)
		{
			if ((episode == null) || !this._prewarmed.Contains(episode))
			{
				return;
			}
			while ((this._grace.Count > 0) && (this._grace.Count >= Math.Max(1, graceCap)))
			{
				this.End(this._grace[0], false, "replaced", "reminimized=0", now);
			}

			this._prewarmed.Remove(episode);
			episode.GraceDue = due;
			this._grace.Add(episode);
			this._write(episode.Title, "released", reason, PrewarmLedger.Join("since_prewarm_ms=" + PrewarmLedger.Ms(now - episode.At), detail));
		}

		// A client in its grace period is wanted ahead again: prewarmed again as it is, no new prewarm line. The caller then
		// releases the prewarmed clients no longer wanted (with one client ahead: the one prewarmed meanwhile)
		public void Resume(PrewarmEpisode episode, string detail, DateTime now)
		{
			if ((episode == null) || !this._grace.Contains(episode))
			{
				return;
			}

			this._grace.Remove(episode);
			this._prewarmed.Add(episode);
			this._write(episode.Title, "resumed", "prediction again", PrewarmLedger.Join("since_prewarm_ms=" + PrewarmLedger.Ms(now - episode.At), detail));
		}

		// The end of an episode: kept (a switch landed on it) or wasted (minimized again, dropped, closed, ...)
		public void End(PrewarmEpisode episode, bool kept, string reason, string detail, DateTime now)
		{
			if (episode == null)
			{
				return;
			}

			bool wasGrace = this._grace.Contains(episode);
			if (!this._prewarmed.Remove(episode) && !this._grace.Remove(episode))
			{
				// Ended already
				return;
			}

			string head = "since_prewarm_ms=" + PrewarmLedger.Ms(now - episode.At);
			if (kept)
			{
				head += " how=" + (wasGrace ? "grace" : episode.How);
				if (episode.SeenLagMs.HasValue)
				{
					head += " seen_lag_ms=" + episode.SeenLagMs.Value;
				}
			}
			else if (wasGrace)
			{
				head += " in_grace=1";
			}
			this._write(episode.Title, kept ? "kept" : "wasted", reason, PrewarmLedger.Join(head, detail));
		}

		private static int Ms(TimeSpan span)
		{
			return (int)span.TotalMilliseconds;
		}

		private static string Join(string a, string b)
		{
			return string.IsNullOrEmpty(b) ? a : (a + " " + b);
		}
	}
}
