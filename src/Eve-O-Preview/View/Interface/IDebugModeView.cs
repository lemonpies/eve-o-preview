using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// Debug mode's card and its reminder, as the presenter sees them; wired as ILaunchGroupsView is, so IMainFormView keeps its
	// members. The card is in the Setup page's "EVE-O files and logs" window (MainForm.FilesAndLogs.cs)
	public interface IDebugModeView
	{
		Action<bool> DebugModeChanged { get; set; }
		Action DeleteLogsRequested { get; set; }
		// The card was made (its window opened): the card's folder size is read again
		Action DebugModeCardShown { get; set; }
		// The clients the active profile has settings for ("EVE - Name"), asked for when Collect diagnostics leaves character names
		// out. A default member, like the view's others: a view with no card ignores it
		Func<IReadOnlyList<string>> DiagnosticsClientTitles { get => null; set { } }
		void SetDebugMode(bool on, string folder, long folderBytes);
		void ShowDebugModeReminder(int days, int sessions, long folderBytes, Action<Services.Implementation.DebugModeReminderChoice> chosen);
	}
}
