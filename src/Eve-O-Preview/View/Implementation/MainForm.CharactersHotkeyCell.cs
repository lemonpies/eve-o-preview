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

				// Selects the cell as before, then does what a click on it does. The box already open for this row is checked first and
				// left alone: selecting the cell would move the focus from the box, and the box's Leave would close it
				public override void DoDefaultAction()
				{
					DataGridView grid = this._cell.DataGridView;
					MainForm form = grid?.FindForm() as MainForm;
					int rowIndex = this._cell.RowIndex;
					if ((form != null) && (rowIndex >= 0) && (form._characterHotkeyRowIndex == rowIndex))
					{
						return;
					}

					base.DoDefaultAction();

					if ((form == null) || (rowIndex < 0))
					{
						return;
					}

					form.CharactersGrid_CellClick(grid, new DataGridViewCellEventArgs(this._cell.ColumnIndex, rowIndex));
				}
			}
		}
	}
}
