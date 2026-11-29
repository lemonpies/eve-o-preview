using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The Overlay page as drawn on 2026-11-24 (docs/owner/overlay-page-2026-11-24.md): under the intro, one table of the components
	// (Character name, System name, Custom label; Status events and Status effects; Highlight active client), each a row with its box and
	// its Size, Position, Font, Font color, Edge color and Edge thickness where it has them, and the Dummy preview's column beside them;
	// under it the lists of the status events and the status effects; last the alternative logs location
	public partial class MainForm
	{
		// The table's columns, in the mock-up's order: the box with the component's name, then its settings, then the Dummy preview's
		internal const int ComponentColumn = 0;
		internal const int SizeColumn = 1;
		internal const int PositionColumn = 2;
		internal const int FontColumn = 3;
		internal const int FontColorColumn = 4;
		internal const int EdgeColorColumn = 5;
		internal const int EdgeThicknessColumn = 6;
		internal const int DummyColumn = 7;

		// The column headings the three text rows and the seven status effects share: the registry names them as the label of each row's
		// setting (the search shows "Character name: Font color", "Warp scrambled: Intensity X"), but a right click on one resets nothing,
		// as it would reset only the first row's
		internal static readonly string[] SharedOverlayHeaders =
		{
			"FontHeaderLabel", "FontColorHeaderLabel", "EdgeColorHeaderLabel", "EdgeThicknessHeaderLabel",
			"StatusEffectsIntensityXHeaderLabel", "StatusEffectsIntensityYHeaderLabel", "StatusEffectsColorHeaderLabel"
		};

		// The smallest and largest point size a component's size slider gives its font
		internal const int FontSizeMinimum = 6;
		internal const int FontSizeMaximum = 36;

		public TableLayoutPanel OverlayComponentsTable { get; private set; }
		public TableLayoutPanel OverlayListsTable { get; private set; }
		public TableLayoutPanel StatusEventsList { get; private set; }
		public TableLayoutPanel StatusEffectsList { get; private set; }
		public TrackBar OverlayLabelSizeSlider { get; private set; }
		public TrackBar SystemNameLabelSizeSlider { get; private set; }
		public TrackBar ClientLabelSizeSlider { get; private set; }

		public ComboBox OverlayLabelPositionPicker => this.PositionPickerOf(LayoutPart.Name);
		public ComboBox SystemNameLabelPositionPicker => this.PositionPickerOf(LayoutPart.SystemName);
		public ComboBox ClientLabelPositionPicker => this.PositionPickerOf(LayoutPart.Label);
		public ComboBox GameLogIconAnchorPicker => this.PositionPickerOf(LayoutPart.IconRow);

		private ComboBox PositionPickerOf(LayoutPart part)
		{
			return this._positionPickers.TryGetValue(part, out ComboBox picker) ? picker : null;
		}

		private void InitOverlayPage()
		{
			if (this.OverlayTabPage == null)
			{
				return;
			}

			this.OverlayTabPage.Text = "Overlay";
			this.OverlayTabPage.AutoScroll = false;

			Panel overlayPanel = this.OverlayTabPage.Controls["OverlaySettingsPanel"] as Panel;
			if (overlayPanel == null)
			{
				overlayPanel = new Panel
				{
					Name = "OverlaySettingsPanel",
					Dock = DockStyle.Fill,
					BorderStyle = BorderStyle.None,
					AutoScroll = false
				};
				this.OverlayTabPage.Controls.Add(overlayPanel);
			}

			// The page's content, found here once: while it is lent to the setup wizard it is not on the page (MainForm.OverlayLend.cs)
			this._overlaySettingsPanel = overlayPanel;
			this.ActiveClientOutlineStyleCombo.Name = "ActiveClientOutlineStyleCombo";
			this.ActiveClientOutlineStyleCombo.DrawMode = DrawMode.OwnerDrawFixed;
			this.ActiveClientOutlineStyleCombo.ItemHeight = this.LogicalToDeviceUnits(17);
			this.ActiveClientOutlineStyleCombo.DrawItem -= this.ActiveClientOutlineStyleCombo_DrawItem;
			this.ActiveClientOutlineStyleCombo.DrawItem += this.ActiveClientOutlineStyleCombo_DrawItem;
			this.ActiveClientOutlineStyleCombo.SelectedIndexChanged -= this.ActiveClientOutlineStyleCombo_SelectedIndexChanged;
			this.ActiveClientOutlineStyleCombo.SelectedIndexChanged += this.ActiveClientOutlineStyleCombo_SelectedIndexChanged;
			this.FillOutlineStyleChoices();

			this.ActiveClientOutlineStyleLabel = overlayPanel.Controls["label2"] as Label ?? new Label();
			this.ActiveClientOutlineStyleLabel.Name = "ActiveClientOutlineStyleLabel";

			overlayPanel.SuspendLayout();
			overlayPanel.Controls.Clear();

			// The intro line under the page's title
			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "OverlayTopFlowPanel",
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 2),
				Margin = new Padding(0)
			};
			this.OverlayIntroLabel = new Label
			{
				Name = "OverlayIntroLabel",
				Text = this.OverlayIntroText(),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			topPanel.Controls.Add(this.OverlayIntroLabel);
			// The row the language change lays out again (MainForm.LongTexts.cs measures its first control)
			this._pickersRow = topPanel;

			this.OverlayComponentsTable = this.BuildComponentsTable();
			this.OverlayListsTable = this.BuildListsTable();
			FlowLayoutPanel folderRow = this.BuildGameLogFolderRow();

			overlayPanel.Controls.Add(folderRow);
			overlayPanel.Controls.Add(this.OverlayListsTable);
			overlayPanel.Controls.Add(this.OverlayComponentsTable);
			overlayPanel.Controls.Add(topPanel);
			// Docked tops stack in reverse of their z-order: the intro first, the components, the lists, the logs location last
			folderRow.SendToBack();
			this.OverlayListsTable.SendToBack();
			this.OverlayComponentsTable.SendToBack();
			topPanel.SendToBack();
			// Tab walks them top to bottom, not in the order they were added
			topPanel.TabIndex = 0;
			this.OverlayComponentsTable.TabIndex = 1;
			this.OverlayListsTable.TabIndex = 2;
			folderRow.TabIndex = 3;

			this.EnableActiveClientHighlightCheckBox.CheckedChanged += (s, e) => this.UpdateActiveClientHighlightEnabledState();
			this.UpdateActiveClientHighlightEnabledState();
			this.ShowGameLogChoices();
			this.InitOverlayToolTips();
			// The pickers of this page draw the Dummy preview window again when their value changes
			this.HookDummyPreviewSources();
			// The window goes with the page: another page shown, or the settings window hidden
			this.OverlayTabPage.ParentChanged += (s, e) =>
			{
				if (this.OverlayTabPage.Parent == null)
				{
					this.CloseDummyPreviewWindow();
				}
			};
			this.VisibleChanged += (s, e) =>
			{
				if (!this.Visible)
				{
					this.CloseDummyPreviewWindow();
				}
			};

			overlayPanel.ResumeLayout(true);
		}

		private TableLayoutPanel NewGrid(string name, int columns)
		{
			TableLayoutPanel grid = new TableLayoutPanel
			{
				Name = name,
				ColumnCount = columns,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			for (int i = 0; i < columns; i++)
			{
				grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			}

			return grid;
		}

		// A row of the grid: its controls by column (null leaves a cell empty). Returns the row's index
		private static int AddGridRow(TableLayoutPanel grid, params Control[] cells)
		{
			int row = grid.RowCount;
			grid.RowCount = row + 1;
			grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			for (int column = 0; column < cells.Length; column++)
			{
				if (cells[column] != null)
				{
					grid.Controls.Add(cells[column], column, row);
				}
			}

			return row;
		}

		// A column's heading: a label of the page, by its name (its locale key)
		private Label NewHeader(string name, string english, bool firstOfBlock = false)
		{
			return this.StyleHeader(new Label { Name = name, Text = MainForm.GameLogText(name, english) }, firstOfBlock);
		}

		private Label StyleHeader(Label header, bool firstOfBlock)
		{
			header.AutoSize = true;
			header.UseMnemonic = false;
			header.Margin = new Padding(2, firstOfBlock ? this.LogicalToDeviceUnits(8) : 2, 2, 0);
			header.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
			return header;
		}

		// The components' table, the mock-up's three upper blocks: each block a header row, then its rows. The Dummy preview's column
		// holds its heading and the button that opens the window, two rows high
		private TableLayoutPanel BuildComponentsTable()
		{
			TableLayoutPanel table = this.NewGrid("OverlayComponentsTable", 8);
			table.Dock = DockStyle.Top;
			table.Padding = new Padding(2, 0, 2, 0);

			// Block 1: Character name, System name, Custom label, under the mock-up's headings (one heading per column for the three rows)
			this.FontHeaderLabel = this.NewHeader("FontHeaderLabel", "Font");
			this.FontColorHeaderLabel = this.NewHeader("FontColorHeaderLabel", "Font color");
			this.EdgeColorHeaderLabel = this.NewHeader("EdgeColorHeaderLabel", "Edge color");
			this.EdgeThicknessHeaderLabel = this.NewHeader("EdgeThicknessHeaderLabel", "Edge thickness");
			Button open = this.BuildOpenDummyPreviewButton();
			Label dummyHeader = this.NewHeader("DummyPreviewHeaderLabel", "Dummy preview");
			dummyHeader.Margin = new Padding(this.LogicalToDeviceUnits(8), 2, 2, 0);
			// The heading wraps over the button it names rather than widen the last column: the table does not narrow, and a longer
			// language's heading took the column past the page's edge at the window's width
			dummyHeader.MaximumSize = new Size(open.Width, 0);
			MainForm.AddGridRow(table,
				this.NewHeader("ComponentHeaderLabel", "Component"), this.NewHeader("SizeHeaderLabel", "Size"), this.NewHeader("PositionHeaderLabel", "Position"),
				this.FontHeaderLabel, this.FontColorHeaderLabel, this.EdgeColorHeaderLabel, this.EdgeThicknessHeaderLabel, dummyHeader);

			this.ShowThumbnailOverlaysCheckBox.AutoSize = true;
			this.ShowThumbnailOverlaysCheckBox.Margin = new Padding(2, 2, 2, 1);
			this.OverlayLabelSizeSlider = this.BuildFontSizeSlider(this.btnLabelFont, "OverlayLabelSizeSlider");
			this.btnLabelFont.ValueChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.OptionChanged_Handler(s, e);
				}
			};
			int nameRow = MainForm.AddGridRow(table, this.ShowThumbnailOverlaysCheckBox, this.OverlayLabelSizeSlider,
				this.BuildPositionPicker(LayoutPart.Name, "OverlayLabelPositionPicker"), this.StyleFontButton(this.btnLabelFont),
				this.StyleSwatch(this.OverlayLabelColorButton, "MainForm.Accessible.LabelColor", "Label color"),
				this.StyleSwatch(this.OverlayLabelOutlineColorButton, "MainForm.Accessible.LabelOutlineColor", "Label outline color"),
				this.StyleThickness(this.OverlayLabelOutlineSizeNumericEdit));
			table.Controls.Add(open, MainForm.DummyColumn, nameRow);
			table.SetRowSpan(open, 2);

			this.BuildSystemNameControls();
			MainForm.AddGridRow(table, this.BuildGameLogBox(MainForm.SystemNameRow), this.SystemNameLabelSizeSlider,
				this.BuildPositionPicker(LayoutPart.SystemName, "SystemNameLabelPositionPicker"), this.StyleFontButton(this.SystemNameLabelFontButton),
				this.SystemNameLabelColorButton, this.SystemNameLabelOutlineColorButton, this.StyleThickness(this.SystemNameLabelOutlineSizeNumericEdit));
			this.GameLogSystemNameCheckBox = this.GameLogBox(MainForm.SystemNameRow.Name);

			this.BuildClientLabelControls();
			MainForm.AddGridRow(table, this.ClientLabelEnabledCheckBox, this.ClientLabelSizeSlider,
				this.BuildPositionPicker(LayoutPart.Label, "ClientLabelPositionPicker"), this.StyleFontButton(this.ClientLabelFontButton),
				this.ClientLabelColorButton, this.ClientLabelOutlineColorButton, this.StyleThickness(this.ClientLabelOutlineSizeNumericEdit));

			// Block 2: Status events (the main switch, the icons' size and corner) and Status effects (the bleed's box)
			MainForm.AddGridRow(table, this.NewHeader("StatusComponentHeaderLabel", "Component", true), this.NewHeader("StatusSizeHeaderLabel", "Size", true),
				this.NewHeader("StatusPositionHeaderLabel", "Position", true));
			this.GameLogEnabledCheckBox = this.BuildGameLogBox(MainForm.StatusEventsRow);
			this.GameLogIconSizeSlider = this.NewSlider("GameLogIconSizeSlider", ThumbnailLimits.GameLogIconSizePercentMin, ThumbnailLimits.GameLogIconSizePercentMax, 72);
			this.GameLogIconSizeSlider.SmallChange = 10;
			this.GameLogIconSizeSlider.LargeChange = 10;
			this.GameLogIconSizeSlider.ValueChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.GameLogChoicesEdited(choices => choices.IconSizePercent = this.GameLogIconSizeSlider.Value);
				}
			};
			MainForm.AddGridRow(table, this.GameLogEnabledCheckBox, this.GameLogIconSizeSlider, this.BuildPositionPicker(LayoutPart.IconRow, "GameLogIconAnchorPicker"));
			// The glow's pulse beside the bleed's box, from the size column on: the row has room for it, and the page none for a row more
			// at the default window's height
			this.GameLogStatusBleedCheckBox = this.BuildGameLogBox(MainForm.StatusEffectsRow);
			CheckBox pulse = this.BuildGameLogBox(MainForm.StatusBleedPulseRow);
			MainForm.AddGridRow(table, this.GameLogStatusBleedCheckBox, pulse);
			table.SetColumnSpan(pulse, MainForm.DummyColumn - MainForm.SizeColumn);

			// Block 3: Highlight active client, its name over the size and position columns, its style under the font's heading, its colour
			// under the edge colour's and its thickness under the edge thickness'
			this.ActiveClientOutlineStyleLabel.Text = MainForm.GameLogText("ActiveClientOutlineStyleLabel", "Highlight style");
			this.HighlightColorLabel.Text = MainForm.GameLogText("HighlightColorLabel", "Highlight color");
			this.HighlightThicknessLabel = new Label
			{
				Name = "HighlightThicknessLabel",
				Text = MainForm.GameLogText("HighlightThicknessLabel", "Highlight thickness"),
				Visible = this.ShowAdvancedOptions
			};
			this._overlayTableCountedAdvanced = this.ShowAdvancedOptions;
			MainForm.AddGridRow(table, this.NewHeader("HighlightComponentHeaderLabel", "Component", true), null, null,
				this.StyleHeader(this.ActiveClientOutlineStyleLabel, true), null, this.StyleHeader(this.HighlightColorLabel, true),
				this.StyleHeader(this.HighlightThicknessLabel, true));
			this.EnableActiveClientHighlightCheckBox.AutoSize = true;
			this.EnableActiveClientHighlightCheckBox.Margin = new Padding(2, 2, 2, 1);
			// As wide as its widest choice, at most as wide as the font buttons above it, which the Dummy preview's column needs the room of
			this.FitOutlineStyleBox();
			this.ActiveClientOutlineStyleCombo.Margin = new Padding(2, 1, 2, 1);
			this.ActiveClientHighlightThicknessNumericEdit = new NumericUpDown
			{
				Name = "ActiveClientHighlightThicknessNumericEdit",
				Minimum = ThumbnailLimits.ActiveClientHighlightThicknessMin,
				Maximum = ThumbnailLimits.ActiveClientHighlightThicknessMax,
				Increment = 1,
				Value = 4
			};
			this.ActiveClientHighlightThicknessNumericEdit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ActiveClientHighlightThicknessChanged?.Invoke((int)this.ActiveClientHighlightThicknessNumericEdit.Value);
			};
			// The thickness is an Advanced setting: its cell shows with the switch on (MainForm.Advanced.cs)
			this.HighlightThicknessRow = new FlowLayoutPanel
			{
				Name = "HighlightThicknessRow",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				WrapContents = false,
				Padding = Padding.Empty,
				Margin = Padding.Empty,
				Visible = this.ShowAdvancedOptions
			};
			this.HighlightThicknessRow.Controls.Add(this.StyleThickness(this.ActiveClientHighlightThicknessNumericEdit));
			MainForm.AddGridRow(table, this.EnableActiveClientHighlightCheckBox, null, null, this.ActiveClientOutlineStyleCombo, null,
				this.StyleSwatch(this.ActiveClientHighlightColorButton, "MainForm.Accessible.HighlightColor", "Highlight color"), this.HighlightThicknessRow);
			table.SetColumnSpan(this.EnableActiveClientHighlightCheckBox, 3);
			// The Dummy preview's heading and button move to the Status events block when the page is too narrow for the eight columns
			// (MainForm.OverlayHeadings.cs)
			this._dummyPreviewHeader = dummyHeader;
			MainForm.TabByCells(table);
			return table;
		}

		// Tab walks a grid's cells row by row, left to right: the Designer's controls keep the tab index the Designer gave them on the
		// old page, which would walk them before or after the cells around them
		private static void TabByCells(TableLayoutPanel grid)
		{
			List<(Control Control, TableLayoutPanelCellPosition Cell)> cells = new List<(Control, TableLayoutPanelCellPosition)>();
			foreach (Control control in grid.Controls)
			{
				cells.Add((control, grid.GetCellPosition(control)));
			}

			cells.Sort((a, b) => (a.Cell.Row != b.Cell.Row) ? a.Cell.Row.CompareTo(b.Cell.Row) : a.Cell.Column.CompareTo(b.Cell.Column));
			for (int i = 0; i < cells.Count; i++)
			{
				cells[i].Control.TabIndex = i;
			}
		}

		// The two lists side by side: the status events on the left, the status effects with their bleeds on the right
		private TableLayoutPanel BuildListsTable()
		{
			TableLayoutPanel lists = this.NewGrid("OverlayListsTable", 2);
			lists.Dock = DockStyle.Top;
			lists.Padding = new Padding(2, this.LogicalToDeviceUnits(6), 2, 0);

			this.StatusEventsList = this.NewGrid("StatusEventsList", 1);
			this.StatusEventsTitleLabel = this.NewTitle("StatusEventsTitleLabel", "Status events (symbols)");
			MainForm.AddGridRow(this.StatusEventsList, this.StatusEventsTitleLabel);
			MainForm.AddGridRow(this.StatusEventsList, this.NewHeader("StatusEventsEventHeaderLabel", "Event"));
			foreach (GameLogBoxRow row in MainForm.StatusEventRows)
			{
				MainForm.AddGridRow(this.StatusEventsList, this.BuildGameLogBox(row));
			}

			// Ratting idle, which the mock-up does not show: its setting stays, and its box with it, after the mock-up's eight
			MainForm.AddGridRow(this.StatusEventsList, this.BuildGameLogBox(MainForm.RattingIdleRow));

			this.StatusEffectsList = this.NewGrid("StatusEffectsList", 4);
			this.StatusEffectsTitleLabel = this.NewTitle("StatusEffectsTitleLabel", "Status effects (bleed effects)");
			MainForm.AddGridRow(this.StatusEffectsList, this.StatusEffectsTitleLabel);
			this.StatusEffectsList.SetColumnSpan(this.StatusEffectsTitleLabel, 4);
			MainForm.AddGridRow(this.StatusEffectsList, this.NewHeader("StatusEffectsEffectHeaderLabel", "Effect"), this.NewHeader("StatusEffectsIntensityXHeaderLabel", "Intensity X"),
				this.NewHeader("StatusEffectsIntensityYHeaderLabel", "Intensity Y"), this.NewHeader("StatusEffectsColorHeaderLabel", "Color"));
			foreach (StatusEffectRow row in MainForm.StatusEffectRows)
			{
				// The mock-up's gap: the effects that last while they act, then those that end by themselves
				if (row.Kind == GameLogMarkerKind.UnderFire)
				{
					this.StatusEffectsList.RowCount++;
					this.StatusEffectsList.RowStyles.Add(new RowStyle(SizeType.Absolute, this.LogicalToDeviceUnits(6)));
				}

				BleedRowControls bleed = this.BuildBleedControls(row.Kind);
				MainForm.AddGridRow(this.StatusEffectsList, this.BuildGameLogBox(row), bleed.Reach, bleed.Strength, bleed.Colour);
			}

			// The gap between the two lists is the left margin of the effects' first column: their rows are not the events' rows, so their
			// boxes are placed on purpose further in than the page's edge (the alignment rule, MainForm.Alignment.cs)
			int listsGap = this.LogicalToDeviceUnits(24);
			foreach (Control cell in this.StatusEffectsList.Controls)
			{
				if (this.StatusEffectsList.GetColumn(cell) == 0)
				{
					cell.Margin = new Padding(cell.Margin.Left + listsGap, cell.Margin.Top, cell.Margin.Right, cell.Margin.Bottom);
				}
			}

			MainForm.AddGridRow(lists, this.StatusEventsList, this.StatusEffectsList);
			MainForm.TabByCells(this.StatusEventsList);
			MainForm.TabByCells(this.StatusEffectsList);
			MainForm.TabByCells(lists);
			return lists;
		}

		private Label NewTitle(string name, string english)
		{
			Label title = new Label
			{
				Name = name,
				Text = MainForm.GameLogText(name, english),
				AutoSize = true,
				UseMnemonic = false,
				Margin = new Padding(2, 2, 2, 2)
			};
			title.Font = new Font(title.Font, FontStyle.Bold);
			return title;
		}

		// A slider of the page: flat, as high as a row, without ticks
		private TrackBar NewSlider(string name, int minimum, int maximum, int logicalWidth)
		{
			return new TrackBar
			{
				Name = name,
				AutoSize = false,
				TickStyle = TickStyle.None,
				Minimum = minimum,
				Maximum = maximum,
				SmallChange = 1,
				LargeChange = Math.Max(1, (maximum - minimum) / 8),
				Size = new Size(this.LogicalToDeviceUnits(logicalWidth), this.LogicalToDeviceUnits(24)),
				Margin = new Padding(2, 1, 2, 1)
			};
		}

		// A component's Size: the point size of its font. The slider and the font picker show one font: a size picked in either is the
		// other's at once, and the slider's goes through the picker, so it is saved as a font picked there is
		private TrackBar BuildFontSizeSlider(FontButton font, string name)
		{
			TrackBar slider = this.NewSlider(name, MainForm.FontSizeMinimum, MainForm.FontSizeMaximum, 72);
			bool following = false;
			void Follow()
			{
				following = true;
				try
				{
					slider.Value = Math.Max(slider.Minimum, Math.Min(slider.Maximum, (int)Math.Round(font.Value.SizeInPoints)));
				}
				finally
				{
					following = false;
				}
			}

			font.ValueChanged += (s, e) => Follow();
			slider.ValueChanged += (s, e) =>
			{
				if (!following && (Math.Abs(font.Value.SizeInPoints - slider.Value) >= 0.5f))
				{
					font.Value = new Font(font.Value.Name, slider.Value, font.Value.Style);
				}
			};
			Follow();
			return slider;
		}

		private FontButton StyleFontButton(FontButton font)
		{
			font.Height = this.LogicalToDeviceUnits(26);
			font.Margin = new Padding(2, 0, 2, 0);
			// The font's name and size are its text: as wide as they need, up to a width a long name is cut at with an ellipsis, its full
			// text in the tooltip (the widest column of the components table, it kept the Dummy preview off the page)
			int minimum = this.LogicalToDeviceUnits(88);
			int maximum = this.LogicalToDeviceUnits(MainForm.FontButtonMaximumWidth);
			font.MinimumSize = new Size(minimum, 0);			font.AutoEllipsis = true;
			void Fit()
			{
				int needed = TextRenderer.MeasureText(font.Text, font.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width
					+ this.LogicalToDeviceUnits(16);
				int width = Math.Min(maximum, Math.Max(minimum, needed));
				if (font.Width != width)
				{
					font.Width = width;
				}

				this.ShowFontNameInTip(font);
			}

			font.TextChanged += (sender, e) => Fit();
			font.FontChanged += (sender, e) => Fit();
			Fit();
			return font;
		}

		// The widest a font button is, in logical pixels
		private const int FontButtonMaximumWidth = 96;

		// The tips the font buttons were given, before their font's full name was added
		private readonly System.Collections.Generic.Dictionary<FontButton, string> _fontTipBase = new System.Collections.Generic.Dictionary<FontButton, string>();

		// The font's full name and size on a line of its own (the text the button cuts), then the font button's tip, which ends with its default
		private void ShowFontNameInTip(FontButton font)
		{
			if ((this._overlayToolTip == null) || !this._fontTipBase.TryGetValue(font, out string tip))
			{
				return;
			}

			this._overlayToolTip.SetToolTip(font, string.IsNullOrEmpty(tip) ? font.Text : (font.Text + Environment.NewLine + tip));
		}

		private ColorSwatch StyleSwatch(ColorSwatch swatch, string accessibleKey, string accessibleEnglish)
		{
			swatch.Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20));
			swatch.Cursor = Cursors.Hand;
			swatch.AccessibleName = LocalizationExtensions.GetString(accessibleKey, accessibleEnglish);
			swatch.Margin = new Padding(2, 3, 2, 1);
			return swatch;
		}

		private NumericUpDown StyleThickness(NumericUpDown thickness)
		{
			thickness.Width = this.LogicalToDeviceUnits(52);
			thickness.Margin = new Padding(2, 1, 2, 1);
			return thickness;
		}

		// The page's controls in the order the mock-up has them, for the tests and the walkers: every row of the components' table
		internal IEnumerable<Control> ComponentRow(int row)
		{
			for (int column = 0; column < this.OverlayComponentsTable.ColumnCount; column++)
			{
				Control control = this.OverlayComponentsTable.GetControlFromPosition(column, row);
				if ((control != null) && (this.OverlayComponentsTable.GetPositionFromControl(control).Column == column))
				{
					yield return control;
				}
			}
		}
	}
}
