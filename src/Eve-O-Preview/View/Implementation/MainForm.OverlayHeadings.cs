using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Overlay page's components table in a page narrower than the table asks. In English too: at the default window it asked 870 px of
	// a page of 756 and the Dummy preview's column lay past the window's edge (r326's pictures). The default window's host has about 20 px
	// of height to spare. At the default window's width and above, the Dummy preview keeps its column while the table fits there, and else
	// takes the wraps below, each only while the table does not fit and the page still fits the host; where neither the width nor the
	// height is enough, the Dummy preview moves to the Status events block (step 4) and the wraps run again. Under that width (the page
	// may scroll there) the Highlight headings wrap whatever the width and the Dummy preview moves where the table or the host does not
	// hold it. The steps:
	//  1. The Highlight block's headings wrap at the width of the controls under them (a line of height)
	//  2. The other headings wrap so too (another line)
	//  3. The components' boxes wrap, the widest column in a longer language (their rows grow)
	//  4. The Dummy preview's heading and button leave the last column for the Status events block, whose cells from the font column on
	//     are empty: the heading in the block's heading row, the button beside Status events, one line high like the font buttons above;
	//     a longer text takes up to three of those cells (DummyButtonSpan) so it keeps its one line
	// A heading or a box wraps only at a space, so never narrower than its longest word. Done again whenever the page's layout is (a resize,
	// a language change), so a window wide enough for the eight columns gets them back
	public partial class MainForm
	{
		// What the window's width exceeds the page's by (the margins and the scroll bar's room), in logical pixels
		private const int DefaultPageMargin = 100;

		// The Dummy preview's heading (the button is OpenDummyPreviewButton)
		private Label _dummyPreviewHeader;

		// The steps that cost height are weighed against the page host's height (pageAsk: the page's height as it stands): a step that would
		// make a page that fits the host scroll is not taken, and the table keeps the width of the step before. A wider table is cut by the
		// window's edge, as earlier, but only in a language that has neither the width nor the height (the longer languages;
		// docs/language-debt.md names which and by how many px); a page that scrolls already takes every step
		private void FitComponentsTable(int tableWidth, Func<int> pageAsk)
		{
			TableLayoutPanel table = this.OverlayComponentsTable;
			Label[] headings = table.Controls.OfType<Label>().Where(label => (label != this._dummyPreviewHeader) && (table.GetColumnSpan(label) == 1)).ToArray();
			CheckBox[] boxes = table.Controls.OfType<CheckBox>().Where(box => (table.GetColumn(box) == MainForm.ComponentColumn) && (table.GetColumnSpan(box) == 1)).ToArray();
			// The host as it stands, and no more than the default window's: the page asks no more than that with the switch on either, whose
			// window is taller (Task958_TheOverlayPage_FitsTheDefaultWindowsHost_InEveryLanguage). While the page is lent to the setup wizard,
			// the host is the wizard's screen (MainForm.OverlayLend.cs)
			int defaultHost = this.LogicalToDeviceUnits(Ui.DefaultWindowHeight - Ui.TopBarHeight - Ui.FooterHeight);
			int host = Math.Min(defaultHost, this.OverlayLentHostHeight() ?? ((this._pageHost != null) ? this._pageHost.Height : defaultHost));
			// At the default window's width and above (the scroll bar of a page that asks too much included), the Dummy preview keeps its
			// column where the table fits there (its width from the font buttons' limit): no wrap, no added line. Else it takes the Status
			// events cells and the wraps follow only while the page fits the host. Under that width (scrolling is allowed) the steps below run
			if (tableWidth >= this.LogicalToDeviceUnits(Ui.DefaultWindowWidth - MainForm.DefaultPageMargin))
			{
				this.PlaceDummyPreview(inItsColumn: true);
				// Unwrapped first, so the height compared is the page's as it stands without the wraps an earlier pass left
				this.WrapComponentsTable(headings, boxes, 0, tableWidth);
				if (MainForm.Fits(table, tableWidth))
				{
					return;
				}

				// The wraps, while the page still fits the host: the column asks no more height than the cells do
				bool columnFitsTheHost = pageAsk() <= host;
				for (int step = 1; step <= 3; step++)
				{
					this.WrapComponentsTable(headings, boxes, step, tableWidth);
					if (columnFitsTheHost && (pageAsk() > host))
					{
						break;
					}

					if (MainForm.Fits(table, tableWidth))
					{
						return;
					}
				}

				// Neither the width nor the height is enough for the column: the Dummy preview takes the Status events cells
				this.WrapComponentsTable(headings, boxes, 0, tableWidth);
				this.PlaceDummyPreview(inItsColumn: false, wideButton: true);
				this.WrapMovedDummy(headings, boxes, tableWidth, pageAsk, host);
				return;
			}

			// The Highlight headings wrap whatever the width. The Dummy preview keeps its column only where the table fits and the page still
			// fits the host: its two-line heading and its wrapped neighbours cost height the Status events block's cells do not
			this.WrapComponentsTable(headings, boxes, 1, tableWidth);
			this.PlaceDummyPreview(inItsColumn: true);
			if (MainForm.Fits(table, tableWidth) && (pageAsk() <= host))
			{
				return;
			}

			this.PlaceDummyPreview(inItsColumn: false);
			if (MainForm.Fits(table, tableWidth))
			{
				return;
			}

			bool fitsTheHost = pageAsk() <= host;
			for (int step = 1; step <= 3; step++)
			{
				this.WrapComponentsTable(headings, boxes, step, tableWidth);
				if (fitsTheHost && (pageAsk() > host))
				{
					this.WrapComponentsTable(headings, boxes, Math.Max(step - 1, 1), tableWidth);
					return;
				}

				if (MainForm.Fits(table, tableWidth))
				{
					return;
				}
			}
		}

		// The wraps, one step at a time, with the Dummy preview in the Status events cells, until the table fits or the next wrap would make
		// a page that fits the host scroll
		private void WrapMovedDummy(Label[] headings, CheckBox[] boxes, int tableWidth, Func<int> pageAsk, int host)
		{
			TableLayoutPanel table = this.OverlayComponentsTable;
			bool fits = pageAsk() <= host;
			for (int step = 1; (step <= 3) && !MainForm.Fits(table, tableWidth); step++)
			{
				this.WrapComponentsTable(headings, boxes, step, tableWidth);
				if (fits && (pageAsk() > host))
				{
					this.WrapComponentsTable(headings, boxes, step - 1, tableWidth);
					return;
				}
			}
		}

		// The wraps up to the step: none (0), the Highlight block's headings (1), every heading (2), the components' boxes too (3)
		private void WrapComponentsTable(Label[] headings, CheckBox[] boxes, int step, int tableWidth)
		{
			TableLayoutPanel table = this.OverlayComponentsTable;
			foreach (Control control in headings.Concat<Control>(boxes))
			{
				MainForm.SetMaximumWidth(control, 0);
			}

			if (step >= 1)
			{
				int highlightRow = table.GetRow(this.HighlightColorLabel);
				MainForm.WrapHeadings(table, headings.Where(heading => table.GetRow(heading) == highlightRow).ToArray());
			}

			if (step >= 2)
			{
				MainForm.WrapHeadings(table, headings);
			}

			if (step >= 3)
			{
				MainForm.WrapBoxes(boxes, table.GetPreferredSize(Size.Empty).Width - tableWidth);
				MainForm.WrapHeadings(table, headings.Where(heading => table.GetColumn(heading) == MainForm.ComponentColumn).ToArray());
			}

			// The table's own layout, so the width it asks next is the one of these wraps and not the one it counted before them
			table.PerformLayout();
		}

		private static bool Fits(TableLayoutPanel table, int tableWidth)
		{
			return table.GetPreferredSize(Size.Empty).Width <= tableWidth;
		}

		// Each heading as wide as the widest control under it in its column, or its longest word where that is wider
		private static void WrapHeadings(TableLayoutPanel table, Label[] headings)
		{
			foreach (Label heading in headings)
			{
				int column = table.GetColumn(heading);
				int room = table.Controls.Cast<Control>()
					.Where(cell => !(cell is Label) && (table.GetColumn(cell) == column) && (table.GetColumnSpan(cell) == 1))
					.Select(cell => (cell.AutoSize ? cell.GetPreferredSize(Size.Empty).Width : cell.Width) + cell.Margin.Horizontal)
					.DefaultIfEmpty(0)
					.Max() - heading.Margin.Horizontal;
				room = Math.Max(room, MainForm.WidestWord(heading));
				MainForm.SetMaximumWidth(heading, 0);
				if (heading.GetPreferredSize(Size.Empty).Width > room)
				{
					MainForm.SetMaximumWidth(heading, room);
				}
			}
		}

		// The components' boxes narrower by the width the table is too wide, each down to its longest word and its check mark
		private static void WrapBoxes(CheckBox[] boxes, int excess)
		{
			if (boxes.Length == 0)
			{
				return;
			}

			int target = boxes.Max(box => box.GetPreferredSize(Size.Empty).Width) - excess;
			foreach (CheckBox box in boxes)
			{
				int width = box.GetPreferredSize(Size.Empty).Width;
				if (width > target)
				{
					int checkMark = width - TextRenderer.MeasureText(box.Text, box.Font).Width;
					MainForm.SetMaximumWidth(box, Math.Max(target, checkMark + MainForm.WidestWord(box)));
				}
			}
		}

		// The Dummy preview's heading and button: over each other in the table's last column, the button two rows high, or in the Status
		// events block, the heading in its heading row and the button beside Status events, both in the font column
		private void PlaceDummyPreview(bool inItsColumn, bool wideButton = false)
		{
			TableLayoutPanel table = this.OverlayComponentsTable;
			Label heading = this._dummyPreviewHeader;
			Button button = this.OpenDummyPreviewButton;
			int eventsRow = table.GetRow(this.GameLogEnabledCheckBox);
			TableLayoutPanelCellPosition headingCell = inItsColumn
				? new TableLayoutPanelCellPosition(MainForm.DummyColumn, 0)
				: new TableLayoutPanelCellPosition(MainForm.FontColumn, eventsRow - 1);
			if (table.GetCellPosition(heading).Equals(headingCell))
			{
				return;
			}

			table.SuspendLayout();
			if (inItsColumn)
			{
				// The sizes BuildComponentsTable and BuildOpenDummyPreviewButton gave them, taken from the controls they match (two swatches
				// wide, two font buttons high; the gap of a block's heading), so they follow a change of scale the page has had since
				int gap = this.ActiveClientOutlineStyleLabel.Margin.Top;
				int edge = this.btnLabelFont.Margin.Left;
				button.Size = new Size(2 * this.OverlayLabelColorButton.Width, 2 * this.btnLabelFont.Height);
				table.SetCellPosition(heading, headingCell);
				table.SetCellPosition(button, new TableLayoutPanelCellPosition(MainForm.DummyColumn, 1));
				table.SetRowSpan(button, 2);
					table.SetColumnSpan(button, 1);
				heading.Margin = new Padding(gap, edge, edge, 0);
				button.Margin = new Padding(gap, edge, edge, edge);
			}
			else
			{
				table.SetRowSpan(button, 1);
				table.SetCellPosition(heading, headingCell);
				table.SetCellPosition(button, new TableLayoutPanelCellPosition(MainForm.FontColumn, eventsRow));
				// The heading stands as the block's other headings do, and the button as the font buttons above it: as wide and as high, where
				// its text fits them on one line, else the two lines of its own column
				heading.Margin = table.GetControlFromPosition(MainForm.PositionColumn, eventsRow - 1).Margin;
				button.Margin = this.btnLabelFont.Margin;
				int room = new Control[] { this.btnLabelFont, this.SystemNameLabelFontButton, this.ClientLabelFontButton }.Max(font => font.Width);
				int oneLine;
				// A longer text takes the font colour column's cell too (empty in these rows), so the button stays one line high
				int span = this.DummyButtonSpan(wideButton, out oneLine);
				table.SetColumnSpan(button, span);
				if (span > 1)
				{
					button.Size = new Size(oneLine, this.btnLabelFont.Height);
				}
				else if (oneLine <= room)
				{
					button.Size = new Size(room, this.btnLabelFont.Height);
				}
			}

			// The heading wraps over the button it names
			table.SetColumnSpan(heading, table.GetColumnSpan(button));
			heading.MaximumSize = new Size(button.Width, 0);
			MainForm.TabByCells(table);
			table.ResumeLayout(true);
		}

		// How many columns the button in the Status events cells takes, from the font column on: one where its text fits a font button's
		// width, and more (the cells beside are empty) where it fits that on one line and wideButton is set; else one, with its two lines
		private int DummyButtonSpan(bool wideButton, out int oneLine)
		{
			int room = new Control[] { this.btnLabelFont, this.SystemNameLabelFontButton, this.ClientLabelFontButton }.Max(font => font.Width);
			oneLine = TextRenderer.MeasureText(this.OpenDummyPreviewButton.Text, this.OpenDummyPreviewButton.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width
				+ this.LogicalToDeviceUnits(16);
			int swatch = this.OverlayLabelColorButton.Width + this.OverlayLabelColorButton.Margin.Horizontal;
			// Up to nearly two swatches beyond the font button: a longer text (the pseudo-locale's) keeps the two lines of the font column
			return ((oneLine <= room) || !wideButton) ? 1 : ((oneLine <= room + swatch) ? 2 : ((oneLine <= room + (7 * swatch / 4)) ? 3 : 1));
		}

		// The widest word of a control's text, as wide as the control needs it
		private static int WidestWord(Control control)
		{
			return control.Text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
				.Select(word => TextRenderer.MeasureText(word, control.Font).Width)
				.DefaultIfEmpty(0)
				.Max() + control.Padding.Horizontal;
		}

		// A width of 0 leaves the control as wide as its text
		private static void SetMaximumWidth(Control control, int width)
		{
			Size maximum = new Size(width, 0);
			if (control.MaximumSize != maximum)
			{
				control.MaximumSize = maximum;
			}
		}
	}
}
