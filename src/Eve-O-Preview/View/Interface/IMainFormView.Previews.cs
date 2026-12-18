using System;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		bool EnableThumbnailSnap { get; set; }
		Action<bool> EnableThumbnailSnapChanged { get; set; }

		// The Other settings dialog of the Previews page: the previews' refresh period and resize timeout (ms), and the Wine compatibility
		// mode (usable in the Linux build only). Pushed at every profile load; an edit reports the value as it is now
		int ThumbnailRefreshPeriod { get; set; }
		int ThumbnailResizeTimeoutPeriod { get; set; }
		bool EnableWineCompatibilityMode { get; set; }
		Action<int> ThumbnailRefreshPeriodChanged { get; set; }
		Action<int> ThumbnailResizeTimeoutPeriodChanged { get; set; }
		Action<bool> EnableWineCompatibilityModeChanged { get; set; }
	}
}
