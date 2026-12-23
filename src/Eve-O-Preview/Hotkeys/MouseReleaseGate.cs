using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Services;
using EveOPreview.Services.Interop;

namespace EveOPreview.UI.Hotkeys
{
	// Holds a cycle-key switch back until the user's own mouse click has finished. EVE fires buttons on mouse
	// release; if the client loses focus before it has handled the release, the click is lost. So when the cycle
	// key is pressed while the left or the right button is still down (was released only a moment ago), the
	// switch waits for the physical release plus a short settle time. The right button counts as well: a
	// right-click (EVE's menus) is lost the same way. Only the button *state* is read (GetAsyncKeyState, as the
	// OS reports it to every app); no input is generated or sent, and nothing inside any client is touched.
	public sealed class MouseReleaseGate : IDisposable
	{

		private const int VK_LBUTTON = 0x01;
		private const int VK_RBUTTON = 0x02;
		// How often the poller looks at the buttons. At 16 ms, idle wakeups drop from ~250/s to ~62/s.
		// A whole click shorter than 16 ms can fall between two polls. A release the poller sees is timed at its look, up to
		// 16 ms late (the switch waits a little longer, never shorter); a key's own look and a wait's looks time it sooner
		// (LookAtButtons)
		private const int POLL_MS = 16;
		// How often a wait for the release looks again: a release during a wait is timed to about 1 ms
		private const int WAIT_POLL_MS = 1;

		private readonly IClock _clock;
		private volatile bool _disposed;
		private int _periodBegun;
		private readonly bool _pollThread;
		// Pause and Resume, and where a paused poller waits
		private readonly object _pauseLock = new object();
		private bool _paused;
		// The looks at the buttons come from the poller thread and the UI thread (a key's check, a wait): each look reads the
		// buttons and the clock and updates the two fields below under this lock, so the looks are ordered and a look read
		// before a later one never lands after it
		private readonly object _buttonsLock = new object();
		// The last look saw the left or the right button down
		private bool _seenDown;
		// When the first look that saw the buttons up after one saw a button down took place
		private long _lastReleaseMs = -100_000;

		// Unminimize next in cycle's steal guard (PrewarmStealGuard): when a mouse button or the Alt or Windows key was last
		// seen down, and when one of them last went down (a press), so a change of the foreground the user made (a click,
		// Alt+Tab, the taskbar, Win+Tab) is told apart from one they didn't, and a new press from a key or button held since
		// before (a cycle key's modifier). Only the key state is read, as for the button above, and only while
		// WatchActivationInput is on (the setting is on, or the guard has a switch's superseded restore armed)
		private static readonly int[] ActivationInputKeys = { 0x01, 0x02, 0x04, 0x05, 0x06, 0x12, 0x5B, 0x5C };
		// Tab and Esc count only while Alt is down: Alt+Tab and Alt+Esc with Alt held since a cycle key switch windows, and
		// only their own press tells that apart from the held Alt
		private static readonly int[] AltSwitchKeys = { 0x09, 0x1B };
		private const int VK_MENU = 0x12;
		// Written by the UI thread (ThumbnailManager) and read by the background poller thread; volatile requires a field (CA1051)
		public volatile bool WatchActivationInput;
		private long _lastActivationInputTicks;
		private long _lastActivationPressTicks;
		// The poller's own: which of ActivationInputKeys were down at its last look (one bit each)
		private int _activationInputDown;

		public MouseReleaseGate(IClock clock, bool pollThread)
		{
			this._clock = clock;
			this._pollThread = pollThread;

			if (pollThread)
			{
				this.BeginPeriod();

				var poller = new Thread(this.Poll) { IsBackground = true, Name = "MouseReleaseGate" };
				poller.Start();
			}
		}

		public bool IsPaused
		{
			get
			{
				lock (this._pauseLock)
				{
					return this._paused;
				}
			}
		}

		// Parks the poller and gives the timer period back, while there is no client to switch (ThumbnailManager.IdleTimers.cs).
		// A key's check and a wait still take their own looks
		public void Pause()
		{
			lock (this._pauseLock)
			{
				if (this._paused || this._disposed)
				{
					return;
				}

				this._paused = true;
				this.EndPeriod();
			}
		}

		public void Resume()
		{
			lock (this._pauseLock)
			{
				if (!this._paused || this._disposed)
				{
					return;
				}

				this._paused = false;
				if (this._pollThread)
				{
					this.BeginPeriod();
				}
				Monitor.PulseAll(this._pauseLock);
			}
		}

		// Ends the poller and gives the timer period back
		public void Dispose()
		{
			lock (this._pauseLock)
			{
				this._disposed = true;
				this.EndPeriod();
				Monitor.PulseAll(this._pauseLock);
			}
		}

		// 1 ms timer precision so the poller and delays really run at ~1 ms (default tick is 15.6 ms). Kept while not paused:
		// the timers and delays of the other parts (the stack timer, the prewarm polls, the hotkey hold) are tuned to it
		private void BeginPeriod()
		{
			if (Interlocked.Exchange(ref this._periodBegun, 1) == 0)
			{
				WinmmNativeMethods.timeBeginPeriod(1);
			}
		}

		private void EndPeriod()
		{
			if (Interlocked.Exchange(ref this._periodBegun, 0) == 1)
			{
				WinmmNativeMethods.timeEndPeriod(1);
			}
		}

		// GetAsyncKeyState reports physical buttons. Left or right down (so swapped buttons need no special case); with
		// both down, the click is over only when both are up
		public static bool IsClickButtonDown()
		{
			return ((User32NativeMethods.GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0) || ((User32NativeMethods.GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0);
		}

		internal void PollOnce()
		{
			lock (this._buttonsLock)
			{
				this.LookAtButtons();
			}
			this.PollActivationInput();
		}

		// One look at the buttons, by the poller, a key's check or a wait; the caller holds _buttonsLock. The first look that
		// sees them up after one saw a button down times the release, so whichever looks first, the 16 ms poll or a 1 ms look
		// of a wait, sets it, and a later look doesn't move it. Returns whether a button is down and the time of the look
		private (bool Down, long NowMs) LookAtButtons()
		{
			bool down = IsClickButtonDown();
			long nowMs = this._clock.Milliseconds;
			if (this._seenDown && !down)
			{
				this._lastReleaseMs = nowMs;
			}
			this._seenDown = down;
			return (down, nowMs);
		}

		// Remembers when the button last came up, so a key press shortly after a release can wait out the rest.
		private void Poll()
		{
			try
			{
				while (!this._disposed)
				{
					lock (this._pauseLock)
					{
						while (this._paused && !this._disposed)
						{
							Monitor.Wait(this._pauseLock);
						}
					}
					if (this._disposed)
					{
						break;
					}

					this.PollOnce();
					this._clock.Sleep(POLL_MS);
				}
			}
			finally
			{
				this.EndPeriod();
			}
		}

		// Which mouse buttons (left, right, middle, X1, X2), Alt and Windows keys are down, and with Alt also Tab and Esc, one
		// bit each
		private static int ActivationInputDown()
		{
			int down = MouseReleaseGate.Down(MouseReleaseGate.ActivationInputKeys);
			if ((User32NativeMethods.GetAsyncKeyState(MouseReleaseGate.VK_MENU) & 0x8000) != 0)
			{
				down |= MouseReleaseGate.Down(MouseReleaseGate.AltSwitchKeys) << MouseReleaseGate.ActivationInputKeys.Length;
			}
			return down;
		}

		private static int Down(int[] keys)
		{
			int down = 0;
			for (int i = 0; i < keys.Length; i++)
			{
				if ((User32NativeMethods.GetAsyncKeyState(keys[i]) & 0x8000) != 0)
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

		// 0 while a button is down; otherwise ms since the last release. Each call is a look of its own (LookAtButtons): a wait calls it every 1 ms, so a
		// release during the wait is timed to about 1 ms. A release no look has seen yet (the poller's last look saw the button down, this one sees it
		// up) happened between that look and this one, one poll (16 ms, more on a busy PC) ago at most; it is timed at this look, the bound that never
		// makes a wait shorter than the settle time after the real release. So a key in that gap waits the settle time from the key, not until the next
		// poll plus the settle time
		public long MsSinceRelease()
		{
			lock (this._buttonsLock)
			{
				var look = this.LookAtButtons();
				if (look.Down)
				{
					return 0;
				}
				return look.NowMs - this._lastReleaseMs;
			}
		}

		public bool IsSafeToSwitch(int settleMs)
		{
			return this.MsSinceRelease() >= settleMs;
		}

		// Completes once the button has been up for settleMs, or after maxWaitMs (e.g. a drag) at the latest.
		// Returns true if it gave up waiting. Completes synchronously when it is already safe, so an
		// ordinary key press switches exactly as fast as before. pollMs: how often it looks again (0: WAIT_POLL_MS); a longer
		// step ends the wait up to that much later, never sooner
		public async Task<bool> WaitUntilSafeAsync(int settleMs, int maxWaitMs, int pollMs = 0)
		{
			long startMs = this._clock.Milliseconds;
			while (!this.IsSafeToSwitch(settleMs))
			{
				if (this._clock.Milliseconds - startMs >= maxWaitMs)
				{
					return true;
				}
				await this._clock.Delay((pollMs > 0) ? pollMs : WAIT_POLL_MS);
			}
			return false;
		}
	}
}
