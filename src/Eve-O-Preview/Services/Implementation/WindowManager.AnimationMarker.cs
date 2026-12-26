using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Implementation
{
	// A small marker file next to the priority ledger that exists only while EVE-O has Windows' minimize animation off
	// (TurnOffAnimation until RestoreAnimation). When EVE-O's process ends during that wait (an unhandled exception on
	// another thread ends it with Environment.Exit, or it is killed), the finally that puts the animation back never runs;
	// the next start finds the marker and puts the animation back as found
	public partial class WindowManager
	{
		private const string ANIMATION_MARKER_FILE_NAME = "EVE-O-Preview-animation.marker";

		// Set by Program.Main only: a test process never runs Main, so a test writes no marker unless it sets a path of its own. Asked each
		// time, so the marker follows the profiles when they move next to the exe while EVE-O runs (ConfigurationStorage.EnablePortable)
		internal static Func<string> AnimationMarkerPath { get; set; }

		// How far two reads of this Windows session's boot time may differ and still be the same boot (the clock may be set
		// in between). A marker from an earlier boot is not acted on: a restart reads the setting from the user's profile again
		private static readonly TimeSpan BootTimeTolerance = TimeSpan.FromMinutes(1);

		// Next to the priority ledger (PriorityLedger.DefaultPath), by the same rule: read after DecideUseAppdata has chosen the folder
		internal static string DefaultAnimationMarkerPath()
		{
			return Path.Combine(ConfigurationStorage.DiagnosticsDirectory(), ANIMATION_MARKER_FILE_NAME);
		}

		// At start, before anything is minimized: puts back an animation an earlier run turned off and never put back
		internal static void PutBackAnimationLeftOff()
		{
			WindowManager.PutBackAnimationLeftOff(WindowManager.AnimationMarkerPath?.Invoke(), WindowManager.BootTimeUtc());
		}

		internal static void PutBackAnimationLeftOff(string markerPath, DateTime bootTimeUtc)
		{
			if (string.IsNullOrEmpty(markerPath) || !File.Exists(markerPath))
			{
				return;
			}

			try
			{
				string[] lines = File.ReadAllLines(markerPath);
				if ((lines.Length >= 2)
					&& int.TryParse(lines[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int settingToRestore)
					&& (settingToRestore != NO_ANIMATION)
					&& long.TryParse(lines[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long markerBootTicks)
					&& (Math.Abs(bootTimeUtc.Ticks - markerBootTicks) <= BootTimeTolerance.Ticks))
				{
					ANIMATIONINFO param = new ANIMATIONINFO();
					param.cbSize = (uint)Marshal.SizeOf(typeof(ANIMATIONINFO));
					// Only while it is still off: a value set since then is someone else's
					if ((User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_GETANIMATION, (int)param.cbSize, ref param, 0) != 0)
						&& (param.iMinAnimate == NO_ANIMATION))
					{
						param.iMinAnimate = settingToRestore;
						User32NativeMethods.SystemParametersInfo(User32NativeMethods.SPI_SETANIMATION, (int)param.cbSize, ref param, 0);
					}
				}

				File.Delete(markerPath);
			}
			// The marker can't be read or deleted (locked by a virus scanner, or a read-only folder): the start goes on, and the
			// animation stays as it is
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
		}

		private static void WriteAnimationMarker(int settingToRestore)
		{
			string path = WindowManager.AnimationMarkerPath?.Invoke();
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			try
			{
				File.WriteAllText(path,
					settingToRestore.ToString(CultureInfo.InvariantCulture) + Environment.NewLine
					+ WindowManager.BootTimeUtc().Ticks.ToString(CultureInfo.InvariantCulture) + Environment.NewLine);
			}
			// The marker can't be written (locked by a virus scanner, or a read-only folder): the minimize goes on without it, as
			// earlier
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
		}

		private static void DeleteAnimationMarker()
		{
			string path = WindowManager.AnimationMarkerPath?.Invoke();
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			try
			{
				File.Delete(path);
			}
			// The marker can't be deleted (locked by a virus scanner): the animation is back already, and the next start puts it
			// back only if it is off then
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
		}

		// When this Windows session booted: the tick count includes time asleep, so it holds across sleep
		private static DateTime BootTimeUtc()
		{
			return DateTime.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);
		}
	}
}
