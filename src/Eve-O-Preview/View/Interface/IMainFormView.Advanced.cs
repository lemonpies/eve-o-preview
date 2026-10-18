using System;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		bool ShowAdvancedOptions { get; set; }
		Action<bool> ShowAdvancedOptionsChanged { get; set; }
		void SetAdvancedOptionsDifferenceCount(int count);
	}
}
