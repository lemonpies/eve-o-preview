using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// Debug mode's card and its reminder, as the presenter sees them; wired on its own (MainFormPresenter.WireDebugMode), so IMainFormView keeps
	// its members. The card is in the Setup page's EVE-BridgeView files and logs window, its summary on the page (MainForm.FilesAndLogs.cs)
	public interface IDebugModeView
	{
		Action<bool> DebugModeChanged { get; set; }
		Action DeleteLogsRequested { get; set; }
		// The card was made (its window opened): the card's folder size is read again
		Action DebugModeCardShown { get; set; }
		// The clients the active profile has settings for ("EVE - Name") and the windows open now, asked for when Collect diagnostics leaves
		// character names and window titles out. A default member, like the view's others: a view with no card ignores it
		Func<IReadOnlyList<string>> DiagnosticsClientTitles { get => null; set { } }
		// The setting, the log folder, how many log files it holds and their size
		void SetDebugMode(bool on, string folder, int logFiles, long folderBytes);
		// Delete the logs left this many files another program holds open
		void ShowLogsNotDeleted(int left) { }
		void ShowDebugModeReminder(int days, int sessions, long folderBytes, Action<Services.Implementation.DebugModeReminderChoice> chosen);
	}
}
