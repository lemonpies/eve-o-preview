using System;

namespace EveOPreview.View
{
	public partial interface IMainFormView
	{
		// The page list stays as wide as when it is open (on by default); false: the player minimized it with "Minimize menu" (an
		// app-wide setting, MainForm.NavStrip.Pin.cs)
		bool KeepMenuOpen { get; set; }
		Action<bool> KeepMenuOpenChanged { get; set; }
	}
}
