using System;

namespace EveOPreview.View
{
	// The update notice's three actions; closing the window is Later
	public enum UpdateNoticeChoice
	{
		Open,
		Later,
		Skip
	}

	public partial interface IMainFormView
	{
		// MainForm.Show, the one call that starts EVE-O's message loop, which a test never makes: the start's update check begins here
		Action RunStarting { get; set; }

		// The app-wide "Check for a newer version when EVE-O starts" (the Preferences window), and an edit of it
		bool CheckForUpdates { get; set; }
		Action<bool> CheckForUpdatesChanged { get; set; }

		// The start's notice: a window of its own, not modal and not on top; chosen is called once, however it closes
		void ShowUpdateNotice(string name, string why, Action<UpdateNoticeChoice> chosen);
	}
}
