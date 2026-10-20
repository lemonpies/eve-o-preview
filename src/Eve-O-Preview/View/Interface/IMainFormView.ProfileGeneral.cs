using System;

namespace EveOPreview.View
{
	// The "General" page: what is per profile and is built with the page (the Designer controls of Start that moved to it are in
	// IMainFormView.cs)
	public partial interface IMainFormView
	{
		int ThumbnailRefreshPeriod { get; set; }
		int ThumbnailResizeTimeoutPeriod { get; set; }
		bool EnableWineCompatibilityMode { get; set; }
		bool PriorityBoostEnabled { get; set; }
		bool PriorityBoostNextInCycle { get; set; }
		// Run EVE-O itself at High priority (Advanced)
		bool EveOPriorityHigh { get; set; }
		// Keep the clients stacked in cycle order; shown only while Minimize inactive clients is off
		bool CycleKeepStackOrder { get; set; }

		Action<int> ThumbnailRefreshPeriodChanged { get; set; }
		Action<int> ThumbnailResizeTimeoutPeriodChanged { get; set; }
		Action<bool> EnableWineCompatibilityModeChanged { get; set; }
		Action<bool> PriorityBoostEnabledChanged { get; set; }
		Action<bool> PriorityBoostNextInCycleChanged { get; set; }
		Action<bool> EveOPriorityHighChanged { get; set; }
		Action<bool> CycleKeepStackOrderChanged { get; set; }
	}
}
