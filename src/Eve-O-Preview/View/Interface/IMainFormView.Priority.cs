using System;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		bool PriorityBoostEnabled { get; set; }
		string DefaultCoreAffinity { get; set; }
		bool PriorityBoostNextInCycle { get; set; }
		bool EveOPriorityHigh { get; set; }

		Action<bool> PriorityBoostEnabledChanged { get; set; }
		Action<string> DefaultCoreAffinityChanged { get; set; }
		Action<bool> PriorityBoostNextInCycleChanged { get; set; }
		Action<bool> EveOPriorityHighChanged { get; set; }
	}
}
