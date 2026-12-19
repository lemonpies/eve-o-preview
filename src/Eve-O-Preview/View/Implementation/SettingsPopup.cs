using System;
using System.Windows.Forms;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The base of the small windows the settings window opens on top of itself (the "Other…" window of a character, the Cores…
	// and Login screens… windows of the Characters page; settings GUI plan 10.11 P13, P14, P16). They are on DialogBase like the
	// wizard and the import dialog, made when their button is clicked and disposed when they close (plan 9.2 rule 1). This class
	// gives them the helpers they share (the dark caption of the settings window comes from DialogBase, like every dialog's).
	internal abstract partial class SettingsPopup : DialogBase
	{
		protected int U(int logical)
		{
			return this.LogicalToDeviceUnits(logical);
		}

		// One backstop after the window has finished showing (any OS/WinForms DPI scaling on show has settled): lay the dialog out
		// once so self-sizing controls and cards match the final font and DPI
		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			if (!this.IsDisposed && !this.CloseRequestedBeforeShown)
			{
				this.PerformLayout();
			}
		}
	}
}
