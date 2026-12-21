using System;
using System.Diagnostics;

namespace EveOPreview.View
{
	// The preview overlay's default clock (ThumbnailOverlay.Clock): the local time read once, at the first read, and from there the time the
	// Stopwatch counted, so it only moves forward. A change of the system clock (a time sync, a daylight saving step, the player's own)
	// moves no marker's end, fade or bleed pulse, as DateTime.Now would (sweep 2, perf R2)
	internal static class SteadyClock
	{
		private static readonly DateTime Anchor = DateTime.Now;
		private static readonly long AnchorTimestamp = Stopwatch.GetTimestamp();

		public static DateTime Now => SteadyClock.Anchor + Stopwatch.GetElapsedTime(SteadyClock.AnchorTimestamp);
	}
}
