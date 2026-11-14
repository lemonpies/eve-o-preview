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

	// What the Preferences window's update line says
	public enum UpdateStatusKind
	{
		// No check ran this session (the check at start is off, or this is a build for the test suite)
		NotChecked,
		Checking,
		// A newer version is out: its name, with the link
		Newer,
		// No valid file names a newer version than this one
		Newest,
		// No source gave a valid file (no network, the repository not public yet, no file there)
		NoAnswer
	}

	public partial interface IMainFormView
	{
		// MainForm.Show, the one call that starts EVE-O's message loop, which a test never makes: the start's update check begins here
		Action RunStarting { get; set; }

		// The app-wide "Check for a newer version when EVE-O starts" (the Preferences window), and an edit of it
		bool CheckForUpdates { get; set; }
		Action<bool> CheckForUpdatesChanged { get; set; }

		// The Preferences window's Check now, and its link to the newer version's page
		Action UpdateCheckNowRequested { get; set; }
		Action UpdatePageLinkActivated { get; set; }

		// The setup wizard's Game log screen box for the same setting
		Action<bool> WizardCheckForUpdatesChosen { get; set; }

		// The Preferences window's update line: name is the newer version's for Newer, otherwise unused
		void SetUpdateStatus(UpdateStatusKind kind, string name);

		// The start's notice: a window of its own, not modal and not on top; chosen is called once, however it closes
		void ShowUpdateNotice(string name, string why, Action<UpdateNoticeChoice> chosen);
	}
}
