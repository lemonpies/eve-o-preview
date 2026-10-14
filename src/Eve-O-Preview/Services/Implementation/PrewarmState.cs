using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// The bookkeeping of Unminimize next in cycle (see ThumbnailManager.UpdatePrewarm), apart from any window call

	// How many clients ahead of the one in front are kept restored (UnminimizeNextInCycleDepth, 1-3, the player's choice in
	// the main window; 1 is the single prewarmed client). Out of range is clamped
	static class PrewarmPace
	{
		public const int MIN_DEPTH = 1;
		public const int MAX_DEPTH = 3;

		public static int ClampDepth(int depth)
		{
			return Math.Max(PrewarmPace.MIN_DEPTH, Math.Min(PrewarmPace.MAX_DEPTH, depth));
		}
	}

	// The clients the most likely cycle key reaches from the client in front after 1, 2, ... presses: first, then next(first),
	// ... up to count, stopping at the client in front or a client already in the chain (a group smaller than the depth)
	static class PrewarmChain
	{
		public static List<T> Build<T>(T first, Func<T, T> next, T front, int count) where T : class
		{
			var chain = new List<T>();
			EqualityComparer<T> same = EqualityComparer<T>.Default;
			T current = first;
			while ((current != null) && (chain.Count < count) && !same.Equals(current, front) && !chain.Contains(current))
			{
				chain.Add(current);
				if (chain.Count < count)
				{
					current = next(current);
				}
			}
			return chain;
		}
	}

	// The clients up because of the prewarm, as allowed with this depth: at most depth clients in their grace period, and at
	// most depth + 1 clients in all (prewarmed and in the grace period). With depth 1 that is one prewarmed and one in its
	// grace period, as before the depth existed.
	static class PrewarmCaps
	{
		public static int Grace(int depth)
		{
			return PrewarmPace.ClampDepth(depth);
		}

		public static int Total(int depth)
		{
			return PrewarmPace.ClampDepth(depth) + 1;
		}
	}

}
