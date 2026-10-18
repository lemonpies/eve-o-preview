using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Characters" page, part 3: the detail panel of the selected row (settings GUI plan 4.2 rows 7 to 13, step 9), shown
	// only with "Show advanced options" on and built the first time the page is shown with the switch on (plan 9.2 rule 1).
	// Every setting is an override: unticked it follows the global value ("no entry", and its control shows that value, greyed);
	// ticked it is an entry, which may equal the global value and is then still an entry. Switching it on reports the value the
	// control shows, switching it off reports null and the entry goes. The controls are in MainForm.CharacterDetailsBuild.cs,
	// Forget and Forget the examples are above the grid, not in the panel: MainForm.CharactersForget.cs.
	public partial class MainForm
	{
		private GroupBox _characterDetailsGroup;
		// The row the panel shows (the grid's current row); the view keeps its Details up to date as the user edits
		private CharacterRow _characterDetailsRow;
		// Above zero while the controls are filled from a row: their events then report nothing
		private int _characterDetailsFilling;
		// Counts the profile loads the panel has seen (CancelCharactersEdit): a colour picked in a dialog that was opened before
		// a load belongs to the profile that was left. The epoch the open dialog started in, or -1 when none is open
		private int _characterDetailsEpoch;
		private int _characterColorPickEpoch = -1;

		public GroupBox CharacterDetailsGroupBox => this._characterDetailsGroup;
		public Panel CharacterPreviewModePanel { get; private set; }
		public RadioButton CharacterPreviewGlobalRadio { get; private set; }
		public RadioButton CharacterPreviewPlainRadio { get; private set; }
		public RadioButton CharacterPreviewLiveRadio { get; private set; }
		public CheckBox CharacterPlainColorCheckBox { get; private set; }
		public ColorSwatch CharacterPlainColorSwatch { get; private set; }
		public CheckBox CharacterHighlightColorCheckBox { get; private set; }
		public ColorSwatch CharacterHighlightColorSwatch { get; private set; }
		public CheckBox CharacterSizeCheckBox { get; private set; }
		public NumericUpDown CharacterSizeWidthNumeric { get; private set; }
		public NumericUpDown CharacterSizeHeightNumeric { get; private set; }
		public CheckBox CharacterZoomAnchorCheckBox { get; private set; }
		public AnchorPicker CharacterZoomAnchorPicker { get; private set; }
		public CheckBox CharacterCoreMaskCheckBox { get; private set; }
		public CoreMaskPicker CharacterCoreMaskPicker { get; private set; }
		public CheckBox CharacterAlwaysCpuCheckBox { get; private set; }
		public Button CharacterForgetButton { get; private set; }
		public Button CharacterForgetExamplesButton { get; private set; }
		public Label CharacterForgetHintLabel { get; private set; }
		public Label CharacterCoreMaskHintLabel { get; private set; }

		public Action<string, CharacterOverride> CharacterOverrideSwitchedOn { get; set; }
		public Action<string, CharacterPreviewMode> CharacterPreviewModeChanged { get; set; }
		public Action<string, Color?> CharacterPlainColorChanged { get; set; }
		public Action<string, Color?> CharacterHighlightColorChanged { get; set; }
		public Action<string, Size?> CharacterPreviewSizeChanged { get; set; }
		public Action<string, ViewZoomAnchor?> CharacterZoomAnchorChanged { get; set; }
		public Action<string, string> CharacterCoreMaskChanged { get; set; }
		public Action<string, bool> CharacterAlwaysCpuChanged { get; set; }
		public Action<string> CharacterForgetRequested { get; set; }
		public Action CharacterExamplesForgetRequested { get; set; }

		// The row the panel shows now, or null
		internal CharacterRow CharacterDetailsRow => this._characterDetailsRow;

		// Shows or hides the panel with the Advanced switch. Built when the Characters page is on screen and the switch is on
		// (the page is shown, or the switch is turned on while it is)
		internal void UpdateCharactersAdvancedOptions()
		{
			if (this._charactersPage == null)
			{
				return;
			}

			if (this.ShowAdvancedOptions)
			{
				if ((this._characterDetailsGroup == null) && (this.CurrentPage == this._charactersPage))
				{
					this.BuildCharacterDetails();
				}

				if (this._characterDetailsGroup != null)
				{
					this._characterDetailsGroup.Visible = true;
					this.EnsureCharacterSelected();
					this.UpdateCharacterDetails();
				}
			}
			else if (this._characterDetailsGroup != null)
			{
				this._characterDetailsGroup.Visible = false;
			}

			this._charactersPanel.PerformLayout();
		}

		// The grid's current row, or null (no row, or the rows are being replaced)
		private CharacterRow SelectedCharacterRow()
		{
			DataGridViewCell current = this._charactersGrid?.CurrentCell;
			return (current == null) ? null : this.ShownCharacterAt(current.RowIndex);
		}

		// The panel shows the grid's current row, so with the panel on screen a row is current whenever there is one (the search
		// focuses a control of the panel, which a panel without a row leaves greyed). Not called from the grid's own events
		private void EnsureCharacterSelected()
		{
			DataGridView grid = this._charactersGrid;
			if ((this._characterDetailsGroup == null) || !this.ShowAdvancedOptions || (grid == null) || (grid.CurrentCell != null)
				|| (this._shownCharacterRows.Count == 0) || (grid.RowCount == 0) || (grid.ColumnCount == 0))
			{
				return;
			}

			grid.CurrentCell = grid.Rows[0].Cells[0];
		}

		// Fills the panel from the grid's current row; nothing is reported while it does. Called when the current row changes
		// and after the rows were replaced. A control is set only when it differs, so a number being typed is left alone
		private void UpdateCharacterDetails()
		{
			if (this._characterDetailsGroup == null)
			{
				return;
			}

			CharacterRow row = this.SelectedCharacterRow();
			this._characterDetailsRow = row;
			this._characterDetailsFilling++;
			try
			{
				this._characterDetailsGroup.Text = (row == null)
					? this.CharactersText("DetailsGroupBoxNone", "Select a character in the list to see its settings")
					: string.Format(this.CharactersText("DetailsGroupBox", "Settings of {0}"), row.Label);
				foreach (Control child in this._characterDetailsGroup.Controls)
				{
					child.Enabled = row != null;
				}

				CharacterDetails details = row?.Details ?? new CharacterDetails();
				this.FillCharacterPreviewMode(details.PreviewMode);
				this.FillCharacterOverride(this.CharacterPlainColorCheckBox, details.PlainColor.HasValue, this.CharacterPlainColorSwatch, details.PlainColor ?? details.GlobalPlainColor);
				this.FillCharacterOverride(this.CharacterHighlightColorCheckBox, details.HighlightColor.HasValue, this.CharacterHighlightColorSwatch, details.HighlightColor ?? details.GlobalHighlightColor);

				Size size = details.PreviewSize ?? details.GlobalPreviewSize;
				this.SetCharacterNumeric(this.CharacterSizeWidthNumeric, size.Width);
				this.SetCharacterNumeric(this.CharacterSizeHeightNumeric, size.Height);
				this.SetCharacterOverrideState(this.CharacterSizeCheckBox, details.PreviewSize.HasValue, this.CharacterSizeWidthNumeric, this.CharacterSizeHeightNumeric);

				this.SetCharacterOverrideState(this.CharacterZoomAnchorCheckBox, details.ZoomAnchor.HasValue, this.CharacterZoomAnchorPicker);
				ViewZoomAnchor anchor = details.ZoomAnchor ?? details.GlobalZoomAnchor;
				if (this.CharacterZoomAnchorPicker.Value != ViewZoomAnchorConverter.Convert(anchor))
				{
					this.CharacterZoomAnchorPicker.Value = ViewZoomAnchorConverter.Convert(anchor);
				}

				this.SetCharacterOverrideState(this.CharacterCoreMaskCheckBox, details.CoreMask != null, this.CharacterCoreMaskPicker);
				string mask = details.CoreMask ?? details.GlobalCoreMask ?? string.Empty;
				if (this.CharacterCoreMaskPicker.Value != mask)
				{
					this.CharacterCoreMaskPicker.Value = mask;
				}

				// The switching core applies no core mask to another program's window (ThumbnailManager.ApplyCoreAffinity), so the
				// override is not offered for such a row; an entry it has stays shown
				bool coreMaskApplies = (row == null) || (row.Kind != KnownCharacterKind.OtherProgram);
				this.CharacterCoreMaskHintLabel.Visible = !coreMaskApplies;
				this.CharacterCoreMaskCheckBox.Enabled = coreMaskApplies;
				if (!coreMaskApplies)
				{
					this.CharacterCoreMaskPicker.Enabled = false;
				}

				if (this.CharacterAlwaysCpuCheckBox.Checked != details.AlwaysCpu)
				{
					this.CharacterAlwaysCpuCheckBox.Checked = details.AlwaysCpu;
				}
			}
			finally
			{
				this._characterDetailsFilling--;
			}
		}

		private void FillCharacterPreviewMode(CharacterPreviewMode mode)
		{
			RadioButton radio = (mode == CharacterPreviewMode.PlainColor) ? this.CharacterPreviewPlainRadio
				: (mode == CharacterPreviewMode.Live) ? this.CharacterPreviewLiveRadio : this.CharacterPreviewGlobalRadio;
			if (!radio.Checked)
			{
				radio.Checked = true;
			}
		}

		// A colour override: the check box says whether there is an entry; the swatch shows the entry, or else the global colour
		private void FillCharacterOverride(CheckBox box, bool isOverridden, ColorSwatch swatch, Color color)
		{
			this.SetCharacterOverrideState(box, isOverridden, swatch);
			if (swatch.Value != color)
			{
				swatch.Value = color;
			}
		}

		// The check box is the entry; its value controls are greyed while there is none
		private void SetCharacterOverrideState(CheckBox box, bool isOverridden, params Control[] values)
		{
			if (box.Checked != isOverridden)
			{
				box.Checked = isOverridden;
			}

			foreach (Control value in values)
			{
				value.Enabled = isOverridden && (this._characterDetailsRow != null);
			}
		}

		// A value of a stored size outside the box's range (a profile file is loaded as written) is shown at the nearest end and
		// not written back
		private void SetCharacterNumeric(NumericUpDown box, int value)
		{
			decimal shown = MainForm.ClampedToRange(box, value);
			if (box.Value != shown)
			{
				box.Value = shown;
			}
		}

		private static decimal ClampedToRange(NumericUpDown box, int value)
		{
			return Math.Max(box.Minimum, Math.Min(box.Maximum, value));
		}

		// An edit of a control of the panel: reported for the row shown, unless the control is being filled
		private void CharacterDetailEdit(Action<CharacterRow> report)
		{
			CharacterRow row = this._characterDetailsRow;
			if ((this._characterDetailsFilling > 0) || (row == null))
			{
				return;
			}

			report(row);
		}

		// The row's profile changed under an edit in progress (a profile hotkey, a reloaded file): numbers typed but not yet taken
		// are dropped so that leaving the box does not write them into the other profile
		private void CancelCharacterDetailsEdit()
		{
			this._characterDetailsEpoch++;
			CharacterDetails details = this._characterDetailsRow?.Details;
			if ((this._characterDetailsGroup == null) || (details == null))
			{
				return;
			}

			// The text goes back to the value the row holds. The box's own Value is not read: it takes a typed text in first
			Size size = details.PreviewSize ?? details.GlobalPreviewSize;
			this._characterDetailsFilling++;
			try
			{
				this.CharacterSizeWidthNumeric.Text = MainForm.ClampedToRange(this.CharacterSizeWidthNumeric, size.Width).ToString();
				this.CharacterSizeHeightNumeric.Text = MainForm.ClampedToRange(this.CharacterSizeHeightNumeric, size.Height).ToString();
			}
			finally
			{
				this._characterDetailsFilling--;
			}
		}
	}
}
