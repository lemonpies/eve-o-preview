using EveOPreview.Services.Interop;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace EveOPreview.UI.Hotkeys
{
	// Turns EVE-O's hotkeys off while one of these modes is in force:
	//  - GlobalDisable: the toggle-hotkeys hotkey turned the other hotkeys off (off at launch)
	//  - CaretDisable: a text caret shows in the window in front (a text box has the focus)
	//  - ContextualDisable: the window in front belongs to neither a client nor EVE-O itself
	// CaretDisable and ContextualDisable are checks, on at launch as the profile says; each has a hotkey too, which turns
	// the check off and on until EVE-O restarts. GlobalDisable and ContextualDisable don't hold back their own hotkey, so
	// e.g. ContextualDisable can be turned off from a browser; CaretDisable does, so typing can't turn it off.
	// RegisterHotKey takes a hotkey's key away from the window in front, so a hotkey that is off is unregistered
	// beforehand (held back, see HotkeyHandler.Hold) and its key reaches that window untouched; it is registered again
	// once it may act. The window in front is checked every 25 ms, and again when a hotkey is
	// pressed: a key pressed in the moment before the check caught up is still taken, but does nothing (EVE-O sends no
	// input, so it can't hand the key on). The caret is the Windows caret of the window's thread (GetGUIThreadInfo); a
	// text box that draws its own cursor doesn't show one. Only window state is read; nothing inside any client is
	// touched.
	sealed class HotkeyHold
	{
		private const int CHECK_MS = 25;
		private const uint GUI_CARETBLINKING = 0x1;
		private const HotkeyDisableMode WINDOW_MODES = HotkeyDisableMode.CaretDisable | HotkeyDisableMode.ContextualDisable;

		[StructLayout(LayoutKind.Sequential)]
		private struct GUITHREADINFO
		{
			public int cbSize;
			public uint flags;
			public IntPtr hwndActive;
			public IntPtr hwndFocus;
			public IntPtr hwndCapture;
			public IntPtr hwndMenuOwner;
			public IntPtr hwndMoveSize;
			public IntPtr hwndCaret;
			public int caretLeft;
			public int caretTop;
			public int caretRight;
			public int caretBottom;
		}

		[DllImport("user32.dll")]
		private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO info);

		private static readonly CsvLog Log = new CsvLog("EVE-O-Preview-hotkeys.csv", "time,hotkeys,why,typing_check,outside_check,caret,in_front", "HotkeyLog");

		// A client's window title by its process id; null for any other process
		private readonly Func<int, string> _clientTitle;
		private readonly int _processId = Environment.ProcessId;
		private readonly DispatcherTimer _timer;

		// GlobalDisable, and the checks that are on: the modes that may be in force
		private HotkeyDisableMode _on;
		// The launch settings last applied (null before the first)
		private bool? _caretAtLaunch;
		private bool? _contextualAtLaunch;
		// The modes in force
		private HotkeyDisableMode _held;
		private HotkeyDisableMode _loggedOn;
		// The caret of the window in front as last logged: shown, hidden (created but not shown) or none, so the log shows
		// whether an application's text boxes use the Windows caret at all
		private string _loggedCaret = "";

		public HotkeyHold(Func<int, string> clientTitle)
		{
			this._clientTitle = clientTitle;

			this._timer = new DispatcherTimer();
			this._timer.Tick += (sender, e) => this.Update();
			this._timer.Interval = TimeSpan.FromMilliseconds(HotkeyHold.CHECK_MS);

			HotkeyHandler.BeforePressed = this.Update;
		}

		// At launch, and when a launch setting changes, the check follows the setting; its hotkey turns it off and on in
		// between. Without a toggle-hotkeys hotkey nothing could turn the hotkeys on again, so GlobalDisable ends
		public void Configure(bool caretAtLaunch, bool contextualAtLaunch, bool hasGlobalToggle)
		{
			if (caretAtLaunch != this._caretAtLaunch)
			{
				this._caretAtLaunch = caretAtLaunch;
				this.Set(HotkeyDisableMode.CaretDisable, caretAtLaunch);
			}

			if (contextualAtLaunch != this._contextualAtLaunch)
			{
				this._contextualAtLaunch = contextualAtLaunch;
				this.Set(HotkeyDisableMode.ContextualDisable, contextualAtLaunch);
			}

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

		// A mode's own hotkey
		public void Toggle(HotkeyDisableMode mode)
		{
			this.Set(mode, !this._on.HasFlag(mode));
			this.Update();
		}

		private void Set(HotkeyDisableMode mode, bool on)
		{
			this._on = on ? (this._on | mode) : (this._on & ~mode);
		}

		private void Update()
		{
			HotkeyDisableMode held = this._on & HotkeyDisableMode.GlobalDisable;
			string inFront = "";
			string caret = this._loggedCaret;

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

					if (this._on.HasFlag(HotkeyDisableMode.ContextualDisable) && (client == null))
					{
						held |= HotkeyDisableMode.ContextualDisable;
					}

					GUITHREADINFO info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
					caret = !GetGUIThreadInfo(thread, ref info) ? "unknown"
						: (info.hwndCaret == IntPtr.Zero) ? "none"
						: ((info.flags & HotkeyHold.GUI_CARETBLINKING) != 0) ? "shown" : "hidden";
					if (this._on.HasFlag(HotkeyDisableMode.CaretDisable) && (caret == "shown"))
					{
						held |= HotkeyDisableMode.CaretDisable;
					}

					inFront = client ?? "another application";
				}
			}

			if ((held == this._held) && (this._on == this._loggedOn) && (caret == this._loggedCaret))
			{
				return;
			}

			if (held != this._held)
			{
				this._held = held;
				HotkeyHandler.Hold(held);
			}

			this._loggedOn = this._on;
			this._loggedCaret = caret;
			string why = string.Join("+", new[] {
				held.HasFlag(HotkeyDisableMode.GlobalDisable) ? "toggled off" : null,
				held.HasFlag(HotkeyDisableMode.CaretDisable) ? "caret" : null,
				held.HasFlag(HotkeyDisableMode.ContextualDisable) ? "outside" : null }.Where(x => x != null));
			Log.Write(string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), (held != HotkeyDisableMode.None) ? "off" : "on", why,
				this._on.HasFlag(HotkeyDisableMode.CaretDisable) ? "on" : "off", this._on.HasFlag(HotkeyDisableMode.ContextualDisable) ? "on" : "off",
				caret, CsvLog.Quote(inFront)));
		}
	}
}
