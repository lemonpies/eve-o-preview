using System;
using System.Collections.Generic;

namespace EveOPreview.Services
{
	// The bookkeeping of Unminimize next in cycle (see ThumbnailManager.UpdatePrewarm), apart from any window call

	// Prewarm depth is fixed to 1: only the single next client in cycle is prepared ahead
	static class PrewarmPace
	{
		public const int MIN_DEPTH = 1;
		public const int MAX_DEPTH = 1;

		public static int ClampDepth(int depth = 1)
		{
			return 1;
		}
	}

	// The client the most likely cycle key reaches from the client in front: first, stopping at the client in front
	static class PrewarmChain
	{
		public static List<T> Build<T>(T first, Func<T, T> next, T front, int count = 1) where T : class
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

	// The clients up because of the prewarm: at most 1 client in its grace period, and at most 2 clients in all
	// (one prewarmed and one in its grace period).
	static class PrewarmCaps
	{
		public const int GRACE = 1;
		public const int TOTAL = 2;

		public static int Grace(int depth = 1)
		{
			return PrewarmCaps.GRACE;
		}

		public static int Total(int depth = 1)
		{
			return PrewarmCaps.TOTAL;
		}
	}
}
