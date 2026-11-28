using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Overlay page's components table in a page too narrow for its longer texts (a language with longer words, 35 % longer in the
	// pseudo-locale walk): the Highlight block's headings wrap at the width the rows above them give their column, rather than widen it
	// over a colour swatch and a thickness box and take the Dummy preview's column past the page's edge. Where the table fits, or where
	// the wrap would not make it fit, they keep one line. Done again whenever the page's layout is (a resize, a language change)
	public partial class MainForm
	{
		private void FitHighlightHeadings(int tableWidth)
		{
			TableLayoutPanel table = this.OverlayComponentsTable;
			Label[] headings = { this.ActiveClientOutlineStyleLabel, this.HighlightColorLabel, this.HighlightThicknessLabel };
			foreach (Label heading in headings)
			{
				MainForm.SetMaximumWidth(heading, 0);
			}

			if (table.GetPreferredSize(Size.Empty).Width <= tableWidth)
			{
				return;
			}

			foreach (Label heading in headings)
			{
				int column = table.GetColumn(heading);
				int room = table.Controls.Cast<Control>()
					.Where(cell => !(cell is Label label && headings.Contains(label)) && (table.GetColumn(cell) == column) && (table.GetColumnSpan(cell) == 1))
					.Select(cell => (cell.AutoSize ? cell.GetPreferredSize(Size.Empty).Width : cell.Width) + cell.Margin.Horizontal)
					.DefaultIfEmpty(0)
					.Max();
				MainForm.SetMaximumWidth(heading, Math.Max(0, room - heading.Margin.Horizontal));
			}

			// A wrap that still leaves the table wider than the page only costs the page a line of its height, which the default window's
			// host has no room for (SettingsWindowTests.Task958_TheOverlayPage_FitsTheDefaultWindowsHost_InEveryLanguage)
			if (table.GetPreferredSize(Size.Empty).Width > tableWidth)
			{
				foreach (Label heading in headings)
				{
					MainForm.SetMaximumWidth(heading, 0);
				}
			}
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
