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
	}
}