using EveOPreview.Configuration;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Input;
using System.Windows.Media.Media3D;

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
#endif
		private const string EXCEPTION_DUMP_FILE_NAME = "EVE-O-Preview.log";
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
				this._wmctrlLocation = FindLinuxBinLocation(WmctrlCommand.WMCTRL);
			}
#endif
			// Composition is always enabled for Windows 8+
			this.IsCompositionEnabled = 
				((Environment.OSVersion.Version.Major == 6) && (Environment.OSVersion.Version.Minor >= 2)) // Win 8 and Win 8.1
				|| (Environment.OSVersion.Version.Major >= 10) // Win 10
				|| DwmNativeMethods.DwmIsCompositionEnabled(); // In case of Win 7 an API call is requiredWin 7
			_animationParam.cbSize = (System.UInt32)Marshal.SizeOf(typeof(ANIMATIONINFO));
		}
#if LINUX
		private string FindLinuxBinLocation(string command, string[] paths = null)
		{
			// Check common paths for command
			paths ??= new[] { "/run/host/usr/bin", "/bin", "/usr/bin" };
			foreach (var path in paths)
			{
			    string locationToCheck = $"{path}/{command}";
				if (System.IO.File.Exists(locationToCheck))
				{
					string binLocation = System.IO.Path.GetDirectoryName(locationToCheck);
					string binLocationUnixStyle = binLocation.Replace("\\", "/");

					return binLocationUnixStyle;
				}
			}

			WriteToLog($"[{DateTime.Now}] Error: {command} not found in expected locations.");
			return null;
		}
#endif

		private void WriteToLog(string message)
		{
			try
			{
				System.IO.File.AppendAllText(Path.Combine(AppContext.BaseDirectory, EXCEPTION_DUMP_FILE_NAME), message + Environment.NewLine);
			}
			// Diagnostic logging fallback: don't crash if the log directory is read-only or inaccessible
			catch (Exception ex)
			{
				Console.WriteLine($"Failed to write to log file: {ex.Message}");
			}
		}

		private int? _currentAnimationSetting = null;
		private ANIMATIONINFO _animationParam = new ANIMATIONINFO();

		public bool IsCompositionEnabled { get; }

		public IntPtr GetForegroundWindowHandle()
		{
			return User32NativeMethods.GetForegroundWindow();
		}

		public void TurnOffAnimation()
		{
			_currentAnimationSetting = null;
			_animationParam.cbSize = (uint)Marshal.SizeOf(typeof(ANIMATIONINFO));
			var currentAnimationSetup = User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_GETANIMATION, (int)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
			if (currentAnimationSetup == 0 || _animationParam.iMinAnimate == NO_ANIMATION)
			{
				return;
			}

			_currentAnimationSetting = _animationParam.iMinAnimate;
			_animationParam.iMinAnimate = NO_ANIMATION;
			User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_SETANIMATION, (int)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
		}

		public void RestoreAnimation()
		{
			if (!_currentAnimationSetting.HasValue)
			{
				return;
			}

			int settingToRestore = _currentAnimationSetting.Value;
			_currentAnimationSetting = null;

			_animationParam.cbSize = (uint)Marshal.SizeOf(typeof(ANIMATIONINFO));
			var currentAnimationSetup = User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_GETANIMATION, (int)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
			if (currentAnimationSetup != 0 && _animationParam.iMinAnimate == settingToRestore)
			{
				return;
			}

			_animationParam.iMinAnimate = settingToRestore;
			User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_SETANIMATION, (int)Marshal.SizeOf(typeof(ANIMATIONINFO)), ref _animationParam, 0);
		}

		// if building for LINUX the window handling is slightly different
#if LINUX
		private void WindowsActivateWindow(IntPtr handle, bool focus)
		{
		    if ( focus) {
				User32NativeMethods.SetForegroundWindow(handle);
            }
			uint style = User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_STYLE);

			if ((style & InteropConstants.WS_MINIMIZE) == InteropConstants.WS_MINIMIZE)
			{
				User32NativeMethods.ShowWindowAsync(handle, InteropConstants.SW_RESTORE);
			}
		}

		private void WineActivateWindow(string windowName)
		{
			// On Wine it is not possible to manipulate windows directly.
			// They are managed by native Window Manager
			// So a separate command-line utility is used
			if (string.IsNullOrEmpty(windowName))
			{
				return;
			}

			try
			{
				// wmctrl -a <title>, or in a flatpak flatpak-spawn --host wmctrl -a <title> to run wmctrl outside the sandbox.
				// Started directly, without a shell: the title is one argument and is never run as a command.
				var processStartInfo = WmctrlCommand.CreateStartInfo(this._inFlatpak, this._wmctrlLocation, this._flatpakSpawnLocation, windowName);

				using (var process = System.Diagnostics.Process.Start(processStartInfo))
				{
					process.WaitForExit();
				}
			}
			// Wine/Flatpak environment: don't crash if wmctrl or flatpak-spawn is missing or cannot be started
			catch (Exception ex)
			{
				WriteToLog($"[{DateTime.Now}] executing wmctrl - Exception: {ex.Message}");
			}
		}

        public void ActivateWindow(IntPtr handle, string windowName, bool focus)
        {
            if (this._enableWineCompatabilityMode)
            {
                this.WineActivateWindow(windowName);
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
				param.showCmd = WINDOWPLACEMENT.SW_MINIMIZE;
				User32NativeMethods.SetWindowPlacement(handle, ref param);
			}
		}

#endif

		public bool LastForegroundRefused { get; set; }

		// Did the last ActivateWindow on this thread post a restore (the window was minimized)
		[ThreadStatic]
		private static bool _lastActivateRestored;
		public bool LastActivateRestored => WindowManager._lastActivateRestored;

#if WINDOWS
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
				// own no-transitions flag covers it when set (NoAnimationEve / ClientTransitions)
				User32NativeMethods.ShowWindowAsync(handle, restore);
			}
		}

		// false: the minimize message wasn't carried out within MINIMIZE_TIMEOUT_MS (see SendMinimize)
		public bool MinimizeWindow(IntPtr handle, AnimationStyle animation, bool enableAnimation, uint timeoutMs = WindowManager.MINIMIZE_TIMEOUT_MS)
		{
			System.Diagnostics.Debug.WriteLine($"MinimizeWindow");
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
		// false: not carried out within that time; a message the wait timed out on stays queued, so the client may carry it
		// out when it next reads its queue. Not SMTO_ABORTIFHUNG: for a client Windows takes as hung (not reading its queue
		// for 5 s, a long load) it returns at once without sending, and the minimize would be lost, not late
		private static bool SendMinimize(IntPtr handle, uint timeoutMs)
		{
			return User32NativeMethods.SendMessageTimeout(handle, (uint)InteropConstants.WM_SYSCOMMAND, new IntPtr(InteropConstants.SC_MINIMIZE), IntPtr.Zero,
				User32NativeMethods.SMTO_NORMAL, timeoutMs, out IntPtr _) != IntPtr.Zero;
		}
#endif

	}
}
