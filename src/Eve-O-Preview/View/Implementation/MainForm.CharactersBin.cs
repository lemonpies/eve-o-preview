using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Characters" page, part 8: the bin of a member's row. a member's row of the Cycle groups tab has a bin, which takes the
	// character out of that group only, with no question (it is one drag away from being put back); forgetting is done in the Settings
	// column. The gear that stood after it, with its menu, went: the Settings column holds its actions
	// (MainForm.CharactersSettingsActions.cs)
	public partial class MainForm
	{
		private const string CharacterRemoveColumn = "RemoveColumn";
		private const string RemoveGlyph = "🗑";

		// The bin of a member's row: a button column, the grid's last, shown in the Groups layout only (ApplyCharactersViewColumns); its glyph
		// is drawn by CharactersGrid_RemoveCellPainting, its click handled by CharactersGrid_CellContentClick
		private DataGridViewButtonColumn BuildCharacterRemoveColumn()
		{
			return new DataGridViewButtonColumn
			{
				Name = MainForm.CharacterRemoveColumn,
				HeaderText = string.Empty,
				Width = this.LogicalToDeviceUnits(32),
				SortMode = DataGridViewColumnSortMode.NotSortable,
				Text = MainForm.RemoveGlyph,
				UseColumnTextForButtonValue = true,
				FlatStyle = FlatStyle.Standard,
				Visible = false
			};
		}

		// The bin was clicked (or Enter, F2 or Space on its cell): the character leaves the group its row is listed under and keeps its
		// others. Nothing is asked. Internal so the tests can click without a mouse
		internal void RemoveFromSection(CharacterGridItem item)
		{
			if ((item == null) || item.IsHeader || (item.GroupIndex < 0))
			{
				return;
			}

			this.ApplyCharacterGroups(item.Row, this.GroupIndexesOf(item.Row).Where(group => group != item.GroupIndex).ToList());
		}

		// The look of the bin cell: the glyph in the symbol font and the palette's text colour in place of the grid's own button, which is
		// light in the dark look
		private void CharactersGrid_RemoveCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
		{
			if ((e.RowIndex < 0) || (e.ColumnIndex < 0) || e.Handled || (this._charactersGrid.Columns[e.ColumnIndex].Name != MainForm.CharacterRemoveColumn))
			{
				return;
			}

			e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground);
			using (Font symbols = new Font("Segoe UI Symbol", MainForm.BodyFont.Size + 2f))
			{
				TextRenderer.DrawText(e.Graphics, MainForm.RemoveGlyph, symbols, e.CellBounds, Ui.CurrentPalette.BodyText,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
			}

			if (this._charactersGrid.Focused && ReferenceEquals(this._charactersGrid.CurrentCell, this._charactersGrid[e.ColumnIndex, e.RowIndex]))
			{
				ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(e.CellBounds, -2, -2));
			}

			e.Handled = true;
		}
	}
}
