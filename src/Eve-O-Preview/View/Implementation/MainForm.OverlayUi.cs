using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	public partial class MainForm
	{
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

			this.OverlayLabelAnchorPicker = new AnchorPicker
			{
				Name = "OverlayLabelAnchorPicker",
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.OverlayLabelAnchor", "Overlay label position"),
				Margin = new Padding(0, 0, 2, 0)
			};
			this.OverlayLabelAnchorPicker.ValueChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.OptionChanged_Handler(s, e);
				}
			};

			this.CycleGroupIndicatorAnchorPicker = new AnchorPicker
			{
				Name = "CycleGroupIndicatorAnchorPicker",
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.CycleIndicatorAnchor", "Cycle group indicator position"),
				Margin = new Padding(0, 0, 2, 0)
			};
			this.CycleGroupIndicatorAnchorPicker.ValueChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.OptionChanged_Handler(s, e);
				}
			};

			this.ActiveClientOutlineStyleCombo.Name = "ActiveClientOutlineStyleCombo";
			this.ActiveClientOutlineStyleCombo.DrawMode = DrawMode.OwnerDrawFixed;
			this.ActiveClientOutlineStyleCombo.ItemHeight = this.LogicalToDeviceUnits(17);
			this.ActiveClientOutlineStyleCombo.DrawItem -= this.ActiveClientOutlineStyleCombo_DrawItem;
			this.ActiveClientOutlineStyleCombo.DrawItem += this.ActiveClientOutlineStyleCombo_DrawItem;
			this.FillOutlineStyleChoices();

			this.OverlayLabelOutlineSizeLabel = overlayPanel.Controls["label1"] as Label ?? new Label { Name = "OverlayLabelOutlineSizeLabel" };
			this.ActiveClientOutlineStyleLabel = overlayPanel.Controls["label2"] as Label ?? new Label();
			this.ActiveClientOutlineStyleLabel.Name = "ActiveClientOutlineStyleLabel";

			this.OverlayLabelOutlineSizeLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.OverlayLabelOutlineSizeLabel", "Outline size:");
			this.ActiveClientOutlineStyleLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.ActiveClientOutlineStyleLabel", "Outline style:");

			overlayPanel.SuspendLayout();
			overlayPanel.Controls.Clear();

			// --- Top Panel: Intro Line under Page Title (Rule 2) ---
			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "OverlayTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(26),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 0),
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
			// The window that shows where each part sits stands beside the intro, in the page's one row with room (the cards have none left)
			topPanel.Controls.Add(this.BuildPreviewLayoutButton());
			topPanel.Height = this.LogicalToDeviceUnits(28);

			// --- Columns Panel (Left and Right) ---
			this._overlayColumnsPanel = new TableLayoutPanel
			{
				Name = "OverlayColumnsPanel",
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 2,
				RowCount = 1,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			this._overlayColumnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			this._overlayColumnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			this._overlayColumnsPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

			// --- Left Column ---
			FlowLayoutPanel leftFlow = new FlowLayoutPanel
			{
				Name = "OverlayLeftFlowPanel",
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				AutoScroll = false,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Group 1: Character label (Visible)
			this.CharacterLabelGroupBox = new GroupBox
			{
				Name = "CharacterLabelGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.OverlayTabPage.CharacterLabelGroupBox", "Name and label"),
				Width = this.LogicalToDeviceUnits(260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 0, 2, 2)
			};

			FlowLayoutPanel charFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.ShowThumbnailOverlaysCheckBox.AutoSize = true;
			this.ShowThumbnailOverlaysCheckBox.Margin = new Padding(2, 1, 2, 1);

			// Font Row
			FlowLayoutPanel fontRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			// The same font picker as the system label's: a button that shows the font name and size, which are its text, so as wide as they need
			this.OverlayLabelFontLabel = new Label
			{
				Name = "OverlayLabelFontLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.OverlayLabelFontLabel", "Font:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.btnLabelFont.Size = new Size(this.LogicalToDeviceUnits(120), this.LogicalToDeviceUnits(24));
			this.KeepButtonWide(this.btnLabelFont, this.LogicalToDeviceUnits(120));
			this.btnLabelFont.Margin = new Padding(0, 0, 2, 0);
			this.btnLabelFont.ValueChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.OptionChanged_Handler(s, e);
				}
			};
			fontRow.Controls.Add(this.OverlayLabelFontLabel);
			fontRow.Controls.Add(this.btnLabelFont);

			// Colors Row
			FlowLayoutPanel colorRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.OverlayLabelColourLabel.AutoSize = true;
			this.OverlayLabelColourLabel.Margin = new Padding(0, 3, 4, 0);
			this.OverlayLabelColorButton.Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20));
			this.OverlayLabelColorButton.Cursor = Cursors.Hand;
			this.OverlayLabelColorButton.AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.LabelColor", "Label color");
			this.OverlayLabelColorButton.Margin = new Padding(0, 1, 2, 0);

			this.OverlayLabelOutlineColourLabel.AutoSize = true;
			this.OverlayLabelOutlineColourLabel.Margin = new Padding(0, 3, 4, 0);
			this.OverlayLabelOutlineColorButton.Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20));
			this.OverlayLabelOutlineColorButton.Cursor = Cursors.Hand;
			this.OverlayLabelOutlineColorButton.AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.LabelOutlineColor", "Label outline color");
			this.OverlayLabelOutlineColorButton.Margin = new Padding(0, 1, 2, 0);

			// the outline color is a row of its own, so every row of the card is a label and its input and the inputs stand in one column
			FlowLayoutPanel outlineColorRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			colorRow.Controls.Add(this.OverlayLabelColourLabel);
			colorRow.Controls.Add(this.OverlayLabelColorButton);
			outlineColorRow.Controls.Add(this.OverlayLabelOutlineColourLabel);
			outlineColorRow.Controls.Add(this.OverlayLabelOutlineColorButton);

			// Outline size Row
			FlowLayoutPanel outlineSizeRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.OverlayLabelOutlineSizeLabel.AutoSize = true;
			this.OverlayLabelOutlineSizeLabel.Margin = new Padding(0, 3, 4, 0);
			this.OverlayLabelOutlineSizeNumericEdit.Width = this.LogicalToDeviceUnits(56);
			this.OverlayLabelOutlineSizeNumericEdit.Margin = new Padding(0, 0, 2, 0);
			outlineSizeRow.Controls.Add(this.OverlayLabelOutlineSizeLabel);
			outlineSizeRow.Controls.Add(this.OverlayLabelOutlineSizeNumericEdit);

			// Side-by-side pickers: Position and Cycle group indicator (Move 2)
			FlowLayoutPanel posCol = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 1, 8, 1)
			};
			this.OverlayPositionLabel.AutoSize = true;
			this.OverlayPositionLabel.Margin = new Padding(0, 1, 0, 2);
			this.OverlayLabelAnchorPicker.Margin = new Padding(0, 0, 0, 0);
			posCol.Controls.Add(this.OverlayPositionLabel);
			posCol.Controls.Add(this.OverlayLabelAnchorPicker);

			FlowLayoutPanel cycleCol = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 1, 0, 1)
			};
			this.CycleGroupIndicatorPositionLabel.AutoSize = true;
			this.CycleGroupIndicatorPositionLabel.Margin = new Padding(0, 1, 0, 2);
			this.CycleGroupIndicatorAnchorPicker.Margin = new Padding(0, 0, 0, 0);
			cycleCol.Controls.Add(this.CycleGroupIndicatorPositionLabel);
			cycleCol.Controls.Add(this.CycleGroupIndicatorAnchorPicker);

			FlowLayoutPanel pickersRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 2, 2, 2)
			};
			pickersRow.Controls.Add(posCol);
			pickersRow.Controls.Add(cycleCol);
			this._pickersRow = pickersRow;

			charFlow.Controls.Add(this.ShowThumbnailOverlaysCheckBox);
			charFlow.Controls.Add(fontRow);
			charFlow.Controls.Add(colorRow);
			charFlow.Controls.Add(outlineColorRow);
			charFlow.Controls.Add(outlineSizeRow);
			charFlow.Controls.Add(pickersRow);
			charFlow.Controls.Add(this.BuildClientLabelPositionRow());
			this.CharacterLabelGroupBox.Controls.Add(charFlow);

			// Group 2: System label (Advanced)
			this.SystemLabelGroupBox = new GroupBox
			{
				Name = "SystemLabelGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.OverlayTabPage.SystemLabelGroupBox", "System label"),
				Width = this.LogicalToDeviceUnits(260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 2, 2, 2),
				Visible = this.ShowAdvancedOptions
			};

			FlowLayoutPanel sysFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Active client highlight thickness row
			FlowLayoutPanel thickRow = new FlowLayoutPanel
			{
				Name = "HighlightThicknessRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1),
				Visible = this.ShowAdvancedOptions
			};
			this.HighlightThicknessRow = thickRow;
			this.HighlightThicknessLabel = new Label
			{
				Name = "HighlightThicknessLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.HighlightThicknessLabel", "Highlight thickness:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.ActiveClientHighlightThicknessNumericEdit = new NumericUpDown
			{
				Name = "ActiveClientHighlightThicknessNumericEdit",
				Minimum = ThumbnailLimits.ActiveClientHighlightThicknessMin,
				Maximum = ThumbnailLimits.ActiveClientHighlightThicknessMax,
				Increment = 1,
				Value = 4,
				Width = this.LogicalToDeviceUnits(56),
				Margin = new Padding(0, 0, 2, 0)
			};
			this.ActiveClientHighlightThicknessNumericEdit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.ActiveClientHighlightThicknessChanged?.Invoke((int)this.ActiveClientHighlightThicknessNumericEdit.Value);
			};
			thickRow.Controls.Add(this.HighlightThicknessLabel);
			thickRow.Controls.Add(this.ActiveClientHighlightThicknessNumericEdit);

			// System Name Label Anchor row
			FlowLayoutPanel sysPosRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.SystemNameLabelAnchorLabel = new Label
			{
				Name = "SystemNameLabelAnchorLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.SystemNameLabelAnchorLabel", "System label position:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.SystemNameLabelAnchorPicker = new AnchorPicker
			{
				Name = "SystemNameLabelAnchorPicker",
				Value = ZoomAnchor.NE,
				Margin = new Padding(0, 0, 2, 0)
			};
			this.SystemNameLabelAnchorPicker.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.SystemNameLabelAnchorChanged?.Invoke(this.SystemNameLabelAnchorPicker.Value);
			};
			sysPosRow.Controls.Add(this.SystemNameLabelAnchorLabel);
			sysPosRow.Controls.Add(this.SystemNameLabelAnchorPicker);

			// System Name Label Font row
			FlowLayoutPanel sysFontRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.SystemNameLabelFontLabel = new Label
			{
				Name = "SystemNameLabelFontLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.SystemNameLabelFontLabel", "Font:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.SystemNameLabelFontButton = new FontButton
			{
				Name = "SystemNameLabelFontButton",
				Width = this.LogicalToDeviceUnits(120),
				Height = this.LogicalToDeviceUnits(26),
				Margin = new Padding(0, 0, 2, 0)
			};
			// The font's name and size are its text: as wide as they need
			this.KeepButtonWide(this.SystemNameLabelFontButton, this.LogicalToDeviceUnits(120));
			this.SystemNameLabelFontButton.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.SystemNameLabelFontChanged?.Invoke(this.SystemNameLabelFontButton.Value);
			};
			sysFontRow.Controls.Add(this.SystemNameLabelFontLabel);
			sysFontRow.Controls.Add(this.SystemNameLabelFontButton);

			// System Name Color Row
			FlowLayoutPanel sysColorRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.SystemNameLabelColorLabel = new Label
			{
				Name = "SystemNameLabelColorLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.SystemNameLabelColorLabel", "Color:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.SystemNameLabelColorButton = new ColorSwatch
			{
				Name = "SystemNameLabelColorButton",
				// The Overlay page's own tooltip says what the swatch is for; the swatch's default text (about #000001) is not shown on top
				ToolTipText = null,
				Value = Color.Orange,
				Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20)),
				Margin = new Padding(0, 1, 2, 0),
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.SystemLabelColor", "System label color")
			};
			this.SystemNameLabelColorButton.ColorChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.SystemNameLabelColorChanged?.Invoke(this.SystemNameLabelColorButton.Value);
			};
			sysColorRow.Controls.Add(this.SystemNameLabelColorLabel);
			sysColorRow.Controls.Add(this.SystemNameLabelColorButton);

			// System Name Outline Color Row
			FlowLayoutPanel sysOutlineColorRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.SystemNameLabelOutlineColorLabel = new Label
			{
				Name = "SystemNameLabelOutlineColorLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.SystemNameLabelOutlineColorLabel", "Outline color:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.SystemNameLabelOutlineColorButton = new ColorSwatch
			{
				Name = "SystemNameLabelOutlineColorButton",
				ToolTipText = null,
				Value = Color.Black,
				Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20)),
				Margin = new Padding(0, 1, 2, 0),
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.SystemLabelOutlineColor", "System label outline color")
			};
			this.SystemNameLabelOutlineColorButton.ColorChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.SystemNameLabelOutlineColorChanged?.Invoke(this.SystemNameLabelOutlineColorButton.Value);
			};
			sysOutlineColorRow.Controls.Add(this.SystemNameLabelOutlineColorLabel);
			sysOutlineColorRow.Controls.Add(this.SystemNameLabelOutlineColorButton);

			// System Name Outline size Row
			FlowLayoutPanel sysOutlineSizeRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.SystemNameLabelOutlineSizeLabel = new Label
			{
				Name = "SystemNameLabelOutlineSizeLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.SystemNameLabelOutlineSizeLabel", "Outline size:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.SystemNameLabelOutlineSizeNumericEdit = new NumericUpDown
			{
				Name = "SystemNameLabelOutlineSizeNumericEdit",
				Minimum = 0,
				Maximum = 10,
				Increment = 1,
				Value = 1,
				Width = this.LogicalToDeviceUnits(56),
				Margin = new Padding(0, 0, 2, 0)
			};
			this.SystemNameLabelOutlineSizeNumericEdit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.SystemNameLabelOutlineSizeChanged?.Invoke((int)this.SystemNameLabelOutlineSizeNumericEdit.Value);
			};
			sysOutlineSizeRow.Controls.Add(this.SystemNameLabelOutlineSizeLabel);
			sysOutlineSizeRow.Controls.Add(this.SystemNameLabelOutlineSizeNumericEdit);

			sysFlow.Controls.Add(sysPosRow);
			sysFlow.Controls.Add(sysFontRow);
			sysFlow.Controls.Add(sysColorRow);
			sysFlow.Controls.Add(sysOutlineColorRow);
			sysFlow.Controls.Add(sysOutlineSizeRow);
			this.SystemLabelGroupBox.Controls.Add(sysFlow);

			leftFlow.Controls.Add(this.CharacterLabelGroupBox);
			leftFlow.Controls.Add(this.SystemLabelGroupBox);

			// --- Right Column ---
			FlowLayoutPanel rightFlow = new FlowLayoutPanel
			{
				Name = "OverlayRightFlowPanel",
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				AutoScroll = false,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Group 3: Highlight (Visible)
			this.HighlightGroupBox = new GroupBox
			{
				Name = "HighlightGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.OverlayTabPage.HighlightGroupBox", "Highlight"),
				Width = this.LogicalToDeviceUnits(260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 0, 2, 2)
			};

			FlowLayoutPanel hlFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.EnableActiveClientHighlightCheckBox.AutoSize = true;
			this.EnableActiveClientHighlightCheckBox.Margin = new Padding(2, 1, 2, 1);

			// Highlight Color Row
			FlowLayoutPanel hlColorRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.HighlightColorLabel.AutoSize = true;
			this.HighlightColorLabel.Margin = new Padding(0, 3, 4, 0);
			this.ActiveClientHighlightColorButton.Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20));
			this.ActiveClientHighlightColorButton.Cursor = Cursors.Hand;
			this.ActiveClientHighlightColorButton.AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.HighlightColor", "Highlight color");
			this.ActiveClientHighlightColorButton.Margin = new Padding(0, 1, 2, 0);
			hlColorRow.Controls.Add(this.HighlightColorLabel);
			hlColorRow.Controls.Add(this.ActiveClientHighlightColorButton);

			// Outline style Row
			FlowLayoutPanel styleRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.ActiveClientOutlineStyleLabel.AutoSize = true;
			this.ActiveClientOutlineStyleLabel.Margin = new Padding(0, 3, 4, 0);
			this.ActiveClientOutlineStyleCombo.Width = this.LogicalToDeviceUnits(110);
			this.ActiveClientOutlineStyleCombo.Margin = new Padding(0, 0, 2, 0);
			styleRow.Controls.Add(this.ActiveClientOutlineStyleLabel);
			styleRow.Controls.Add(this.ActiveClientOutlineStyleCombo);

			hlFlow.Controls.Add(this.EnableActiveClientHighlightCheckBox);
			hlFlow.Controls.Add(hlColorRow);
			hlFlow.Controls.Add(styleRow);
			hlFlow.Controls.Add(thickRow);
			this.EnableActiveClientHighlightCheckBox.CheckedChanged += (s, e) => this.UpdateActiveClientHighlightEnabledState();
			this.UpdateActiveClientHighlightEnabledState();
			this.HighlightGroupBox.Controls.Add(hlFlow);

			// Group 4: Alerts and markers (Advanced)
			this.AlertsAndMarkersGroupBox = new GroupBox
			{
				Name = "AlertsAndMarkersGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.OverlayTabPage.AlertsAndMarkersGroupBox", "Alerts and markers"),
				Width = this.LogicalToDeviceUnits(260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 2, 2, 2),
				Visible = this.ShowAdvancedOptions
			};

			FlowLayoutPanel alertFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Alert Colors Row
			FlowLayoutPanel alertColorsRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.AlertColorsLabel = new Label
			{
				Name = "AlertColorsLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.AlertColorsLabel", "Alert colors:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};

			this.AlertColorsPanel = new FlowLayoutPanel
			{
				Name = "AlertColorsPanel",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 1, 2, 1)
			};

			this.AlertColorSwatches = new ColorSwatch[5];
			Color[] defaultAlerts = ThumbnailLimits.CreateDefaultAlertColors();
			for (int i = 0; i < 5; i++)
			{
				int slot = i;
				ColorSwatch swatch = new ColorSwatch
				{
					Name = $"AlertColorSwatch{slot}",
					ToolTipText = null,
					Value = defaultAlerts[slot],
					Size = new Size(this.LogicalToDeviceUnits(28), this.LogicalToDeviceUnits(20)),
					Margin = new Padding(0, 0, 2, 0),
					AccessibleName = LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.Accessible.AlertColor", "Alert color {0}"), "Alert color {0}", slot + 1)
				};
				swatch.ColorChanged += (s, e) =>
				{
					if (this._suppressEvents) return;
					if (this._alertColors == null || this._alertColors.Length != ThumbnailLimits.AlertColorsCount)
					{
						this._alertColors = ThumbnailLimits.CreateDefaultAlertColors();
					}
					this._alertColors[slot] = swatch.Value;
					this.AlertColorSlotChanged?.Invoke(slot, swatch.Value);
				};
				this.AlertColorSwatches[i] = swatch;
				this.AlertColorsPanel.Controls.Add(swatch);
			}

			alertColorsRow.Controls.Add(this.AlertColorsLabel);
			alertColorsRow.Controls.Add(this.AlertColorsPanel);

			// Aggression Color Row
			FlowLayoutPanel aggColorRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.AgressionColorLabel = new Label
			{
				Name = "AgressionColorLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.AgressionColorLabel", "Aggression color:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.AgressionColorButton = new ColorSwatch
			{
				Name = "AgressionColorButton",
				ToolTipText = null,
				Value = Color.Red,
				Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20)),
				Margin = new Padding(0, 1, 2, 0),
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.AggressionColor", "Aggression color")
			};
			this.AgressionColorButton.ColorChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.AgressionColorChanged?.Invoke(this.AgressionColorButton.Value);
			};
			aggColorRow.Controls.Add(this.AgressionColorLabel);
			aggColorRow.Controls.Add(this.AgressionColorButton);

			// Aggression Anchor Row
			FlowLayoutPanel aggAnchorRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.AgressionAnchorLabel = new Label
			{
				Name = "AgressionAnchorLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.AgressionAnchorLabel", "Aggression position:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.AgressionAnchorPicker = new AnchorPicker
			{
				Name = "AgressionAnchorPicker",
				Value = ZoomAnchor.E,
				Margin = new Padding(0, 0, 2, 0)
			};
			this.AgressionAnchorPicker.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.AgressionAnchorChanged?.Invoke(this.AgressionAnchorPicker.Value);
			};
			aggAnchorRow.Controls.Add(this.AgressionAnchorLabel);
			aggAnchorRow.Controls.Add(this.AgressionAnchorPicker);

			// Alert duration row
			FlowLayoutPanel alertSecRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.AlertSecondsLabel = new Label
			{
				Name = "AlertSecondsLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.AlertSecondsLabel", "Alert duration (s):"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.AlertSecondsNumericEdit = new NumericUpDown
			{
				Name = "AlertSecondsNumericEdit",
				Minimum = 1,
				Maximum = 300,
				Increment = 1,
				Value = 20,
				Width = this.LogicalToDeviceUnits(56),
				Margin = new Padding(0, 0, 2, 0)
			};
			this.AlertSecondsNumericEdit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.AlertSecondsChanged?.Invoke((int)this.AlertSecondsNumericEdit.Value);
			};
			alertSecRow.Controls.Add(this.AlertSecondsLabel);
			alertSecRow.Controls.Add(this.AlertSecondsNumericEdit);

			// Alert thickness row
			FlowLayoutPanel alertThickRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.AlertThicknessLabel = new Label
			{
				Name = "AlertThicknessLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.AlertThicknessLabel", "Alert thickness:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.AlertThicknessNumericEdit = new NumericUpDown
			{
				Name = "AlertThicknessNumericEdit",
				Minimum = 1,
				Maximum = 20,
				Increment = 1,
				Value = 2,
				Width = this.LogicalToDeviceUnits(56),
				Margin = new Padding(0, 0, 2, 0)
			};
			this.AlertThicknessNumericEdit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.AlertThicknessChanged?.Invoke((int)this.AlertThicknessNumericEdit.Value);
			};
			alertThickRow.Controls.Add(this.AlertThicknessLabel);
			alertThickRow.Controls.Add(this.AlertThicknessNumericEdit);

			// Aggression duration row
			FlowLayoutPanel aggSecRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.AgressionSecondsLabel = new Label
			{
				Name = "AgressionSecondsLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.AgressionSecondsLabel", "Aggression duration (s):"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.AgressionSecondsNumericEdit = new NumericUpDown
			{
				Name = "AgressionSecondsNumericEdit",
				Minimum = 1,
				Maximum = 600,
				Increment = 1,
				Value = 60,
				Width = this.LogicalToDeviceUnits(56),
				Margin = new Padding(0, 0, 2, 0)
			};
			this.AgressionSecondsNumericEdit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.AgressionSecondsChanged?.Invoke((int)this.AgressionSecondsNumericEdit.Value);
			};
			aggSecRow.Controls.Add(this.AgressionSecondsLabel);
			aggSecRow.Controls.Add(this.AgressionSecondsNumericEdit);

			// Aggression size row
			FlowLayoutPanel aggSizeRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.AgressionSizeLabel = new Label
			{
				Name = "AgressionSizeLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.AgressionSizeLabel", "Aggression size:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 4, 0)
			};
			this.AgressionSizeNumericEdit = new NumericUpDown
			{
				Name = "AgressionSizeNumericEdit",
				Minimum = 1,
				Maximum = 100,
				Increment = 1,
				Value = 20,
				Width = this.LogicalToDeviceUnits(56),
				Margin = new Padding(0, 0, 2, 0)
			};
			this.AgressionSizeNumericEdit.ValueChanged += (s, e) =>
			{
				if (this._suppressEvents) return;
				this.AgressionSizeChanged?.Invoke((int)this.AgressionSizeNumericEdit.Value);
			};
			aggSizeRow.Controls.Add(this.AgressionSizeLabel);
			aggSizeRow.Controls.Add(this.AgressionSizeNumericEdit);

			alertFlow.Controls.Add(alertColorsRow);
			alertFlow.Controls.Add(aggColorRow);
			alertFlow.Controls.Add(aggAnchorRow);
			alertFlow.Controls.Add(alertSecRow);
			alertFlow.Controls.Add(alertThickRow);
			alertFlow.Controls.Add(aggSecRow);
			alertFlow.Controls.Add(aggSizeRow);
			this.AlertsAndMarkersGroupBox.Controls.Add(alertFlow);

			rightFlow.Controls.Add(this.HighlightGroupBox);
			rightFlow.Controls.Add(this.AlertsAndMarkersGroupBox);
			rightFlow.Controls.Add(this.BuildGameLogCard());

			this._overlayColumnsPanel.Controls.Add(leftFlow, 0, 0);
			this._overlayColumnsPanel.Controls.Add(rightFlow, 1, 0);

			overlayPanel.Controls.Add(this._overlayColumnsPanel);
			overlayPanel.Controls.Add(topPanel);
			topPanel.SendToBack();

			this.InitOverlayToolTips();
			// The button was made before the page's tooltip object existed
			this.RefreshPreviewLayoutButton();

			overlayPanel.ResumeLayout(true);
		}
	}
}
