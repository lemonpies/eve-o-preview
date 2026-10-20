using System;
using System.Drawing;
using System.Windows.Forms;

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

		// The window for a row, made and wired, and registered as the open one until it is disposed. The row's profile pushes
		// reach it through SetCharacters
		internal CharacterOtherForm BuildCharacterOtherDialog(CharacterRow row)
		{
			CharacterOtherForm dialog = new CharacterOtherForm(this, row);
			if (MainForm.NeedsDarkThemeFallback())
			{
				if (this.IsEffectiveDarkTheme())
				{
					this.ApplyDarkFallbackTheme(dialog);
				}
				else
				{
					this.ApplyLightFallbackTheme(dialog);
				}
			}

			this._characterOther = dialog;
			dialog.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._characterOther, dialog))
				{
					this._characterOther = null;
				}
			};
			return dialog;
		}

		// The "Other…" button of a row was clicked (or Enter or F2 on its cell): the window of that character, until it is closed.
		// Run as one of the grid's own events, so the page's rows wait for it (SetCharacters) and are shown when it is closed
		internal void ShowCharacterOther(CharacterRow row)
		{
			if ((row == null) || (this._characterOther != null))
			{
				return;
			}

			this.InCharactersGridEvent(() =>
			{
				using (CharacterOtherForm dialog = this.BuildCharacterOtherDialog(row))
				{
					if (this.CharacterOtherDialogRun != null)
					{
						this.CharacterOtherDialogRun(dialog);
					}
					else
					{
						dialog.ShowDialog(this);
					}
				}
			});

			this.RefreshCharactersIfDirty();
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
