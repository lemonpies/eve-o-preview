using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// The "Characters" page, part 3: the "Other…" button of a row and the window it opens (CharacterOtherForm), and the actions
	// that window reports its edits through (settings GUI plan 10.11 P13, P14, P16). The window is made when the button is
	// clicked and disposed when it closes (plan 9.2 rule 1): nothing of it exists at start-up or while it is closed. Forget and
	// Forget the examples are above the grid, not in the window: MainForm.CharactersForget.cs.
	public partial class MainForm
	{
		// The open "Other…" window, or null
		private CharacterOtherForm _characterOther;

		// Test seam: runs the window in place of ShowDialog (null: shown modally). A test acts on the window while it is open,
		// and no window is shown
		internal Action<DialogBase> CharacterOtherDialogRun { get; set; }

		// The open window, or null
		internal CharacterOtherForm CharacterOtherDialog => this._characterOther;

		public Action<string, CharacterOverride> CharacterOverrideSwitchedOn { get; set; }
		public Action<string, CharacterPreviewMode> CharacterPreviewModeChanged { get; set; }
		public Action<string, Color?> CharacterPlainColorChanged { get; set; }
		public Action<string, Color?> CharacterHighlightColorChanged { get; set; }
		public Action<string, Size?> CharacterPreviewSizeChanged { get; set; }
		public Action<string, ViewZoomAnchor?> CharacterZoomAnchorChanged { get; set; }
		public Action<string, string> CharacterCoreMaskChanged { get; set; }
		public Action<string, CharacterLayoutKind> CharacterLayoutResetRequested { get; set; }
		public Action<string> CharacterForgetRequested { get; set; }
		public Action CharacterExamplesForgetRequested { get; set; }
		public Action<string, OtherProgramEntry> ApplicationEntryChanged { get; set; }
		public Action<string> ApplicationEntryCreateRequested { get; set; }
		public Action<string, OtherProgramPreview> ApplicationPreviewChanged { get; set; }
		public Action<string> ApplicationEntryRemoveRequested { get; set; }
		public Action<string> ApplicationProgramRemoveRequested { get; set; }
		public Action<string> ApplicationProgramRequested { get; set; }

		// An application row's entry was renamed or made (GUI G7 step 2): the open window of the old name follows the row to its new
		// name, so the next push fills it from that row instead of greying it as gone
		public void RetitleCharacterOther(string oldTitle, string newTitle)
		{
			CharacterOtherForm open = this._characterOther;
			if ((open != null) && !open.IsDisposed && !string.IsNullOrEmpty(newTitle) && string.Equals(open.CharacterTitle, oldTitle, StringComparison.Ordinal))
			{
				open.Retitle(newTitle);
			}
		}

		// The window in the look of the settings window's pages: the page background, the V6 cards and the button and input colors
		internal void StyleSettingsPopup(Form dialog)
		{
			UiPalette palette = Ui.CurrentPalette;
			dialog.BackColor = palette.PageBack;
			dialog.ForeColor = palette.BodyText;
			dialog.Font = MainForm.BodyFont;
			foreach (Control control in MainForm.GetAllControls(dialog))
			{
				this.StyleV6Control(control);
			}
		}

		// The window for a row, made and wired, and registered as the open one until it is disposed. The row's profile pushes
		// reach it through SetCharacters
		internal CharacterOtherForm BuildCharacterOtherDialog(CharacterRow row)
		{
			CharacterOtherForm dialog = new CharacterOtherForm(this, row);
			this.ThemeSettingsPopup(dialog);

			this._characterOther = dialog;
			dialog.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._characterOther, dialog))
				{
					this._characterOther = null;
				}
			};

			// A window by its title doesn't tell its program: the presenter looks at the open window once, now the window is the open
			// one (its push reaches it), so the card shows the program's settings (GUI G7 step 3). After the click's own turn: the push
			// of the rows that follows waits until the grid is done with the click
			if ((row != null) && row.IsOpen && (row.Details.Application != null) && (row.Details.Application.Entry == null) && (row.Details.Application.Program == null))
			{
				string title = row.Title;
				this.RunAfterClick(() => this.ApplicationProgramRequested?.Invoke(title));
			}

			return dialog;
		}

		// The "Other…" button of a row was clicked (or Enter or F2 on its cell): the window of that character, until it is closed.
		// Run as one of the grid's own events, so the page's rows wait for it (SetCharacters) and are shown when it is closed.
		// focusControl: the name of the control to focus, or null
		internal void ShowCharacterOther(CharacterRow row, string focusControl = null)
		{
			if (row == null)
			{
				return;
			}

			CharacterOtherForm open = this._characterOther;
			if (open != null)
			{
				if (open.CharacterTitle == row.Title)
				{
					// The same character again: its window comes to the front (a window not shown yet is shown by the click's own turn)
					bool shown = open.IsHandleCreated && open.Visible && !open.Modal;
					if (shown)
					{
						open.Activate();
					}

					if (focusControl != null)
					{
						// A window that is already shown never raises Shown again: the control the search picked is focused directly
						Control[] found = shown ? open.Controls.Find(focusControl, true) : Array.Empty<Control>();
						if (found.Length > 0)
						{
							MainForm.SearchFocusTarget(found[0]).Focus();
						}
						else
						{
							this.NoteSearchFocus(open, focusControl);
						}
					}

					return;
				}

				// Another character's: the open window closes as on a normal close (typed numbers taken in; every edit was saved when it
				// was made) and the new one opens at once
				this.CloseCharacterOther(open);
			}

			if (this.CharacterOtherDialogRun == null && ((this.CharacterOtherShow != null) || (this.IsHandleCreated && this.Visible)))
			{
				this.ShowCharacterOtherModeless(row, focusControl);
				return;
			}

			this._charactersGridEventDepth++;
			bool ended = false;
			void EndEvent()
			{
				if (ended)
				{
					return;
				}

				ended = true;
				this._charactersGridEventDepth--;
				if (!this.IsDisposed)
				{
					this.RefreshCharactersIfDirty();
				}
			}

			CharacterOtherForm dialog = this.BuildCharacterOtherDialog(row);
			dialog.Disposed += (sender, e) => EndEvent();
			this.RunPopup(dialog, this.CharacterOtherDialogRun, focusControl);
		}

		// The search chose a setting inside the "Other…" window of a character: opens the window for the selected
		// character (or the first character) with the control focused
		internal void ShowOtherWindow(string focusControl = null)
		{
			CharacterRow row = this.SelectedCharacterRow() ?? this.ShownCharacterAt(0);
			if (row != null)
			{
				this.ShowCharacterOther(row, focusControl);
			}
		}

		// An application row's icon: Windows' own generic program icon, never one taken from a process
		private static void DrawApplicationIcon(Graphics graphics, Rectangle bounds)
		{
			try
			{
				graphics.DrawIcon(SystemIcons.Application, bounds);
			}
			catch (ExternalException)
			{
				// Graphics.DrawIcon draws through the cell's device context (Graphics.GetHdc, then DrawIconEx): GDI+ throws an
				// ExternalException when it can't hand out the device context, Win32Exception (an ExternalException) when the
				// draw fails. Not seen; the row then gets a plain window outline in its place rather than a broken grid paint
				using (Pen pen = new Pen(SystemColors.WindowFrame))
				{
					graphics.DrawRectangle(pen, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
				}
			}
		}

		// An application row's name cell (GUI G7 step 1): the program icon, then the name as the other cells draw it
		private bool PaintApplicationNameCell(DataGridViewCellPaintingEventArgs e)
		{
			CharacterRow row = this.ShownCharacterAt(e.RowIndex);
			if ((row == null) || (row.Kind != KnownCharacterKind.OtherProgram))
			{
				return false;
			}

			e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Focus);

			int iconSize = Math.Min(this.LogicalToDeviceUnits(16), Math.Max(12, e.CellBounds.Height - this.LogicalToDeviceUnits(6)));
			int iconX = e.CellBounds.X + this.LogicalToDeviceUnits(4);
			int iconY = e.CellBounds.Y + ((e.CellBounds.Height - iconSize) / 2);
			MainForm.DrawApplicationIcon(e.Graphics, new Rectangle(iconX, iconY, iconSize, iconSize));

			// The text in the cell style's colours: CharactersGrid_CellFormatting greys a row that isn't open
			int textX = iconX + iconSize + this.LogicalToDeviceUnits(4);
			Rectangle text = new Rectangle(textX, e.CellBounds.Y, Math.Max(0, e.CellBounds.Right - textX - this.LogicalToDeviceUnits(2)), e.CellBounds.Height);
			bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
			TextRenderer.DrawText(e.Graphics, e.FormattedValue?.ToString() ?? string.Empty, e.CellStyle.Font, text, selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

			e.Handled = true;
			return true;
		}

		// The look of the "Other…" button: the grid's own button is drawn in the system colors, light in the dark look, so it is drawn
		// here in the palette's button colors (the Previews and Overlay pages' buttons are those). An application row's name cell
		// has its icon (PaintApplicationNameCell)
		private void CharactersGrid_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
		{
			if ((e.RowIndex < 0) || (e.ColumnIndex < 0))
			{
				return;
			}

			DataGridViewColumn gridColumn = this._charactersGrid.Columns[e.ColumnIndex];
			if ((gridColumn.Name == MainForm.CharacterNameColumn) && this.PaintApplicationNameCell(e))
			{
				return;
			}

			if (!(gridColumn is DataGridViewButtonColumn column) || (column.Name != MainForm.CharacterOtherColumn))
			{
				return;
			}

			e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border);
			UiPalette palette = Ui.CurrentPalette;
			Rectangle button = Rectangle.Inflate(e.CellBounds, -this.LogicalToDeviceUnits(3), -this.LogicalToDeviceUnits(2));
			using (SolidBrush back = new SolidBrush(palette.ButtonBack))
			{
				e.Graphics.FillRectangle(back, button);
			}

			using (Pen border = new Pen(palette.ButtonBorder))
			{
				e.Graphics.DrawRectangle(border, button.X, button.Y, button.Width - 1, button.Height - 1);
			}

			TextRenderer.DrawText(e.Graphics, column.Text, e.CellStyle.Font, button, palette.BodyText,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
			if (this._charactersGrid.Focused && ReferenceEquals(this._charactersGrid.CurrentCell, this._charactersGrid[e.ColumnIndex, e.RowIndex]))
			{
				ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(button, -2, -2));
			}

			e.Handled = true;
		}

		// The rows were pushed: the open window shows its character's new row
		private void ShowRowsInCharacterOther()
		{
			CharacterOtherForm dialog = this._characterOther;
			if (dialog == null)
			{
				return;
			}

			CharacterRow found = null;
			foreach (CharacterRow row in this._characterRows)
			{
				if (row.Title == dialog.CharacterTitle)
				{
					found = row;
					break;
				}
			}

			dialog.SetRow(found);
		}
	}
}
