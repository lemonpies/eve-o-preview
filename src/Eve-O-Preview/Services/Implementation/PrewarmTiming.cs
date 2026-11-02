using System;

namespace EveOPreview.Services
{
	// When the next prewarm may start after a switch. A switch that had to restore the new client (it was minimized when
	// the switch began: every miss) is followed by EVE's first frame after the restore, about 486 ms with the client's
	// message queue blocked. EVE-O can't see that frame, so a fixed allowance is waited out before the settle time; a
	// restore of the next client meanwhile would compete with it. A switch that landed on a client already up (a hit): the
	// next prewarm starts AFTER_HIT_MS after it. A client restored ahead and still in its first frame can't take the
	// foreground (its queue is blocked), and the prewarm starts only once the new client is in front, so the next restore
	// never overlaps that first frame; no further wait is added for it (the 500 ms first-frame wait after a hit made fast
	// cycling slower press by press).
	static class PrewarmTiming
	{
		// Settle time after a miss (cut from 400 ms to 100 ms / review P3-01 to allow hits during dense cycling)
		public const int SETTLE_MS = 100;
		public const int FIRST_FRAME_MS = 500;
		public const int AFTER_HIT_MS = 50;

		public static int FirstFrameAllowanceMs(bool frontWasMinimized)
		{
			return frontWasMinimized ? PrewarmTiming.FIRST_FRAME_MS : 0;
		}

		// The wait after the first-frame allowance (a miss) or after the switch (a hit)
		public static int SettleMs(bool frontWasMinimized)
		{
			return frontWasMinimized ? PrewarmTiming.SETTLE_MS : PrewarmTiming.AFTER_HIT_MS;
		}

		// unusedFrontFirstFrameDue: no longer read. Kept only because ThumbnailManager.PrewarmLooks.cs, outside that
		// task's paths, still passes null for it; a follow-up drops it there and here.
		public static DateTime EarliestPrewarm(DateTime switchAt, bool frontWasMinimized, DateTime? unusedFrontFirstFrameDue = null)
		{
			int settle = PrewarmTiming.SettleMs(frontWasMinimized);
			return switchAt.AddMilliseconds(PrewarmTiming.FirstFrameAllowanceMs(frontWasMinimized) + settle);
		}
	}
}
