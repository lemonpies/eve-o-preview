using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// A previewed EVE client window that was gone from one process scan while its process still ran
	readonly struct VanishedWindow
	{
		public VanishedWindow(long handle, int processId, long startTicks, DateTime since, DateTime until)
		{
			this.Handle = handle;
			this.ProcessId = processId;
			this.StartTicks = startTicks;
			this.Since = since;
			this.Until = until;
		}

		public long Handle { get; }
		public int ProcessId { get; }
		// The process's start time (UTC ticks) when it was known as the window vanished, else 0
		public long StartTicks { get; }
		// When the window was missed (UTC), and when the grace ends
		public DateTime Since { get; }
		public DateTime Until { get; }
	}

	// What became of a window that came back (see VanishGrace.Return)
	enum VanishReturn
	{
		// The handle is not in its grace
		NotVanished,
		// The same window of the same process, within the grace: it goes on as it was, nothing is forgotten
		Same,
		// The handle belongs to another process now (Windows gave it away): the old window is gone, the new one is a stranger
		OtherProcess,
		// The grace was over: the old window counts as closed, the new one is a new window
		Expired
	}

	// The bookkeeping of the vanish grace. EVE-O reads an EVE client's window from its process's main window
	// (ProcessMonitor); when a client recreates its window (a change of the display mode, windowed or fullscreen) the
	// process is still running but a scan can read the main window as 0 for a moment. Counted as closed at once, the window
	// lost what EVE-O knew of it: a window at the login screen that kept its character (WindowIdentity) came back as a
	// plain login screen, without the character's place, hotkey and groups. So an EVE client window that vanishes while its
	// process still runs gets GRACE_SECONDS before it counts as closed:
	// - if the same window (the same handle) of the same process (the same process id, and the same start time where both
	//   sides know it) is found again within the grace, it goes on as it was (Return: Same);
	// - after the grace, or when the process is gone (TakeWithoutProcess), or when another window of the same process
	//   takes its place (TakeOfProcess), or when the handle belongs to another process (Return), it is closed, as it was
	//   before the grace existed.
	// Only the bookkeeping of the windows (handles, process ids, times); what is kept and freed is ThumbnailManager's. No
	// Windows calls and no clock of its own: the caller gives the time (UTC), so the rule can be checked on its own.
	sealed class VanishGrace
	{
		// How long a vanished EVE client window waits before it counts as closed
		public const int GRACE_SECONDS = 3;

		private readonly TimeSpan _grace;
		// In the order the windows vanished
		private readonly List<VanishedWindow> _windows = new List<VanishedWindow>();

		public VanishGrace()
			: this(TimeSpan.FromSeconds(VanishGrace.GRACE_SECONDS))
		{
		}

		// grace: for the tests
		public VanishGrace(TimeSpan grace)
		{
			this._grace = grace;
		}

		public TimeSpan Grace => this._grace;

		public int Count => this._windows.Count;

		public IReadOnlyList<VanishedWindow> Windows => this._windows;

		public bool Contains(long handle)
		{
			return this._windows.Any(window => window.Handle == handle);
		}

		// A window vanished at now. false: nothing is kept (no handle or process id to know it by, or it waits already)
		public bool Enter(long handle, int processId, long startTicks, DateTime now)
		{
			if ((handle == 0) || (processId <= 0) || this.Contains(handle))
			{
				return false;
			}

			this._windows.Add(new VanishedWindow(handle, processId, startTicks, now, now + this._grace));
			return true;
		}

		// A window with this handle was found, of this process (and start time, 0: not known). The window leaves the grace
		// whatever the answer: it either goes on (Same) or the caller closes it (the others). The grace is over at Until
		// exactly: a window found then is a new one
		public VanishReturn Return(long handle, int processId, long startTicks, DateTime now, out VanishedWindow window)
		{
			int index = this._windows.FindIndex(known => known.Handle == handle);
			if (index < 0)
			{
				window = default;
				return VanishReturn.NotVanished;
			}

			window = this._windows[index];
			this._windows.RemoveAt(index);
			if (now >= window.Until)
			{
				return VanishReturn.Expired;
			}

			return VanishGrace.SameProcess(window.ProcessId, window.StartTicks, processId, startTicks) ? VanishReturn.Same : VanishReturn.OtherProcess;
		}

		// The same process: the same id, and the same start time unless one side doesn't know it (a process id that Windows
		// gave to a new process is told apart by its start time)
		public static bool SameProcess(int processId, long startTicks, int otherProcessId, long otherStartTicks)
		{
			return (processId != 0) && (processId == otherProcessId)
				&& ((startTicks == 0) || (otherStartTicks == 0) || (startTicks == otherStartTicks));
		}

		// The windows whose grace is over (at now), out of the grace
		public IReadOnlyList<VanishedWindow> TakeExpired(DateTime now)
		{
			return this.Take(window => now >= window.Until);
		}

		// The windows of the process other than the one with this handle: the process has a new main window, so they are gone
		public IReadOnlyList<VanishedWindow> TakeOfProcess(int processId, long exceptHandle)
		{
			return this.Take(window => (window.ProcessId == processId) && (window.Handle != exceptHandle));
		}

		// The windows whose process is not among the running ones: the process exited, so there is nothing to wait for
		public IReadOnlyList<VanishedWindow> TakeWithoutProcess(ICollection<int> runningProcessIds)
		{
			return this.Take(window => !runningProcessIds.Contains(window.ProcessId));
		}

		public IReadOnlyList<VanishedWindow> TakeAll()
		{
			return this.Take(window => true);
		}

		private IReadOnlyList<VanishedWindow> Take(Func<VanishedWindow, bool> taken)
		{
			List<VanishedWindow> result = this._windows.Where(taken).ToList();
			if (result.Count > 0)
			{
				this._windows.RemoveAll(window => taken(window));
			}

			return result;
		}
	}
}
