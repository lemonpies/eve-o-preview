using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Characters page's grid. It is a DataGridView with one difference: a key meant for the hotkey box, a child control
	// that sits over a cell of the grid, is the box's to record and not the grid's navigation (arrows, Enter, F2, Tab). The
	// grid sees every key of its children first, in ProcessKeyPreview
	internal sealed class CharactersGridView : DataGridView
	{
		protected override bool ProcessKeyPreview(ref Message m)
		{
			if (Control.FromHandle(m.HWnd) is HotkeyInputControl)
			{
				return false;
			}

			return base.ProcessKeyPreview(ref m);
		}
	}
}
