using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		public Label PreviewsIntroLabel { get; private set; }
		public GroupBox DisplayGroupBox { get; private set; }
		public GroupBox GridGroupBox { get; private set; }
		public GroupBox ZoomGroupBox { get; private set; }
		public GroupBox AdvancedGroupBox { get; private set; }

		public Label OpacityValueLabel { get; private set; }
		public Label WidthLabel { get; private set; }
		public Label HeigthLabel { get; private set; }
		public Label OpacityLabel { get; private set; }
		public Label ZoomFactorLabel { get; private set; }
		public Label ZoomAnchorLabel { get; private set; }

		public CheckBox EnableThumbnailSnapCheckBox { get; private set; }
		public CheckBox HideThumbnailsDelayCheckBox { get; private set; }

		private Size _thumbnailMinimumSize = new Size(192, 108);
		private Size _thumbnailMaximumSize = new Size(960, 540);
		private int _hideThumbnailsDelay = 2;

		private ToolTip _previewsToolTip;
		private TableLayoutPanel _previewsColumnsPanel;

		public Action<Size> ThumbnailMinimumSizeChanged { get; set; }
		public Action<Size> ThumbnailMaximumSizeChanged { get; set; }
		public Action<bool> EnableThumbnailSnapChanged { get; set; }
		public Action<int> HideThumbnailsDelayChanged { get; set; }

		public Size ThumbnailMinimumSize
		{
			get => this._thumbnailMinimumSize;
			set
			{
				this._thumbnailMinimumSize = value;
				this.SetThumbnailSizeLimitations(this._thumbnailMinimumSize, this._thumbnailMaximumSize);
			}
		}

		public Size ThumbnailMaximumSize
		{
			get => this._thumbnailMaximumSize;
			set
			{
				this._thumbnailMaximumSize = value;
				this.SetThumbnailSizeLimitations(this._thumbnailMinimumSize, this._thumbnailMaximumSize);
			}
		}

		public bool EnableThumbnailSnap
		{
			get => this.EnableThumbnailSnapCheckBox?.Checked ?? true;
			set
			{
				if (this.EnableThumbnailSnapCheckBox == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.EnableThumbnailSnapCheckBox.Checked = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public int HideThumbnailsDelay
		{
			get => this.HideThumbnailsDelayCheckBox?.Checked == true ? (this._hideThumbnailsDelay > 0 ? this._hideThumbnailsDelay : 2) : 0;
			set
			{
				this._hideThumbnailsDelay = value;
				if (this.HideThumbnailsDelayCheckBox == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.HideThumbnailsDelayCheckBox.Checked = value > 0;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		public void UpdatePreviewsAdvancedOptions()
		{
			if (this.AdvancedGroupBox != null)
			{
				this.AdvancedGroupBox.Visible = this.ShowAdvancedOptions;
				this.UpdatePreviewsLayout();
			}
		}

		private void InitPreviewsPage()
		{
			if (this.ThumbnailTabPage == null)
			{
				return;
			}

			this.ThumbnailTabPage.Text = "Previews";
			this.ThumbnailTabPage.AutoScroll = false;

			Panel thumbnailPanel = this.ThumbnailTabPage.Controls["ThumbnailSettingsPanel"] as Panel;
			if (thumbnailPanel == null)
			{
				thumbnailPanel = new Panel
				{
					Name = "ThumbnailSettingsPanel",
					Dock = DockStyle.Fill,
					BorderStyle = BorderStyle.None,
					AutoScroll = false
				};
				this.ThumbnailTabPage.Controls.Add(thumbnailPanel);
			}

			this.WidthLabel = thumbnailPanel.Controls["WidthLabel"] as Label ?? new Label { Name = "WidthLabel" };
			this.HeigthLabel = thumbnailPanel.Controls["HeigthLabel"] as Label ?? new Label { Name = "HeigthLabel" };
			this.OpacityLabel = thumbnailPanel.Controls["OpacityLabel"] as Label ?? new Label { Name = "OpacityLabel" };

			Control zoomSettingsPanel = this.ThumbnailTabPage.Controls.Find("ZoomSettingsPanel", true).FirstOrDefault()
				?? this.Controls.Find("ZoomSettingsPanel", true).FirstOrDefault();
			this.ZoomFactorLabel = zoomSettingsPanel?.Controls["ZoomFactorLabel"] as Label ?? new Label { Name = "ZoomFactorLabel" };
			this.ZoomAnchorLabel = zoomSettingsPanel?.Controls["ZoomAnchorLabel"] as Label ?? new Label { Name = "ZoomAnchorLabel" };

			this.WidthLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.WidthLabel", "Width:");
			this.HeigthLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.HeigthLabel", "Height:");
			this.OpacityLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.OpacityLabel", "Opacity:");
			this.ZoomFactorLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.ZoomFactorLabel", "Factor:");
			this.ZoomAnchorLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.ZoomAnchorLabel", "Anchor:");

			this.WidthLabel.AutoSize = true;
			this.HeigthLabel.AutoSize = true;
			this.OpacityLabel.AutoSize = true;
			this.ZoomFactorLabel.AutoSize = true;
			this.ZoomAnchorLabel.AutoSize = true;

			thumbnailPanel.SuspendLayout();
			thumbnailPanel.Controls.Clear();

			this._previewsToolTip = FormToolTips.For(this);

			// --- Top Panel: Intro Line under Page Title (Rule 2) ---
			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "PreviewsTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(26),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 0),
				Margin = new Padding(0)
			};

			this.PreviewsIntroLabel = new Label
			{
				Name = "PreviewsIntroLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.IntroLabel",
					"Preview size, opacity, grid snapping and zoom on hover."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			topPanel.Controls.Add(this.PreviewsIntroLabel);

			// --- Columns Panel (Left and Right) ---
			this._previewsColumnsPanel = new TableLayoutPanel
			{
				Name = "PreviewsColumnsPanel",
				Dock = DockStyle.Fill,
				ColumnCount = 2,
				RowCount = 1,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			this._previewsColumnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			this._previewsColumnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			this._previewsColumnsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

			// --- Left Column ---
			FlowLayoutPanel leftFlow = new FlowLayoutPanel
			{
				Name = "PreviewsLeftFlowPanel",
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = false,
				AutoScroll = false,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Group 1: Display
			this.DisplayGroupBox = new GroupBox
			{
				Name = "DisplayGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.DisplayGroupBox", "Display"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 0, 2, 2)
			};

			FlowLayoutPanel displayFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Size Row
			FlowLayoutPanel sizeRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};

			this.WidthLabel.Margin = new Padding(0, 3, 2, 0);
			this.ThumbnailsWidthNumericEdit.Width = this.LogicalToDeviceUnits(56);
			this.ThumbnailsWidthNumericEdit.Margin = new Padding(0, 0, 8, 0);

			this.HeigthLabel.Margin = new Padding(0, 3, 2, 0);
			this.ThumbnailsHeightNumericEdit.Width = this.LogicalToDeviceUnits(56);
			this.ThumbnailsHeightNumericEdit.Maximum = ThumbnailLimits.MaxThumbnailDimension;
			this.ThumbnailsHeightNumericEdit.Margin = new Padding(0, 0, 2, 0);

			sizeRow.Controls.Add(this.WidthLabel);
			sizeRow.Controls.Add(this.ThumbnailsWidthNumericEdit);
			sizeRow.Controls.Add(this.HeigthLabel);
			sizeRow.Controls.Add(this.ThumbnailsHeightNumericEdit);
			this.InitSizeControls(sizeRow, displayFlow);

			// Opacity Row
			FlowLayoutPanel opacityRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};

			this.OpacityLabel.Margin = new Padding(0, 3, 2, 0);
			this.ThumbnailOpacityTrackBar.Width = this.LogicalToDeviceUnits(130);
			this.ThumbnailOpacityTrackBar.Height = this.LogicalToDeviceUnits(30);
			this.ThumbnailOpacityTrackBar.Margin = new Padding(0, 0, 4, 0);
			this.ThumbnailOpacityTrackBar.Scroll += (s, e) => this.UpdateOpacityLabel();
			this.ThumbnailOpacityTrackBar.ValueChanged += (s, e) => this.UpdateOpacityLabel();

			this.OpacityValueLabel = new Label
			{
				Name = "OpacityValueLabel",
				Text = $"{this.ThumbnailOpacityTrackBar.Value}%",
				AutoSize = true,
				Margin = new Padding(0, 3, 2, 0)
			};

			opacityRow.Controls.Add(this.OpacityLabel);
			opacityRow.Controls.Add(this.ThumbnailOpacityTrackBar);
			opacityRow.Controls.Add(this.OpacityValueLabel);

			// Prevent Previews Row
			FlowLayoutPanel preventRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};

			this.PreventPreviewsCheckBox.AutoSize = true;
			this.PreventPreviewsCheckBox.Margin = new Padding(0, 1, 4, 0);

			this.DoNotDisplayPreviewColour.AutoSize = true;
			this.DoNotDisplayPreviewColour.Margin = new Padding(0, 2, 2, 0);

			this.PreventPreviewColorButton.Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20));
			this.PreventPreviewColorButton.Cursor = Cursors.Hand;
			this.PreventPreviewColorButton.AccessibleName = "Preview color";
			this.PreventPreviewColorButton.Margin = new Padding(0, 1, 2, 0);

			preventRow.Controls.Add(this.PreventPreviewsCheckBox);
			preventRow.Controls.Add(this.DoNotDisplayPreviewColour);
			preventRow.Controls.Add(this.PreventPreviewColorButton);
			this.PreventPreviewsCheckBox.CheckedChanged += (s, e) => this.UpdatePreventPreviewEnabledState();
			this.UpdatePreventPreviewEnabledState();

			this.ShowThumbnailFramesCheckBox.AutoSize = true;
			this.ShowThumbnailFramesCheckBox.Margin = new Padding(2, 1, 2, 1);

			displayFlow.Controls.Add(sizeRow);
			displayFlow.Controls.Add(opacityRow);
			displayFlow.Controls.Add(preventRow);
			displayFlow.Controls.Add(this.ShowThumbnailFramesCheckBox);
			this.DisplayGroupBox.Controls.Add(displayFlow);

			// Group 2: Grid
			this.GridGroupBox = new GroupBox
			{
				Name = "GridGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.GridGroupBox", "Snap to grid"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 2, 2, 2)
			};

			FlowLayoutPanel gridFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.ThumbnailSnapToGridCheckBox.AutoSize = true;
			this.ThumbnailSnapToGridCheckBox.Margin = new Padding(2, 1, 2, 1);

			FlowLayoutPanel gridSizeRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};

			this.SnapXLabel.Margin = new Padding(0, 3, 2, 0);
			this.ThumbnailSnapToGridSizeXNumericEdit.Width = this.LogicalToDeviceUnits(56);
			this.ThumbnailSnapToGridSizeXNumericEdit.Margin = new Padding(0, 0, 8, 0);

			this.SnapYLabel.Margin = new Padding(0, 3, 2, 0);
			this.ThumbnailSnapToGridSizeYNumericEdit.Width = this.LogicalToDeviceUnits(56);
			this.ThumbnailSnapToGridSizeYNumericEdit.Margin = new Padding(0, 0, 2, 0);

			gridSizeRow.Controls.Add(this.SnapXLabel);
			gridSizeRow.Controls.Add(this.ThumbnailSnapToGridSizeXNumericEdit);
			gridSizeRow.Controls.Add(this.SnapYLabel);
			gridSizeRow.Controls.Add(this.ThumbnailSnapToGridSizeYNumericEdit);

			gridFlow.Controls.Add(this.ThumbnailSnapToGridCheckBox);
			gridFlow.Controls.Add(gridSizeRow);
			this.ThumbnailSnapToGridCheckBox.CheckedChanged += (s, e) => this.UpdateThumbnailSnapToGridEnabledState();
			this.UpdateThumbnailSnapToGridEnabledState();
			this.GridGroupBox.Controls.Add(gridFlow);

			leftFlow.Controls.Add(this.DisplayGroupBox);
			leftFlow.Controls.Add(this.GridGroupBox);

			// --- Right Column ---
			FlowLayoutPanel rightFlow = new FlowLayoutPanel
			{
				Name = "PreviewsRightFlowPanel",
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = false,
				AutoScroll = false,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Group 3: Zoom on hover
			this.ZoomGroupBox = new GroupBox
			{
				Name = "ZoomGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.ZoomGroupBox", "Zoom on hover"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 0, 2, 2)
			};

			FlowLayoutPanel zoomFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.EnableThumbnailZoomCheckBox.AutoSize = true;
			this.EnableThumbnailZoomCheckBox.Margin = new Padding(2, 1, 2, 1);

			FlowLayoutPanel zoomFactorRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};

			this.ZoomFactorLabel.Margin = new Padding(0, 3, 4, 0);
			this.ThumbnailZoomFactorNumericEdit.Width = this.LogicalToDeviceUnits(56);
			this.ThumbnailZoomFactorNumericEdit.Margin = new Padding(0, 0, 2, 0);

			zoomFactorRow.Controls.Add(this.ZoomFactorLabel);
			zoomFactorRow.Controls.Add(this.ThumbnailZoomFactorNumericEdit);

			FlowLayoutPanel zoomAnchorRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};

			this.ZoomAnchorLabel.Margin = new Padding(0, 3, 4, 0);
			zoomAnchorRow.Controls.Add(this.ZoomAnchorLabel);
			zoomAnchorRow.Controls.Add(this.ZoomAnchorPicker);

			zoomFlow.Controls.Add(this.EnableThumbnailZoomCheckBox);
			zoomFlow.Controls.Add(zoomFactorRow);
			zoomFlow.Controls.Add(zoomAnchorRow);
			this.ZoomGroupBox.Controls.Add(zoomFlow);

			// Group 4: Advanced (shown only with Show advanced options on)
			this.AdvancedGroupBox = new GroupBox
			{
				Name = "AdvancedGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.AdvancedGroupBox", "Snapping and delay"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Visible = this.ShowAdvancedOptions,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 2, 2, 2)
			};

			FlowLayoutPanel advFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Enable Thumbnail Snap CheckBox
			this.EnableThumbnailSnapCheckBox = new CheckBox
			{
				Name = "EnableThumbnailSnapCheckBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.EnableThumbnailSnapCheckBox",
					"Snap previews to screen edges and other previews"),
				Checked = true,
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.EnableThumbnailSnapCheckBox.CheckedChanged += this.EnableThumbnailSnap_CheckedChanged;

			// Hide Thumbnails Delay CheckBox
			this.HideThumbnailsDelayCheckBox = new CheckBox
			{
				Name = "HideThumbnailsDelayCheckBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.HideThumbnailsDelayCheckBox",
					"Hide previews when EVE isn't in front"),
				Checked = true,
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.HideThumbnailsDelayCheckBox.CheckedChanged += this.HideThumbnailsDelay_CheckedChanged;

			advFlow.Controls.Add(this.EnableThumbnailSnapCheckBox);
			advFlow.Controls.Add(this.HideThumbnailsDelayCheckBox);
			this.AdvancedGroupBox.Controls.Add(advFlow);

			rightFlow.Controls.Add(this.ZoomGroupBox);
			this.BuildPreviewsAndLayoutsCard(rightFlow);
			rightFlow.Controls.Add(this.AdvancedGroupBox);

			this._previewsColumnsPanel.Controls.Add(leftFlow, 0, 0);
			this._previewsColumnsPanel.Controls.Add(rightFlow, 1, 0);

			thumbnailPanel.Controls.Add(this._previewsColumnsPanel);
			thumbnailPanel.Controls.Add(topPanel);

			// --- Tooltips ending with "Default: X" (Rule 1) ---
			this.InitPreviewsToolTips();

			thumbnailPanel.ResumeLayout(true);
		}

		private void UpdateOpacityLabel()
		{
			if (this.OpacityValueLabel != null && this.ThumbnailOpacityTrackBar != null)
			{
				this.OpacityValueLabel.Text = $"{this.ThumbnailOpacityTrackBar.Value}%";
			}
		}

		private void EnableThumbnailSnap_CheckedChanged(object sender, EventArgs e)
		{
			if (this._suppressEvents)
			{
				return;
			}
			this.EnableThumbnailSnapChanged?.Invoke(this.EnableThumbnailSnapCheckBox.Checked);
		}

		private void HideThumbnailsDelay_CheckedChanged(object sender, EventArgs e)
		{
			if (this._suppressEvents)
			{
				return;
			}
			int delay = this.HideThumbnailsDelayCheckBox.Checked ? (this._hideThumbnailsDelay > 0 ? this._hideThumbnailsDelay : 2) : 0;
			this._hideThumbnailsDelay = delay;
			this.HideThumbnailsDelayChanged?.Invoke(delay);
		}

		private void InitPreviewsToolTips()
		{
			this._previewsToolTip.SetToolTip(this.ThumbnailOpacityTrackBar, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailOpacityTrackBar.ToolTip",
				"Preview window opacity (20% to 100%). Default: 50%"));

			this._previewsToolTip.SetToolTip(this.ThumbnailsWidthNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailsWidthNumericEdit.ToolTip",
				"Default preview width in pixels. Default: 384"));

			this._previewsToolTip.SetToolTip(this.ThumbnailsHeightNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailsHeightNumericEdit.ToolTip",
				"Default preview height in pixels. Default: 216"));

			if (this.ThumbnailSizeRatioLockToggle != null)
			{
				this._previewsToolTip.SetToolTip(this.ThumbnailSizeRatioLockToggle, LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailSizeRatioLockToggle.ToolTip",
					"Lock aspect ratio when changing preview size. Default: Off"));
			}

			if (this.ThumbnailScaleTrackBar != null)
			{
				this._previewsToolTip.SetToolTip(this.ThumbnailScaleTrackBar, LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailScaleTrackBar.ToolTip",
					"Scale preview size while keeping aspect ratio."));
			}

			this._previewsToolTip.SetToolTip(this.PreventPreviewsCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.PreventPreviewsCheckBox.ToolTip",
				"Show a solid color instead of the live client picture. Default: Off"));

			this._previewsToolTip.SetToolTip(this.PreventPreviewColorButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.PreventPreviewColorButton.ToolTip",
				"Solid color shown when preview display is disabled. Default: Purple"));
			this._previewsToolTip.SetToolTip(this.ShowThumbnailFramesCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ShowThumbnailFramesCheckBox.ToolTip",
				"Show standard window title bars and borders on previews. Default: Off"));

			this._previewsToolTip.SetToolTip(this.ThumbnailSnapToGridCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailSnapToGridCheckBox.ToolTip",
				"Snap preview positions to a grid when dragged. Default: On"));

			this._previewsToolTip.SetToolTip(this.ThumbnailSnapToGridSizeXNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailSnapToGridSizeXNumericEdit.ToolTip",
				"Horizontal grid cell width in pixels. Default: 100"));

			this._previewsToolTip.SetToolTip(this.ThumbnailSnapToGridSizeYNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailSnapToGridSizeYNumericEdit.ToolTip",
				"Vertical grid cell height in pixels. Default: 50"));

			this._previewsToolTip.SetToolTip(this.EnableThumbnailZoomCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.EnableThumbnailZoomCheckBox.ToolTip",
				"Enlarge the preview window when hovering over it with the mouse cursor. Default: Off"));

			this._previewsToolTip.SetToolTip(this.ThumbnailZoomFactorNumericEdit, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailZoomFactorNumericEdit.ToolTip",
				"Magnification factor for preview zoom (2 to 10). Default: 2"));

			this._previewsToolTip.SetToolTip(this.ZoomAnchorPicker, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ZoomAnchorPicker.ToolTip",
				"Corner or edge from which the zoomed preview expands. Default: NW"));

			this._previewsToolTip.SetToolTip(this.EnableThumbnailSnapCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.EnableThumbnailSnapCheckBox.ToolTip",
				"Snap previews to screen edges and to other preview windows when moving. Default: On"));

			this._previewsToolTip.SetToolTip(this.HideThumbnailsDelayCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.HideThumbnailsDelayCheckBox.ToolTip",
				"Wait 1 second before hiding previews when no EVE client is in front. Default: On"));

			this.SetPreviewsAndLayoutsToolTips();
		}

		private bool _updatingPreviewsLayout;

		public void UpdatePreviewsLayout()
		{
			if (this.BatchingPageLayout)
			{
				return;
			}

			if (this._updatingPreviewsLayout || this.ThumbnailTabPage == null)
			{
				return;
			}

			Panel thumbnailPanel = this.ThumbnailTabPage.Controls["ThumbnailSettingsPanel"] as Panel;
			if (thumbnailPanel == null || this._previewsColumnsPanel == null)
			{
				return;
			}

			this._updatingPreviewsLayout = true;
			try
			{
				int totalW = Math.Max(this.LogicalToDeviceUnits(495), thumbnailPanel.ClientSize.Width);
				int colGap = this.LogicalToDeviceUnits(4);
				int colW = Math.Max(this.LogicalToDeviceUnits(240), (totalW - colGap) / 2);
				int groupW = colW - this.LogicalToDeviceUnits(4);

				SuspendRecursiveLayout(this._previewsColumnsPanel);
				thumbnailPanel.SuspendLayout();
				try
				{
					if (this.AdvancedGroupBox != null)
					{
						this.AdvancedGroupBox.Visible = this.ShowAdvancedOptions;
					}

					int contentW = Math.Min(groupW - this.LogicalToDeviceUnits(20), this.CardTextMaxWidth);

					this.UpdateMultilineCheckBox(this.ShowThumbnailFramesCheckBox, contentW);
					this.UpdateMultilineCheckBox(this.PreventPreviewsCheckBox, contentW);
					this.UpdateMultilineCheckBox(this.ThumbnailSnapToGridCheckBox, contentW);
					this.UpdateMultilineCheckBox(this.EnableThumbnailZoomCheckBox, contentW);
					this.UpdateMultilineCheckBox(this.EnableThumbnailSnapCheckBox, contentW);
					this.UpdateMultilineCheckBox(this.HideThumbnailsDelayCheckBox, contentW);
					if (this.PreviewsGroupBox != null)
					{
						this.UpdatePreviewsAndLayoutsCard(contentW);
					}

					// Narrow cards, each into the shorter column The order is the tallest cards first, so
					// the two columns end close together
					List<Control> shownCards = new List<Control> { this.DisplayGroupBox, this.ZoomGroupBox };
					if (this.AdvancedGroupBox != null && this.ShowAdvancedOptions)
					{
						shownCards.Add(this.AdvancedGroupBox);
					}
					shownCards.Add(this.PreviewsGroupBox);
					shownCards.Add(this.GridGroupBox);
					this.FitAndBalanceCards(this._previewsColumnsPanel, groupW, shownCards, this.ShowAdvancedOptions ? null : this.AdvancedGroupBox);
				}
				finally
				{
					ResumeRecursiveLayout(this._previewsColumnsPanel);
					thumbnailPanel.ResumeLayout(false);
					thumbnailPanel.PerformLayout();
				}

				int maxBottom = 0;
				foreach (GroupBox g in new[] { this.DisplayGroupBox, this.GridGroupBox, this.ZoomGroupBox, this.PreviewsGroupBox, this.AdvancedGroupBox })
				{
					if (g != null && g.Visible)
					{
						int b = GetControlBottomIn(g, thumbnailPanel);
						if (b > maxBottom)
						{
							maxBottom = b;
						}
					}
				}

				int borderHeight = Math.Max(2, thumbnailPanel.Height - thumbnailPanel.ClientSize.Height);
				int frameAndPaddingH = this.ThumbnailTabPage.Padding.Vertical + borderHeight;
				int innerPad = this.LogicalToDeviceUnits(4);
				int requiredPageHeight = maxBottom + innerPad + frameAndPaddingH;

				int baseMinW = this.LogicalToDeviceUnits(495);
				int baseMinH = this.LogicalToDeviceUnits(345);
				int minW = baseMinW;
				int minH = Math.Max(baseMinH, requiredPageHeight);

				Size newMinSize = new Size(minW, minH);
				if (this.ThumbnailTabPage.MinimumSize != newMinSize)
				{
					this.ThumbnailTabPage.MinimumSize = newMinSize;
				}
			}
			finally
			{
				this._updatingPreviewsLayout = false;
			}
		}
	}
}
