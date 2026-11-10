using System;
using EveOPreview.Services.Interop;

namespace EveOPreview.Services.Implementation
{
	// "The start time of process X" (client-identity design 2.7), the only thing this class does. Windows only: L1.Tests runs it
	// on the simulated Kernel32 to pin its handle rights; the other unit tests use IProcessStartTimeSource fakes.
	// Allowed: a process handle with PROCESS_QUERY_LIMITED_INFORMATION only, GetProcessTimes on it, CloseHandle at once. The
	// handle lives inside TryGetStartTimeUtc and never leaves it; nothing else is called with it. It is its own handle, not the
	// priority booster's. The creation time is a UTC FILETIME, the clock the launcher's log uses.
	public sealed class ProcessStartTimeSource : IProcessStartTimeSource
	{
		private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

		public bool TryGetStartTimeUtc(int processId, out DateTime startTimeUtc)
		{
			startTimeUtc = default;
			if (processId <= 0)
			{
				return false;
			}

			IntPtr handle = Kernel32NativeMethods.OpenProcess(ProcessStartTimeSource.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)processId);
			if (handle == IntPtr.Zero)
			{
				return false;
			}

			try
			{
				if (!Kernel32NativeMethods.GetProcessTimes(handle, out long creationTime, out _, out _, out _) || (creationTime <= 0))
				{
					return false;
				}

				startTimeUtc = DateTime.FromFileTimeUtc(creationTime);
				return true;
			}
			// FileTime before DateTime.MinValue (1601-01-01 UTC) or invalid timestamp: return false
			catch (ArgumentOutOfRangeException)
			{
				return false;
			}
			finally
			{
				Kernel32NativeMethods.CloseHandle(handle);
			}
		}
	}
}
