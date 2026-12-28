using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	// Keeps the release of a cycle key from the client it switched to, when the key was pressed with Ctrl, Shift or Alt held.
	// RegisterHotKey takes a key's press and not its release, and the switch is done while the finger is still on the key: the
	// new client got a release without a press, and a Ctrl+click right after it didn't lock its target. RegisterHotKey keeps
	// the press, which gives EVE-O the right to change the window in front; one low-level keyboard hook (WH_KEYBOARD_LL) in
	// EVE-O's own process swallows that one release and nothing else.
	// It is installed only while HotkeyHandler has an extra held-modifier combination registered with Windows: the setting is
	// on, a cycle group has a keyboard hotkey, and the hotkeys aren't held back. It runs on a thread of its own with its own
	// message loop, so a busy UI thread never delays anyone's typing. Windows hands it every key event of the session: one of a
	// key that isn't such a cycle key goes on at once, unread but for its key code, and a press always goes on. No key is kept,
	// logged or sent.
	// Windows counted the press, so by its own key state (GetAsyncKeyState) a key whose release was swallowed stays down until
	// its next release goes through. Only sending input could correct that, which EVE-O never does; a cycle key still works,
	// as it is registered without MOD_NOREPEAT
	static class KeyboardReleaseHook
	{
		private const int WH_KEYBOARD_LL = 13;
		internal const int WM_KEYDOWN = 0x0100;
		internal const int WM_KEYUP = 0x0101;
		internal const int WM_SYSKEYDOWN = 0x0104;
		internal const int WM_SYSKEYUP = 0x0105;
		private const uint WM_CHECK_STOP = 0x8000 + 1; // WM_APP + 1
		private const uint PM_NOREMOVE = 0;
		private const int KBDLLHOOKSTRUCT_VKCODE = 0;
		private const int KEY_COUNT = 256;

		// How long after a press its release is still swallowed. The keyboard's repeats of a key held down are presses too, and
		// each starts it anew
		internal const int ARMED_MS = 1_000;

		// Kept here so the garbage collector never frees the delegate Windows calls
		private static readonly KeyboardReleaseHookNativeMethods.LowLevelKeyboardProc Proc = KeyboardReleaseHook.HookProc;

		// By virtual key code, for the watched keys only: whether the key is a cycle key to look at, whether it is down, and until
		// when its release is swallowed (Environment.TickCount64; 0: it isn't). Written by the UI thread and the hook thread
		private static readonly bool[] _watched = new bool[KeyboardReleaseHook.KEY_COUNT];
		private static readonly bool[] _down = new bool[KeyboardReleaseHook.KEY_COUNT];
		private static readonly long[] _armedUntil = new long[KeyboardReleaseHook.KEY_COUNT];

		// The hook thread: whether it should run, and the running one's id (0 until its message queue is there)
		private static readonly object _lock = new object();
		private static bool _wantRunning;
		private static Thread _thread;
		private static uint _threadId;

		// Whether the hook is to be installed; it is, moments later, where RunsHookThread says so
		internal static bool IsWanted
		{
			get
			{
				lock (KeyboardReleaseHook._lock)
				{
					return KeyboardReleaseHook._wantRunning;
				}
			}
		}

		// UI thread: the keys whose release may have to be swallowed, as they are now. The first one installs the hook, and none
		// removes it. A key no longer watched forgets its state at once, before the hook thread gets to unhook
		public static void Watch(IEnumerable<Keys> keys)
		{
			HashSet<int> wanted = keys.Select(key => (int)(key & Keys.KeyCode)).Where(vk => vk < KeyboardReleaseHook.KEY_COUNT).ToHashSet();
			for (int vk = 0; vk < KeyboardReleaseHook.KEY_COUNT; vk++)
			{
				bool watch = wanted.Contains(vk);
				Volatile.Write(ref KeyboardReleaseHook._watched[vk], watch);
				if (!watch)
				{
					Volatile.Write(ref KeyboardReleaseHook._down[vk], false);
					Volatile.Write(ref KeyboardReleaseHook._armedUntil[vk], 0);
				}
			}

			lock (KeyboardReleaseHook._lock)
			{
				KeyboardReleaseHook._wantRunning = wanted.Count > 0;

				// In the unit tests there is no keyboard to hook: the keys are only listed
				if (!KeyboardReleaseHookNativeMethods.RunsHookThread)
				{
					return;
				}

				if (KeyboardReleaseHook._wantRunning && (KeyboardReleaseHook._thread == null))
				{
					KeyboardReleaseHook._threadId = 0;
					KeyboardReleaseHook._thread = new Thread(KeyboardReleaseHook.Run) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "KeyboardReleaseHook" };
					KeyboardReleaseHook._thread.Start();
				}
				else if (!KeyboardReleaseHook._wantRunning && (KeyboardReleaseHook._threadId != 0))
				{
					KeyboardReleaseHookNativeMethods.PostThreadMessage(KeyboardReleaseHook._threadId, KeyboardReleaseHook.WM_CHECK_STOP, IntPtr.Zero, IntPtr.Zero);
				}
			}
		}

		// UI thread, as a press with an extra modifier held is acted on, before it switches: the key's release is swallowed. A key
		// that is up again by now isn't armed: its release went to the client in front at the press, and the next one is another
		// press's. The key is armed before it is looked at, and Swallows notes it up before it looks whether it is armed, so a
		// release in between is seen by one of the two
		public static void Arm(Keys key, long nowMs)
		{
			int vk = (int)(key & Keys.KeyCode);
			if (!KeyboardReleaseHook.IsWatched(vk))
			{
				return;
			}

			Interlocked.Exchange(ref KeyboardReleaseHook._armedUntil[vk], nowMs + KeyboardReleaseHook.ARMED_MS);
			if (!Volatile.Read(ref KeyboardReleaseHook._down[vk]))
			{
				Interlocked.Exchange(ref KeyboardReleaseHook._armedUntil[vk], 0);
			}
		}

		// Whether this key event is swallowed: only the first release of an armed key, in time. Any release disarms its key
		internal static bool Swallows(int message, int vk, long nowMs)
		{
			if (!KeyboardReleaseHook.IsWatched(vk))
			{
				return false;
			}

			if ((message == KeyboardReleaseHook.WM_KEYDOWN) || (message == KeyboardReleaseHook.WM_SYSKEYDOWN))
			{
				Volatile.Write(ref KeyboardReleaseHook._down[vk], true);
				return false;
			}

			if ((message != KeyboardReleaseHook.WM_KEYUP) && (message != KeyboardReleaseHook.WM_SYSKEYUP))
			{
				return false;
			}

			Volatile.Write(ref KeyboardReleaseHook._down[vk], false);
			return Interlocked.Exchange(ref KeyboardReleaseHook._armedUntil[vk], 0) > nowMs;
		}

		private static bool IsWatched(int vk)
		{
			return (vk >= 0) && (vk < KeyboardReleaseHook.KEY_COUNT) && Volatile.Read(ref KeyboardReleaseHook._watched[vk]);
		}

		private static bool AnyArmed(long nowMs)
		{
			for (int vk = 0; vk < KeyboardReleaseHook.KEY_COUNT; vk++)
			{
				if (Volatile.Read(ref KeyboardReleaseHook._armedUntil[vk]) > nowMs)
				{
					return true;
				}
			}

			return false;
		}

		private static void Run()
		{
			// Creates this thread's message queue, so it can be told to stop
			KeyboardReleaseHookNativeMethods.PeekMessage(out KeyboardReleaseHookNativeMethods.MSG msg, IntPtr.Zero, 0, 0, KeyboardReleaseHook.PM_NOREMOVE);
			lock (KeyboardReleaseHook._lock)
			{
				KeyboardReleaseHook._threadId = KeyboardReleaseHookNativeMethods.GetCurrentThreadId();
			}

			IntPtr hook = KeyboardReleaseHook.Install(out int error);
			HookReinstallSchedule reinstall = new HookReinstallSchedule(Environment.TickCount64);
			if (hook == IntPtr.Zero)
			{
				reinstall.Done(Environment.TickCount64, false);
			}
			KeyboardReleaseHook.NoteLater(hook != IntPtr.Zero, error);

			UIntPtr timer = UIntPtr.Zero;
			long timerMs = 0;
			while (true)
			{
				// Also checks at the start: the last key may have gone before this thread could be told
				lock (KeyboardReleaseHook._lock)
				{
					if (!KeyboardReleaseHook._wantRunning)
					{
						// Unhooked before the next thread can hook, so two hooks never run at once
						if (hook != IntPtr.Zero)
						{
							KeyboardReleaseHookNativeMethods.UnhookWindowsHookEx(hook);
						}

						KeyboardReleaseHook._thread = null;
						KeyboardReleaseHook._threadId = 0;
						break;
					}
				}

				// Windows removes a low-level hook without a word when its callback once runs too long, so it is installed anew
				// every minute (see HookReinstallSchedule), but not while a release is waited for, which could come in the gap
				long nowMs = Environment.TickCount64;
				if (reinstall.IsDue(nowMs, KeyboardReleaseHook.AnyArmed(nowMs), out _))
				{
					if (hook != IntPtr.Zero)
					{
						KeyboardReleaseHookNativeMethods.UnhookWindowsHookEx(hook);
					}

					hook = KeyboardReleaseHook.Install(out error);
					if (reinstall.Done(Environment.TickCount64, hook != IntPtr.Zero))
					{
						KeyboardReleaseHook.NoteLater(hook != IntPtr.Zero, error);
					}
				}

				// Wakes the thread for the next reinstall, or sooner while one is held back or failed. Same id: replaces the
				// running timer. Should it fail, the next pass tries again
				if (reinstall.CheckEveryMs != timerMs)
				{
					timer = KeyboardReleaseHookNativeMethods.SetTimer(IntPtr.Zero, timer, (uint)reinstall.CheckEveryMs, IntPtr.Zero);
					timerMs = (timer != UIntPtr.Zero) ? reinstall.CheckEveryMs : 0;
				}

				// Hook callbacks run inside GetMessage; only this thread's own messages come out of it
				KeyboardReleaseHookNativeMethods.GetMessage(out msg, IntPtr.Zero, 0, 0);
			}

			if (timer != UIntPtr.Zero)
			{
				KeyboardReleaseHookNativeMethods.KillTimer(IntPtr.Zero, timer);
			}

			MouseHotkeyHook.Note("key release hook off", "");
		}

		private static IntPtr Install(out int error)
		{
			IntPtr hook = KeyboardReleaseHookNativeMethods.SetWindowsHookEx(KeyboardReleaseHook.WH_KEYBOARD_LL, KeyboardReleaseHook.Proc, KeyboardReleaseHookNativeMethods.GetModuleHandle(null), 0);
			error = (hook != IntPtr.Zero) ? 0 : Marshal.GetLastWin32Error();
			return hook;
		}

		// Whether the hook is on, in the mouse hook's log and never a key; written on a pool thread, as this one doesn't wait for
		// the file while its hook is on
		private static void NoteLater(bool hooked, int error)
		{
			ThreadPool.QueueUserWorkItem(_ => MouseHotkeyHook.Note(hooked ? "key release hook on" : "key release hook failed",
				hooked ? "" : "SetWindowsHookEx error " + error + "; a cycle key's release reaches the client switched to until a retry succeeds (every " + (HookReinstallSchedule.RETRY_MS / 1000) + " s)"));
		}

		// Runs for every key event in the session, so it only decides: no I/O, no logging, no waiting, and nothing that can throw
		internal static IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
		{
			if ((nCode >= 0) && KeyboardReleaseHook.Swallows((int)wParam, Marshal.ReadInt32(lParam, KeyboardReleaseHook.KBDLLHOOKSTRUCT_VKCODE), Environment.TickCount64))
			{
				return (IntPtr)1;
			}

			return KeyboardReleaseHookNativeMethods.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
		}
	}
}
