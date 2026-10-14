using System;
using EveOPreview.Services.Implementation;

namespace EveOPreview.Services
{
	partial class ThumbnailManager
	{
		// After a hit: the one-shot timer set for the earliest prewarm (see PrewarmAfterHit)
		private void StartPrewarmAfterHitTimer()
		{
			this._prewarmAfterHitTimer.Stop();
			int waitMs = this._prewarmAfterHit.WaitMs(this._clock.UtcNow);
			if (waitMs > 0)
			{
				this._prewarmAfterHitTimer.Interval = TimeSpan.FromMilliseconds(waitMs);
				this._prewarmAfterHitTimer.Start();
			}
		}

		// No prewarm on the one-shot timer: a new key, the setting off, a profile switch, the client in front closed,
		// EVE-O closing. The regular checks go on
		private void CancelPrewarmAfterHit()
		{
			if (this._prewarmAfterHit.Armed || this._prewarmAfterHitTimer.IsEnabled)
			{
				this._prewarmAfterHit.Cancel();
				this._prewarmAfterHitTimer.Stop();
			}
		}

		// The one-shot timer after a hit: the regular check, run now (on the UI thread, as the stack timer's). Stopped at
		// the gates of a switch not settled yet: run again shortly (see PrewarmAfterHit)
		private void PrewarmAfterHitTick()
		{
			this._prewarmAfterHitTimer.Stop();
			switch (this._prewarmAfterHit.Fire(this._clock.UtcNow))
			{
				case PrewarmAfterHit.Tick.Early:
					// The system timer fired before the due time: never earlier than that
					this.StartPrewarmAfterHitTimer();
					break;
				case PrewarmAfterHit.Tick.Due:
					if (this.UpdatePrewarm(true) && this._prewarmAfterHit.NotSettled(this._clock.UtcNow).HasValue)
					{
						this.StartPrewarmAfterHitTimer();
					}
					break;
			}
		}
	}
}
