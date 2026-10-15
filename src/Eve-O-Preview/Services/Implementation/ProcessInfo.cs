using System;

namespace EveOPreview.Services
{
	public sealed class ProcessInfo
	{
		public ProcessInfo(IntPtr handle, string title, int id, bool isEveClient = false, string programName = null, bool mainWindowLost = false)
		{
			this.Handle = handle;
			this.Title = title;
			this.Id = id;
			this.IsEveClient = isEveClient;
			this.ProgramName = programName;
			this.MainWindowLost = mainWindowLost;
		}

		public IntPtr Handle { get; }
		public string Title { get; }
		public int Id { get; }
		// The window's process is EVE's, by its name (set for the windows ProcessMonitor.GetUpdatedProcesses finds)
		public bool IsEveClient { get; }
		// The window's process name, as ExecutablesToPreview lists it (set for the windows GetUpdatedProcesses finds)
		public string ProgramName { get; }
		// Only for a removed EVE client window: its process is still running, but its main window read 0 at this scan (the
		// client is recreating its window, or it is hidden for a moment). A closed window's process is gone or has another
		// main window (see VanishGrace)
		public bool MainWindowLost { get; }
	}
}