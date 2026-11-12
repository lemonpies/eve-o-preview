using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// How long one Minimize all waits for clients to carry out the minimize message, in all (each wait is bounded by
	// WindowManager.MINIMIZE_TIMEOUT_MS on its own, so four hung clients held EVE-O up for 4 s). What is left of it is each
	// next wait's bound; once it is spent, the remaining clients get a posted minimize (ShowWindowAsync SW_MINIMIZE, as one
	// that timed out) that doesn't wait, recorded as a late minimize like one that timed out (see ThumbnailManager.MinimizeWaiting)
	sealed class MinimizeBudget
	{
		public const int TOTAL_MS = 1000;

		private int _spentMs;

		public bool IsSpent => this._spentMs >= MinimizeBudget.TOTAL_MS;

		// What the next wait may take at most
		public int RemainingMs => Math.Max(0, MinimizeBudget.TOTAL_MS - this._spentMs);

		public void Spend(int ms)
		{
			this._spentMs += Math.Max(0, ms);
		}
	}

	// Minimize all while a restore of the prewarm may still be queued for some clients (see
	// ThumbnailManager.MinimizeAllAfterPrewarmRestores): the other clients wait, looked at every POLL_MS, while for one of
	// these clients
	// - it has been seen up since the press (its restore carried out) and not minimized again yet: the minimize queued
	//   behind that restore is still to come (the client may be in its first frame, and the client in front, once
	//   minimized, would hand it the focus); or
	// - it has not been seen up, and its restore may still be queued (PrewarmReminimizes.RestoreMayBeQueued: less than
	//   RESTORE_BOUND_MS since that restore was posted). After that, never seen up: its thread carried out the restore
	//   and the minimize behind it between two looks (lab, r016), or it is hung and carries both out later, back to back
	//   as they are queued, or with the client up without activation (SW_SHOWNOACTIVATE) long after the client in front
	//   was minimized, when Windows has handed the focus on already.
	// MAX_MS after the press at most, whatever happens (a client hung in its first frame).
	// Each client ends as done (seen up, then minimized again), bound (never seen up; the bound is over), cap (MAX_MS) or
	// gone (closed).
	sealed class PrewarmMinimizeAllWait
	{
		public const int MAX_MS = 1500;
		public const int POLL_MS = 20;

		public enum Outcome { Waiting, Done, Bound, Cap, Gone }

		private sealed class Client
		{
			public IntPtr Handle;
			public DateTime RestorePostedAt;
			public bool SeenUp;
			public Outcome Outcome;
		}

		private readonly List<Client> _clients;
		private readonly DateTime _pressAt;

		public PrewarmMinimizeAllWait(IEnumerable<(IntPtr Handle, DateTime RestorePostedAt)> clients, DateTime pressAt)
		{
			this._pressAt = pressAt;
			this._clients = clients.GroupBy(c => c.Handle).Select(g => new Client { Handle = g.Key, RestorePostedAt = g.Max(c => c.RestorePostedAt), Outcome = Outcome.Waiting }).ToList();
		}

		public List<IntPtr> Handles => this._clients.Select(c => c.Handle).ToList();

		public bool Waiting => this._clients.Any(c => c.Outcome == Outcome.Waiting);

		// One look at the clients; true while the others still wait
		public bool Observe(Func<IntPtr, bool> isGone, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			foreach (Client client in this._clients.Where(c => c.Outcome == Outcome.Waiting))
			{
				if (isGone(client.Handle))
				{
					client.Outcome = Outcome.Gone;
				}
				else if (!isMinimized(client.Handle))
				{
					client.SeenUp = true;
				}
				else if (client.SeenUp)
				{
					client.Outcome = Outcome.Done;
				}
				else if (!PrewarmReminimizes.RestoreMayBeQueued(client.RestorePostedAt, now))
				{
					client.Outcome = Outcome.Bound;
				}
			}

			if ((now - this._pressAt).TotalMilliseconds >= PrewarmMinimizeAllWait.MAX_MS)
			{
				foreach (Client client in this._clients.Where(c => c.Outcome == Outcome.Waiting))
				{
					client.Outcome = Outcome.Cap;
				}
			}
			return this.Waiting;
		}

		// For the log: how this client ended, whether it was seen up, and how long before the press its restore was posted
		public (Outcome Outcome, bool SeenUp, int RestorePostedMs) Result(IntPtr handle)
		{
			Client client = this._clients.FirstOrDefault(c => c.Handle == handle);
			return (client == null) ? (Outcome.Waiting, false, 0)
				: (client.Outcome, client.SeenUp, (int)(this._pressAt - client.RestorePostedAt).TotalMilliseconds);
		}

		public static string Name(Outcome outcome)
		{
			switch (outcome)
			{
				case Outcome.Done: return "done";
				case Outcome.Bound: return "bound";
				case Outcome.Cap: return "cap";
				case Outcome.Gone: return "gone";
				default: return "waiting";
			}
		}
	}
}
