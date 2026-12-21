namespace EveOPreview.Services
{
	// The two 25 ms timers, the stack timer here and HotkeyHold's check, are stopped while no window is previewed:
	// 80 wake-ups a second with no client open did nothing. Each starts again the moment a preview appears (AddClientView, ResumeVanished);
	// the refresh stops them once the last preview went and nothing they look after waits any more
	sealed partial class ThumbnailManager
	{
		// Between Start and Stop; and whether the stack timer runs now
		private bool _idleTimersRunning;
		private bool _stackTimerTicking;

		// The stack timer runs while a window is previewed, or while what its tick looks after still waits: a key or a pick waiting for the
		// mouse's release, a switch whose activation the client hasn't carried out, a minimize EVE-O posted or stopped waiting for, a
		// prewarmed client's restore being judged. HotkeyHold is told whether a window is previewed (its own rules: PreviewsShown)
		private void SyncIdleTimers()
		{
			bool previews = this._thumbnailViews.Count > 0;
			bool needed = this._idleTimersRunning && (previews || this._isWaitingForMouseRelease || this._activationPending.IsPending
				|| (this._lateMinimizes.Count > 0) || (this._postedMinimizes.Count > 0) || this._prewarmSteal.IsJudging);
			if (needed != this._stackTimerTicking)
			{
				this._stackTimerTicking = needed;
				if (needed)
				{
					this._stackTimer.Start();
				}
				else
				{
					this._stackTimer.Stop();
				}
			}

			this._hotkeyHold.PreviewsShown(previews);
		}

		// Start: the timers follow the previews from now on
		private void StartIdleTimers()
		{
			this._idleTimersRunning = true;
			this.SyncIdleTimers();
		}

		// Stop: both timers stop, whatever is previewed
		private void StopIdleTimers()
		{
			this._idleTimersRunning = false;
			this.SyncIdleTimers();
		}
	}
}
