using System;
using System.Drawing;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		bool EnableThumbnailSnap { get; set; }

		// The hidden size limits have no control; the reset of the Edge snapping card raises these to put the defaults back
		Action<Size> ThumbnailMinimumSizeChanged { get; set; }
		Action<Size> ThumbnailMaximumSizeChanged { get; set; }
		Action<bool> EnableThumbnailSnapChanged { get; set; }
	}
}
