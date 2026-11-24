using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Other…" window, part 2: filling the controls from the character's row, and the reports of the user's edits
	// (see CharacterOtherForm.cs). The rules are those of the detail panel the window replaced: nothing is reported while the
	// controls are filled, a value control reports only while its override is on, and the check box switches the entry.
	internal sealed partial class CharacterOtherForm
	{
		// The presenter pushed the rows: the window shows the new row of its character, or none when the row is gone
		internal void SetRow(CharacterRow row)
		{
			this._row = row;
			if (row != null)
			{
				// The label may have been edited in the grid while the window is open
				this.UpdateTitle();
			}

			this.Fill();
		}

		// The settings window's language or theme changed while this window is open: the texts and the look are applied again
		internal void ReapplyLook()
		{
			this.ApplyTexts();
			// The look rule marks a hint label by the system grey it is made with, which the first pass replaced: set it again so
			// the header stays muted after a restyle
			this.OwnValueHeaderLabel.ForeColor = SystemColors.GrayText;
			this._owner.StyleSettingsPopup(this);
			this._owner.ThemeSettingsPopup(this);
			this.SizeCoreMaskPicker();
			this.SizeApplicationCard();
			this.SizeSavedCard();
			this.ApplyCaptionTheme();
			this.PerformLayout();
		}

		// Fills the controls from the row; nothing is reported while it does. A control is set only when it differs, so a number
		// being typed is left alone
		private void Fill()
		{
			CharacterRow row = this._row;
			this._filling++;
			try
			{
				this._content.Enabled = row != null;
				CharacterDetails details = row?.Details ?? new CharacterDetails();
				this.FillPreviewMode(details.PreviewMode);
				this.FillOverride(this.PlainColorCheckBox, details.PlainColor.HasValue, this.PlainColorSwatch, details.PlainColor ?? details.GlobalPlainColor);
				this.SetOverrideState(this.PreventPreviewImageCheckBox, details.PreventPreviewImage != null);
				this.UpdatePreventPreviewImageRow();
				this.FillOverride(this.HighlightColorCheckBox, details.HighlightColor.HasValue, this.HighlightColorSwatch, details.HighlightColor ?? details.GlobalHighlightColor);

				Size size = details.PreviewSize ?? details.GlobalPreviewSize;
				this.SetNumeric(this.SizeWidthNumeric, size.Width);
				this.SetNumeric(this.SizeHeightNumeric, size.Height);
				this.SetOverrideState(this.SizeCheckBox, details.PreviewSize.HasValue, this.SizeWidthNumeric, this.SizeHeightNumeric);

				this.SetOverrideState(this.ZoomAnchorCheckBox, details.ZoomAnchor.HasValue, this.ZoomAnchorPicker);
				ViewZoomAnchor anchor = details.ZoomAnchor ?? details.GlobalZoomAnchor;
				if (this.ZoomAnchorPicker.Value != ViewZoomAnchorConverter.Convert(anchor))
				{
					this.ZoomAnchorPicker.Value = ViewZoomAnchorConverter.Convert(anchor);
				}

				this.SetOverrideState(this.CoreMaskCheckBox, details.CoreMask != null, this.CoreMaskPicker);
				string mask = details.CoreMask ?? details.GlobalCoreMask ?? string.Empty;
				if (this.CoreMaskPicker.Value != mask)
				{
					this.CoreMaskPicker.Value = mask;
				}

				// The switching core applies no core mask to another program's window (ThumbnailManager.ApplyCoreAffinity), so the
				// override is not offered for such a row; an entry it has stays shown
				bool coreMaskApplies = (row == null) || (row.Kind != KnownCharacterKind.OtherProgram);
				this.CoreMaskHintLabel.Visible = !coreMaskApplies;
				this.CoreMaskCheckBox.Enabled = coreMaskApplies;
				if (!coreMaskApplies)
				{
					this.CoreMaskPicker.Enabled = false;
				}

				// The game log knows characters by name: another program's window and a login screen have no log of their own
				this.GameLogOptOutCheckBox.Visible = (row != null) && (KnownCharacters.NameOfTitle(row.Title) != null);
				if (this.GameLogOptOutCheckBox.Checked != details.GameLogOptedOut)
				{
					this.GameLogOptOutCheckBox.Checked = details.GameLogOptedOut;
				}

				this.UpdateSavedTexts();
				// Not while the client is open, as Forget: it writes its places again as it is used
				bool open = (row != null) && row.IsOpen;
				this.ResetPreviewPositionButton.Enabled = details.HasSavedPreviewPosition && !open;
				this.ResetWindowLayoutButton.Enabled = details.HasSavedWindowLayout && !open;
				this.ResetHintLabel.Visible = open;
				this.FillApplication(row);
				this.SizeApplicationCard();
				this.SizeSavedCard();
			}
			finally
			{
				this._filling--;
			}
		}

		private void FillPreviewMode(CharacterPreviewMode mode)
		{
			RadioButton radio = (mode == CharacterPreviewMode.PlainColor) ? this.PreviewPlainRadio
				: (mode == CharacterPreviewMode.Live) ? this.PreviewLiveRadio : this.PreviewGlobalRadio;
			if (!radio.Checked)
			{
				radio.Checked = true;
			}
		}

		// A colour override: the check box says whether there is an entry; the swatch shows the entry, or else the global colour
		private void FillOverride(CheckBox box, bool isOverridden, ColorSwatch swatch, Color color)
		{
			this.SetOverrideState(box, isOverridden, swatch);
			if (swatch.Value != color)
			{
				swatch.Value = color;
			}
		}

		// The check box is the entry; its value controls are greyed while there is none
		private void SetOverrideState(CheckBox box, bool isOverridden, params Control[] values)
		{
			if (box.Checked != isOverridden)
			{
				box.Checked = isOverridden;
			}

			foreach (Control value in values)
			{
				value.Enabled = isOverridden && (this._row != null);
			}
		}

		// A value of a stored size outside the box's range (a profile file is loaded as written) is shown at the nearest end and
		// not written back
		private void SetNumeric(NumericUpDown box, int value)
		{
			if (this.IsBoxActive(box))
			{
				return;
			}

			decimal shown = CharacterOtherForm.ClampedToRange(box, value);
			if (box.Value != shown)
			{
				box.Value = shown;
			}
		}

		private static decimal ClampedToRange(NumericUpDown box, int value)
		{
			return Math.Max(box.Minimum, Math.Min(box.Maximum, value));
		}

		// An edit of a control of the window: reported for the row shown, unless the control is being filled
		private void Edit(Action<CharacterRow> report)
		{
			CharacterRow row = this._row;
			if ((this._filling > 0) || (row == null))
			{
				return;
			}

			report(row);
		}

		// The row's profile changed under an edit in progress (a profile hotkey, a reloaded file): numbers typed but not yet taken
		// are dropped so that leaving the box does not write them into the other profile
		internal void CancelEdit()
		{
			this._epoch++;
			CharacterDetails details = this._row?.Details;
			if (details == null)
			{
				return;
			}

			// The text goes back to the value the row holds. The box's own Value is not read: it takes a typed text in first
			Size size = details.PreviewSize ?? details.GlobalPreviewSize;
			this._filling++;
			try
			{
				this.SizeWidthNumeric.Text = CharacterOtherForm.ClampedToRange(this.SizeWidthNumeric, size.Width).ToString();
				this.SizeHeightNumeric.Text = CharacterOtherForm.ClampedToRange(this.SizeHeightNumeric, size.Height).ToString();
				// An application row's entry texts typed but not yet taken go the same way
				this.ResetApplicationTexts(details.Application);
			}
			finally
			{
				this._filling--;
			}
		}

		// The window was activated (the user comes back from a preview or another program): the rows may be out of date, so the
		// presenter pushes them again. Not while one of the size boxes is the active control: a push would put the row's value
		// over a number typed there
		private void RefreshRowsUnlessTyping()
		{
			if (!this.SizeBoxIsActive())
			{
				this._owner.CharactersRefreshRequested?.Invoke();
			}
		}

		private bool SizeBoxIsActive()
		{
			return this.IsBoxActive(this.SizeWidthNumeric) || this.IsBoxActive(this.SizeHeightNumeric);
		}

		// A size box, or a text box of an application row's card (CharacterOtherForm.Application.cs)
		private bool IsBoxActive(Control box)
		{
			if (box == null)
			{
				return false;
			}

			if (box.ContainsFocus)
			{
				return true;
			}

			Control active = this;
			while ((active is ContainerControl container) && (container.ActiveControl != null) && !ReferenceEquals(container.ActiveControl, active))
			{
				active = container.ActiveControl;
			}

			for (Control control = active; control != null; control = control.Parent)
			{
				if (ReferenceEquals(control, box))
				{
					return true;
				}
			}

			return false;
		}

		// An override's check box was ticked or cleared. Ticked, the presenter writes the entry from the global value that applies
		// now (the window's copy of it is as old as the last push); cleared, the entry goes (the row follows at the push)
		private void ReportOverrideSwitch(CheckBox box, CharacterOverride which, Action<CharacterRow> cleared)
		{
			this.Edit(row =>
			{
				if (box.Checked)
				{
					this._owner.CharacterOverrideSwitchedOn?.Invoke(row.Title, which);
				}
				else
				{
					cleared(row);
				}
			});
		}

		// The check box switches the entry on or off (ReportOverrideSwitch); the swatch reports a new colour while the entry is
		// on. A colour picked in a dialog that was opened before the profile changed is dropped: it was picked for a row of the
		// profile that was left (the same rule as for a number typed in the size boxes, CancelEdit)
		private void WireColorOverride(CheckBox box, ColorSwatch swatch, CharacterOverride which, Action<CharacterRow, Color?> report)
		{
			box.CheckedChanged += (sender, e) =>
			{
				swatch.Enabled = box.Checked && (this._row != null);
				this.ReportOverrideSwitch(box, which, row => report(row, null));
			};
			swatch.ColorPicking += (sender, e) => this._colorPickEpoch = this._epoch;
			swatch.ColorChanged += (sender, e) =>
			{
				if (this._filling > 0)
				{
					return;
				}

				bool profileChanged = (this._colorPickEpoch >= 0) && (this._colorPickEpoch != this._epoch);
				this._colorPickEpoch = -1;
				if (profileChanged)
				{
					this.Fill();
				}
				else if (box.Checked)
				{
					this.Edit(row => report(row, swatch.Value));
				}
			};
		}

		// The overwrite image's row: the entry's file, or else the global one, by its name (its tooltip is the whole path), or nothing
		// when there is none and the colour shows. Choose... and Remove work only while the override is on; Remove shows only beside a file
		private void UpdatePreventPreviewImageRow()
		{
			CharacterDetails details = this._row?.Details;
			string file = details?.PreventPreviewImage ?? details?.GlobalPreventPreviewImage ?? string.Empty;
			bool on = this.PreventPreviewImageCheckBox.Checked && (this._row != null);
			bool picked = file.Length > 0;
			this.PreventPreviewImageButton.Enabled = on;
			this.PreventPreviewImageClearButton.Enabled = on;
			this.PreventPreviewImageClearButton.Visible = on && picked;
			this.PreventPreviewImageNameLabel.Enabled = on;
			this.PreventPreviewImageNameLabel.Text = picked ? System.IO.Path.GetFileName(file) : string.Empty;
			this._toolTip.SetToolTip(this.PreventPreviewImageNameLabel, picked ? file : null);
		}

		// Choose...: the file dialog of the Previews page's image (MainForm.AskPreventPreviewImage), starting at the file shown. A file
		// picked in a dialog that was opened before the profile changed is dropped, as a colour is (WireColorOverride)
		private void PickPreventPreviewImage()
		{
			CharacterDetails details = this._row?.Details;
			if ((details == null) || !this.PreventPreviewImageCheckBox.Checked)
			{
				return;
			}

			int epoch = this._epoch;
			string picked = this._owner.AskPreventPreviewImage(this.PreventPreviewImageButton, details.PreventPreviewImage ?? details.GlobalPreventPreviewImage);
			if (epoch != this._epoch)
			{
				this.Fill();
			}
			else if (picked != null)
			{
				this.ReportPreventPreviewImage(picked);
			}
		}

		// The entry's file (the empty text: the colour with no image), reported while the override is on
		private void ReportPreventPreviewImage(string file)
		{
			if (!this.PreventPreviewImageCheckBox.Checked)
			{
				return;
			}

			this.Edit(row =>
			{
				row.Details.PreventPreviewImage = file;
				this.UpdatePreventPreviewImageRow();
				this._owner.CharacterPreventPreviewImageChanged?.Invoke(row.Title, file);
			});
		}

		// The value controls report only while their override is on: they are greyed otherwise and change only when filled
		private void ReportSize()
		{
			if (!this.SizeCheckBox.Checked)
			{
				return;
			}

			this.Edit(row =>
			{
				Size size = new Size((int)this.SizeWidthNumeric.Value, (int)this.SizeHeightNumeric.Value);
				row.Details.PreviewSize = size;
				this._owner.CharacterPreviewSizeChanged?.Invoke(row.Title, size);
			});
		}

		private void ReportZoomAnchor()
		{
			if (!this.ZoomAnchorCheckBox.Checked)
			{
				return;
			}

			this.Edit(row =>
			{
				ViewZoomAnchor anchor = ViewZoomAnchorConverter.Convert(this.ZoomAnchorPicker.Value);
				row.Details.ZoomAnchor = anchor;
				this._owner.CharacterZoomAnchorChanged?.Invoke(row.Title, anchor);
			});
		}

		private void ReportCoreMask()
		{
			if (!this.CoreMaskCheckBox.Checked)
			{
				return;
			}

			this.Edit(row =>
			{
				string mask = this.CoreMaskPicker.Value;
				row.Details.CoreMask = mask;
				this._owner.CharacterCoreMaskChanged?.Invoke(row.Title, mask);
			});
		}
	}
}
