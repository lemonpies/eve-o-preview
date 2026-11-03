using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;

namespace EveOPreview.Services
{
	sealed partial class ThumbnailManager
	{
		// The follow at a key (FollowForegroundAtKey) on a client in front whose minimize EVE-O still has pending: held off,
		// so the key goes on from EVE-O's active client, while LateMinimizes.HoldsAtKey says so: not for a minimize posted to
		// a window that was minimized already once LateMinimizes.KEY_HOLD_MINIMIZED_MS have passed, nor once the user clicked
		// since the minimize was asked (row 4: before, the key went on from the client EVE-O had switched to, and nothing in
		// the logs showed it). Logged each time it holds a key off
		private bool MinimizeHoldsAtKey(IntPtr foreground, string via)
		{
			if (foreground == IntPtr.Zero)
			{
				return false;
			}

			DateTime now = this._clock.UtcNow;
			DateTime? lastRelease = this.LastClickRelease(now);
			DateTime? lastPress = this._mouseReleaseGate.ActivationInput.LastPress;
			string minimize = ((this._postedMinimizes.Count > 0) && this._postedMinimizes.HoldsAtKey(foreground, now, lastRelease, lastPress)) ? "posted"
				: ((this._lateMinimizes.Count > 0) && this._lateMinimizes.HoldsAtKey(foreground, now, lastRelease, lastPress)) ? "late" : null;
			if (minimize == null)
			{
				return false;
			}

			this.WritePrewarmLog(this._thumbnailViews.TryGetValue(foreground, out IThumbnailView held) ? held.Title : "", "skip", "minimize pending",
				"via=" + via + " minimize=" + minimize + " front=" + this._activeClient.Title);
			return true;
		}

		// When the left or the right button last came up (the release gate's look, MsSinceRelease); null while one is down
		private DateTime? LastClickRelease(DateTime now)
		{
			if (MouseReleaseGate.IsClickButtonDown())
			{
				return null;
			}
			return now.AddMilliseconds(-this._mouseReleaseGate.MsSinceRelease());
		}

		// At a minimize EVE-O records as pending: both click buttons up, so a release after it ends the hold at a key; with
		// one down, only a release after a press since (LateMinimizes.Sent's buttonsUpAtAsk)
		private static bool ClickButtonsUp()
		{
			return !MouseReleaseGate.IsClickButtonDown();
		}
	}
}
