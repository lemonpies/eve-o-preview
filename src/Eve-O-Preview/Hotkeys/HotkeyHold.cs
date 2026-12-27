using EveOPreview.Services;
using EveOPreview.Services.Interop;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace EveOPreview.UI.Hotkeys
{
	// Turns EVE-O's hotkeys off while one of these modes is in force:
	//  - GlobalDisable: the toggle-hotkeys hotkey turned the other hotkeys off (off at launch; that hotkey stays on)
	//  - CaretDisable: a text caret shows in the window in front (a text box has the focus); a setting
	//  - ContextualDisable: the window in front belongs to neither a client nor EVE-O itself; a setting, off by default. The
	//    desktop and the taskbar (the explorer shell's windows, by class name) count as no window in front: the state stays as
	//    it was, so a hotkey after Minimize all, which leaves the desktop in front, acts as before it
	//  - Capturing: a key box of EVE-O's records a key (HotkeyCapture); every hotkey, the toggle-hotkeys one too, so the key reaches the box
	// RegisterHotKey takes a hotkey's key away from the window in front, so a hotkey that is off is unregistered
	// beforehand (held back, see HotkeyHandler.Hold) and its key reaches that window untouched; it is registered again
	// once it may act (a mouse-button hotkey stays with MouseHotkeyHook, which lets its button through meanwhile). The
	// window in front is checked every 25 ms while a window is previewed, less often while only a window mode or a clash keeps the check
	// running with none (CheckTimer), and again when a hotkey is pressed: a key pressed in
	// the moment before the check caught up is still taken, but does nothing (EVE-O sends no input, so it can't hand the
	// key on). The caret is the Windows caret of the window's thread (GetGUIThreadInfo). EVE draws its own text cursor
	// and shows no Windows caret, so CaretDisable only sees text boxes outside EVE. Only window state is read; nothing
	// inside any client is touched.
	sealed class HotkeyHold
	{
		private const int CHECK_MS = 25;
		// With no window previewed: a window mode alone is checked every 250 ms, a clashed hotkey alone only at its
		// retry, every 2 s whatever the interval
		private const int IDLE_WINDOW_CHECK_MS = 250;
		private const int CLASH_RETRY_MS = 2000;
		private const uint GUI_CARETBLINKING = 0x1;
		private const int CLASS_NAME_CHARS = 64;
		private const HotkeyDisableMode WINDOW_MODES = HotkeyDisableMode.CaretDisable | HotkeyDisableMode.ContextualDisable;

		private static readonly CsvLog Log = new CsvLog(DiagnosticLogs.Hotkeys,"time,hotkeys,why,typing_check,outside_check,in_front", "HotkeyLog");

		// A hotkey left unregistered, such as a profile hotkey (MainFormPresenter.SyncProfileHotkeys): hotkeys is
		// "not registered", why says which key, for what, and the reason; the checks and the window in front stay empty
		public static void LogNotRegistered(string hotkey, string what, string reason)
		{
			Log.Write(string.Join(",", (_clock?.Now ?? DateTime.Now).ToString("HH:mm:ss.fff"), "not registered", CsvLog.Quote(hotkey + " for " + what + ": " + reason), "", "", ""));
		}

		private static IClock _clock;
		// The name of the client whose window, of this process, is in front; null for any other window
		private readonly Func<IntPtr, int, string> _clientTitle;
		private readonly int _processId = Environment.ProcessId;
		private readonly IUiTimer _timer;
		// The check's interval now, and the time its ticks have counted since the last retry of the clashed hotkeys
		private int _intervalMs = HotkeyHold.CHECK_MS;
		private int _clashRetryElapsedMs;
		// Between Start and Stop; whether a window is previewed (PreviewsShown); and whether the check's timer runs now (CheckTimer)
		private bool _running;
		private bool _previewsShown = true;
		private bool _ticking;

		// GlobalDisable, and the checks that are on: the modes that may be in force
		private HotkeyDisableMode _on;
		// The modes in force
		private HotkeyDisableMode _held;
		private HotkeyDisableMode _loggedOn;

		public HotkeyHold(Func<IntPtr, int, string> clientTitle, IPlatform platform)
		{
			this._clientTitle = clientTitle;
			_clock = platform.Clock;

			this._timer = platform.CreateTimer();
			this._timer.Tick += (sender, e) => this.OnTimerTick();
			this._timer.Interval = TimeSpan.FromMilliseconds(HotkeyHold.CHECK_MS);

			HotkeyHandler.BeforePressed = this.Update;
		}

		private void OnTimerTick()
		{
			this._clashRetryElapsedMs += this._intervalMs;
			if (this._clashRetryElapsedMs >= HotkeyHold.CLASH_RETRY_MS)
			{
				this._clashRetryElapsedMs = 0;
				HotkeyHandler.RetryClashed();
			}

			this.Update();
		}

		// The settings: CaretDisable and ContextualDisable on or off. GlobalDisable stays as it is, also with no toggle-hotkeys hotkey: the
		// tray menu's Hotkeys on row turns the hotkeys on again, and a refresh of the hotkeys (an edit, a profile switch, a reload) leaves
		// the player's choice alone
		public void Configure(bool caretDisable, bool contextualDisable)
		{
			this.Set(HotkeyDisableMode.CaretDisable, caretDisable);
			this.Set(HotkeyDisableMode.ContextualDisable, contextualDisable);
			this.Update();
		}

		// Running, the hold also follows a key box's capture the moment it begins or ends (HotkeyCapture)
		public void Start()
		{
			HotkeyCapture.Changed = this.Update;
			this._running = true;
			// Keep ticking every 25 ms until the first PreviewsShown(false) from the first refresh sees 0 clients, preserving startup timing
			if (!this._ticking)
			{
				this._ticking = true;
				this._clashRetryElapsedMs = 0;
				this.SetInterval(HotkeyHold.CHECK_MS);
				this._timer.Start();
			}
		}

		public void Stop()
		{
			this._running = false;
			this.CheckTimer();
			if (HotkeyCapture.Changed == (Action)this.Update)
			{
				HotkeyCapture.Changed = null;
			}
		}

		// Whether a window is previewed (the manager tells it at every change): the check runs every 25 ms while one is, and starts or
		// speeds up at once with the first (ThumbnailManager.SyncIdleTimers)
		public void PreviewsShown(bool shown)
		{
			this._previewsShown = shown;
			this.CheckTimer();
		}

		// The check runs only while it has work: a window is previewed, a window mode is on (whether the
		// hotkeys are held then depends on the window in front, which only the check sees: a mode with no check would leave them held, or
		// let them take the keys typed, for as long as no client is open), or a hotkey another program held waits for its retry. With
		// none of these, nothing it reads can change: the toggle-hotkeys hotkey and a key box's capture tell the hold themselves. With no
		// window previewed it runs slower (CheckInterval), and back at 25 ms the moment a preview appears
		private void CheckTimer()
		{
			int interval = this.CheckInterval();
			bool needed = interval > 0;
			if (needed)
			{
				this.SetInterval(interval);
			}

			if (needed == this._ticking)
			{
				return;
			}

			this._ticking = needed;
			if (needed)
			{
				this._clashRetryElapsedMs = 0;
				this._timer.Start();
			}
			else
			{
				this._timer.Stop();
			}
		}

		// The check's interval in ms, 0 when it has no work: 25 while a window is previewed; with none, 250 while a window mode is on, and
		// the clash retry's 2 s while only a clashed hotkey waits
		private int CheckInterval()
		{
			if (!this._running)
			{
				return 0;
			}

			if (this._previewsShown)
			{
				return HotkeyHold.CHECK_MS;
			}

			if ((this._on & HotkeyHold.WINDOW_MODES) != HotkeyDisableMode.None)
			{
				return HotkeyHold.IDLE_WINDOW_CHECK_MS;
			}

			return HotkeyHandler.AnyClashed ? HotkeyHold.CLASH_RETRY_MS : 0;
		}

		// A new interval re-arms a running timer from now (a WinForms timer, and the simulator's timer alike), so it is set only when it changes
		private void SetInterval(int intervalMs)
		{
			if (intervalMs != this._intervalMs)
			{
				this._intervalMs = intervalMs;
				this._timer.Interval = TimeSpan.FromMilliseconds(intervalMs);
			}
		}

		// The toggle-hotkeys hotkey turned the hotkeys off
		public bool IsToggledOff => this._held.HasFlag(HotkeyDisableMode.GlobalDisable);

		// The toggle-hotkeys hotkey
		public void ToggleGlobal()
		{
			this.Set(HotkeyDisableMode.GlobalDisable, !this._on.HasFlag(HotkeyDisableMode.GlobalDisable));
			this.Update();
		}

		private void Set(HotkeyDisableMode mode, bool on)
		{
			this._on = on ? (this._on | mode) : (this._on & ~mode);
		}

		// The class names of the explorer shell's windows: the desktop (Progman, or the WorkerW it hands the wallpaper to) and the
		// taskbar of the main and of every other monitor. Read from the window in front when it is neither EVE-O's nor a client's
		private static bool IsShellWindow(IntPtr window)
		{
			StringBuilder name = new StringBuilder(HotkeyHold.CLASS_NAME_CHARS);
			if (User32NativeMethods.GetClassName(window, name, name.Capacity) == 0)
			{
				return false;
			}

			switch (name.ToString())
			{
				case "Progman":
				case "WorkerW":
				case "Shell_TrayWnd":
				case "Shell_SecondaryTrayWnd":
					return true;
				default:
					return false;
			}
		}

		// The modes in force looked at again, and the check's timer kept to what it has to watch (a mode switched on or off, a clash that
		// came or ended)
		private void Update()
		{
			this.Check();
			this.CheckTimer();
		}

		private void Check()
		{
			HotkeyDisableMode held = this._on & HotkeyDisableMode.GlobalDisable;
			if (HotkeyCapture.IsActive)
			{
				held |= HotkeyDisableMode.Capturing;
			}

			string inFront = "";

			if ((this._on & HotkeyHold.WINDOW_MODES) != HotkeyDisableMode.None)
			{
				IntPtr window = User32NativeMethods.GetForegroundWindow();
				if (window == IntPtr.Zero)
				{
					// A window is losing activation: nothing changes until the next one is in front
					held |= this._held & this._on & HotkeyHold.WINDOW_MODES;
				}
				else
				{
					uint thread = User32NativeMethods.GetWindowThreadProcessId(window, out uint processId);
					string client = ((int)processId == this._processId) ? "EVE-O" : this._clientTitle(window, (int)processId);

					// Neither EVE-O nor a client (so never an EVE window): the shell's desktop and taskbar leave the state as it is
					bool shell = this._on.HasFlag(HotkeyDisableMode.ContextualDisable) && (client == null) && HotkeyHold.IsShellWindow(window);
					if (shell)
					{
						held |= this._held & this._on & HotkeyHold.WINDOW_MODES;
					}
					else if (this._on.HasFlag(HotkeyDisableMode.ContextualDisable) && (client == null))
					{
						held |= HotkeyDisableMode.ContextualDisable;
					}

					User32NativeMethods.GUITHREADINFO info = new User32NativeMethods.GUITHREADINFO { cbSize = Marshal.SizeOf<User32NativeMethods.GUITHREADINFO>() };
					if (!shell && this._on.HasFlag(HotkeyDisableMode.CaretDisable) && User32NativeMethods.GetGUIThreadInfo(thread, ref info)
						&& ((info.flags & HotkeyHold.GUI_CARETBLINKING) != 0) && (info.hwndCaret != IntPtr.Zero))
					{
						held |= HotkeyDisableMode.CaretDisable;
					}

					inFront = client ?? (shell ? "desktop" : "another application");
				}
			}

			if ((held == this._held) && (this._on == this._loggedOn))
			{
				return;
			}

			if (held != this._held)
			{
				this._held = held;
				HotkeyHandler.Hold(held);
			}

			this._loggedOn = this._on;
			string why = string.Join("+", new[] {
				held.HasFlag(HotkeyDisableMode.GlobalDisable) ? "toggled off" : null,
				held.HasFlag(HotkeyDisableMode.CaretDisable) ? "caret" : null,
				held.HasFlag(HotkeyDisableMode.ContextualDisable) ? "outside" : null,
				held.HasFlag(HotkeyDisableMode.Capturing) ? "key box" : null }.Where(x => x != null));
			Log.Write(string.Join(",", _clock.Now.ToString("HH:mm:ss.fff"), (held != HotkeyDisableMode.None) ? "off" : "on", why,
				this._on.HasFlag(HotkeyDisableMode.CaretDisable) ? "on" : "off", this._on.HasFlag(HotkeyDisableMode.ContextualDisable) ? "on" : "off",
				CsvLog.Quote(inFront)));
		}
	}
}
