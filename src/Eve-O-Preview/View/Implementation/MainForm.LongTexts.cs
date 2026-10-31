using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// Layouts of the settings window that give way when the texts are longer than the width they sit in (a language with longer words,
	// 35 % longer in the pseudo-locale walk): the EVE windows card's two rows of choices, and the two position pickers of the Overlay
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

		// The labels of the Overlay page's two pickers (name position, cycle group indicator position) side by side: each may take half of
		// the row's width and wraps to a second line past it, so the row stays inside its card
		private void FitPickerLabels(int rowWidth)
		{
			if (this._pickersRow == null)
			{
				return;
			}

			int margins = this._pickersRow.Margin.Horizontal + this._pickersRow.Controls.Cast<Control>().Sum(column => column.Margin.Horizontal);
			int each = Math.Max(1, (rowWidth - margins) / 2);
			this.OverlayPositionLabel.MaximumSize = new Size(each, 0);
			this.CycleGroupIndicatorPositionLabel.MaximumSize = new Size(each, 0);
		}
	}
}
