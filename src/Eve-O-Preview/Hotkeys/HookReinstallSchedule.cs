namespace EveOPreview.UI.Hotkeys
{
	// When the hook thread reinstalls its hook (see MouseHotkeyHook). Windows removes a low-level hook without a word
	// when its callback once takes longer than LowLevelHooksTimeout (a blocking garbage collection can do that), and
	// every mouse hotkey would stay dead until the hotkeys are registered again. Nothing tells EVE-O, so the hook is
	// simply unhooked and hooked again every INTERVAL_MS. Not while a swallowed button is down (MouseButtonGate
	// .AnySwallowed): its up could come in the gap and reach a window alone. That is looked at again every RETRY_MS, and
	// a button still swallowed after SWALLOWED_STALE_MS counts as stale (its up went past a hook Windows had removed)
	// and no longer holds the reinstall back (nor does it at the next ones, until every button was seen up: it stays
	// stale in the gate, and the interval stays INTERVAL_MS); otherwise a hook lost in that moment would never come
	// back. A failed reinstall is tried again every RETRY_MS, swallowed button or not: with no hook there is no up to wait
	// for. No Windows calls, so the bookkeeping can be checked on its own
	sealed class HookReinstallSchedule
	{
		public const long INTERVAL_MS = 60_000;
		public const long RETRY_MS = 1_000;
		public const long SWALLOWED_STALE_MS = 60_000;
		// The hook thread's timer is set to the wait, and a tick can come a few ms before it is up; that still counts, or the
		// reinstall would wait for the next tick
		public const long TICK_SLACK_MS = 100;

		private long _dueMs;
		// Since when every look found a swallowed button down, or -1
		private long _swallowedSinceMs = -1;
		private bool _failing;
		// A swallowed button was judged stale (and reported), and no look since found every button up
		private bool _stale;

		public HookReinstallSchedule(long nowMs)
		{
			this._dueMs = nowMs + HookReinstallSchedule.INTERVAL_MS;
		}

		// A failed reinstall left the thread without a hook
		public bool Failing
		{
			get { return this._failing; }
		}

		// How long the hook thread's timer waits until it looks again
		public long CheckEveryMs
		{
			get { return (this._failing || (this._swallowedSinceMs >= 0)) ? HookReinstallSchedule.RETRY_MS : HookReinstallSchedule.INTERVAL_MS; }
		}

		// Whether to reinstall now. noteStale: it is only because a swallowed button has been down too long, for the first
		// time since every button was seen up (the button stays swallowed in the gate until it is pressed again, and is
		// stale for the reinstalls after that, which then go ahead without waiting)
		public bool IsDue(long nowMs, bool anySwallowed, out bool noteStale)
		{
			noteStale = false;
			if (nowMs + HookReinstallSchedule.TICK_SLACK_MS < this._dueMs)
			{
				return false;
			}

			if (!anySwallowed)
			{
				this._swallowedSinceMs = -1;
				this._stale = false;
				return true;
			}

			// No hook, so no up to wait for; or a button already judged stale
			if (this._failing || this._stale)
			{
				return true;
			}

			if (this._swallowedSinceMs < 0)
			{
				this._swallowedSinceMs = nowMs;
			}

			if (nowMs - this._swallowedSinceMs < HookReinstallSchedule.SWALLOWED_STALE_MS)
			{
				return false;
			}

			this._stale = true;
			noteStale = true;
			return true;
		}

		// After a reinstall: whether it hooked. Returns true when that is worth a log line: the first failure, or the
		// first success after failures
		public bool Done(long nowMs, bool hooked)
		{
			this._swallowedSinceMs = -1;
			this._dueMs = nowMs + (hooked ? HookReinstallSchedule.INTERVAL_MS : HookReinstallSchedule.RETRY_MS);
			bool changed = hooked == this._failing;
			this._failing = !hooked;
			return changed;
		}
	}
}
