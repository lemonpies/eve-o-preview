using System.Windows.Forms;

namespace EveOPreview.View
{
	// The "Characters" page, part 2b: the hotkey cell's accessible default action. A text cell's own default action only selects it,
	// so an accessibility tool's Invoke (a screen reader, Narrator) never opened the hotkey box that a click or F2 opens. The cell
	// answers it with the click's own path (CharactersGrid_CellClick), as the gear does through its button cell
	public partial class MainForm
	{
		private sealed class CharacterHotkeyCell : DataGridViewTextBoxCell
		{
			protected override AccessibleObject CreateAccessibilityInstance()
			{
				return new CharacterHotkeyCellAccessibleObject(this);
			}

			// Nested here because DataGridViewCellAccessibleObject is a protected member of DataGridViewCell
			private sealed class CharacterHotkeyCellAccessibleObject : DataGridViewCellAccessibleObject
			{
				private readonly CharacterHotkeyCell _cell;

				public CharacterHotkeyCellAccessibleObject(CharacterHotkeyCell cell)
					: base(cell)
				{
					this._cell = cell;
				}

				// Selects the cell as before, then does what a click on it does; the box already open for this row stays as it is
				public override void DoDefaultAction()
				{
					base.DoDefaultAction();

					DataGridView grid = this._cell.DataGridView;
					MainForm form = grid?.FindForm() as MainForm;
					int rowIndex = this._cell.RowIndex;
					if ((form == null) || (rowIndex < 0) || (form._characterHotkeyRowIndex == rowIndex))
					{
						return;
					}

					form.CharactersGrid_CellClick(grid, new DataGridViewCellEventArgs(this._cell.ColumnIndex, rowIndex));
				}
			}
		}
	}
}
