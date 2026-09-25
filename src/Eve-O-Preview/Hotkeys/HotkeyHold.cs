using EveOPreview.Configuration;
using EveOPreview.Services.Interop;
using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace EveOPreview.UI.Hotkeys
{
	// Turns EVE-O's hotkeys off as HotkeyDisableMode says:
	//  - GlobalDisable: the toggle-hotkeys hotkey turned the other hotkeys off
	//  - CaretDisable: a text caret shows in the window in front (a text box has the focus)
	//  - ContextualDisable: the window in front belongs to neither a client nor EVE-O itself
	// RegisterHotKey takes a hotkey's key away from the window in front, so a hotkey that is off is unregistered
	// beforehand (held back, see HotkeyHandler.Hold) and its key reaches that window untouched; it is registered again
	// once it may act. The window in front is checked every 25 ms, and again when a hotkey is pressed: a key pressed in
	// the moment before the check caught up is still taken, but does nothing (EVE-O sends no input, so it can't hand the
	// key on). The caret is the Windows caret of the window's thread (GetGUIThreadInfo); a text box that draws its own
	// cursor doesn't show one. Only window state is read; nothing inside any client is touched.
	sealed class HotkeyHold
	{
		private const int CHECK_MS = 25;
		private const uint GUI_CARETBLINKING = 0x1;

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

		private static readonly CsvLog Log = new CsvLog("EVE-O-Preview-hotkeys.csv", "time,hotkeys,reason,in_front", "HotkeyLog");

		// A client's window title by its process id; null for any other process
		private readonly Func<int, string> _clientTitle;
		private readonly int _processId = Environment.ProcessId;
		private readonly DispatcherTimer _timer;
		private HotkeyDisableMode _mode;
		private bool _toggledOff;
		// Why every hotkey is off: "caret" or "outside"; "" while they aren't
		private string _reason = "";
		private bool _allButToggleOff;

		public HotkeyHold(Func<int, string> clientTitle)
		{
			this._clientTitle = clientTitle;

			this._timer = new DispatcherTimer();
			this._timer.Tick += (sender, e) => this.Update();
			this._timer.Interval = TimeSpan.FromMilliseconds(HotkeyHold.CHECK_MS);

			HotkeyHandler.BeforePressed = this.Update;
		}

		public HotkeyDisableMode Mode
		{
			get => this._mode;
			set
			{
				this._mode = value;
				if (!value.HasFlag(HotkeyDisableMode.GlobalDisable))
				{
					// No toggle key left to turn them on again
					this._toggledOff = false;
				}

				this.Update();
			}
		}

		public void Start()
		{
			this._timer.Start();
		}

		public void Stop()
		{
			this._timer.Stop();
		}

		// The toggle-hotkeys hotkey
		public void Toggle()
		{
			this._toggledOff = !this._toggledOff;
			this.Update();
		}

		private void Update()
		{
			bool allButToggleOff = this._mode.HasFlag(HotkeyDisableMode.GlobalDisable) && this._toggledOff;
			string reason = "";
			string inFront = "";

			if ((this._mode & (HotkeyDisableMode.CaretDisable | HotkeyDisableMode.ContextualDisable)) != 0)
			{
				IntPtr window = User32NativeMethods.GetForegroundWindow();
				if (window == IntPtr.Zero)
				{
					// A window is losing activation: nothing changes until the next one is in front
					reason = this._reason;
				}
				else
				{
					uint thread = User32NativeMethods.GetWindowThreadProcessId(window, out uint processId);
					string client = ((int)processId == this._processId) ? "EVE-O" : this._clientTitle((int)processId);
					GUITHREADINFO info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };

					if (this._mode.HasFlag(HotkeyDisableMode.ContextualDisable) && (client == null))
					{
						reason = "outside";
					}
					else if (this._mode.HasFlag(HotkeyDisableMode.CaretDisable) && GetGUIThreadInfo(thread, ref info)
						&& ((info.flags & HotkeyHold.GUI_CARETBLINKING) != 0) && (info.hwndCaret != IntPtr.Zero))
					{
						reason = "caret";
					}

					inFront = client ?? "another application";
				}
			}

			if ((reason == this._reason) && (allButToggleOff == this._allButToggleOff))
			{
				return;
			}

			this._reason = reason;
			this._allButToggleOff = allButToggleOff;
			HotkeyHandler.Hold(reason != "", allButToggleOff);

			string hotkeys = (reason != "") ? "off" : (allButToggleOff ? "toggle key only" : "on");
			Log.Write(string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), hotkeys, (reason != "") ? reason : (allButToggleOff ? "toggled off" : ""),
				CsvLog.Quote(inFront)));
		}
	}
}
