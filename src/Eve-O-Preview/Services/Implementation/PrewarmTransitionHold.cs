using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// A window's transitions held off for a restore or minimize posted by the prewarm (see ClientTransitions.HoldOff):
	// done HOLD_MS after the window was seen in the target state, or TIMEOUT_MS after the hold (re)started. A minimize
	// posted while an earlier restore of the prewarm was not carried out yet (the window still minimized) is carried out
	// after that restore, so the window has to be seen restored first and then minimized again.
	struct PrewarmTransitionHold
	{
		public const int HOLD_MS = 1000;
		public const int TIMEOUT_MS = 15_000;

		public bool Minimize;
		public bool RestoreFirst;
		public DateTime Since;
		public DateTime? Reached;

		// The hold for a restore (minimize false) or minimize about to be posted; current is the window's hold so far, if
		// any, and isMinimized the window's state now, before the new one is posted. restorePending: a restore of the
		// prewarm has not been seen carried out, even if its own hold is over (it timed out)
		public static PrewarmTransitionHold Next(PrewarmTransitionHold? current, bool minimize, bool isMinimized, DateTime now, bool restorePending = false)
		{
			bool restoreFirst = false;
			if (minimize)
			{
				// Still minimized with a restore to come: that restore is carried out first
				restoreFirst = isMinimized && (restorePending || (current.HasValue && !current.Value.Minimize && !current.Value.Reached.HasValue));
				// A minimize hold still waiting for its restore keeps waiting
				restoreFirst |= current.HasValue && current.Value.Minimize && current.Value.RestoreFirst;
			}

			return new PrewarmTransitionHold { Minimize = minimize, RestoreFirst = restoreFirst, Since = now, Reached = null };
		}

		// One look at the window; true once the hold is done
		public bool Step(bool isMinimized, DateTime now)
		{
			if (this.RestoreFirst)
			{
				if (!isMinimized)
				{
					this.RestoreFirst = false;
				}
			}
			else if (!this.Reached.HasValue && (isMinimized == this.Minimize))
			{
				this.Reached = now;
			}

			return (this.Reached.HasValue && ((now - this.Reached.Value).TotalMilliseconds >= PrewarmTransitionHold.HOLD_MS))
				|| ((now - this.Since).TotalMilliseconds >= PrewarmTransitionHold.TIMEOUT_MS);
		}
	}
}
