using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation
{
	// The failed-warp signal (status-effects design, 1.5). A blocked-warp line (a bubble, a warp scrambler, an object on the warp path, a
	// cloak) gives DidntWarp at once, also alone: then it is a warp by hand that failed. On a fleet warp it comes within LineWindow, by the
	// lines' own times, of the "Following ..." ("Regrouping ...") line of the character that was held, and the pair is one failed warp:
	// - the fleet-warp line first, in the same poll: DidntWarp alone, and the fleet-warp line goes no further
	// - the fleet-warp line first, a poll or more earlier: it was shown (below), and the hub takes its marker back at the DidntWarp
	// - the blocked-warp line first: its DidntWarp is out and the line is remembered for HoldTime; the fleet-warp line then gives nothing A
	// follow or regroup line alone is a fleet warp the character took: it goes on at the end of the poll that read it (FleetWarpFollow or
	// FleetRegroup), and is remembered for HoldTime. Every other event passes at once. One pairing per file, no I/O, no name kept.
	public sealed class GameLogWarpPairing
	{
		public static readonly TimeSpan LineWindow = TimeSpan.FromSeconds(1);

		// How long a line is remembered for the partner of the next whole second
		public static readonly TimeSpan HoldTime = TimeSpan.FromSeconds(2);

		// The fleet-warp lines of the poll being read, which Release shows
		private readonly List<(GameLogEvent Line, DateTime ReadAt)> _fresh = new List<(GameLogEvent Line, DateTime ReadAt)>();
		// The lines that have given their event and have no partner yet: fleet-warp lines already shown, and blocked-warp lines
		private readonly List<(GameLogEvent Line, DateTime ReadAt)> _held = new List<(GameLogEvent Line, DateTime ReadAt)>();

		// A line of a fleet warp the character was told to follow: a follow line or a regroup line, either of which a blocked-warp line pairs with
		public static bool IsFleetWarpLine(GameLogEventKind kind)
		{
			return (kind == GameLogEventKind.FleetWarpFollow) || (kind == GameLogEventKind.FleetRegroup);
		}

		public void Add(GameLogEvent line, DateTime nowUtc, List<GameLogEvent> output)
		{
			bool blocked = line.Kind == GameLogEventKind.WarpBubbleBlocked;
			if (!GameLogWarpPairing.IsFleetWarpLine(line.Kind) && !blocked)
			{
				output.Add(line);
				return;
			}

			this.DropExpired(nowUtc);

			// A line over MaxLineAge old when first read gives nothing, as for every marker (game-log design, section 4)
			if ((nowUtc - line.Time) > GameLogHub.MaxLineAge)
			{
				return;
			}

			if (blocked)
			{
				this.AddBlocked(line, nowUtc, output);
			}
			else
			{
				this.AddFleetWarp(line, nowUtc);
			}
		}

		// Always one DidntWarp; with a partner its time is the later line's, and neither line pairs again
		private void AddBlocked(GameLogEvent line, DateTime nowUtc, List<GameLogEvent> output)
		{
			// A fleet-warp line not shown yet is taken before one that was
			List<(GameLogEvent Line, DateTime ReadAt)> from = this._fresh;
			int partner = GameLogWarpPairing.FindPartner(from, line);
			if (partner < 0)
			{
				from = this._held;
				partner = GameLogWarpPairing.FindPartner(from, line);
			}

			DateTime time = line.Time;
			if (partner < 0)
			{
				this._held.Add((line, nowUtc));
			}
			else
			{
				time = (time > from[partner].Line.Time) ? time : from[partner].Line.Time;
				from.RemoveAt(partner);
			}

			output.Add(new GameLogEvent(GameLogEventKind.DidntWarp, time, string.Empty));
		}

		// A fleet-warp line whose blocked-warp line came first gives nothing: that line gave the DidntWarp of the pair. Any other waits for
		// the end of its poll
		private void AddFleetWarp(GameLogEvent line, DateTime nowUtc)
		{
			int partner = GameLogWarpPairing.FindPartner(this._held, line);
			if (partner < 0)
			{
				this._fresh.Add((line, nowUtc));
			}
			else
			{
				this._held.RemoveAt(partner);
			}
		}

		// The end of a poll: the follow and regroup lines no blocked-warp line came with go on, and are remembered. Call it at every poll,
		// also when there are no new lines.
		public void Release(DateTime nowUtc, List<GameLogEvent> output)
		{
			this.DropExpired(nowUtc);
			foreach ((GameLogEvent Line, DateTime ReadAt) fresh in this._fresh)
			{
				output.Add(fresh.Line);
				this._held.Add(fresh);
			}

			this._fresh.Clear();
		}

		// The line of the other side that is nearest in time, within the window (a blocked-warp line for a fleet-warp line, a follow or
		// regroup line for a blocked-warp line); one line never pairs twice
		private static int FindPartner(List<(GameLogEvent Line, DateTime ReadAt)> lines, GameLogEvent line)
		{
			bool blocked = line.Kind == GameLogEventKind.WarpBubbleBlocked;
			int found = -1;
			TimeSpan nearest = TimeSpan.MaxValue;
			for (int i = 0; i < lines.Count; i++)
			{
				GameLogEventKind held = lines[i].Line.Kind;
				bool other = blocked ? GameLogWarpPairing.IsFleetWarpLine(held) : (held == GameLogEventKind.WarpBubbleBlocked);
				TimeSpan apart = (lines[i].Line.Time - line.Time).Duration();
				if (other && (apart <= GameLogWarpPairing.LineWindow) && (apart < nearest))
				{
					found = i;
					nearest = apart;
				}
			}

			return found;
		}

		private void DropExpired(DateTime nowUtc)
		{
			this._held.RemoveAll(held => (nowUtc - held.ReadAt).Duration() >= GameLogWarpPairing.HoldTime);
		}
	}
}
