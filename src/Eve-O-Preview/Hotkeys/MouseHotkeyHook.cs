using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	// Hotkeys on the middle button and the side buttons (X1, X2), alone or with Ctrl, Shift or Alt, and on the wheel:
	// turned up or down or tilted left or right, with or without them (see HotkeyText).
	// RegisterHotKey takes keys only, so a HotkeyHandler for these registers here instead. One low-level mouse hook
	// (WH_MOUSE_LL) in EVE-O's own process sees them; it is installed only while a mouse hotkey is registered, on a thread
	// of its own with its own message loop, so a busy UI thread never delays anyone's mouse (Windows drops a low-level
	// hook that keeps it waiting). The hook only decides and posts: a button that fires a hotkey is swallowed (down and
	// up, see MouseButtonGate), as is every wheel event in a bound direction, and the hotkey acts on the UI thread; any
	// other button or wheel event, and every one while its hotkey is held back (see HotkeyHold) or the settings GUI
	// records one, goes on untouched. Left and right are never bound (see MouseReleaseGate, which reads them). Events
	// injected by other programs count like physical ones, as they do for RegisterHotKey. Windows removes a low-level
	// hook silently when its callback once runs too long, so the hook thread reinstalls it every minute (see
	// HookReinstallSchedule). Nothing is sent to any window and nothing inside any client is touched
	static class MouseHotkeyHook
	{
		private const int WH_MOUSE_LL = 14;
		private const int WM_MBUTTONDOWN = 0x0207;
		private const int WM_MBUTTONUP = 0x0208;
		private const int WM_XBUTTONDOWN = 0x020B;
		private const int WM_XBUTTONUP = 0x020C;
		private const int WM_MOUSEWHEEL = 0x020A;
		private const int WM_MOUSEHWHEEL = 0x020E;
		private const uint WM_CHECK_STOP = 0x8000 + 1; // WM_APP + 1
		private const uint PM_NOREMOVE = 0;
		private const int XBUTTON1 = 1;
		private const int XBUTTON2 = 2;
		private const int MSLLHOOKSTRUCT_MOUSEDATA = 8; // after POINT pt
		private const int MSLLHOOKSTRUCT_TIME = 16;
		private const int VK_SHIFT = 0x10;
		private const int VK_CONTROL = 0x11;
		private const int VK_MENU = 0x12;
		private const int VK_LWIN = 0x5B;
		private const int VK_RWIN = 0x5C;

		// When the last mouse hotkey goes, the hook stays a moment: re-registering all hotkeys (a settings change, a
		// profile reload) removes the last one and adds the next right after, and shouldn't reinstall the hook
		internal const int STOP_DELAY_MS = 500;
		// It also stays until a button it swallowed is up again, so that up isn't let through alone; at most this long
		internal const int STOP_WAIT_MS = 10_000;
		private const uint STOP_CHECK_MS = 50;

		private static readonly CsvLog Log = new CsvLog(DiagnosticLogs.MouseHotkeys,"time,event,detail", "MouseHotkeyLog");

		// Kept here so the garbage collector never frees the delegate Windows calls
		private static readonly MouseHotkeyHookNativeMethods.LowLevelMouseProc Proc = MouseHotkeyHook.HookProc;

		// The UI thread's: the handlers registered, and where their Pressed runs
		private static readonly List<HotkeyHandler> _handlers = new List<HotkeyHandler>();
		private static SynchronizationContext _uiContext;
		private static int _uiThreadId;
		private static bool _offUiThreadNoted;

		// Read by the hook thread
		private static volatile MouseBinding[] _bindings = Array.Empty<MouseBinding>();
		private static int _capturing;
		private static MouseButtonGate _gate;
		private static IntPtr _hook;

		// The hook thread: whether it should run, and the running one's id (0 until its message queue is there)
		private static readonly object _lock = new object();
		private static bool _wantRunning;
		private static Thread _thread;
		private static uint _threadId;

		// Another registered handler has this button and these modifiers (RegisterHotKey refuses such a second one too)
		public static bool IsTaken(Keys hotkey)
		{
			return MouseHotkeyHook._handlers.Any(handler => handler.KeyCode == hotkey);
		}

		// UI thread
		public static void Add(HotkeyHandler handler)
		{
			MouseHotkeyHook._handlers.Add(handler);
			MouseHotkeyHook.Refresh();

			// Where L1 runs EVE-O there is no mouse to hook: the handlers are only listed
			if (!MouseHotkeyHookNativeMethods.RunsHookThread)
			{
				return;
			}

			// The presses act on the UI thread's context, taken from the first call here (as the other classes take
			// theirs in their constructors, on the UI thread). A call from another thread would make a context nothing
			// pumps, and every press would be lost: that is noted, once
			if (MouseHotkeyHook._uiContext == null)
			{
				MouseHotkeyHook._uiContext = new WindowsFormsSynchronizationContext();
				MouseHotkeyHook._uiThreadId = Environment.CurrentManagedThreadId;
			}

			if (((Environment.CurrentManagedThreadId != MouseHotkeyHook._uiThreadId) || (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)) && !MouseHotkeyHook._offUiThreadNoted)
			{
				MouseHotkeyHook._offUiThreadNoted = true;
				MouseHotkeyHook.Note("off the UI thread", "a mouse hotkey was registered from a thread other than the UI thread's; its presses may be lost");
			}

			lock (MouseHotkeyHook._lock)
			{
				MouseHotkeyHook._wantRunning = true;
				if (MouseHotkeyHook._thread == null)
				{
					MouseHotkeyHook._gate = new MouseButtonGate();
					MouseHotkeyHook._threadId = 0;
					MouseHotkeyHook._thread = new Thread(MouseHotkeyHook.Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "MouseHotkeyHook" };
					MouseHotkeyHook._thread.Start();
				}
			}
		}

		// UI thread
		public static void Remove(HotkeyHandler handler)
		{
			if (!MouseHotkeyHook._handlers.Remove(handler))
			{
				return;
			}

			MouseHotkeyHook.Refresh();

			if (MouseHotkeyHook._handlers.Count == 0)
			{
				lock (MouseHotkeyHook._lock)
				{
					MouseHotkeyHook._wantRunning = false;
					if (MouseHotkeyHook._threadId != 0)
					{
						MouseHotkeyHookNativeMethods.PostThreadMessage(MouseHotkeyHook._threadId, MouseHotkeyHook.WM_CHECK_STOP, IntPtr.Zero, IntPtr.Zero);
					}
				}
			}
		}

		// UI thread: hands the hook thread the bindings as they are now (after a registration or a hold change). A reserved
		// combination that no handler holds (a character not logged in) is listed as a binding that is never active, so no
		// other hotkey takes it
		public static void Refresh()
		{
			MouseHotkeyHook._bindings = MouseHotkeyHook._handlers
				.Select(handler => new MouseBinding(handler.KeyCode & Keys.KeyCode, handler.KeyCode & Keys.Modifiers, handler, handler.IsActiveMouseBinding,
					handler.TakesHeldModifiers))
				.Concat(HotkeyHandler.ReservedCombinations
					.Where(combination => HotkeyText.IsMouseHotkey(combination & Keys.KeyCode))
					.Select(combination => new MouseBinding(combination & Keys.KeyCode, combination & Keys.Modifiers, null, false)))
				.ToArray();
		}

		// The settings GUI records a button (see HotkeyInputControl): every button goes on untouched meanwhile, so a
		// button already bound can be bound again
		public static void BeginCapture()
		{
			Interlocked.Increment(ref MouseHotkeyHook._capturing);
		}

		public static void EndCapture()
		{
			Interlocked.Decrement(ref MouseHotkeyHook._capturing);
		}

		// A note for the log, from any thread except in the hook callback
		public static void Note(string what, string detail)
		{
			MouseHotkeyHook.Log.Write(string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), what, CsvLog.Quote(detail)));
		}

		// The same, written on a pool thread: the hook thread doesn't wait for the file while its hook is on
		private static void NoteLater(string what, string detail)
		{
			string line = string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), what, CsvLog.Quote(detail));
			ThreadPool.QueueUserWorkItem(_ => MouseHotkeyHook.Log.Write(line));
		}

		// Whether the hook thread stops, waitedMs after the last mouse hotkey went: not before STOP_DELAY_MS, and while a
		// button it swallowed is still down, not before its up or STOP_WAIT_MS
		internal static bool StopDue(long waitedMs, bool anySwallowed)
		{
			return (waitedMs >= MouseHotkeyHook.STOP_DELAY_MS) && (!anySwallowed || (waitedMs >= MouseHotkeyHook.STOP_WAIT_MS));
		}

		// The "hook off" note's detail: empty for a clean stop; a stop with a swallowed button still down lets its up through
		// alone, the first thing to look for in a stuck-button report
		internal static string HookOffDetail(bool swallowedButtonDown)
		{
			return swallowedButtonDown
				? "stopped with a swallowed button down after " + (MouseHotkeyHook.STOP_WAIT_MS / 1000) + " s; its up goes through alone"
				: "";
		}

		private static void Run()
		{
			// Creates this thread's message queue, so it can be told to stop
			MouseHotkeyHookNativeMethods.PeekMessage(out MouseHotkeyHookNativeMethods.MSG msg, IntPtr.Zero, 0, 0, MouseHotkeyHook.PM_NOREMOVE);

			HookReinstallSchedule reinstall = new HookReinstallSchedule(Environment.TickCount64);
			MouseHotkeyHook._hook = MouseHotkeyHookNativeMethods.SetWindowsHookEx(MouseHotkeyHook.WH_MOUSE_LL, MouseHotkeyHook.Proc, MouseHotkeyHookNativeMethods.GetModuleHandle(null), 0);
			if (MouseHotkeyHook._hook == IntPtr.Zero)
			{
				// A refused first install is a failed reinstall: the thread stays, and the loop tries again every RETRY_MS, so
				// the hotkeys still registered don't stay without a hook
				int error = Marshal.GetLastWin32Error();
				reinstall.Done(Environment.TickCount64, false);
				MouseHotkeyHook.Note("hook failed", "SetWindowsHookEx error " + error + "; mouse hotkeys don't work until a retry succeeds (every " + (HookReinstallSchedule.RETRY_MS / 1000) + " s)");
			}
			else
			{
				MouseHotkeyHook.Note("hook on", "");
			}

			lock (MouseHotkeyHook._lock)
			{
				MouseHotkeyHook._threadId = MouseHotkeyHookNativeMethods.GetCurrentThreadId();
			}

			long stopAsked = -1;
			UIntPtr timer = UIntPtr.Zero;
			UIntPtr reinstallTimer = UIntPtr.Zero;
			long reinstallTimerMs = 0;
			bool stoppedSwallowed = false;
			while (true)
			{
				// Also checks at the start: the last binding may have gone before this thread could be told
				bool stop = false;
				lock (MouseHotkeyHook._lock)
				{
					if (MouseHotkeyHook._wantRunning)
					{
						stopAsked = -1;
					}
					else
					{
						if (stopAsked < 0)
						{
							stopAsked = Environment.TickCount64;
						}

						// Read once, so the stop and its note agree should the up come in between
						long waited = Environment.TickCount64 - stopAsked;
						bool swallowed = MouseHotkeyHook._gate.AnySwallowed;
						stop = MouseHotkeyHook.StopDue(waited, swallowed);
						if (stop)
						{
							stoppedSwallowed = swallowed;
							// Unhooked before the next thread can hook, so two hooks never run at once
							if (MouseHotkeyHook._hook != IntPtr.Zero)
							{
								MouseHotkeyHookNativeMethods.UnhookWindowsHookEx(MouseHotkeyHook._hook);
							}
							MouseHotkeyHook._hook = IntPtr.Zero;
							MouseHotkeyHook._thread = null;
							MouseHotkeyHook._threadId = 0;
						}
					}
				}

				if (stop)
				{
					break;
				}

				// The periodic reinstall (see HookReinstallSchedule); not while waiting to stop. Only this thread hooks and
				// unhooks, the old hook always first, so two of ours never feed the gate at once; the gate keeps its state
				if ((stopAsked < 0) && reinstall.IsDue(Environment.TickCount64, MouseHotkeyHook._gate.AnySwallowed, out bool noteStale))
				{
					if (MouseHotkeyHook._hook != IntPtr.Zero)
					{
						MouseHotkeyHookNativeMethods.UnhookWindowsHookEx(MouseHotkeyHook._hook);
					}

					MouseHotkeyHook._hook = MouseHotkeyHookNativeMethods.SetWindowsHookEx(MouseHotkeyHook.WH_MOUSE_LL, MouseHotkeyHook.Proc, MouseHotkeyHookNativeMethods.GetModuleHandle(null), 0);
					bool hooked = MouseHotkeyHook._hook != IntPtr.Zero;
					int error = hooked ? 0 : Marshal.GetLastWin32Error();
					if (noteStale)
					{
						MouseHotkeyHook.NoteLater("hook reinstalled", "a swallowed button's up hadn't come for " + (HookReinstallSchedule.SWALLOWED_STALE_MS / 1000) + " s");
					}

					if (reinstall.Done(Environment.TickCount64, hooked))
					{
						MouseHotkeyHook.NoteLater(hooked ? "hook back" : "hook reinstall failed",
							hooked ? "" : "SetWindowsHookEx error " + error + "; mouse hotkeys don't work until a retry succeeds (every " + (HookReinstallSchedule.RETRY_MS / 1000) + " s)");
					}
				}

				// Wakes the thread for the next reinstall, or sooner while one is held back or failed
				long reinstallEveryMs = (stopAsked < 0) ? reinstall.CheckEveryMs : 0;
				if (reinstallEveryMs != reinstallTimerMs)
				{
					if (reinstallEveryMs == 0)
					{
						MouseHotkeyHookNativeMethods.KillTimer(IntPtr.Zero, reinstallTimer);
						reinstallTimer = UIntPtr.Zero;
					}
					else
					{
						// Same id: replaces the running timer. Should it fail, the next pass tries again
						reinstallTimer = MouseHotkeyHookNativeMethods.SetTimer(IntPtr.Zero, reinstallTimer, (uint)reinstallEveryMs, IntPtr.Zero);
					}

					reinstallTimerMs = (reinstallTimer != UIntPtr.Zero) ? reinstallEveryMs : 0;
				}

				// Waiting out the delay, or for a swallowed button's up: look again shortly
				if ((stopAsked >= 0) && (timer == UIntPtr.Zero))
				{
					timer = MouseHotkeyHookNativeMethods.SetTimer(IntPtr.Zero, UIntPtr.Zero, MouseHotkeyHook.STOP_CHECK_MS, IntPtr.Zero);
				}
				else if ((stopAsked < 0) && (timer != UIntPtr.Zero))
				{
					MouseHotkeyHookNativeMethods.KillTimer(IntPtr.Zero, timer);
					timer = UIntPtr.Zero;
				}

				// Hook callbacks run inside GetMessage; only our own thread messages come out of it. Nothing posts
				// WM_QUIT here; should one come anyway, the next pass checks again
				MouseHotkeyHookNativeMethods.GetMessage(out msg, IntPtr.Zero, 0, 0);
			}

			if (timer != UIntPtr.Zero)
			{
				MouseHotkeyHookNativeMethods.KillTimer(IntPtr.Zero, timer);
			}

			if (reinstallTimer != UIntPtr.Zero)
			{
				MouseHotkeyHookNativeMethods.KillTimer(IntPtr.Zero, reinstallTimer);
			}

			MouseHotkeyHook.Note("hook off", MouseHotkeyHook.HookOffDetail(stoppedSwallowed));
		}

		// Runs for every mouse event in the session, so it only reads and decides: no I/O, no logging, no waiting
		private static IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
		{
			if (nCode >= 0)
			{
				try
				{
					int message = (int)wParam;
					if ((message == MouseHotkeyHook.WM_MOUSEWHEEL) || (message == MouseHotkeyHook.WM_MOUSEHWHEEL))
					{
						// Up and right are positive
						int delta = (short)((Marshal.ReadInt32(lParam, MouseHotkeyHook.MSLLHOOKSTRUCT_MOUSEDATA) >> 16) & 0xFFFF);
						Keys wheel = (message == MouseHotkeyHook.WM_MOUSEWHEEL)
							? ((delta > 0) ? HotkeyText.WheelUp : HotkeyText.WheelDown)
							: ((delta > 0) ? HotkeyText.WheelRight : HotkeyText.WheelLeft);
						Keys modifiers = MouseHotkeyHook.Modifiers();
						object target = MouseHotkeyHook._gate.Wheel(wheel, Math.Abs(delta), modifiers, MouseHotkeyHook.IsWinDown(),
							MouseHotkeyHook._bindings, Volatile.Read(ref MouseHotkeyHook._capturing) > 0, Environment.TickCount64, out bool swallow);
						int time = Marshal.ReadInt32(lParam, MouseHotkeyHook.MSLLHOOKSTRUCT_TIME);
						MouseHotkeyHook.Post(target as HotkeyHandler, time, wheel | modifiers);

						if (swallow)
						{
							return (IntPtr)1;
						}
					}

					Keys button = Keys.None;
					if ((message == MouseHotkeyHook.WM_MBUTTONDOWN) || (message == MouseHotkeyHook.WM_MBUTTONUP))
					{
						button = Keys.MButton;
					}
					else if ((message == MouseHotkeyHook.WM_XBUTTONDOWN) || (message == MouseHotkeyHook.WM_XBUTTONUP))
					{
						int which = (Marshal.ReadInt32(lParam, MouseHotkeyHook.MSLLHOOKSTRUCT_MOUSEDATA) >> 16) & 0xFFFF;
						button = (which == MouseHotkeyHook.XBUTTON1) ? Keys.XButton1 : (which == MouseHotkeyHook.XBUTTON2) ? Keys.XButton2 : Keys.None;
					}

					if (button != Keys.None)
					{
						if ((message == MouseHotkeyHook.WM_MBUTTONDOWN) || (message == MouseHotkeyHook.WM_XBUTTONDOWN))
						{
							Keys modifiers = MouseHotkeyHook.Modifiers();
							object target = MouseHotkeyHook._gate.Down(button, modifiers, MouseHotkeyHook.IsWinDown(),
								MouseHotkeyHook._bindings, Volatile.Read(ref MouseHotkeyHook._capturing) > 0);
							if (target != null)
							{
								// The gate has recorded the down as swallowed, so it is, whatever the dispatch does: if it
								// failed, the down would go through and its up be swallowed
								int time = Marshal.ReadInt32(lParam, MouseHotkeyHook.MSLLHOOKSTRUCT_TIME);
								MouseHotkeyHook.Post(target as HotkeyHandler, time, button | modifiers);
								return (IntPtr)1;
							}
						}
						else if (MouseHotkeyHook._gate.Up(button))
						{
							return (IntPtr)1;
						}
					}
				}
				catch (Exception)
				{
					// An exception must never leave the callback; the event goes on as it came
				}
			}

			return MouseHotkeyHookNativeMethods.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
		}

		// Posts the press to the UI thread; a failure to (the UI thread's marshaling window gone) loses that press and nothing more
		private static void Post(HotkeyHandler handler, int time, Keys pressed)
		{
			if (handler == null)
			{
				return;
			}

			try
			{
				MouseHotkeyHook._uiContext.Post(static state => ((Action)state)(), new Action(() => handler.OnMouseButtonPressed(time, pressed)));
			}
			// UI thread's marshaling window gone or unavailable: drop the press rather than crashing the hook
			catch (Exception)
			{
			}
		}

		private static Keys Modifiers()
		{
			return (MouseHotkeyHook.IsDown(MouseHotkeyHook.VK_CONTROL) ? Keys.Control : Keys.None)
				| (MouseHotkeyHook.IsDown(MouseHotkeyHook.VK_SHIFT) ? Keys.Shift : Keys.None)
				| (MouseHotkeyHook.IsDown(MouseHotkeyHook.VK_MENU) ? Keys.Alt : Keys.None);
		}

		private static bool IsWinDown()
		{
			return MouseHotkeyHook.IsDown(MouseHotkeyHook.VK_LWIN) || MouseHotkeyHook.IsDown(MouseHotkeyHook.VK_RWIN);
		}

		private static bool IsDown(int vKey)
		{
			return (MouseHotkeyHookNativeMethods.GetAsyncKeyState(vKey) & 0x8000) != 0;
		}
	}
}
