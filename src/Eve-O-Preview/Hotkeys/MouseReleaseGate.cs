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
	public sealed class MouseReleaseGate
	{


		private const int VK_LBUTTON = 0x01;
		private const int VK_RBUTTON = 0x02;
		private const int POLL_MS = 1;

		internal static IClock Clock;

		private readonly IClock _clock;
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
		{
			this._clock = clock;
			Clock = clock;

			if (pollThread)
			{
				// 1 ms timer precision so the poller and delays really run at ~1 ms (default tick is 15.6 ms).
				WinmmNativeMethods.timeBeginPeriod(1);

				var poller = new Thread(this.Poll) { IsBackground = true, Name = "MouseReleaseGate" };
				poller.Start();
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
			this._wasDown = IsClickButtonDown();
			while (true)
			{
				this.PollOnce();
				Thread.Sleep(POLL_MS);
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
			long startMs = this._clock.Milliseconds;
			while (!this.IsSafeToSwitch(settleMs))
			{
				if (this._clock.Milliseconds - startMs >= maxWaitMs)
				{
					return true;
				}
				await this._clock.Delay(POLL_MS);
			}
			return false;
		}
	}

	// A CSV file next to the exe, written on a background thread so a slow disk never delays the caller.
	sealed class CsvLog
	{
		internal static Action<string, string> Sink { get; set; }

		internal const long DefaultMaxLogBytes = 10 * 1024 * 1024; // 10 MB

		private readonly string _fileName;
		private readonly string _path;
		private readonly BlockingCollection<string> _lines = new BlockingCollection<string>();

		public CsvLog(string fileName, string header, string threadName)
			: this(fileName, header, threadName, DefaultMaxLogBytes)
		{
		}

		internal CsvLog(string fileName, string header, string threadName, long maxBytes)
		{
			this._fileName = fileName;
			this._path = Path.IsPathRooted(fileName) ? fileName : Path.Combine(AppContext.BaseDirectory, fileName);
			if (Sink != null)
			{
				return;
			}
			var writer = new Thread(() =>
			{
				EnsureLogCapped(this._path, header, maxBytes);

				foreach (string line in this._lines.GetConsumingEnumerable())
				{
					try
					{
						if (!File.Exists(this._path))
						{
							File.WriteAllText(this._path, header + Environment.NewLine);
						}
						File.AppendAllText(this._path, line + Environment.NewLine);
					}
					catch (IOException)
					{
						// Logging is diagnostic only.
					}
				}
			}) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = threadName };
			writer.Start();
		}

		internal static void EnsureLogCapped(string path, string header, long maxBytes = DefaultMaxLogBytes)
		{
			try
			{
				if (!File.Exists(path))
				{
					return;
				}

				var fileInfo = new FileInfo(path);
				if (fileInfo.Length > maxBytes)
				{
					string oldPath = Path.ChangeExtension(path, null) + ".old.csv";
					if (File.Exists(oldPath))
					{
						File.Delete(oldPath);
					}
					File.Move(path, oldPath);
					File.WriteAllText(path, header + Environment.NewLine);
					return;
				}

				// A file written with other columns is moved aside, so every file has one header
				if (File.ReadLines(path).FirstOrDefault() != header)
				{
					File.Move(path, Path.ChangeExtension(path, null) + ".before-" + (MouseReleaseGate.Clock?.Now ?? DateTime.Now).ToString("yyyyMMdd-HHmmss") + ".csv");
				}
			}
			catch (IOException)
			{
			}
		}

		public void Write(string line)
		{
			var sink = Sink;
			if (sink != null)
			{
				sink(this._fileName, line);
				return;
			}
			this._lines.Add(line);
		}

		public static string Quote(string s)
		{
			return "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
		}
	}

	// One CSV line per cycle-key press.
	static class CycleLog
	{
		private static readonly CsvLog Log = new CsvLog("EVE-O-Preview-cycle.csv",
			"key_time,switch_time,button_down_at_key,ms_since_release_at_key,waited_ms,timed_out,presses,from,to,foreground_refused,stack,outcome", "CycleLog");

		public static void Write(string line)
		{
			Log.Write(line);
		}

		public static string Quote(string s)
		{
			return CsvLog.Quote(s);
		}
	}
}
