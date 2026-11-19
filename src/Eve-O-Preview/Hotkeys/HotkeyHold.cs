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
	// RegisterHotKey takes a hotkey's key away from the window in front, so a hotkey that is off is unregistered
	// beforehand (held back, see HotkeyHandler.Hold) and its key reaches that window untouched; it is registered again
	// once it may act (a mouse-button hotkey stays with MouseHotkeyHook, which lets its button through meanwhile). The
	// window in front is checked every 25 ms, and again when a hotkey is pressed: a key pressed in
	// the moment before the check caught up is still taken, but does nothing (EVE-O sends no input, so it can't hand the
	// key on). The caret is the Windows caret of the window's thread (GetGUIThreadInfo). EVE draws its own text cursor
	// and shows no Windows caret, so CaretDisable only sees text boxes outside EVE. Only window state is read; nothing
	// inside any client is touched.
	sealed class HotkeyHold
	{
		private const int CHECK_MS = 25;
		private const int CLASH_RETRY_TICKS = 2000 / HotkeyHold.CHECK_MS;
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
		// A client's window title by its process id; null for any other process
		private readonly Func<int, string> _clientTitle;
		private readonly int _processId = Environment.ProcessId;
		private readonly IUiTimer _timer;
		private int _clashRetryTicks;

		// GlobalDisable, and the checks that are on: the modes that may be in force
		private HotkeyDisableMode _on;
		// The modes in force
		private HotkeyDisableMode _held;
		private HotkeyDisableMode _loggedOn;

		public HotkeyHold(Func<int, string> clientTitle, IPlatform platform)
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
			if (++this._clashRetryTicks >= HotkeyHold.CLASH_RETRY_TICKS)
			{
				this._clashRetryTicks = 0;
				HotkeyHandler.RetryClashed();
			}

			this.Update();
		}

		// The settings: CaretDisable and ContextualDisable on or off. Without a toggle-hotkeys hotkey nothing could turn the
		// hotkeys on again, so GlobalDisable ends
		public void Configure(bool caretDisable, bool contextualDisable, bool hasGlobalToggle)
		{
			this.Set(HotkeyDisableMode.CaretDisable, caretDisable);
			this.Set(HotkeyDisableMode.ContextualDisable, contextualDisable);

			if (!hasGlobalToggle)
			{
				this.Set(HotkeyDisableMode.GlobalDisable, false);
			}

			this.Update();
		}

		public void Start()
		{
			this._timer.Start();
		}

		public void Stop()
		{
			this._timer.Stop();
		}

		// The toggle-hotkeys hotkey turned the hotkeys off
		public bool IsToggledOff => this._held.HasFlag(HotkeyDisableMode.GlobalDisable);

		// IsToggledOff changed (its new value): raised from Update, the one place it changes, so the toggle-hotkeys hotkey, a
		// profile without one (Configure) and a check at a key press all reach it. The manager marks the previews with it
		// (ThumbnailManager.OnHotkeysToggledOff); a presenter can listen too
		public event Action<bool> ToggledOffChanged;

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

		private void Update()
		{
			HotkeyDisableMode held = this._on & HotkeyDisableMode.GlobalDisable;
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
					string client = ((int)processId == this._processId) ? "EVE-O" : this._clientTitle((int)processId);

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

			bool toggledOffChanged = (held & HotkeyDisableMode.GlobalDisable) != (this._held & HotkeyDisableMode.GlobalDisable);
			if (held != this._held)
			{
				this._held = held;
				HotkeyHandler.Hold(held);
			}

			this._loggedOn = this._on;
			string why = string.Join("+", new[] {
				held.HasFlag(HotkeyDisableMode.GlobalDisable) ? "toggled off" : null,
				held.HasFlag(HotkeyDisableMode.CaretDisable) ? "caret" : null,
				held.HasFlag(HotkeyDisableMode.ContextualDisable) ? "outside" : null }.Where(x => x != null));
			Log.Write(string.Join(",", _clock.Now.ToString("HH:mm:ss.fff"), (held != HotkeyDisableMode.None) ? "off" : "on", why,
				this._on.HasFlag(HotkeyDisableMode.CaretDisable) ? "on" : "off", this._on.HasFlag(HotkeyDisableMode.ContextualDisable) ? "on" : "off",
				CsvLog.Quote(inFront)));

			if (toggledOffChanged)
			{
				this.ToggledOffChanged?.Invoke(this.IsToggledOff);
			}
		}
	}
}
