using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Services;
using EveOPreview.Services.Interop;

namespace EveOPreview.UI.Hotkeys
{
	// Holds a cycle-key switch back until the user's own mouse click has finished.
	// EVE fires buttons on mouse release; if the client loses focus before it has handled the release,
	// the click is lost. So when the cycle key is pressed while the left or the right button is still down (or
	// was released only a moment ago), the switch waits for the physical release plus a short settle time.
	// The right button counts as well: a right-click (EVE's menus) is lost the same way.
	// Only the button *state* is read (GetAsyncKeyState, as the OS reports it to every app); no input is
	// generated or sent, and nothing inside any client is touched.
	public sealed class MouseReleaseGate : IDisposable
	{


		private const int VK_LBUTTON = 0x01;
		private const int VK_RBUTTON = 0x02;
		// How often the poller looks at the buttons. A click lasts tens of ms and the settle time is 20 ms, so 4 ms is fine
		private const int POLL_MS = 4;
		// How often a wait for the release looks again
		private const int WAIT_POLL_MS = 1;
		// The 1 ms timer period is held while a button or key is down or a switch waits for a release, and for this long
		// after; idle, the system's own period is back (see TimerPeriodHold)
		private const long IDLE_MS = 500;

		internal static IClock Clock;

		private readonly IClock _clock;
		private readonly TimerPeriodHold _timerPeriod;
		private volatile bool _disposed;
		private int _waiters;
		private long _lastActiveMs = -100_000;
		private bool _wasDown;
		private long _lastReleaseMs = -100_000;
		private volatile bool _pollerSeesDown;

		// Unminimize next in cycle's steal guard (PrewarmStealGuard): when a mouse button or the Alt or Windows key was last
		// seen down, and when one of them last went down (a press), so a change of the foreground the user made (a click,
		// Alt+Tab, the taskbar, Win+Tab) is told apart from one they didn't, and a new press from a key or button held since
		// before (a cycle key's modifier). Only the key state is read, as for the button above, and only while
		// WatchActivationInput is on (the setting is on, or the guard has a switch's superseded restore armed)
		private static readonly int[] ActivationInputKeys = { 0x01, 0x02, 0x04, 0x05, 0x06, 0x12, 0x5B, 0x5C };
		public volatile bool WatchActivationInput;
		private long _lastActivationInputTicks;
		private long _lastActivationPressTicks;
		// The poller's own: which of ActivationInputKeys were down at its last look (one bit each)
		private int _activationInputDown;

		public MouseReleaseGate(IClock clock, bool pollThread)
			: this(clock, pollThread, pollThread ? TimerPeriodHold.ForSystem() : new TimerPeriodHold(null, null))
		{
		}

		internal MouseReleaseGate(IClock clock, bool pollThread, TimerPeriodHold timerPeriod)
		{
			this._clock = clock;
			Clock = clock;
			this._timerPeriod = timerPeriod;

			if (pollThread)
			{
				var poller = new Thread(this.Poll) { IsBackground = true, Name = "MouseReleaseGate" };
				poller.Start();
			}
		}

		// Ends the poller and gives the timer period back
		public void Dispose()
		{
			this._disposed = true;
			this._timerPeriod.Release();
		}

		// GetAsyncKeyState reports physical buttons. Left or right down (so swapped buttons need no special case); with
		// both down, the click is over only when both are up
		public static bool IsClickButtonDown()
		{
			return ((User32NativeMethods.GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0) || ((User32NativeMethods.GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0);
		}

		internal void PollOnce()
		{
			bool down = IsClickButtonDown();
			if (this._wasDown && !down)
			{
				Interlocked.Exchange(ref this._lastReleaseMs, this._clock.Milliseconds);
			}
			this._pollerSeesDown = down;
			this._wasDown = down;
			this.PollActivationInput();
		}

		// Remembers when the button last came up, so a key press shortly after a release can wait out the rest.
		private void Poll()
		{
			try
			{
				this._wasDown = IsClickButtonDown();
				while (!this._disposed)
				{
					this.PollStep();
					Thread.Sleep(POLL_MS);
				}
			}
			finally
			{
				this._timerPeriod.Release();
			}
		}

		// One look, and the timer period to go with it: the 1 ms period (so the sleeps and delays here really run at about
		// 1 ms, the default tick is 15.6 ms) is held while something is down or a wait is running, and ended once all has
		// been quiet for IDLE_MS. The poller finds the next press at the system's own pace, within a tick, and goes back
		// to the fine pace from then on
		internal void PollStep()
		{
			this.PollOnce();

			long now = this._clock.Milliseconds;
			if (this._pollerSeesDown || (this._activationInputDown != 0) || (Volatile.Read(ref this._waiters) > 0))
			{
				this._lastActiveMs = now;
				this._timerPeriod.Acquire();
			}
			else if (now - this._lastActiveMs >= IDLE_MS)
			{
				this._timerPeriod.Release();
			}
		}

		// Which mouse buttons (left, right, middle, X1, X2), Alt and Windows keys are down, one bit each
		private static int ActivationInputDown()
		{
			int down = 0;
			for (int i = 0; i < MouseReleaseGate.ActivationInputKeys.Length; i++)
			{
				if ((User32NativeMethods.GetAsyncKeyState(MouseReleaseGate.ActivationInputKeys[i]) & 0x8000) != 0)
				{
					down |= 1 << i;
				}
			}
			return down;
		}

		// One look at those, while watched. A key or button down now that wasn't at the last look is a press. The press is
		// written before the time seen down, and ActivationInput reads them the other way round, so a press read is never
		// older than the time seen down it goes with
		private void PollActivationInput()
		{
			if (!this.WatchActivationInput)
			{
				this._activationInputDown = 0;
				return;
			}

			int down = MouseReleaseGate.ActivationInputDown();
			if (down != 0)
			{
				long ticks = this._clock.UtcNow.Ticks;
				if ((down & ~this._activationInputDown) != 0)
				{
					Interlocked.Exchange(ref this._lastActivationPressTicks, ticks);
				}
				Interlocked.Exchange(ref this._lastActivationInputTicks, ticks);
			}
			this._activationInputDown = down;
		}

		// When one of those was last seen down, and when one last went down (UTC; null if never while watched)
		public (DateTime? LastDown, DateTime? LastPress) ActivationInput
		{
			get
			{
				long down = Interlocked.Read(ref this._lastActivationInputTicks);
				long press = Interlocked.Read(ref this._lastActivationPressTicks);
				return (MouseReleaseGate.Utc(down), MouseReleaseGate.Utc(press));
			}
		}

		private static DateTime? Utc(long ticks)
		{
			return (ticks == 0) ? (DateTime?)null : new DateTime(ticks, DateTimeKind.Utc);
		}

		// 0 while the button is (or, per the poller, was just) down; otherwise ms since the last release.
		public long MsSinceRelease()
		{
			if (this._pollerSeesDown || IsClickButtonDown())
			{
				return 0;
			}
			return this._clock.Milliseconds - Interlocked.Read(ref this._lastReleaseMs);
		}

		public bool IsSafeToSwitch(int settleMs)
		{
			return this.MsSinceRelease() >= settleMs;
		}

		// Completes once the button has been up for settleMs, or after maxWaitMs (e.g. a drag) at the latest.
		// Returns true if it gave up waiting. Completes synchronously when it is already safe, so an
		// ordinary key press switches exactly as fast as before.
		public async Task<bool> WaitUntilSafeAsync(int settleMs, int maxWaitMs)
		{
			if (this.IsSafeToSwitch(settleMs))
			{
				return false;
			}

			// The delays below should run at 1 ms from the first one on, so the period is held before the poller sees the press
			Interlocked.Increment(ref this._waiters);
			this._timerPeriod.Acquire();
			try
			{
				long startMs = this._clock.Milliseconds;
				while (!this.IsSafeToSwitch(settleMs))
				{
					if (this._clock.Milliseconds - startMs >= maxWaitMs)
					{
						return true;
					}
					await this._clock.Delay(WAIT_POLL_MS);
				}
				return false;
			}
			finally
			{
				Interlocked.Decrement(ref this._waiters);
			}
		}
	}
}
