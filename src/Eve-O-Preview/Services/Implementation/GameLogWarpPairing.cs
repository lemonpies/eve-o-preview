using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation
{
	// The didn't-warp signal (status-effects design, 1.5): on a fleet warp, a bubble line comes in the same second as the "Following ..."
	// line in the log of a character that was held. Either line alone is nothing (a normal fleet warp has no bubble line, and a bubble
	// line alone is a failed attempt by hand). So, as GameLogReloadFilter does for an out of ammo line, the first of the two lines read is
	// held until HoldTime after it was read, and gives a DidntWarp event only if the other comes within LineWindow by the lines' own
	// times, in either order, in one poll or in two. A bubble line whose partner never comes is dropped when the hold is over. A follow
	// line whose partner never comes is a fleet warp the character took: it goes on as FleetWarpFollow when the hold is over, so the hub
	// can end a DidntWarp marker of an earlier warp (design 1.5). Every other event passes at once. One pairing per file, no I/O, no
	// name kept.
	public sealed class GameLogWarpPairing
	{
		public static readonly TimeSpan LineWindow = TimeSpan.FromSeconds(1);

		// The partner of the next whole second, and one poll of 1 second to read it
		public static readonly TimeSpan HoldTime = TimeSpan.FromSeconds(2);

		private readonly List<(GameLogEvent Line, DateTime ReadAt)> _held = new List<(GameLogEvent Line, DateTime ReadAt)>();

		public void Add(GameLogEvent line, DateTime nowUtc, List<GameLogEvent> output)
		{
			if ((line.Kind != GameLogEventKind.FleetWarpFollow) && (line.Kind != GameLogEventKind.WarpBubbleBlocked))
			{
				output.Add(line);
				return;
			}

			this.DropExpired(nowUtc, output);

			// A line over MaxLineAge old when first read gives nothing, as for every marker (game-log design, section 4)
			if ((nowUtc - line.Time) > GameLogHub.MaxLineAge)
			{
				return;
			}

			int partner = this.FindPartner(line);
			if (partner < 0)
			{
				this._held.Add((line, nowUtc));
				return;
			}

			DateTime later = (line.Time > this._held[partner].Line.Time) ? line.Time : this._held[partner].Line.Time;
			this._held.RemoveAt(partner);
			output.Add(new GameLogEvent(GameLogEventKind.DidntWarp, later, string.Empty));
		}

		// Ends the hold of the lines no partner came for: a follow line goes on, a bubble line is dropped. Call it at every poll, also
		// when there are no new lines.
		public void Release(DateTime nowUtc, List<GameLogEvent> output)
		{
			this.DropExpired(nowUtc, output);
		}

		// The held line of the other kind that is nearest in time, within the window; one line never pairs twice
		private int FindPartner(GameLogEvent line)
		{
			GameLogEventKind other = (line.Kind == GameLogEventKind.FleetWarpFollow)
				? GameLogEventKind.WarpBubbleBlocked
				: GameLogEventKind.FleetWarpFollow;
			int found = -1;
			TimeSpan nearest = TimeSpan.MaxValue;
			for (int i = 0; i < this._held.Count; i++)
			{
				TimeSpan apart = (this._held[i].Line.Time - line.Time).Duration();
				if ((this._held[i].Line.Kind == other) && (apart <= GameLogWarpPairing.LineWindow) && (apart < nearest))
				{
					found = i;
					nearest = apart;
				}
			}

			return found;
		}

		private void DropExpired(DateTime nowUtc, List<GameLogEvent> output)
		{
			foreach ((GameLogEvent line, DateTime readAt) in this._held)
			{
				if (((nowUtc - readAt).Duration() >= GameLogWarpPairing.HoldTime) && (line.Kind == GameLogEventKind.FleetWarpFollow))
				{
					output.Add(line);
				}
			}

			this._held.RemoveAll(held => (nowUtc - held.ReadAt).Duration() >= GameLogWarpPairing.HoldTime);
		}
	}
}
