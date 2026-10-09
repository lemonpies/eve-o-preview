using System.Collections.Generic;

namespace EveOPreview.Services
{
	public interface IProcessMonitor
	{
		IProcessInfo GetMainProcess();
		ICollection<IProcessInfo> GetAllProcesses();
		// A removed EVE client window whose process still runs, with no main window at this scan, comes with MainWindowLost
		// set, and its process id (see VanishGrace); every other removed window is closed
		void GetUpdatedProcesses(out ICollection<IProcessInfo> addedProcesses, out ICollection<IProcessInfo> updatedProcesses, out ICollection<IProcessInfo> removedProcesses);

		// For the Other programs tab: a program's windows (never EVE's), and the running programs that have windows
		IReadOnlyList<(System.IntPtr Handle, string Title, string AppId)> GetProgramWindows(string processName);
		IReadOnlyList<string> GetProgramsWithWindows();

		// The EVE client processes that had no window at the last GetUpdatedProcesses (still starting): the launch-line route
		// counts them in a burst of launches. Only their ids; nothing is asked of Windows for them
		IReadOnlyCollection<int> EveProcessesWithoutWindow { get; }

		// The window is reported as new the next time it is found
		void Forget(System.IntPtr handle);
	}
}