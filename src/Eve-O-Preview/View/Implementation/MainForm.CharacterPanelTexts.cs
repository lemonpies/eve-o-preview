using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Characters" page, the third column's character part: its texts and tooltips in the window's language, and its widths. The column
	// is as wide as its key rows and its preview mode row need (SettingsPanelWantedWidth); every text that is longer wraps in it, and the
	// column scrolls down when the part is taller than the page
	public partial class MainForm
	{
		private void RefreshCharacterPanelTexts()
		{
			if (this._characterPanelPart == null)
			{
				return;
			}

			this._characterModeLabel.Text = this.CharactersText("CharacterPreviewModePanel", "Preview mode");
			this._characterGlobalRadio.Text = this.CharactersText("PreviewModeGlobal", "Global");
			this._characterPlainRadio.Text = this.CharactersText("PreviewModePlain", "Plain preview");
			this._characterLiveRadio.Text = this.CharactersText("PreviewModeLive", "Live");
			this._characterPlainShowsLabel.Text = this.CharactersText("PlainShowsLabel", "A plain preview shows");
			this._characterPlainColorRadio.Text = this.CharactersText("PlainShowsColor", "A color");
			this._characterPlainImageRadio.Text = this.CharactersText("PlainShowsImage", "An image");
			foreach (SegmentedButton radio in new[] { this._characterGlobalRadio, this._characterPlainRadio, this._characterLiveRadio, this._characterPlainColorRadio, this._characterPlainImageRadio })
			{
				radio.AdjustSize();
			}

			this._characterPlainColorCheckBox.Text = this.CharactersText("CharacterPlainColorCheckBox", "Plain-preview color");
			this._characterImageButton.Text = this.CharactersText("CharacterPreventPreviewImageButton", "Choose…");
			this._characterOverridesLabel.Text = this.CharactersText("OwnValueOverridesLabel", "Own value overrides");
			this._characterHighlightCheckBox.Text = this.CharactersText("CharacterHighlightColorCheckBox", "Highlight color");
			this._characterSizeCheckBox.Text = this.CharactersText("CharacterSizeCheckBox", "Preview size");
			this._characterZoomAnchorCheckBox.Text = this.CharactersText("CharacterZoomAnchorCheckBox", "Zoom anchor");
			this._characterCoreMaskCheckBox.Text = this.CharactersText("CoreMaskOverrideCheckBox", "Core mask (CPU affinity)");
			this._characterAllCoresCheckBox.Text = LocalizationExtensions.GetString("MainForm.CoreMaskPicker.AllCores", "All cores");
			string coreText = this.CharactersText("CoreBoxText", "C{0}");
			string coreName = LocalizationExtensions.GetString("MainForm.CoreMaskPicker.Core", "Core {0}");
			for (int core = 0; core < this._characterCoreBoxes.Count; core++)
			{
				this._characterCoreBoxes[core].Text = LocalizationExtensions.Format(coreText, "C{0}", core);
				this._characterCoreBoxes[core].AccessibleName = LocalizationExtensions.Format(coreName, "Core {0}", core);
			}

			this._characterNotShownLabel.Text = this.CharactersText("NotShownLabel", "Not shown on this character's preview");
			this.RefreshCharacterNotShownButtonText();
			this._characterEventsLabel.Text = this.TabText("OverlayTabPage", "StatusEventsTitleLabel", "Status events (symbols)");
			this._characterEffectsLabel.Text = this.TabText("OverlayTabPage", "StatusEffectsTitleLabel", "Status effects (bleed effects)");
			foreach ((GameLogFeature Feature, string OverlayBox, string English) marker in MainForm.CharacterPanelEvents.Concat(MainForm.CharacterPanelEffects))
			{
				this._characterMarkerBoxes[marker.Feature].Text = this.TabText("OverlayTabPage", marker.OverlayBox, marker.English);
			}

			this._characterSystemNameCheckBox.Text = this.TabText("OverlayTabPage", "GameLogSystemNameCheckBox", "System name");
			this._characterNoLoginCheckBox.Text = this.CharactersText("NoLoginSupportCheckBox", "Don't use login screen support for this character");
			this._characterSavedLabel.Text = this.CharactersText("OtherSavedGroup", "Saved places");
			this._characterPreviewPlaceLabel.Text = this.CharactersText("SavedPreviewPositionLabel", "Preview position");
			this._characterWindowPlaceLabel.Text = this.CharactersText("SavedWindowLayoutLabel", "Client window position and size");
			this._characterResetPreviewButton.Text = this.CharactersText("OtherResetButton", "Reset");
			this._characterResetWindowButton.Text = this.CharactersText("OtherResetButton", "Reset");
			this._characterResetHintLabel.Text = this.CharactersText("OtherResetHintLabel", "Close the client first to reset.");
			// The texts that depend on the row (the client state, the saved places) follow at the next fill
			this.InitCharacterPanelToolTips();
		}

		private void RefreshCharacterNotShownButtonText()
		{
			this._characterNotShownButton.Text = this._characterNotShownList.Visible
				? this.CharactersText("NotShownHideButton", "Hide the list")
				: this.CharactersText("NotShownShowButton", "Show the list");
		}

		// Each tooltip ends in its default, as every tooltip of the page does
		private void InitCharacterPanelToolTips()
		{
			ToolTip tips = this._charactersToolTip;
			string mode = this.CharactersText("CharacterPreviewModePanel.ToolTip",
				"How this character's preview looks: as the global setting says, a plain color in place of the picture, or the live picture. Default: Global");
			foreach (Control control in new Control[] { this._characterModeLabel, this._characterGlobalRadio, this._characterPlainRadio, this._characterLiveRadio })
			{
				tips.SetToolTip(control, mode);
			}

			string shows = this.CharactersText("PlainShows.ToolTip",
				"What this character's plain preview shows: its color, or an image file in its place. Choose… picks the file. Default: as the Previews page says");
			foreach (Control control in new Control[] { this._characterPlainShowsLabel, this._characterPlainColorRadio, this._characterPlainImageRadio, this._characterImageButton })
			{
				tips.SetToolTip(control, shows);
			}

			this.SetCharacterPanelTip(this._characterPlainColorCheckBox, "CharacterPlainColorCheckBox.ToolTip",
				"Tick to give this character its own color for a plain preview; unticked it uses the global one. Default: no override", this._characterPlainColorSwatch);
			this.SetCharacterPanelTip(this._characterHighlightCheckBox, "CharacterHighlightColorCheckBox.ToolTip",
				"Tick to give this character its own color for the border shown while its client is in front; unticked it uses the global one. Default: no override", this._characterHighlightSwatch);
			this.SetCharacterPanelTip(this._characterSizeCheckBox, "CharacterSizeCheckBox.ToolTip",
				"Tick to give this character's preview its own width and height; unticked it uses the global size. Default: no override", this._characterSizeWidthNumeric, this._characterSizeHeightNumeric);
			this.SetCharacterPanelTip(this._characterZoomAnchorCheckBox, "CharacterZoomAnchorCheckBox.ToolTip",
				"Tick to give this character's preview its own zoom anchor; unticked it uses the global one. Default: no override", this._characterZoomAnchorPicker);
			this.SetCharacterPanelTip(this._characterCoreMaskCheckBox, "CharacterCoreMaskCheckBox.ToolTip",
				"Tick to give this character's client its own CPU cores (needs Enforce Core Affinity on); unticked it uses the default mask. It is applied when the client opens or a profile is switched to. Default: no override",
				new Control[] { this._characterAllCoresCheckBox }.Concat(this._characterCoreBoxes).ToArray());

			string marker = this.CharactersText("NotShownMarker.ToolTip",
				"Ticked, this character's preview does not show it, whatever the Overlay page says. What the Overlay page has off stays off. Default: Off");
			foreach (CheckBox box in this._characterMarkerBoxes.Values)
			{
				tips.SetToolTip(box, marker);
			}

			tips.SetToolTip(this._characterSystemNameCheckBox, this.CharactersText("NotShownSystemName.ToolTip",
				"Ticked, this character's preview does not show the system name, whatever the Overlay page says. Default: Off"));
			tips.SetToolTip(this._characterNoLoginCheckBox, this.CharactersText("NoLoginSupportCheckBox.ToolTip",
				"Ticked, this character is left out of login screen support: it is not kept after a log-off, and its login screen is not told apart. The other characters keep it. Default: Off"));
			tips.SetToolTip(this._characterResetPreviewButton, this.CharactersText("CharacterResetPreviewButton.ToolTip",
				"Removes only this character's saved preview position; its preview goes back to the default place the next time it appears. Also the places saved while this character was in front. Default: none saved"));
			tips.SetToolTip(this._characterResetWindowButton, this.CharactersText("CharacterResetWindowButton.ToolTip",
				"Removes only this character's saved client window position and size. Default: none saved"));
		}

		// A tick box's tooltip, which is also the one of the value controls it switches
		private void SetCharacterPanelTip(CheckBox box, string key, string english, params Control[] values)
		{
			string tip = this.CharactersText(key, english);
			this._charactersToolTip.SetToolTip(box, tip);
			foreach (Control value in values)
			{
				if (value is ColorSwatch swatch)
				{
					swatch.ToolTipText = tip;
				}
				else
				{
					this._charactersToolTip.SetToolTip(value, tip);
				}
			}
		}

		// The width the part needs that does not wrap: the preview mode's three buttons side by side, measured from their texts as the buttons
		// measure themselves (SegmentedButton.GetPreferredSize), so the column has its width before the part is made
		private int CharacterPanelWantedWidth()
		{
			Font font = this._settingsPanelFlow.Font;
			int segment = this.LogicalToDeviceUnits(14);
			string[] modes =
			{
				this.CharactersText("PreviewModeGlobal", "Global"), this.CharactersText("PreviewModePlain", "Plain preview"), this.CharactersText("PreviewModeLive", "Live")
			};
			return modes.Sum(text => TextRenderer.MeasureText(text, font).Width + segment);
		}

		// The part's texts wrap in the column's inner width; the value rows stand in by the indent
		private void FitCharacterPanelWidths(int inner)
		{
			if (this._characterPanelPart == null)
			{
				return;
			}

			foreach (Control control in MainForm.GetAllControls(this._characterPanelPart))
			{
				if ((control is CheckBox box) && !this._characterCoreBoxes.Contains(box))
				{
					this.FitCharacterPanelCheckBox(box, inner - box.Margin.Horizontal);
				}
				else if ((control is Label label) && label.AutoSize)
				{
					label.MaximumSize = new Size(Math.Max(1, inner - label.Margin.Horizontal), 0);
				}
			}

			int indent = this.LogicalToDeviceUnits(MainForm.CharacterPanelIndent);
			this._characterImageNameLabel.Width = Math.Max(this.LogicalToDeviceUnits(40), inner - indent - this._characterImageButton.GetPreferredSize(Size.Empty).Width - this._characterImageButton.Margin.Horizontal);
			this.FitCharacterCoresFlow(inner - indent);
		}

		// A tick box as wide as the column and as high as its words wrapped in it (the native glyph takes about 20 px)
		private void FitCharacterPanelCheckBox(CheckBox box, int width)
		{
			int glyph = this.LogicalToDeviceUnits(20);
			Size words = TextRenderer.MeasureText(box.Text, box.Font, new Size(Math.Max(1, width - glyph - 2), int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
			box.AutoSize = false;
			box.Size = new Size(Math.Max(1, width), Math.Max(this.LogicalToDeviceUnits(20), words.Height + this.LogicalToDeviceUnits(4)));
		}

		// The cores in rows of equal cells, as many to a row as the width holds; the flow as high as its rows
		private void FitCharacterCoresFlow(int width)
		{
			if (this._characterCoreBoxes.Count == 0)
			{
				return;
			}

			Size cell = Size.Empty;
			foreach (CheckBox core in this._characterCoreBoxes)
			{
				core.AutoSize = true;
				Size preferred = core.GetPreferredSize(Size.Empty);
				cell = new Size(Math.Max(cell.Width, preferred.Width), Math.Max(cell.Height, preferred.Height));
			}

			foreach (CheckBox core in this._characterCoreBoxes)
			{
				core.AutoSize = false;
				core.Size = cell;
			}

			int step = cell.Width + this._characterCoreBoxes[0].Margin.Horizontal;
			int perRow = Math.Max(1, width / Math.Max(1, step));
			int rows = (this._characterCoreBoxes.Count + perRow - 1) / perRow;
			this._characterCoresFlow.Size = new Size(Math.Max(1, width), rows * (cell.Height + this._characterCoreBoxes[0].Margin.Vertical));
		}
	}
}
