using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Characters" page, the third column's character part: filling it from the picked character's row, its texts and widths, and the
	// reports of the player's edits. The rules are the "Other…" window's (CharacterOtherForm.Edits.cs): nothing is reported while the part is
	// filled, a tick box switches its override's entry on (from the global value in force now, which the presenter reads) or off, and the
	// push of the rows that follows every edit fills the part again. One difference, 's: nothing is greyed, so a value changed while its box
	// is unticked becomes the character's own value and ticks the box
	public partial class MainForm
	{
		// The row the column shows, or null
		private CharacterRow CharacterPanelRow()
		{
			return (this._settingsPanelCharacterTitle == null) ? null : this._characterRows.FirstOrDefault(row => row.Title == this._settingsPanelCharacterTitle);
		}

		// An edit of a control of the part: reported for the row shown, unless the part is being filled
		private void CharacterPanelEdit(Action<CharacterRow> report)
		{
			CharacterRow row = this.CharacterPanelRow();
			if ((this._characterPanelFilling > 0) || (row == null) || this._suppressSettingsPanelEvents)
			{
				return;
			}

			report(row);
		}

		// Sets a box while the part reports nothing
		private void SetCharacterPanelChecked(CheckBox box, bool on)
		{
			if (box.Checked == on)
			{
				return;
			}

			this._characterPanelFilling++;
			try
			{
				box.Checked = on;
			}
			finally
			{
				this._characterPanelFilling--;
			}
		}

		// The part from the character's row. A size box the player is typing in keeps its text
		private void FillCharacterPanel(CharacterRow row)
		{
			this.EnsureCharacterPanelPart();
			CharacterDetails details = row.Details;
			this._characterPanelFilling++;
			try
			{
				this._characterStateLabel.Text = LocalizationExtensions.Format(this.CharactersText("ClientStateText", "Client state: {0}"), "Client state: {0}",
					row.IsOpen ? this.CharactersText("ClientStateOpen", "open") : this.CharactersText("StatusNotOpen", "not open"));

				SegmentedButton mode = (details.PreviewMode == CharacterPreviewMode.PlainColor) ? this._characterPlainRadio
					: (details.PreviewMode == CharacterPreviewMode.Live) ? this._characterLiveRadio : this._characterGlobalRadio;
				mode.Checked = true;
				this.ShowCharacterPlainBlock(details.PreviewMode);
				this.FillCharacterPlainShows(details);
				this.FillCharacterColor(this._characterPlainColorCheckBox, this._characterPlainColorSwatch, details.PlainColor, details.GlobalPlainColor);
				this.FillCharacterColor(this._characterHighlightCheckBox, this._characterHighlightSwatch, details.HighlightColor, details.GlobalHighlightColor);

				this._characterSizeCheckBox.Checked = details.PreviewSize.HasValue;
				Size size = details.PreviewSize ?? details.GlobalPreviewSize;
				MainForm.SetCharacterPanelNumeric(this._characterSizeWidthNumeric, size.Width);
				MainForm.SetCharacterPanelNumeric(this._characterSizeHeightNumeric, size.Height);

				this._characterZoomAnchorCheckBox.Checked = details.ZoomAnchor.HasValue;
				ZoomAnchor anchor = ViewZoomAnchorConverter.Convert(details.ZoomAnchor ?? details.GlobalZoomAnchor);
				if (this._characterZoomAnchorPicker.Value != anchor)
				{
					this._characterZoomAnchorPicker.Value = anchor;
				}

				this._characterCoreMaskCheckBox.Checked = details.CoreMask != null;
				this.FillCharacterCores(details.CoreMask ?? details.GlobalCoreMask ?? string.Empty);
				// The switching core applies no core mask to another program's window (ThumbnailManager.ApplyCoreAffinity): not offered there
				this._characterCoreSection.Visible = row.Kind != KnownCharacterKind.OtherProgram;

				// The game log knows characters by name: another program's window and a login screen have no markers or login of their own
				this._characterEveSection.Visible = KnownCharacters.NameOfTitle(row.Title) != null;
				foreach (KeyValuePair<GameLogFeature, CheckBox> marker in this._characterMarkerBoxes)
				{
					marker.Value.Checked = details.RefusedMarkers.Any(name => string.Equals(name, marker.Key.ToString(), StringComparison.OrdinalIgnoreCase));
				}

				this._characterSystemNameCheckBox.Checked = details.HideSystemName;
				this._characterNoLoginCheckBox.Checked = details.NoLoginSupport;
				this.UpdateCharacterNotShownHint(row);
				this.FillCharacterSavedPlaces(row);
			}
			finally
			{
				this._characterPanelFilling--;
			}
		}

		private void FillCharacterColor(CheckBox box, ColorSwatch swatch, Color? own, Color global)
		{
			box.Checked = own.HasValue;
			Color shown = own ?? global;
			if (swatch.Value != shown)
			{
				swatch.Value = shown;
			}
		}

		// A stored size outside the box's range (a profile file is loaded as written) is shown at the nearest end and not written back
		private static void SetCharacterPanelNumeric(NumericUpDown box, int value)
		{
			if (box.ContainsFocus)
			{
				return;
			}

			decimal shown = Math.Max(box.Minimum, Math.Min(box.Maximum, value));
			if (box.Value != shown)
			{
				box.Value = shown;
			}
		}

		// --- Preview mode and the plain preview's question ---

		// The question of a plain preview stands under the mode while a plain preview can show: picked here, or by the global setting the
		// character follows. A live preview shows neither
		private void ShowCharacterPlainBlock(CharacterPreviewMode mode)
		{
			if (this._characterPlainBlock != null)
			{
				this._characterPlainBlock.Visible = mode != CharacterPreviewMode.Live;
			}
		}

		// The image the character's plain preview shows: its own entry (the empty text is "the colour") or else the global one
		private static string CharacterImageOf(CharacterDetails details)
		{
			return details.PreventPreviewImage ?? details.GlobalPreventPreviewImage ?? string.Empty;
		}

		// The answer that holds (an image while there is a file, else the colour) and only that answer's half: the colour, or the file
		private void FillCharacterPlainShows(CharacterDetails details)
		{
			string image = MainForm.CharacterImageOf(details);
			bool showsImage = image.Length > 0;
			(showsImage ? this._characterPlainImageRadio : this._characterPlainColorRadio).Checked = true;
			this._characterPlainColorCheckBox.Visible = !showsImage;
			this._characterPlainColorSwatch.Parent.Visible = !showsImage;
			this._characterImageRow.Visible = showsImage;
			this._characterImageNameLabel.Text = showsImage ? System.IO.Path.GetFileName(image) : string.Empty;
			this._charactersToolTip?.SetToolTip(this._characterImageNameLabel, showsImage ? image : null);
		}

		// The colour answered: the character's plain preview shows its colour. Over a global image that is an entry of no image (the empty
		// text); over a global colour the entry goes, and the character follows the global setting again
		private void ReportCharacterPlainShowsColor()
		{
			this.CharacterPanelEdit(row =>
			{
				string file = string.IsNullOrEmpty(row.Details.GlobalPreventPreviewImage) ? null : string.Empty;
				if (string.Equals(row.Details.PreventPreviewImage, file, StringComparison.Ordinal))
				{
					return;
				}

				row.Details.PreventPreviewImage = file;
				this.FillCharacterPlainShowsQuietly(row.Details);
				this.CharacterPreventPreviewImageChanged?.Invoke(row.Title, file);
			});
		}

		// The image answered, or Choose… clicked: the file dialog of the Previews page's image, starting at the file shown. Cancelled, the
		// answer goes back to what holds; a file picked in a dialog opened before the profile changed belongs to the profile that was left
		private void PickCharacterImage(bool answered)
		{
			CharacterRow row = this.CharacterPanelRow();
			if ((this._characterPanelFilling > 0) || (row == null) || this._suppressSettingsPanelEvents)
			{
				return;
			}

			string current = MainForm.CharacterImageOf(row.Details);
			if (answered && (current.Length > 0))
			{
				return;
			}

			int loads = this._charactersProfileLoads;
			string picked = this.AskPreventPreviewImage(this._characterImageButton, current);
			if ((picked == null) || (loads != this._charactersProfileLoads))
			{
				this.RefreshCharactersSettingsPanel();
				return;
			}

			this.CharacterPanelEdit(shown =>
			{
				shown.Details.PreventPreviewImage = picked;
				this.FillCharacterPlainShowsQuietly(shown.Details);
				this.CharacterPreventPreviewImageChanged?.Invoke(shown.Title, picked);
			});
		}

		private void FillCharacterPlainShowsQuietly(CharacterDetails details)
		{
			this._characterPanelFilling++;
			try
			{
				this.FillCharacterPlainShows(details);
			}
			finally
			{
				this._characterPanelFilling--;
			}
		}

		// --- The overrides ---

		// A tick box was ticked or cleared. Ticked, the presenter writes the entry from the global value in force now (the part's copy of it is
		// as old as the last push); cleared, the entry goes (the row follows at the push)
		private void ReportCharacterOverrideSwitch(CheckBox box, CharacterOverride which, Action<CharacterRow> cleared)
		{
			this.CharacterPanelEdit(row =>
			{
				if (box.Checked)
				{
					this.CharacterOverrideSwitchedOn?.Invoke(row.Title, which);
				}
				else
				{
					cleared(row);
				}
			});
		}

		// A colour override: the box switches the entry; a colour picked is the character's own, ticked or not. A colour picked in a dialog
		// that was opened before the profile changed is dropped, as the "Other…" window drops it
		private void WireCharacterPanelColor(CheckBox box, ColorSwatch swatch, CharacterOverride which, Action<CharacterRow, Color?> report)
		{
			box.CheckedChanged += (sender, e) => this.ReportCharacterOverrideSwitch(box, which, row => report(row, null));
			swatch.ColorPicking += (sender, e) => this._characterPanelColorPickLoads = this._charactersProfileLoads;
			swatch.ColorChanged += (sender, e) =>
			{
				if (this._characterPanelFilling > 0)
				{
					return;
				}

				bool profileChanged = (this._characterPanelColorPickLoads >= 0) && (this._characterPanelColorPickLoads != this._charactersProfileLoads);
				this._characterPanelColorPickLoads = -1;
				if (profileChanged)
				{
					this.RefreshCharactersSettingsPanel();
					return;
				}

				this.CharacterPanelEdit(row =>
				{
					this.SetCharacterPanelChecked(box, true);
					report(row, swatch.Value);
				});
			};
		}

		private void ReportCharacterSize()
		{
			this.CharacterPanelEdit(row =>
			{
				Size size = new Size((int)this._characterSizeWidthNumeric.Value, (int)this._characterSizeHeightNumeric.Value);
				this.SetCharacterPanelChecked(this._characterSizeCheckBox, true);
				row.Details.PreviewSize = size;
				this.CharacterPreviewSizeChanged?.Invoke(row.Title, size);
			});
		}

		private void ReportCharacterZoomAnchor()
		{
			this.CharacterPanelEdit(row =>
			{
				ViewZoomAnchor anchor = ViewZoomAnchorConverter.Convert(this._characterZoomAnchorPicker.Value);
				this.SetCharacterPanelChecked(this._characterZoomAnchorCheckBox, true);
				row.Details.ZoomAnchor = anchor;
				this.CharacterZoomAnchorChanged?.Invoke(row.Title, anchor);
			});
		}

		// The profile changed under an edit in progress (a profile hotkey, a reloaded file): numbers typed but not yet taken go back to the
		// row's, so leaving the box does not write them into the other profile
		private void CancelCharacterPanelEdit()
		{
			CharacterRow row = this.CharacterPanelRow();
			if ((this._characterPanelPart == null) || (row == null))
			{
				return;
			}

			Size size = row.Details.PreviewSize ?? row.Details.GlobalPreviewSize;
			this._characterPanelFilling++;
			try
			{
				this._characterSizeWidthNumeric.Text = Math.Max(this._characterSizeWidthNumeric.Minimum, Math.Min(this._characterSizeWidthNumeric.Maximum, size.Width)).ToString();
				this._characterSizeHeightNumeric.Text = Math.Max(this._characterSizeHeightNumeric.Minimum, Math.Min(this._characterSizeHeightNumeric.Maximum, size.Height)).ToString();
			}
			finally
			{
				this._characterPanelFilling--;
			}
		}

		// --- The core mask: "0"/"1" per core as CoreAffinityMask reads it, the empty text for All cores ---

		private void FillCharacterCores(string mask)
		{
			bool binary = !string.IsNullOrEmpty(mask) && mask.All(c => (c == '0') || (c == '1'));
			this._characterCoreSuffix = (binary && (mask.Length > this._characterCoreBoxes.Count)) ? mask.Substring(this._characterCoreBoxes.Count) : string.Empty;
			for (int core = 0; core < this._characterCoreBoxes.Count; core++)
			{
				this._characterCoreBoxes[core].Checked = !binary || ((core < mask.Length) && (mask[core] == '1'));
			}

			this._characterAllCoresCheckBox.Checked = !binary || (this._characterCoreBoxes.All(box => box.Checked) && (this._characterCoreSuffix.Length == 0));
		}

		// All cores ticked: every core, the empty text. Unticked: the boxes clear for the player to tick the cores, and nothing is reported
		// until one is ticked (no core is not a mask)
		private void CharacterAllCoresChanged()
		{
			if ((this._characterPanelFilling > 0) || (this.CharacterPanelRow() == null))
			{
				return;
			}

			bool all = this._characterAllCoresCheckBox.Checked;
			this._characterPanelFilling++;
			try
			{
				this._characterCoreSuffix = string.Empty;
				foreach (CheckBox box in this._characterCoreBoxes)
				{
					box.Checked = all;
				}
			}
			finally
			{
				this._characterPanelFilling--;
			}

			if (all)
			{
				this.ReportCharacterCoreMask(string.Empty);
			}
		}

		// A core box: the mask of the boxes, or All cores when every one is ticked; unticking the last one goes back to All cores, as the
		// default mask's picker does
		private void CharacterCoreBoxChanged()
		{
			if ((this._characterPanelFilling > 0) || (this.CharacterPanelRow() == null))
			{
				return;
			}

			if (!this._characterCoreBoxes.Any(box => box.Checked))
			{
				this._characterPanelFilling++;
				try
				{
					this.FillCharacterCores(string.Empty);
				}
				finally
				{
					this._characterPanelFilling--;
				}

				this.ReportCharacterCoreMask(string.Empty);
				return;
			}

			bool all = this._characterCoreBoxes.All(box => box.Checked) && (this._characterCoreSuffix.Length == 0);
			this.SetCharacterPanelChecked(this._characterAllCoresCheckBox, all);
			string mask = all ? string.Empty : new string(this._characterCoreBoxes.Select(box => box.Checked ? '1' : '0').ToArray()) + this._characterCoreSuffix;
			this.ReportCharacterCoreMask(mask);
		}

		private void ReportCharacterCoreMask(string mask)
		{
			this.CharacterPanelEdit(row =>
			{
				this.SetCharacterPanelChecked(this._characterCoreMaskCheckBox, true);
				row.Details.CoreMask = mask;
				this.CharacterCoreMaskChanged?.Invoke(row.Title, mask);
			});
		}

		// --- What the character does not show, and its saved places ---

		// How many of the list's boxes are ticked, so a folded list still says whether the character departs from the profile
		private void UpdateCharacterNotShownHint(CharacterRow row)
		{
			int off = this._characterMarkerBoxes.Keys.Count(feature => row.Details.RefusedMarkers.Any(name => string.Equals(name, feature.ToString(), StringComparison.OrdinalIgnoreCase)))
				+ (row.Details.HideSystemName ? 1 : 0);
			this._characterNotShownHintLabel.Text = (off == 0)
				? this.CharactersText("NotShownNoneHint", "Nothing: it shows what the Overlay page has on.")
				: LocalizationExtensions.Format(this.CharactersText("NotShownCountHint", "Switched off for this character: {0}"), "Switched off for this character: {0}", off);
		}

		// The values of the two saved places, which of a character's preview positions is shown, and the Reset buttons: there is something
		// to reset, and the client is closed (an open client writes its places again as it is used; the presenter refuses it too)
		private void FillCharacterSavedPlaces(CharacterRow row)
		{
			CharacterDetails details = row.Details;
			if (details.PreviewPosition is Point place)
			{
				string format = details.PerClientLayouts ? this.CharactersText("SavedPointWhileFrontText", "({0}, {1}), while this character is in front")
					: this.CharactersText("SavedPointText", "({0}, {1})");
				string english = details.PerClientLayouts ? "({0}, {1}), while this character is in front" : "({0}, {1})";
				this._characterPreviewPlaceValueLabel.Text = LocalizationExtensions.Format(format, english, place.X, place.Y);
			}
			else
			{
				this._characterPreviewPlaceValueLabel.Text = this.CharactersText("OtherNotSaved", "none saved");
			}

			// More than the one shown: one per client in front, which Reset takes out together
			bool several = (details.PreviewPositionCount > 1) || ((details.PreviewPositionCount > 0) && !details.PreviewPosition.HasValue);
			this._characterPreviewPlaceHintLabel.Visible = several;
			this._characterPreviewPlaceHintLabel.Text = LocalizationExtensions.Format(
				this.CharactersText("SavedPreviewCountHint", "{0} saved, one per client in front; Reset clears every one"), "{0} saved, one per client in front; Reset clears every one",
				details.PreviewPositionCount);

			if (details.WindowLayout is Rectangle window)
			{
				string format = details.WindowLayoutMaximized ? this.CharactersText("SavedWindowMaximizedText", "{0} × {1} at ({2}, {3}), maximized")
					: this.CharactersText("SavedWindowText", "{0} × {1} at ({2}, {3})");
				string english = details.WindowLayoutMaximized ? "{0} × {1} at ({2}, {3}), maximized" : "{0} × {1} at ({2}, {3})";
				this._characterWindowPlaceValueLabel.Text = LocalizationExtensions.Format(format, english, window.Width, window.Height, window.X, window.Y);
			}
			else
			{
				this._characterWindowPlaceValueLabel.Text = this.CharactersText("OtherNotSaved", "none saved");
			}

			this._characterResetPreviewButton.Enabled = (details.PreviewPositionCount > 0) && !row.IsOpen;
			this._characterResetWindowButton.Enabled = details.WindowLayout.HasValue && !row.IsOpen;
			this._characterResetHintLabel.Visible = row.IsOpen;
		}
	}
}
