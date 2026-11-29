using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		public Label OverlayIntroLabel { get; private set; }

		// The components' column headings over the three text rows: Font, Font color, Edge color and Edge thickness
		public Label FontHeaderLabel { get; private set; }
		public Label FontColorHeaderLabel { get; private set; }
		public Label EdgeColorHeaderLabel { get; private set; }
		public Label EdgeThicknessHeaderLabel { get; private set; }

		public Label ActiveClientOutlineStyleLabel { get; private set; }
		public ComboBox ActiveClientOutlineStyleComboControl => this.ActiveClientOutlineStyleCombo;

		public Label HighlightThicknessLabel { get; private set; }
		public NumericUpDown ActiveClientHighlightThicknessNumericEdit { get; private set; }
		public FlowLayoutPanel HighlightThicknessRow { get; private set; }

		// The switch's value the components' table last counted its thickness cells with (UpdateOverlayLayout)
		private bool _overlayTableCountedAdvanced;

		public ColorSwatch SystemNameLabelColorButton { get; private set; }
		public ColorSwatch SystemNameLabelOutlineColorButton { get; private set; }
		public NumericUpDown SystemNameLabelOutlineSizeNumericEdit { get; private set; }
		public FontButton SystemNameLabelFontButton { get; private set; }

		private ToolTip _overlayToolTip;

		public Action<int> ActiveClientHighlightThicknessChanged { get; set; }
		public Action<ZoomAnchor> SystemNameLabelAnchorChanged { get; set; }
		public Action<Color> SystemNameLabelColorChanged { get; set; }
		public Action<Color> SystemNameLabelOutlineColorChanged { get; set; }
		public Action<int> SystemNameLabelOutlineSizeChanged { get; set; }
		public Action<Font> SystemNameLabelFontChanged { get; set; }

		// The places of the parts (MainForm.PreviewLayout.cs): the Overlay page's Position dropdowns, its Dummy preview window and the
		// "Where things sit on a preview…" window change them. Held here, from the profile, whether or not a page is built
		private ZoomAnchor _overlayLabelAnchor = ZoomAnchor.NW;
		private ZoomAnchor _cycleGroupIndicatorAnchor = ZoomAnchor.NW;
		private ZoomAnchor _systemNameLabelAnchor = ZoomAnchor.NE;

		public ViewZoomAnchor OverlayLabelAnchor
		{
			get => ViewZoomAnchorConverter.Convert(this._overlayLabelAnchor);
			set
			{
				this._overlayLabelAnchor = ViewZoomAnchorConverter.Convert(value);
				this.RefreshPlaceLines();
			}
		}

		public ViewZoomAnchor CycleGroupIndicatorAnchor
		{
			get => ViewZoomAnchorConverter.Convert(this._cycleGroupIndicatorAnchor);
			set
			{
				this._cycleGroupIndicatorAnchor = ViewZoomAnchorConverter.Convert(value);
				this.RefreshPlaceLines();
			}
		}

		public Color OverlayLabelColor
		{
			get => this._OverlayLabelColor;
			set
			{
				this._OverlayLabelColor = value;
				if (this.OverlayLabelColorButton != null)
				{
					this.SetSwatchFromCode(this.OverlayLabelColorButton, value);
				}
			}
		}
		private Color _OverlayLabelColor;

		public Color OverlayLabelOutlineColor
		{
			get => this._OverlayLabelOutlineColor;
			set
			{
				this._OverlayLabelOutlineColor = value;
				if (this.OverlayLabelOutlineColorButton != null)
				{
					this.SetSwatchFromCode(this.OverlayLabelOutlineColorButton, value);
				}
			}
		}
		private Color _OverlayLabelOutlineColor;

		public int OverlayLabelOutlineSize
		{
			get => (int)(this.OverlayLabelOutlineSizeNumericEdit?.Value ?? 1);
			set
			{
				if (this.OverlayLabelOutlineSizeNumericEdit == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.OverlayLabelOutlineSizeNumericEdit.Value = Math.Max(this.OverlayLabelOutlineSizeNumericEdit.Minimum, Math.Min(this.OverlayLabelOutlineSizeNumericEdit.Maximum, value));
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public Font OverlayLabelFont
		{
			get => this.btnLabelFont.Value;
			set
			{
				if (value == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.btnLabelFont.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public int ActiveClientHighlightThickness
		{
			get => (int)(this.ActiveClientHighlightThicknessNumericEdit?.Value ?? 4);
			set
			{
				if (this.ActiveClientHighlightThicknessNumericEdit == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.ActiveClientHighlightThicknessNumericEdit.Value = Math.Max(this.ActiveClientHighlightThicknessNumericEdit.Minimum, Math.Min(this.ActiveClientHighlightThicknessNumericEdit.Maximum, value));
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public ZoomAnchor SystemNameLabelAnchor
		{
			get => this._systemNameLabelAnchor;
			set
			{
				this._systemNameLabelAnchor = value;
				this.RefreshPlaceLines();
			}
		}

		public Color SystemNameLabelColor
		{
			get => this.SystemNameLabelColorButton?.Value ?? Color.Orange;
			set
			{
				if (this.SystemNameLabelColorButton == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.SystemNameLabelColorButton.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public Color SystemNameLabelOutlineColor
		{
			get => this.SystemNameLabelOutlineColorButton?.Value ?? Color.Black;
			set
			{
				if (this.SystemNameLabelOutlineColorButton == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.SystemNameLabelOutlineColorButton.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public int SystemNameLabelOutlineSize
		{
			get => (int)(this.SystemNameLabelOutlineSizeNumericEdit?.Value ?? 1);
			set
			{
				if (this.SystemNameLabelOutlineSizeNumericEdit == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.SystemNameLabelOutlineSizeNumericEdit.Value = Math.Max(this.SystemNameLabelOutlineSizeNumericEdit.Minimum, Math.Min(this.SystemNameLabelOutlineSizeNumericEdit.Maximum, value));
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public Font SystemNameLabelFont
		{
			get => this.SystemNameLabelFontButton?.Value;
			set
			{
				if (this.SystemNameLabelFontButton == null || value == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.SystemNameLabelFontButton.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		private void ActiveClientOutlineStyleCombo_DrawItem(object sender, DrawItemEventArgs e)
		{
			if (e.Index < 0 || this.ActiveClientOutlineStyleCombo == null)
			{
				return;
			}

			bool isDark = this.Theme == AppTheme.Dark;
			Color backColor = isDark ? Color.FromArgb(51, 51, 55) : SystemColors.Window;
			Color textColor = isDark ? Color.Gainsboro : SystemColors.WindowText;

			if ((e.State & DrawItemState.Selected) == DrawItemState.Selected)
			{
				backColor = isDark ? Color.FromArgb(70, 70, 74) : SystemColors.Highlight;
				textColor = isDark ? Color.White : SystemColors.HighlightText;
			}

			using (SolidBrush backBrush = new SolidBrush(backColor))
			{
				e.Graphics.FillRectangle(backBrush, e.Bounds);
			}

			// One line, cut with an ellipsis where the box is too narrow for the choice; the box's tip then names it
			string text = this.ActiveClientOutlineStyleCombo.Items[e.Index]?.ToString() ?? string.Empty;
			using (SolidBrush textBrush = new SolidBrush(textColor))
			{
				using (StringFormat sf = MainForm.OutlineStyleItemFormat())
				{
					e.Graphics.DrawString(text, e.Font, textBrush, this.OutlineStyleTextBounds(e.Bounds), sf);
				}
			}

			if ((e.State & DrawItemState.Focus) == DrawItemState.Focus)
			{
				e.DrawFocusRectangle();
			}
		}

		public void UpdateOverlayAdvancedOptions()
		{
			// The highlight's thickness is an Advanced setting: its cell and its heading show with the switch on
			if (this.HighlightThicknessRow != null)
			{
				this.HighlightThicknessRow.Visible = this.ShowAdvancedOptions;
				this.HighlightThicknessLabel.Visible = this.ShowAdvancedOptions;
			}

			this.UpdateOverlayLayout();
		}

		// The system name's font, colours, outline and size, made for its row of the components' table
		private void BuildSystemNameControls()
		{
			this.SystemNameLabelFontButton = new FontButton
			{
				Name = "SystemNameLabelFontButton",
				Width = this.LogicalToDeviceUnits(120),
				Height = this.LogicalToDeviceUnits(26)
			};
			this.SystemNameLabelFontButton.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.SystemNameLabelFontChanged?.Invoke(this.SystemNameLabelFontButton.Value);
			};
			this.SystemNameLabelSizeSlider = this.BuildFontSizeSlider(this.SystemNameLabelFontButton, "SystemNameLabelSizeSlider");

			this.SystemNameLabelColorButton = new ColorSwatch
			{
				Name = "SystemNameLabelColorButton",
				// The Overlay page's own tooltip says what the swatch is for; the swatch's default text (about #000001) is not shown on top
				ToolTipText = null,
				Value = Color.Orange
			};
			this.StyleSwatch(this.SystemNameLabelColorButton, "MainForm.Accessible.SystemLabelColor", "System label color");
			this.SystemNameLabelColorButton.ColorChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.SystemNameLabelColorChanged?.Invoke(this.SystemNameLabelColorButton.Value);
			};

			this.SystemNameLabelOutlineColorButton = new ColorSwatch
			{
				Name = "SystemNameLabelOutlineColorButton",
				ToolTipText = null,
				Value = Color.Black
			};
			this.StyleSwatch(this.SystemNameLabelOutlineColorButton, "MainForm.Accessible.SystemLabelOutlineColor", "System label outline color");
			this.SystemNameLabelOutlineColorButton.ColorChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.SystemNameLabelOutlineColorChanged?.Invoke(this.SystemNameLabelOutlineColorButton.Value);
			};

			this.SystemNameLabelOutlineSizeNumericEdit = new NumericUpDown
			{
				Name = "SystemNameLabelOutlineSizeNumericEdit",
				Minimum = 0,
				Maximum = 10,
				Increment = 1,
				Value = 1
			};
			this.SystemNameLabelOutlineSizeNumericEdit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.SystemNameLabelOutlineSizeChanged?.Invoke((int)this.SystemNameLabelOutlineSizeNumericEdit.Value);
			};
		}

		private void SetOverlayTip(Control control, string key, string english)
		{
			if (control != null)
			{
				string tip = MainForm.GameLogText(key, english);
				if (control is FontButton font)
				{
					this._fontTipBase[font] = tip;
					this.ShowFontNameInTip(font);
					return;
				}

				// The style box's tip names its selected choice while the box cuts it
				if (control == this.ActiveClientOutlineStyleCombo)
				{
					this._outlineStyleTipBase = tip;
					this.ShowOutlineStyleNameInTip();
					return;
				}

				this._overlayToolTip.SetToolTip(control, tip);
			}
		}

		private void InitOverlayToolTips()
		{
			this._overlayToolTip = FormToolTips.For(this);
			string fontDefault = $"{FontFamily.GenericSansSerif.Name}, 10pt, Bold";
			this.SetOverlayTip(this.ShowThumbnailOverlaysCheckBox, "ShowThumbnailOverlaysCheckBox.ToolTip",
				"Display the character's name on its preview. Off hides the name alone: each other component shows by its own box, and the cycle group mark and the active client's border still show. Default: On");
			this.SetOverlayTip(this.OverlayLabelColorButton, "OverlayLabelColorButton.ToolTip", "Text color for the character name on previews. Default: Orange");
			this.SetOverlayTip(this.OverlayLabelOutlineColorButton, "OverlayLabelOutlineColorButton.ToolTip", "Outline color for the character name. Default: Black");
			this.SetOverlayTip(this.OverlayLabelOutlineSizeNumericEdit, "OverlayLabelOutlineSizeNumericEdit.ToolTip", "Outline width in pixels for the character name (0 to 10). Default: 1");
			this.SetOverlayTip(this.btnLabelFont, "btnLabelFont.ToolTip", $"Font used for the character name on preview overlays. Default: {fontDefault}");
			this.SetOverlayTip(this.EnableActiveClientHighlightCheckBox, "EnableActiveClientHighlightCheckBox.ToolTip",
				"Draw a highlighted border around the preview of the currently focused client. Default: On");
			this.SetOverlayTip(this.ActiveClientHighlightColorButton, "ActiveClientHighlightColorButton.ToolTip", "Border color for the active client preview highlight. Default: GreenYellow");
			this.SetOverlayTip(this.ActiveClientOutlineStyleCombo, "ActiveClientOutlineStyleCombo.ToolTip", "Border line style for the active client preview highlight. Default: Solid");
			this.SetOverlayTip(this.ActiveClientHighlightThicknessNumericEdit, "ActiveClientHighlightThicknessNumericEdit.ToolTip",
				"Border thickness in pixels for the active client preview highlight (1 to 10). Default: 4");
			this.SetOverlayTip(this.SystemNameLabelColorButton, "SystemNameLabelColorButton.ToolTip", "Text color for the solar system name label. Default: Orange");
			this.SetOverlayTip(this.SystemNameLabelOutlineColorButton, "SystemNameLabelOutlineColorButton.ToolTip", "Outline color for the solar system name label. Default: Black");
			this.SetOverlayTip(this.SystemNameLabelOutlineSizeNumericEdit, "SystemNameLabelOutlineSizeNumericEdit.ToolTip",
				"Outline width in pixels for the solar system name label (0 to 10). Default: 1");
			this.SetOverlayTip(this.SystemNameLabelFontButton, "SystemNameLabelFontButton.ToolTip", $"Font used for displaying the solar system name on preview overlays. Default: {fontDefault}");

			// The sizes and the places
			foreach (TrackBar size in new[] { this.OverlayLabelSizeSlider, this.SystemNameLabelSizeSlider, this.ClientLabelSizeSlider })
			{
				this.SetOverlayTip(size, "FontSizeSlider.ToolTip", "The size of the text in points: the size of the font beside it. Default: 10");
			}

			this.SetOverlayTip(this.OverlayLabelPositionPicker, "OverlayLabelAnchorPicker.ToolTip", "Corner or edge of the preview where the character name is placed. Default: Top left");
			this.SetOverlayTip(this.SystemNameLabelPositionPicker, "SystemNameLabelAnchorPicker.ToolTip", "Corner or edge of the preview where the system name is placed. Default: Top right");
			this.SetOverlayTip(this.ClientLabelPositionPicker, "ClientLabelAnchorPicker.ToolTip",
				"Corner or edge of the preview where a character's custom label (the Custom label column on the Characters page) is drawn. Default: Bottom");
			this.SetOverlayTip(this.GameLogIconAnchorPicker, "GameLogIconAnchorPicker.ToolTip", "The corner of the preview where the row of status events starts. Default: Bottom right");
			this.SetOverlayTip(this.GameLogIconSizeSlider, "GameLogIconSizeSlider.ToolTip", "The size of the status events in percent of the size that follows the preview (50 to 200). Default: 100");
			this.SetOverlayTip(this.OpenDummyPreviewButton, "OpenDummyPreviewButton.ToolTip",
				"Opens a small window with a made-up preview that shows the components that are on, as this page draws them. Drag a component to another cell to move it. Default: none");

			// The game log's boxes, each effect's bleed and the logs location
			foreach (GameLogBoxRow row in MainForm.GameLogPageBoxes())
			{
				this.SetOverlayTip(this.GameLogBox(row.Name), row.Name + ".ToolTip", row.Tip);
			}

			foreach (BleedRowControls bleed in this._bleedControls.Values)
			{
				this.SetOverlayTip(bleed.Reach, "StatusEffectBleedReach.ToolTip",
					"Intensity X: how far in from the edge of the preview the effect's glow reaches; 100 is the standard depth, and 50 half as far. Default: 100");
				this.SetOverlayTip(bleed.Strength, "StatusEffectBleedStrength.ToolTip",
					"Intensity Y: how strong the effect's glow is at the edge of the preview, from 1 (faint) to 64 (near solid). Default: 13");
				this.SetOverlayTip(bleed.Colour, "StatusEffectBleedColor.ToolTip", "The color of the effect's glow: its own, one of the set, or any other. Default: Its own");
			}

			this.SetOverlayTip(this.GameLogFolderCheckBox, "GameLogFolderCheckBox.ToolTip",
				"Reads the game logs from another folder than EVE\\logs under Documents, for EVE under Wine or Proton in another prefix. Default: Off");
			this.SetOverlayTip(this.GameLogFolderTextBox, "GameLogFolderTextBox.ToolTip",
				"The folder that holds Gamelogs and Chatlogs, for EVE under Wine or Proton in another prefix than EVE-O's. Default: none");

			this.InitClientLabelToolTips();
			// That tip is set apart from SetOverlayTip: the full font name goes in front of it as it does for the other font buttons
			this._fontTipBase[this.ClientLabelFontButton] = this._overlayToolTip.GetToolTip(this.ClientLabelFontButton);
			this.ShowFontNameInTip(this.ClientLabelFontButton);
		}

		private bool _updatingOverlayLayout;

		// The page's height: what its rows need, so the host scrolls it only below the default size. The two tables size themselves
		public void UpdateOverlayLayout()
		{
			if (this.BatchingPageLayout)
			{
				return;
			}

			if (this._updatingOverlayLayout || this.OverlayTabPage == null)
			{
				return;
			}

			// The page's content, on the page or in the setup wizard's Overlay screen (MainForm.OverlayLend.cs), where it is fitted to the screen
			Panel overlayPanel = this._overlaySettingsPanel;
			if (overlayPanel == null || this.OverlayComponentsTable == null)
			{
				return;
			}

			this._updatingOverlayLayout = true;
			try
			{
				// The switch sets the flag of the thickness on a page behind without laying it out; this layout, run when the page is shown,
				// places it
				this.HighlightThicknessRow.Visible = this.ShowAdvancedOptions;
				this.HighlightThicknessLabel.Visible = this.ShowAdvancedOptions;
				// On a page that is not shown the flags change no visibility WinForms sees, so the table is not told and keeps the cells it
				// counted before (the thickness heading's width stayed in its column); its own layout makes it count them again
				if (this._overlayTableCountedAdvanced != this.ShowAdvancedOptions)
				{
					this._overlayTableCountedAdvanced = this.ShowAdvancedOptions;
					this.OverlayComponentsTable.PerformLayout();
				}

				this.FitPickerLabels(overlayPanel.ClientSize.Width);
				// The style box is as wide as its widest choice in the window's language, before the table is fitted to its width
				this.FitOutlineStyleBox();
				this.OverlayIntroLabel.MaximumSize = new Size(Math.Max(1, overlayPanel.ClientSize.Width - this.LogicalToDeviceUnits(12)), 0);
				// The table's fit last: it weighs the height its wraps cost against the host's, with the other rows laid out
				this.FitComponentsTable(overlayPanel.ClientSize.Width, () => this.OverlayPageAsk(overlayPanel));
				if (this.OverlayPageLent)
				{
					this.FitLentOverlayPanel(overlayPanel);
					return;
				}

				Size newMinSize = new Size(this.LogicalToDeviceUnits(495), Math.Max(this.LogicalToDeviceUnits(345), this.OverlayPageAsk(overlayPanel)));
				if (this.OverlayTabPage.MinimumSize != newMinSize)
				{
					this.OverlayTabPage.MinimumSize = newMinSize;
				}
			}
			finally
			{
				this._updatingOverlayLayout = false;
			}
		}

		// The height the page's rows need, laid out as they stand: the lowest row's bottom, the page's padding and the panel's frame
		private int OverlayPageAsk(Panel overlayPanel)
		{
			overlayPanel.PerformLayout();
			int maxBottom = 0;
			foreach (Control row in overlayPanel.Controls)
			{
				maxBottom = Math.Max(maxBottom, row.Bottom);
			}

			int borderHeight = Math.Max(2, overlayPanel.Height - overlayPanel.ClientSize.Height);
			int frameAndPaddingH = this.OverlayTabPage.Padding.Vertical + borderHeight;
			int innerPad = this.LogicalToDeviceUnits(Ui.PagePadding);
			return maxBottom + innerPad + frameAndPaddingH;
		}
	}
}
