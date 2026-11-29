using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Overlay page's components table in a page narrower than the table asks. In English too: at the default window it asked 870 px of
	// a page of 756 and the Dummy preview's column lay past the window's edge (r326's pictures). Two steps, each taken only when the table
	// does not fit without it: the column headings wrap at the width of the controls under them (never narrower than their longest word),
	// and then the Dummy preview's heading and button leave the last column for a row of their own under the table's blocks, the heading in
	// the components' column and the button beside it. Done again whenever the page's layout is (a resize, a language change), so a window
	// wide enough for the eight columns gets them back
	public partial class MainForm
	{
		// The empty row under the blocks the Dummy preview moves to, and its heading (the button is OpenDummyPreviewButton)
		private int _dummyPreviewRow;
		private Label _dummyPreviewHeader;

		// The margins the heading and the button have in their own column, kept for their way back from the row under the blocks
		private Padding _dummyHeaderColumnMargin;
		private Padding _dummyButtonColumnMargin;

		private void FitComponentsTable(int tableWidth)
		{
			TableLayoutPanel table = this.OverlayComponentsTable;
			Label[] headings = table.Controls.OfType<Label>().Where(label => (label != this._dummyPreviewHeader) && (table.GetColumnSpan(label) == 1)).ToArray();
			foreach (Label heading in headings)
			{
				MainForm.SetMaximumWidth(heading, 0);
			}

			this.PlaceDummyPreview(inItsColumn: true);
			if (table.GetPreferredSize(Size.Empty).Width <= tableWidth)
			{
				return;
			}

			foreach (Label heading in headings)
			{
				int column = table.GetColumn(heading);
				int room = table.Controls.Cast<Control>()
					.Where(cell => !(cell is Label) && (table.GetColumn(cell) == column) && (table.GetColumnSpan(cell) == 1))
					.Select(cell => (cell.AutoSize ? cell.GetPreferredSize(Size.Empty).Width : cell.Width) + cell.Margin.Horizontal)
					.DefaultIfEmpty(0)
					.Max() - heading.Margin.Horizontal;
				// A heading wraps only at a space: a word longer than the column's controls widens the column to the word, not past it
				room = Math.Max(room, MainForm.WidestWord(heading));
				if (heading.GetPreferredSize(Size.Empty).Width > room)
				{
					MainForm.SetMaximumWidth(heading, room);
				}
			}

			if (table.GetPreferredSize(Size.Empty).Width <= tableWidth)
			{
				return;
			}

			this.PlaceDummyPreview(inItsColumn: false);
		}

		// The Dummy preview's heading and button: over each other in the table's last column, two rows high, or in the row under the blocks,
		// the heading in the components' column and the button over the size and position columns, which are wider than it together
		private void PlaceDummyPreview(bool inItsColumn)
		{
			TableLayoutPanel table = this.OverlayComponentsTable;
			Label heading = this._dummyPreviewHeader;
			Button button = this.OpenDummyPreviewButton;
			TableLayoutPanelCellPosition headingCell = inItsColumn
				? new TableLayoutPanelCellPosition(MainForm.DummyColumn, 0)
				: new TableLayoutPanelCellPosition(MainForm.ComponentColumn, this._dummyPreviewRow);
			if (table.GetCellPosition(heading).Equals(headingCell))
			{
				return;
			}

			table.SuspendLayout();
			if (inItsColumn)
			{
				table.SetColumnSpan(button, 1);
				table.SetCellPosition(heading, headingCell);
				table.SetCellPosition(button, new TableLayoutPanelCellPosition(MainForm.DummyColumn, 1));
				table.SetRowSpan(button, 2);
				heading.Margin = this._dummyHeaderColumnMargin;
				heading.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
				button.Margin = this._dummyButtonColumnMargin;
			}
			else
			{
				this._dummyHeaderColumnMargin = heading.Margin;
				this._dummyButtonColumnMargin = button.Margin;
				table.SetRowSpan(button, 1);
				table.SetCellPosition(heading, headingCell);
				table.SetCellPosition(button, new TableLayoutPanelCellPosition(MainForm.SizeColumn, this._dummyPreviewRow));
				table.SetColumnSpan(button, MainForm.FontColumn - MainForm.SizeColumn);
				// A block of its own: the gap above it is the one above the Highlight block, and it starts at the components' edge
				int left = this.ShowThumbnailOverlaysCheckBox.Margin.Left;
				int top = this.ActiveClientOutlineStyleLabel.Margin.Top;
				heading.Margin = new Padding(left, top, heading.Margin.Right, 0);
				heading.Anchor = AnchorStyles.Left;
				button.Margin = new Padding(left, top, button.Margin.Right, button.Margin.Bottom);
			}

			MainForm.TabByCells(table);
			table.ResumeLayout(true);
		}

		// The widest word of a label's text, as wide as the label needs it
		private static int WidestWord(Label label)
		{
			return label.Text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
				.Select(word => TextRenderer.MeasureText(word, label.Font).Width)
				.DefaultIfEmpty(0)
				.Max() + label.Padding.Horizontal;
		}

		// A width of 0 leaves the label as wide as its text
		private static void SetMaximumWidth(Label label, int width)
		{
			Size maximum = new Size(width, 0);
			if (label.MaximumSize != maximum)
			{
				label.MaximumSize = maximum;
			}
		}
	}
}
