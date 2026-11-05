using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// Layouts of the settings window that give way when the texts are longer than the width they sit in (a language with longer words,
	// 35 % longer in the pseudo-locale walk): the EVE windows card's two rows of choices, and the three position pickers of the Overlay
	// page. Each is done again whenever the page's layout is (a resize, a language change)
	public partial class MainForm
	{
		private TableLayoutPanel _windowsChoiceGrid;
		private FlowLayoutPanel _pickersRow;

		// The EVE windows card's choices in a page totalWidth wide: beside their labels when both fit the card, else under them
		private void FitWindowsChoiceGrid(int totalWidth)
		{
			if (this._windowsChoiceGrid == null)
			{
				return;
			}

			int frame = Math.Max(0, this.WindowsStyleGroupBox.Width - this.WindowsStyleGroupBox.DisplayRectangle.Width);
			SegmentedChoiceControl.FitRule11Grid(this._windowsChoiceGrid, totalWidth - frame - this._windowsChoiceGrid.Margin.Horizontal);
		}

		// The Overlay page's three pickers (name position, label position, cycle group indicator position) side by side: the last picker's
		// label takes the width the others leave in the row and wraps to more lines past it, so the row stays inside its card. The others
		// keep their own width, since they are short and a long word of them could not wrap
		private void FitPickerLabels(int rowWidth)
		{
			if (this._pickersRow == null)
			{
				return;
			}

			int margins = this._pickersRow.Margin.Horizontal + this._pickersRow.Controls.Cast<Control>().Sum(column => column.Margin.Horizontal);
			int others = this._pickersRow.Controls.Cast<Control>().Take(this._pickersRow.Controls.Count - 1).Sum(column => column.GetPreferredSize(Size.Empty).Width);
			this.CycleGroupIndicatorPositionLabel.MaximumSize = new Size(Math.Max(1, rowWidth - margins - others), 0);
		}
	}
}
