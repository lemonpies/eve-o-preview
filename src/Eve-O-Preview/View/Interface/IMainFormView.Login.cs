using System;
using System.Drawing;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		// Profile settings that are new on the Login screens page; the ones that moved to it are in IMainFormView.cs
		bool HideLoginClientThumbnail { get; set; }
		// Where the previews of clients at the login screen start (Advanced)
		Point LoginThumbnailLocation { get; set; }

		Action<bool> HideLoginClientThumbnailChanged { get; set; }
		Action<Point> LoginThumbnailLocationChanged { get; set; }
	}
}
