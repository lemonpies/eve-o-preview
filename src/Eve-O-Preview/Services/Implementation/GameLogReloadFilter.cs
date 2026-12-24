using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation
{
	// Out of ammo without the normal reloads (game-log design, question 11). "<module> has run out of charges" also fires on every automatic
	// reload, with a "Loading the ..." line within a second of it, by the lines' own times. No name pairs the two: the one names the module
	// ("Torpedo Launcher II"), the other its group ("Missile Launcher Torpedo"). But an automatic reload writes one of each (56 of 56 in the
	// logs, the Loading line in the same second or the next), so a Loading line takes back one out of ammo line, in either order, and a
	// module that is empty while another reloads by itself still gives its event. The limit: a reload by hand writes a Loading line alone, so
	// one within a second of another module running dry can take back that module's line (0.4 % of the fighting seconds in the logs are that
	// close to one). Because the Loading line may still come, an out of ammo line is held until HoldTime after it was read and then let
	// through; every other event passes at once. The Loading lines themselves go no further than this class. One filter per file, no I/O.
	public sealed class GameLogReloadFilter
	{
		public static readonly TimeSpan LineWindow = TimeSpan.FromSeconds(1);

		// The Loading line of the next whole second, and up to 3 seconds more: EVE writes its file in batches, and the line may be in the next
		public static readonly TimeSpan HoldTime = TimeSpan.FromSeconds(4);

		private readonly List<GameLogEvent> _loading = new List<GameLogEvent>();
		private readonly List<(GameLogEvent Line, DateTime ReadAt)> _held = new List<(GameLogEvent Line, DateTime ReadAt)>();

		public void Add(GameLogEvent line, DateTime nowUtc, List<GameLogEvent> output)
		{
			switch (line.Kind)
			{
				case GameLogEventKind.ModuleLoading:
					int reloaded = this._held.FindIndex(held => GameLogReloadFilter.IsReload(held.Line, line));
					if (reloaded >= 0)
					{
						this._held.RemoveAt(reloaded);
					}
					else
					{
						this._loading.RemoveAll(earlier => (line.Time - earlier.Time) > GameLogReloadFilter.LineWindow);
						this._loading.Add(line);
					}

					break;
				case GameLogEventKind.OutOfAmmo:
					int loading = this._loading.FindIndex(earlier => GameLogReloadFilter.IsReload(line, earlier));
					if (loading >= 0)
					{
						this._loading.RemoveAt(loading);
					}
					else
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
			return (outOfAmmo.Time - loading.Time).Duration() <= GameLogReloadFilter.LineWindow;
		}
	}
}
