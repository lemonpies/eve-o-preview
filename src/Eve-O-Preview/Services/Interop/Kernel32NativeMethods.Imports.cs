using System;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
	static partial class Kernel32NativeMethods
	{
		[DllImport("kernel32.dll", SetLastError = true)]
		public static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, uint processId);

		[DllImport("kernel32.dll")]
		public static extern bool CloseHandle(IntPtr handle);

		[DllImport("kernel32.dll", SetLastError = true)]
		public static extern uint GetPriorityClass(IntPtr process);

		[DllImport("kernel32.dll", SetLastError = true)]
		public static extern bool SetPriorityClass(IntPtr process, uint priorityClass);

		[DllImport("kernel32.dll", SetLastError = true)]
		public static extern bool GetProcessTimes(
			IntPtr hProcess,
			out long lpCreationTime,
			out long lpExitTime,
			out long lpKernelTime,
			out long lpUserTime);

		[DllImport("kernel32.dll", SetLastError = true)]
		public static extern bool GetProcessAffinityMask(
			IntPtr hProcess,
			out IntPtr lpProcessAffinityMask,
			out IntPtr lpSystemAffinityMask);

		[DllImport("kernel32.dll", SetLastError = true)]
		public static extern bool SetProcessAffinityMask(
			IntPtr hProcess,
			IntPtr dwProcessAffinityMask);
	}
}
