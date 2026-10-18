using System;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		int ThumbnailRefreshPeriod { get; set; }
		int ThumbnailResizeTimeoutPeriod { get; set; }
		bool EnableWineCompatibilityMode { get; set; }

		Action<int> ThumbnailRefreshPeriodChanged { get; set; }
		Action<int> ThumbnailResizeTimeoutPeriodChanged { get; set; }
		Action<bool> EnableWineCompatibilityModeChanged { get; set; }
	}
}
