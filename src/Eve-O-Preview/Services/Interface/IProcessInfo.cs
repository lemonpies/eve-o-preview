using System;

namespace EveOPreview.Services
{
	public interface IProcessInfo
	{
		IntPtr Handle { get; }
		string Title { get; }
		int Id { get; }
		// The window's process is EVE's, by its name (set for the windows ProcessMonitor.GetUpdatedProcesses finds)
		bool IsEveClient { get; }
		// The window's process name, as ExecutablesToPreview lists it (set for the windows GetUpdatedProcesses finds)
		string ProgramName { get; }
		// Only for a removed EVE client window: its process is still running, but its main window read 0 at this scan (the
		// client is recreating its window, or it is hidden for a moment). A closed window's process is gone or has another
		// main window (see VanishGrace)
		bool MainWindowLost { get; }
	}
}