using EveOPreview.Configuration;
using EveOPreview.Services.Interop;
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace EveOPreview.Services.Implementation
{
	public partial class WindowManager : IWindowManager
	{
		#region Private constants
		private const int WINDOW_SIZE_THRESHOLD = 300;
		private const int NO_ANIMATION = 0;
		#endregion

		#region Private fields
#if LINUX
		private readonly bool _enableWineCompatabilityMode;
		private readonly bool _inFlatpak;
		private string _wmctrlLocation;
		private string _flatpakSpawnLocation;
		private readonly PickActivationNote _pickActivation = new PickActivationNote();
#endif
		#endregion


		public WindowManager(IThumbnailConfiguration configuration)
		{
#if LINUX
			this._enableWineCompatabilityMode = configuration.EnableWineCompatibilityMode;
			this._inFlatpak = WmctrlCommand.IsFlatpak(Environment.GetEnvironmentVariable("container"));
			if (this._inFlatpak)
			{
				// In the Flatpak, flatpak-spawn runs wmctrl on the host, found there by its PATH
				this._flatpakSpawnLocation = FindLinuxBinLocation(WmctrlCommand.FLATPAK_SPAWN, WmctrlCommand.FlatpakSpawnPaths);
			}
			else
			{
				// The override first, then PATH, then the known folders (WmctrlCommand.WmctrlFolders)
				this._wmctrlLocation = FindLinuxBinLocation(WmctrlCommand.WMCTRL, WmctrlCommand.WmctrlFolders(
					Environment.GetEnvironmentVariable(WmctrlCommand.WMCTRL_VARIABLE), Environment.GetEnvironmentVariable("PATH")));
				if (this._enableWineCompatabilityMode)
				{
					// Every switch in Wine compatibility mode needs wmctrl: the player is told at the start, before the first key
					WindowManager.WmctrlMissing.Needed(this._wmctrlLocation);
				}
			}
#endif
			// Composition is always enabled for Windows 8+
			this.IsCompositionEnabled =
				((Environment.OSVersion.Version.Major == 6) && (Environment.OSVersion.Version.Minor >= 2)) // Win 8 and Win 8.1
				|| (Environment.OSVersion.Version.Major >= 10) // Win 10
				|| DwmNativeMethods.DwmIsCompositionEnabled(); // In case of Win 7 an API call is required
			_animationParam.cbSize = (System.UInt32)Marshal.SizeOf(typeof(ANIMATIONINFO));
		}
#if LINUX
		// The first of paths that holds command, its folder as listed (Unix style), or null, logged once with every folder
		// looked in
		private string FindLinuxBinLocation(string command, System.Collections.Generic.IReadOnlyList<string> paths)
		{
			string location = WmctrlCommand.FindLocation(command, paths, System.IO.File.Exists);
			if (location == null)
			{
				WriteToLog($"[{DateTime.Now}] Error: {command} not found in expected locations. Looked in: {string.Join(", ", paths)}."
					+ (command == WmctrlCommand.WMCTRL ? $" Set {WmctrlCommand.WMCTRL_VARIABLE} to the path of {command} to name it." : string.Empty));
			}

			return location;
		}

		// The player's notice that wmctrl is missing, once per session: MainFormPresenter sets how it is shown
		internal static readonly WmctrlMissingNotice WmctrlMissing = new WmctrlMissingNotice();

		// The Linux build's wmctrl diagnostics only (FindLinuxBinLocation, WineActivateWindow): in the crash dump, next to the exe or,
		// when that folder can't be written, where the dump goes then (ExceptionHandler.DumpFolders)
		private void WriteToLog(string message)
		{
			try
			{
				if (ExceptionHandler.AppendToDump(message + Environment.NewLine) == null)
				{
					Console.WriteLine($"Failed to write to log file: {message}");
				}
			}
			// Diagnostic logging fallback: don't crash if the log directory is read-only or inaccessible
			catch (Exception ex)
			{
				Console.WriteLine($"Failed to write to log file: {ex.Message}");
			}
		}
#endif

		private int? _currentAnimationSetting = null;
		private ANIMATIONINFO _animationParam = new ANIMATIONINFO();
		// Guards the two fields above: the exit handler (RestoreAnimationAtExit) may run on another thread while the UI thread
		// waits for a minimize. Held only around the SystemParametersInfo calls, never across that wait
		private readonly object _animationLock = new object();

		// The longest the exit handler waits for the UI thread to leave TurnOffAnimation or RestoreAnimation
		private const int ANIMATION_EXIT_WAIT_MS = 500;

		public bool IsCompositionEnabled { get; }

		public IntPtr GetForegroundWindowHandle()
		{
			return User32NativeMethods.GetForegroundWindow();
		}

		public void TurnOffAnimation()
		{
			lock (_animationLock)
			{
				_currentAnimationSetting = null;
				_animationParam.cbSize = (uint)Marshal.SizeOf(typeof(ANIMATIONINFO));
				var currentAnimationSetup = User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_GETANIMATION, (int)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
				if (currentAnimationSetup == 0 || _animationParam.iMinAnimate == NO_ANIMATION)
				{
					return;
				}

				_currentAnimationSetting = _animationParam.iMinAnimate;
				// Written before the change, so a start after a crash at any point from here on finds it
				WindowManager.WriteAnimationMarker(_animationParam.iMinAnimate);
				// An exit while the animation is off (a crash on another thread ends the process with Environment.Exit, and the
				// finally in MinimizeWindow never runs) puts it back at once; RestoreAnimation removes the handler again, so it is
				// registered only while the animation is off
				AppDomain.CurrentDomain.ProcessExit -= this.RestoreAnimationAtExit;
				AppDomain.CurrentDomain.ProcessExit += this.RestoreAnimationAtExit;
				_animationParam.iMinAnimate = NO_ANIMATION;
				User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_SETANIMATION, (int)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
			}
		}

		public void RestoreAnimation()
		{
			lock (_animationLock)
			{
				if (!_currentAnimationSetting.HasValue)
				{
					return;
				}

				int settingToRestore = _currentAnimationSetting.Value;
				_currentAnimationSetting = null;
				AppDomain.CurrentDomain.ProcessExit -= this.RestoreAnimationAtExit;

				_animationParam.cbSize = (uint)Marshal.SizeOf(typeof(ANIMATIONINFO));
				var currentAnimationSetup = User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_GETANIMATION, (int)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
				if (currentAnimationSetup != 0 && _animationParam.iMinAnimate == settingToRestore)
				{
					WindowManager.DeleteAnimationMarker();
					return;
				}

				_animationParam.iMinAnimate = settingToRestore;
				User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_SETANIMATION, (int)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
				WindowManager.DeleteAnimationMarker();
			}
		}

		// Raised by an exit while the animation is off (see TurnOffAnimation). Waits a bounded time for the lock, so a UI thread
		// stuck inside TurnOffAnimation or RestoreAnimation never holds the exit; the marker then covers it at the next start
		private void RestoreAnimationAtExit(object sender, EventArgs e)
		{
			if (!Monitor.TryEnter(_animationLock, ANIMATION_EXIT_WAIT_MS))
			{
				return;
			}

			try
			{
				this.RestoreAnimation();
			}
			// A throw out of an exit handler would skip the ones after it, which put back the clients' priority, transitions and
			// caption bars; the marker still puts the animation back at the next start
			catch (Exception)
			{
			}
			finally
			{
				Monitor.Exit(_animationLock);
			}
		}

		// if building for LINUX the window handling is slightly different
#if LINUX
		private void WindowsActivateWindow(IntPtr handle, bool focus)
		{
		    if ( focus) {
				User32NativeMethods.SetForegroundWindow(handle);
            }
			uint style = User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_STYLE);

			WindowManager._lastActivateRestored = (style & InteropConstants.WS_MINIMIZE) == InteropConstants.WS_MINIMIZE;
			if ((style & InteropConstants.WS_MINIMIZE) == InteropConstants.WS_MINIMIZE)
			{
				// A pick posts this twice (PickActivationNote), so not a bare SW_RESTORE (see RestoreCommand)
				User32NativeMethods.ShowWindowAsync(handle, WindowManager.RestoreCommand(handle));
			}
		}

		// false: nothing raised the window (no title, or the switch is dropped)
		private bool WineActivateWindow(IntPtr handle, string windowName)
		{
			// On Wine it is not possible to manipulate windows directly.
			// They are managed by native Window Manager
			// So a separate command-line utility is used
			if (string.IsNullOrEmpty(windowName))
			{
				return false;
			}

			// wmctrl (in a Flatpak flatpak-spawn) wasn't found at the start, which FindLinuxBinLocation logged once: nothing is
			// started (Process.Start would try "/wmctrl" and throw at every switch), and the switch is dropped as one wmctrl
			// couldn't start (WmctrlFailed)
			if ((this._inFlatpak ? this._flatpakSpawnLocation : this._wmctrlLocation) == null)
			{
				this.LastForegroundRefused = true;
				if (!this._inFlatpak)
				{
					// Told at the start already: a dropped switch never tells it again (WmctrlMissingNotice)
					WindowManager.WmctrlMissing.Needed(this._wmctrlLocation);
				}

				return false;
			}

			// The client's X11 window id (issue #109): every login screen is titled "EVE", and -F -a <title> raises the first of
			// them whatever client was picked. No id (Wine's Wayland driver, an older Wine) keeps the title form
			string windowId = WmctrlCommand.WindowId(handle, User32NativeMethods.GetWineX11WindowId);

			bool started = false;
			bool hasProcess = false;
			bool exited = false;
			int exitCode = 0;
			try
			{
				// wmctrl -i -a 0x<id>, or without an id wmctrl -F -a <title>; in a flatpak behind flatpak-spawn --host to run wmctrl
				// outside the sandbox. Started directly, without a shell: the title is one argument and is never run as a command.
				var processStartInfo = WmctrlCommand.CreateStartInfo(this._inFlatpak, this._wmctrlLocation, this._flatpakSpawnLocation, windowId, windowName);

				using (var process = System.Diagnostics.Process.Start(processStartInfo))
				{
					// Under Wine a Unix binary may start without a process handle: Process.Start then returns null though wmctrl ran
					started = true;
					hasProcess = process != null;
					if (hasProcess)
					{
						exited = process.WaitForExit(1000);
						if (exited)
						{
							exitCode = process.ExitCode;
						}
						else
						{
							WriteToLog($"[{DateTime.Now}] executing wmctrl - timed out after 1000 ms");
						}
					}
				}
			}
			// Wine/Flatpak environment: don't crash if wmctrl or flatpak-spawn is missing or cannot be started
			catch (Exception ex)
			{
				WriteToLog($"[{DateTime.Now}] executing wmctrl - Exception: {ex.Message}");
			}

			// The switch is dropped (SwitchActiveClient), the client left kept up, as for a refusal on Windows
			if (WindowManager.WmctrlFailed(started, hasProcess, exited, exitCode))
			{
				this.LastForegroundRefused = true;
				WriteToLog($"[{DateTime.Now}] executing wmctrl - " + (started ? $"exit code {exitCode}" : "not started") + ", the switch is dropped"
					+ (windowId != null ? $" (window id {windowId})" : string.Empty));
				return false;
			}

			return true;
		}

        public void ActivateWindow(IntPtr handle, string windowName, bool focus)
        {
            if (this._enableWineCompatabilityMode)
            {
                bool onPoolThread = Thread.CurrentThread.IsThreadPoolThread;
                var (raisedAlready, number) = this._pickActivation.Begin(handle, onPoolThread, Environment.TickCount64);
                if (!raisedAlready && this.WineActivateWindow(handle, windowName) && onPoolThread)
                {
                    this._pickActivation.Raised(handle, number, Environment.TickCount64);
                }
            }
            else
            {
                this.WindowsActivateWindow(handle, focus);
            }
        }

        public void MinimizeWindow(IntPtr handle, bool enableAnimation)
		{
			if (enableAnimation)
			{
				User32NativeMethods.SendMessage(handle, InteropConstants.WM_SYSCOMMAND, InteropConstants.SC_MINIMIZE, 0);
			}
			else
			{
				WINDOWPLACEMENT param = new WINDOWPLACEMENT();
				param.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
				User32NativeMethods.GetWindowPlacement(handle, ref param);
				param.showCmd = User32NativeMethods.SW_MINIMIZE;
				User32NativeMethods.SetWindowPlacement(handle, ref param);
			}
		}

#endif

#if LINUX
		// The calling thread's own, as LastActivateRestored: a thumbnail pick activates once on a pool thread before its switch
		// (ThumbnailManager.Picks), and a wmctrl that fails there must not drop a cycle key's switch running on the UI thread
		// at that moment. Only the switch's own activation on the UI thread (SwitchActiveClient) counts
		[ThreadStatic]
		private static bool _lastForegroundRefused;
		public bool LastForegroundRefused
		{
			get => WindowManager._lastForegroundRefused;
			set => WindowManager._lastForegroundRefused = value;
		}
#else
		public bool LastForegroundRefused { get; set; }
#endif

		// The Linux build's wmctrl (WineActivateWindow): did it fail to bring the window up? Not started (Process.Start threw:
		// wmctrl or flatpak-spawn missing), or ended within its wait with an exit code other than 0 (wmctrl -a: no window has
		// that title or id). Started without a process handle (Process.Start returned null) is an unknown result, not a failure.
		// One still running at the end of the wait isn't a failure either: it may yet do it. A wmctrl that exits 0 without
		// doing anything is not caught. Outside LINUX so the unit tests reach it
		internal static bool WmctrlFailed(bool started, bool hasProcess, bool exited, int exitCode)
		{
			return !started || (hasProcess && exited && (exitCode != 0));
		}

		// The Linux build's preview pick activates twice: on a pool thread (ThumbnailManager.Picks), then in SwitchActiveClient on
		// the UI thread. Notes that the first raised the window, so the second starts no wmctrl of its own. The note serves the
		// next activation only, and not for long: a later one must raise the window again. Outside LINUX so the unit tests reach it
		internal sealed class PickActivationNote
		{
			internal const long MAX_AGE_MS = 500;
			private readonly object _lock = new object();
			private long _activations;
			private IntPtr _raised;
			private long _raisedAt;

			// Every activation starts here. RaisedAlready: this one, off the pool, needs no wmctrl. Number is for Raised
			public (bool RaisedAlready, long Number) Begin(IntPtr handle, bool onPoolThread, long nowMs)
			{
				lock (this._lock)
				{
					bool raisedAlready = !onPoolThread && (handle != IntPtr.Zero) && (handle == this._raised) && (nowMs - this._raisedAt <= MAX_AGE_MS);
					this._raised = IntPtr.Zero;
					return (raisedAlready, ++this._activations);
				}
			}

			// A pool thread's activation raised the window. Not noted when another activation began meanwhile
			public void Raised(IntPtr handle, long number, long nowMs)
			{
				lock (this._lock)
				{
					if (number == this._activations)
					{
						this._raised = handle;
						this._raisedAt = nowMs;
					}
				}
			}
		}

		// The Linux build's notice that wmctrl wasn't found: without it every switch in Wine compatibility mode is dropped
		// (WineActivateWindow), and the crash dump's line is all that said so. Told at most once per session, whichever comes
		// first of the start-up lookup and a dropped switch, and from any thread (a preview pick activates on a pool thread):
		// the presenter's show posts the notice to the UI thread, so it is posted once, never once per key. A lookup before the
		// presenter set its show is told when it does. Outside LINUX so the unit tests reach it; only the Linux build feeds it
		// (WmctrlMissing)
		internal sealed class WmctrlMissingNotice
		{
			// 1 once a lookup found no wmctrl, 1 once the notice was handed to the presenter
			private int _missing;
			private int _told;
			private Action _show;

			// wmctrl's folder as the lookup found it, or null: null tells the notice, unless it was told already
			public void Needed(string location)
			{
				if (location != null)
				{
					return;
				}

				Interlocked.Exchange(ref this._missing, 1);
				this.Tell();
			}

			// How the notice is shown (MainFormPresenter): a lookup that failed before this is told now
			public void SetShow(Action show)
			{
				Interlocked.Exchange(ref this._show, show);
				if (Volatile.Read(ref this._missing) == 1)
				{
					this.Tell();
				}
			}

			private void Tell()
			{
				Action show = Volatile.Read(ref this._show);
				if ((show != null) && (Interlocked.Exchange(ref this._told, 1) == 0))
				{
					show();
				}
			}
		}

		// Did the last ActivateWindow on this thread post a restore (the window was minimized)
		[ThreadStatic]
		private static bool _lastActivateRestored;
		public bool LastActivateRestored => WindowManager._lastActivateRestored;

		public void ActivateWindow(IntPtr handle, AnimationStyle animation, bool focus)
		{
			if (focus)
			{
				this.LastForegroundRefused = !User32NativeMethods.SetForegroundWindow(handle);
			}

			uint style = User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_STYLE);

			WindowManager._lastActivateRestored = (style & InteropConstants.WS_MINIMIZE) == InteropConstants.WS_MINIMIZE;
			if ((style & InteropConstants.WS_MINIMIZE) == InteropConstants.WS_MINIMIZE)
			{
				int restore = WindowManager.RestoreCommand(handle);
				// The restore is posted (ShowWindowAsync), carried out later by the client's thread. A system-wide
				// animation toggle here would restore before the client acts on it (review P2-08); the client window's
				// own no-transitions flag covers it when set (NoAnimationEve and NoAnimationGlobal / ClientTransitions)
				User32NativeMethods.ShowWindowAsync(handle, restore);
			}
		}

		// false: the minimize message wasn't carried out within MINIMIZE_TIMEOUT_MS (see SendMinimize)
		public bool MinimizeWindow(IntPtr handle, AnimationStyle animation, bool enableAnimation, uint timeoutMs = WindowManager.MINIMIZE_TIMEOUT_MS)
		{
			if (enableAnimation)
			{
				switch (animation)
				{
					case AnimationStyle.OriginalAnimation:
						return WindowManager.SendMinimize(handle, timeoutMs);
					case AnimationStyle.NoAnimationGlobal:
						// The system-wide animation is off only while EVE-O waits, and back on however that ends
						TurnOffAnimation();
						try
						{
							return WindowManager.SendMinimize(handle, timeoutMs);
						}
						finally
						{
							RestoreAnimation();
						}
					case AnimationStyle.NoAnimationEve:
						return WindowManager.SendMinimize(handle, timeoutMs);
				}
			}
			else
			{
				switch (animation)
				{
					case AnimationStyle.OriginalAnimation:
						// Animation at Shown: Minimize all and a refused switch leave the setting every application shares alone
						return WindowManager.SendMinimize(handle, timeoutMs);
					case AnimationStyle.NoAnimationGlobal:
						TurnOffAnimation();
						try
						{
							return WindowManager.SendMinimize(handle, timeoutMs);
						}
						finally
						{
							RestoreAnimation();
						}
					case AnimationStyle.NoAnimationEve:
						return WindowManager.SendMinimize(handle, timeoutMs);
				}
			}
			return true;
		}

		// How long EVE-O waits for a client to carry out the minimize message it sends (defect 6, SW-05: a Ctrl+click on a
		// frozen client blocked EVE-O for as long as the client was frozen). Ordinary hitches (a first frame after a restore,
		// about 500 ms) stay under it and are waited out as before
		public const uint MINIMIZE_TIMEOUT_MS = IWindowManager.MINIMIZE_TIMEOUT_MS;

		// The minimize message (WM_SYSCOMMAND, SC_MINIMIZE), as SendMessage sent it, waited for timeoutMs at most (by default
		// MINIMIZE_TIMEOUT_MS; less when a Minimize all has spent most of its budget, see MinimizeBudget).
		// false: not carried out within that time; Windows drops a SendMessageTimeout that timed out, so MinimizeWaiting posts
		// MinimizeWindowAsync (ShowWindowAsync SW_MINIMIZE) instead. Not SMTO_ABORTIFHUNG: the flag stays off because the
		// lab-measured behaviour does not depend on it now (for a client Windows takes as hung it returns at once without
		// waiting out timeoutMs).
		private static bool SendMinimize(IntPtr handle, uint timeoutMs)
		{
			return User32NativeMethods.SendMessageTimeout(handle, (uint)InteropConstants.WM_SYSCOMMAND, new IntPtr(InteropConstants.SC_MINIMIZE), IntPtr.Zero,
				User32NativeMethods.SMTO_NORMAL, timeoutMs, out IntPtr _) != IntPtr.Zero;
		}

	}
}
