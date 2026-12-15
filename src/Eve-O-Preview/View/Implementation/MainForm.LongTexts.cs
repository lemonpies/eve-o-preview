using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// Layouts of the settings window that give way when the texts are longer than the width they sit in (a language with longer words,
	// 35 % longer in the pseudo-locale walk): the two position pickers of the Overlay
	// page. Each is done again whenever the page's layout is (a resize, a language change)
	public partial class MainForm
	{
		private FlowLayoutPanel _pickersRow;

		// The Overlay page's two pickers (name position, cycle group indicator position) side by side: the second picker's label takes the
		// width the first one leaves in the row and wraps to a second line past it, so the row stays inside its card. The first label keeps
		// its own width, since it is short and a long word of it could not wrap
		private void FitPickerLabels(int rowWidth)
		{
			if (this._pickersRow == null)
			{
				return;
			}

			int margins = this._pickersRow.Margin.Horizontal + this._pickersRow.Controls.Cast<Control>().Sum(column => column.Margin.Horizontal);
			int first = this._pickersRow.Controls[0].GetPreferredSize(Size.Empty).Width;
			this.CycleGroupIndicatorPositionLabel.MaximumSize = new Size(Math.Max(1, rowWidth - margins - first), 0);
		}
	}
}
