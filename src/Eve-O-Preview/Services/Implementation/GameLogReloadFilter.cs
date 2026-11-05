using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation
{
	// Out of ammo without the normal reloads (game-log design, question 11). "<module> has run out of charges" also fires on a
	// capacitor booster's normal reload, with a "Loading the ..." line in the same second, in either order. So an out of ammo line
	// gives no event when a Loading line for that module is within a second of it, by the lines' own times. Because that line may
	// still come, an out of ammo line is held until HoldTime after it was read and then let through; every other event passes at
	// once. The Loading lines themselves go no further than this class. One filter per file, no I/O.
	public sealed class GameLogReloadFilter
	{
		public static readonly TimeSpan LineWindow = TimeSpan.FromSeconds(1);

		// The Loading line of the next whole second, and one poll of 1 second to read it
		public static readonly TimeSpan HoldTime = TimeSpan.FromSeconds(2);

		private readonly List<GameLogEvent> _loading = new List<GameLogEvent>();
		private readonly List<(GameLogEvent Line, DateTime ReadAt)> _held = new List<(GameLogEvent Line, DateTime ReadAt)>();

		public void Add(GameLogEvent line, DateTime nowUtc, List<GameLogEvent> output)
		{
			switch (line.Kind)
			{
				case GameLogEventKind.ModuleLoading:
					this._loading.RemoveAll(earlier => (line.Time - earlier.Time) > GameLogReloadFilter.LineWindow);
					this._loading.Add(line);
					this._held.RemoveAll(held => GameLogReloadFilter.IsReload(held.Line, line));
					break;
				case GameLogEventKind.OutOfAmmo:
					if (!this._loading.Exists(loading => GameLogReloadFilter.IsReload(line, loading)))
					{
						this._held.Add((line, nowUtc));
					}

					break;
				default:
					output.Add(line);
					break;
			}
		}

		// Lets through the out of ammo lines no Loading line came for. Call it after the new lines are added, also when there are none.
		public void Release(DateTime nowUtc, List<GameLogEvent> output)
		{
			foreach ((GameLogEvent line, DateTime readAt) in this._held)
			{
				if ((nowUtc - readAt).Duration() >= GameLogReloadFilter.HoldTime)
				{
					output.Add(line);
				}
			}

			this._held.RemoveAll(held => (nowUtc - held.ReadAt).Duration() >= GameLogReloadFilter.HoldTime);
		}

		private static bool IsReload(GameLogEvent outOfAmmo, GameLogEvent loading)
		{
			return ((outOfAmmo.Time - loading.Time).Duration() <= GameLogReloadFilter.LineWindow)
				&& (loading.Detail.IndexOf(outOfAmmo.Detail, StringComparison.OrdinalIgnoreCase) >= 0);
		}
	}
}
