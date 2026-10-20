using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// The entries grid's column widths as designed (96 dpi): a column gets at least the room its header's longest word needs in the window's
		// language, because a header wraps between words only ("wiederherstellen" and "geschlossen" were cut)
		private static readonly (string Name, int Width)[] EntryColumnDesignWidths =
		{
			("EntryNameColumn", 110), ("EntryTitleContainsColumn", 130), ("EntryAppWindowColumn", 90),
			("EntryKeepUntilClosedColumn", 70), ("EntryBackgroundColumn", 120), ("EntryRestorePositionColumn", 90)
		};

		private bool _entryColumnsHooked;

		private void FitEntryColumnWidths()
		{
			if (!this._entryColumnsHooked)
			{
				// The grid takes its font from the window once it is on a page and the style gives the headers a bold one, both after the texts are first set: the widths follow
				this._entryColumnsHooked = true;
				this._entriesGrid.FontChanged += (sender, e) => this.FitEntryColumnWidths();
				this._entriesGrid.ColumnHeadersDefaultCellStyleChanged += (sender, e) => this.FitEntryColumnWidths();
			}

			Font font = this._entriesGrid.ColumnHeadersDefaultCellStyle.Font ?? this._entriesGrid.Font;
			foreach ((string name, int designWidth) in MainForm.EntryColumnDesignWidths)
			{
				DataGridViewColumn column = this._entriesGrid.Columns[name];
				int longestWord = 0;
				foreach (string word in column.HeaderText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
				{
					longestWord = Math.Max(longestWord, TextRenderer.MeasureText(word, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width);
				}

				column.Width = Math.Max(this.LogicalToDeviceUnits(designWidth), longestWord + this.LogicalToDeviceUnits(16));
			}
		}
	}
}
