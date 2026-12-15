using System;
using System.Drawing;

namespace EveOPreview.View
{
	// The settings of the Login screens window of the General page (the others it shows are in
	// IMainFormView.cs). The window is made when its button is clicked, so the view keeps these values and the window shows them
	public partial interface IMainFormView
	{
		// No preview for a client at the login screen
		bool HideLoginClientThumbnail { get; set; }
		// Where the previews of clients at the login screen start (Advanced)
		Point LoginThumbnailLocation { get; set; }

		Action<bool> HideLoginClientThumbnailChanged { get; set; }
		Action<Point> LoginThumbnailLocationChanged { get; set; }

		// Selects the page with this key (such as "CharactersTabPage") and says true; false, and nothing changes, for a key no page has
		bool ShowPage(string pageName);
	}
}
