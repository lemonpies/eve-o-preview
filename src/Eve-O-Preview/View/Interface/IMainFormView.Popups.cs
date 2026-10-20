using System;
using System.Drawing;

namespace EveOPreview.View
{
	// The settings of the two windows of the Characters page, "Cores…" and "Login screens…" (the others they show are in
	// IMainFormView.cs). The windows are made when their button is clicked, so the view keeps these values and the windows show them
	public partial interface IMainFormView
	{
		// The "0"/"1" text CoreAffinityMask reads; "All cores" is the empty text
		string DefaultCoreAffinity { get; set; }
		bool EveOPriorityHigh { get; set; }
		// No preview for a client at the login screen
		bool HideLoginClientThumbnail { get; set; }
		// Where the previews of clients at the login screen start (Advanced)
		Point LoginThumbnailLocation { get; set; }

		Action<string> DefaultCoreAffinityChanged { get; set; }
		Action<bool> EveOPriorityHighChanged { get; set; }
		Action<bool> HideLoginClientThumbnailChanged { get; set; }
		Action<Point> LoginThumbnailLocationChanged { get; set; }

		// Selects the page with this key (such as "CharactersTabPage"); does nothing for a key no page has
		void ShowPage(string pageName);
		// The player moved to this page (its key)
		Action<string> PageSelected { get; set; }
	}
}
