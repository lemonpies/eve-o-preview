using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace EveOPreview.UI.Hotkeys
{
	// Holds a cycle-key switch back until the user's own mouse click has finished.
	// EVE fires buttons on mouse release; if the client loses focus before it has handled the release,
	// the click is lost. So when the cycle key is pressed while the primary button is still down (or was
	// released only a moment ago), the switch waits for the physical release plus a short settle time.
	// Only the button *state* is read (GetAsyncKeyState, as the OS reports it to every app); no input is
	// generated or sent, and nothing inside any client is touched.
	sealed class MouseReleaseGate
	{
		[DllImport("user32.dll")]
		private static extern short GetAsyncKeyState(int vKey);

		[DllImport("user32.dll")]
		private static extern int GetSystemMetrics(int nIndex);

		[DllImport("winmm.dll")]
		private static extern uint timeBeginPeriod(uint uPeriod);

		private const int VK_LBUTTON = 0x01;
		private const int VK_RBUTTON = 0x02;
		private const int SM_SWAPBUTTON = 23;
		private const int POLL_MS = 1;

		private readonly Stopwatch _clock = Stopwatch.StartNew();
		private long _lastReleaseMs = -100_000;
		private volatile bool _pollerSeesDown;

		public MouseReleaseGate()
		{
			// 1 ms timer precision so the poller and Task.Delay(1) really run at ~1 ms (default tick is 15.6 ms).
			timeBeginPeriod(1);

			var poller = new Thread(this.Poll) { IsBackground = true, Name = "MouseReleaseGate" };
			poller.Start();
		}

		// GetAsyncKeyState reports physical buttons; the primary (click) button is the right one when swapped.
		public static bool IsPrimaryButtonDown()
		{
			int vk = GetSystemMetrics(SM_SWAPBUTTON) != 0 ? VK_RBUTTON : VK_LBUTTON;
			return (GetAsyncKeyState(vk) & 0x8000) != 0;
		}

		// Remembers when the button last came up, so a key press shortly after a release can wait out the rest.
		private void Poll()
		{
			bool wasDown = IsPrimaryButtonDown();
			while (true)
			{
				bool down = IsPrimaryButtonDown();
				if (wasDown && !down)
				{
					Interlocked.Exchange(ref this._lastReleaseMs, this._clock.ElapsedMilliseconds);
				}
				this._pollerSeesDown = down;
				wasDown = down;
				Thread.Sleep(POLL_MS);
			}
		}

		// 0 while the button is (or, per the poller, was just) down; otherwise ms since the last release.
		public long MsSinceRelease()
		{
			if (this._pollerSeesDown || IsPrimaryButtonDown())
			{
				return 0;
			}
			return this._clock.ElapsedMilliseconds - Interlocked.Read(ref this._lastReleaseMs);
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
			var waited = Stopwatch.StartNew();
			while (!this.IsSafeToSwitch(settleMs))
			{
				if (waited.ElapsedMilliseconds >= maxWaitMs)
				{
					return true;
				}
				await Task.Delay(POLL_MS);
			}
			return false;
		}
	}

	// A CSV file next to the exe, written on a background thread so a slow disk never delays the caller.
	sealed class CsvLog
	{
		private readonly string _path;
		private readonly BlockingCollection<string> _lines = new BlockingCollection<string>();

		public CsvLog(string fileName, string header, string threadName)
		{
			this._path = Path.Combine(AppContext.BaseDirectory, fileName);
			var writer = new Thread(() =>
			{
				// A file written with other columns is moved aside, so every file has one header
				try
				{
					if (File.Exists(this._path) && (File.ReadLines(this._path).FirstOrDefault() != header))
					{
						File.Move(this._path, Path.ChangeExtension(this._path, null) + ".before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
					}
				}
				catch (IOException)
				{
				}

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

		public void Write(string line)
		{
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
			"key_time,switch_time,button_down_at_key,ms_since_release_at_key,waited_ms,timed_out,queued,from,to,foreground_refused,alt_tab_fallback_ok,stack", "CycleLog");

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
