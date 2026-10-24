using System;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		// "Keep menu open": the page list stays as wide as when it is open (an app-wide setting, MainForm.NavStrip.Pin.cs)
		bool KeepMenuOpen { get; set; }
		Action<bool> KeepMenuOpenChanged { get; set; }
	}
}
