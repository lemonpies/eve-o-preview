using System;
using System.Drawing;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		Size ThumbnailMinimumSize { get; set; }
		Size ThumbnailMaximumSize { get; set; }
		bool EnableThumbnailSnap { get; set; }
		int HideThumbnailsDelay { get; set; }

		Action<Size> ThumbnailMinimumSizeChanged { get; set; }
		Action<Size> ThumbnailMaximumSizeChanged { get; set; }
		Action<bool> EnableThumbnailSnapChanged { get; set; }
		Action<int> HideThumbnailsDelayChanged { get; set; }
	}
}
