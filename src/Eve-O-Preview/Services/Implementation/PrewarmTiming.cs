using System;

namespace EveOPreview.Services
{
	// When the next prewarm may start after a switch. A switch that had to restore the new client (it was minimized when
	// the switch began: every miss) is followed by EVE's first frame after the restore, about 486 ms with the client's
	// message queue blocked. EVE-O can't see that frame, so a fixed allowance is waited out before the settle time; a
	// restore of the next client meanwhile would compete with it.
	// A switch that landed on a client already up and past its first frame (a hit) has nothing to compete with: the new
	// client was drawing already. The next prewarm starts AFTER_HIT_MS after it. A client restored ahead whose restore was
	// seen carried out less than FIRST_FRAME_MS before is still in its first frame: then not before that allowance is over.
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

		public static int SettleMs(bool frontWasMinimized, int missSettleMs)
		{
			return frontWasMinimized ? missSettleMs : PrewarmTiming.AFTER_HIT_MS;
		}

		// frontFirstFrameDue (a hit only): when the new client's own first frame after the prewarm's restore is over, if that
		// restore was seen carried out; null if not restored by the prewarm.
		// missSettleMs: optional override for the post-miss settle time (defaults to SETTLE_MS = 100 ms).
		public static DateTime EarliestPrewarm(DateTime switchAt, bool frontWasMinimized, DateTime? frontFirstFrameDue = null, int? missSettleMs = null)
		{
			int settle = missSettleMs.HasValue ? PrewarmTiming.SettleMs(frontWasMinimized, missSettleMs.Value) : PrewarmTiming.SettleMs(frontWasMinimized);
			DateTime earliest = switchAt.AddMilliseconds(PrewarmTiming.FirstFrameAllowanceMs(frontWasMinimized) + settle);
			if (!frontWasMinimized && frontFirstFrameDue.HasValue && (frontFirstFrameDue.Value > earliest))
			{
				earliest = frontFirstFrameDue.Value;
			}
			return earliest;
		}
	}
}
