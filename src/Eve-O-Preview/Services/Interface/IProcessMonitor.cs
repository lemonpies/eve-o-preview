using System.Collections.Generic;

namespace EveOPreview.Services
{
	public interface IProcessMonitor
	{
		ProcessInfo GetMainProcess();
		ICollection<ProcessInfo> GetAllProcesses();
		// A removed EVE client window whose process still runs, with no main window at this scan, comes with MainWindowLost
		// set, and its process id (see VanishGrace); every other removed window is closed
		void GetUpdatedProcesses(out ICollection<ProcessInfo> addedProcesses, out ICollection<ProcessInfo> updatedProcesses, out ICollection<ProcessInfo> removedProcesses);

		// For the Other programs tab: a program's windows (never EVE's), and the running programs that have windows
		IReadOnlyList<(System.IntPtr Handle, string Title, string AppId)> GetProgramWindows(string processName);
		IReadOnlyList<string> GetProgramsWithWindows();

		// The Add application dialog's icon of one of those windows, while it is open: read only after a fresh read of Windows' list
		// of processes names the window's process as this program and not as EVE. A copy the caller owns and disposes; null when there is none
		System.Drawing.Bitmap ReadProgramWindowIcon(System.IntPtr window, string program);

		// The EVE client processes that had no window at the last GetUpdatedProcesses (still starting): the launch-line route
		// counts them in a burst of launches. Only their ids; nothing is asked of Windows for them
		IReadOnlyCollection<int> EveProcessesWithoutWindow { get; }

		// The other programs' windows of the last GetUpdatedProcesses, top of the z-order first across all processes, whether each is
		// styled always-on-top, and whether it is cloaked (listed before, and now on another virtual desktop or suspended)
		IReadOnlyList<(System.IntPtr Handle, bool IsTopMost, bool IsCloaked)> OtherProgramWindows { get; }
	}
}