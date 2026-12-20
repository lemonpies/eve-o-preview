using System;

namespace EveOPreview.View
{
	// The settings of the Login screens window of the General page (the others it shows are in
	// IMainFormView.cs). The window is made when its button is clicked, so the view keeps these values and the window shows them
	public partial interface IMainFormView
	{
		// No preview for a client at the login screen (the window's "Show preview for a client at the login screen" box, the other way round)
		bool HideLoginClientThumbnail { get; set; }

		Action<bool> HideLoginClientThumbnailChanged { get; set; }

		// Selects the page with this key (such as "CharactersTabPage") and says true; false, and nothing changes, for a key no page has
		bool ShowPage(string pageName);
	}
}
