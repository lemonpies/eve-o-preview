using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation
{
	// The didn't-warp signal (status-effects design, 1.5): on a fleet warp, a bubble line comes in the same second as the "Following ..."
	// ("Regrouping ...") line in the log of a character that was held. A bubble line alone is a failed attempt by hand and gives nothing; a
	// follow or regroup line alone is a fleet warp the character took. That line is shown at once, at the end of the poll that read it
	// (FleetWarpFollow or FleetRegroup), and remembered for HoldTime; a bubble line within LineWindow by the lines' own times then gives
	// DidntWarp, and the hub takes the fleet move's marker back. Both lines in one poll give DidntWarp alone. A bubble line read first waits
	// HoldTime for its partner. Every other event passes at once. One pairing per file, no I/O, no name kept.
	public sealed class GameLogWarpPairing
	{
		public static readonly TimeSpan LineWindow = TimeSpan.FromSeconds(1);

		// How long a line waits for, or is remembered for, the partner of the next whole second
		public static readonly TimeSpan HoldTime = TimeSpan.FromSeconds(2);

		// The fleet-warp lines of the poll being read, which Release shows
		private readonly List<(GameLogEvent Line, DateTime ReadAt)> _fresh = new List<(GameLogEvent Line, DateTime ReadAt)>();
		// The fleet-warp lines already shown and the bubble lines waiting for theirs
		private readonly List<(GameLogEvent Line, DateTime ReadAt)> _held = new List<(GameLogEvent Line, DateTime ReadAt)>();

		// A line of a fleet warp the character was told to follow: a follow line or a regroup line, either of which a bubble line pairs with
		public static bool IsFleetWarpLine(GameLogEventKind kind)
		{
			return (kind == GameLogEventKind.FleetWarpFollow) || (kind == GameLogEventKind.FleetRegroup);
		}

		public void Add(GameLogEvent line, DateTime nowUtc, List<GameLogEvent> output)
		{
			bool bubble = line.Kind == GameLogEventKind.WarpBubbleBlocked;
			if (!GameLogWarpPairing.IsFleetWarpLine(line.Kind) && !bubble)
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

			// A bubble line takes a line not shown yet before one that was
			List<(GameLogEvent Line, DateTime ReadAt)> from = this._fresh;
			int partner = GameLogWarpPairing.FindPartner(from, line);
			if (partner < 0)
			{
				from = this._held;
				partner = GameLogWarpPairing.FindPartner(from, line);
			}

			if (partner < 0)
			{
				(bubble ? this._held : this._fresh).Add((line, nowUtc));
				return;
			}

			DateTime later = (line.Time > from[partner].Line.Time) ? line.Time : from[partner].Line.Time;
			from.RemoveAt(partner);
			output.Add(new GameLogEvent(GameLogEventKind.DidntWarp, later, string.Empty));
		}

		// The end of a poll: the follow and regroup lines no bubble line came with go on, and are remembered. Call it at every poll, also
		// when there are no new lines.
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

		// The line of the other side that is nearest in time, within the window (a bubble line for a fleet-warp line, a follow or regroup
		// line for a bubble line); one line never pairs twice
		private static int FindPartner(List<(GameLogEvent Line, DateTime ReadAt)> lines, GameLogEvent line)
		{
			bool bubble = line.Kind == GameLogEventKind.WarpBubbleBlocked;
			int found = -1;
			TimeSpan nearest = TimeSpan.MaxValue;
			for (int i = 0; i < lines.Count; i++)
			{
				GameLogEventKind held = lines[i].Line.Kind;
				bool other = bubble ? GameLogWarpPairing.IsFleetWarpLine(held) : (held == GameLogEventKind.WarpBubbleBlocked);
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
