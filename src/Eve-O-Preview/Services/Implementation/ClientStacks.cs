using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.Services
{
	// The stack rules, without any windows or WinForms. A stack is the pile of windows on one spot (usually one monitor).
	// WindowManager takes the windows' frames and z-order from Windows and asks Overlaps whether two windows lie on one
	// spot; ThumbnailManager.KeepStackOrder groups the clients the keys would switch to next into stacks with Pile.
	public static class ClientStacks
	{
		// Windows cover each other where their visible frames overlap by at least MIN_OVERLAP_PX each way and by at least
		// MIN_OVERLAP_SHARE of the smaller window. The window rect includes invisible resize borders, and a window a few
		// pixels wider than its monitor (EVE in Windowed mode) reaches onto the next one; such strips must not join the
		// clients on two monitors into one stack.
		private const int MIN_OVERLAP_PX = 16;
		private const double MIN_OVERLAP_SHARE = 0.10;

		public static bool Overlaps(Rectangle a, Rectangle b)
		{
			long width = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
			long height = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
			if ((width < MIN_OVERLAP_PX) || (height < MIN_OVERLAP_PX))
			{
				return false;
			}

			long smaller = Math.Min((long)(a.Right - a.Left) * (a.Bottom - a.Top), (long)(b.Right - b.Left) * (b.Bottom - b.Top));
			return width * height >= MIN_OVERLAP_SHARE * smaller;
		}

		// One client of KeepStackOrder's look, the most likely next client first: which stack it is in, and the window it
		// goes directly under. piles: the window on top of a stack -> that window and the clients placed under it so far in
		// this look, top first (empty at the look's start). above: the windows over the client that a click on it could land
		// on instead, topmost first (WindowManager.GetWindowsAbove), so the first one is the window on top of its stack.
		// canAnchor: may clients be placed under this window (an EVE client's, not another program's). maxDepth: the most
		// clients a pile takes under its window on top.
		// null = left alone: already on top of its stack, a window clients aren't placed under on top, or its pile full.
		// Otherwise the window to place it directly under (the last of its pile so far), and whether it lies there already:
		// exactly the pile so far over it, seen from the client itself (overlap is not transitive: a window can overlap the
		// one on top without overlapping the clients in between)
		public static (T Under, bool InPlace)? Pile<T>(Dictionary<T, List<T>> piles, T client, IReadOnlyList<T> above, Func<T, bool> canAnchor, int maxDepth)
		{
			if ((above.Count == 0) || !canAnchor(above[0]))
			{
				return null;
			}

			T top = above[0];
			if (!piles.TryGetValue(top, out List<T> pile))
			{
				pile = new List<T> { top };
				piles[top] = pile;
			}
			if (pile.Count > maxDepth)
			{
				return null;
			}

			bool inPlace = above.SequenceEqual(pile);
			T under = pile[pile.Count - 1];
			pile.Add(client);
			return (under, inPlace);
		}
	}
}
