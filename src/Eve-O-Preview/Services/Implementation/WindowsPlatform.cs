using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Services.Implementation
{
	sealed class WindowsPlatform : IPlatform, IClock, IProcessControl
	{
		internal sealed class WindowsUiTimer : IUiTimer
		{
			private readonly DispatcherTimer _timer;
			private readonly DispatcherPriority _priority;

			public WindowsUiTimer() : this(DispatcherPriority.Normal, Dispatcher.CurrentDispatcher)
			{
			}

			public WindowsUiTimer(DispatcherPriority priority) : this(priority, Dispatcher.CurrentDispatcher)
			{
			}

			public WindowsUiTimer(DispatcherPriority priority, Dispatcher dispatcher)
			{
				this._priority = priority;
				this._timer = new DispatcherTimer(priority, dispatcher);
			}

			public DispatcherPriority Priority => this._priority;

			public TimeSpan Interval
			{
				get => this._timer.Interval;
				set => this._timer.Interval = value;
			}

			public bool IsEnabled
			{
				get => this._timer.IsEnabled;
				set => this._timer.IsEnabled = value;
			}

			public void Start() => this._timer.Start();

			public void Stop() => this._timer.Stop();

			public event EventHandler Tick
			{
				add => this._timer.Tick += value;
				remove => this._timer.Tick -= value;
			}
		}

		private static readonly Stopwatch _stopwatch = Stopwatch.StartNew();
		private readonly Dispatcher _dispatcher;
		// Lives for the process, never disposed
		private readonly MouseReleaseGate _mouseReleaseGate;
		private readonly PriorityBooster _priorityBooster;

		public WindowsPlatform() : this(pollThread: true)
		{
		}

		internal WindowsPlatform(bool pollThread)
		{
			this._dispatcher = Dispatcher.CurrentDispatcher;
			this._mouseReleaseGate = new MouseReleaseGate(this, pollThread: pollThread);
			this._priorityBooster = new PriorityBooster(this);
		}

		public IClock Clock => this;

		public IUiTimer CreateTimer() => new WindowsUiTimer(DispatcherPriority.Normal, this._dispatcher);

		public Task Run(Action work) => Task.Run(work);

		public void Post(Action action) => this._dispatcher.BeginInvoke(action);

		public MouseReleaseGate MouseReleaseGate => this._mouseReleaseGate;

		public IPriorityBooster PriorityBooster => this._priorityBooster;

		public IProcessControl ProcessControl => this;

		// Neither touches a file or a process until the launch-line route uses it
		public ILauncherLogSource LauncherLog { get; } = new LauncherLogReader(LauncherLogReader.DefaultFolder());

		public IProcessStartTimeSource ProcessStartTimes { get; } = new ProcessStartTimeSource();

		public ICharacterNameLookup CharacterNameLookup { get; } = new EsiCharacterNameLookup();

		public ProgramIconCache ProgramIcons => ProgramIconCache.Shared;

		public Bitmap TryReadWindowIcon(IntPtr window, int processId, string programName, Func<int, bool> isKnownEveClient = null)
		{
			IntPtr iconHandle = User32NativeMethods.GetWindowIconHandle(window, processId, programName, isKnownEveClient);
			return WindowsPlatform.CopyIconHandleToBitmap(iconHandle);
		}

		// Clones a non-owned HICON into a managed Bitmap EVE-O owns. Icon.FromHandle creates a non-owning wrapper,
		// so disposing it never calls DestroyIcon on the other program's handle.
		internal static Bitmap CopyIconHandleToBitmap(IntPtr iconHandle)
		{
			if (iconHandle == IntPtr.Zero)
			{
				return null;
			}

			try
			{
				using (Icon icon = Icon.FromHandle(iconHandle))
				{
					return icon.ToBitmap();
				}
			}
			catch (ArgumentException)
			{
				// Icon.FromHandle throws ArgumentException when the HICON is invalid or was freed by the other program
				return null;
			}
			catch (ExternalException)
			{
				// Icon.ToBitmap throws Win32Exception/ExternalException when GDI+ cannot convert a stale or invalid HICON
				return null;
			}
		}

		// The start time and the mask are read through a PROCESS_QUERY_LIMITED_INFORMATION handle; the client is opened with
		// PROCESS_SET_INFORMATION only when its mask must change, and that handle checks the start time again first, so a pid
		// Windows gave to another process in between is left alone
		public void SetProcessAffinity(int processId, IntPtr affinity, long expectedStartTime = 0)
		{
			long startTime;
			IntPtr handle = Kernel32NativeMethods.OpenProcess(Kernel32NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)processId);
			if (handle == IntPtr.Zero)
			{
				throw new Win32Exception();
			}

			try
			{
				if (!Kernel32NativeMethods.GetProcessTimes(handle, out startTime, out _, out _, out _))
				{
					return;
				}

				if ((expectedStartTime != 0) && (startTime != expectedStartTime))
				{
					return;
				}

				if (!Kernel32NativeMethods.GetProcessAffinityMask(handle, out IntPtr processAffinity, out IntPtr systemAffinity))
				{
					throw new Win32Exception();
				}

				// Only the cores of the client's processor group: SetProcessAffinityMask refuses a mask with a core the system
				// mask lacks (a PC with more than 64 logical cores, or one the mask counts past). None left: nothing to set
				affinity = new IntPtr(affinity.ToInt64() & systemAffinity.ToInt64());
				if (affinity == IntPtr.Zero)
				{
					return;
				}

				if (processAffinity == affinity)
				{
					return;
				}
			}
			finally
			{
				Kernel32NativeMethods.CloseHandle(handle);
			}

			handle = Kernel32NativeMethods.OpenProcess(
				Kernel32NativeMethods.PROCESS_SET_INFORMATION | Kernel32NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION,
				false,
				(uint)processId);
			if (handle == IntPtr.Zero)
			{
				throw new Win32Exception();
			}

			try
			{
				if (!Kernel32NativeMethods.GetProcessTimes(handle, out long setStartTime, out _, out _, out _) || (setStartTime != startTime))
				{
					return;
				}

				if (!Kernel32NativeMethods.SetProcessAffinityMask(handle, affinity))
				{
					throw new Win32Exception();
				}
			}
			finally
			{
				Kernel32NativeMethods.CloseHandle(handle);
			}
		}

		public void SetCurrentProcessPriority(bool raised)
		{
			using (var currentProcess = Process.GetCurrentProcess())
			{
				currentProcess.PriorityClass = raised ? ProcessPriorityClass.AboveNormal : ProcessPriorityClass.Normal;
			}
		}

		public string GetProcessName(int processId)
		{
			using (var process = Process.GetProcessById(processId))
			{
				return process.ProcessName;
			}
		}

		public DateTime UtcNow => DateTime.UtcNow;

		public DateTime Now => DateTime.Now;

		public long Milliseconds => _stopwatch.ElapsedMilliseconds;

		public Task Delay(int ms) => Task.Delay(ms);

		public void Sleep(int ms) => Thread.Sleep(ms);
	}
}
