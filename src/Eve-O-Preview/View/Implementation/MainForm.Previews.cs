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
		public Label OpacityLabel { get; private set; }
		public Label ZoomFactorLabel { get; private set; }
		public Label ZoomAnchorLabel { get; private set; }

		public CheckBox EnableThumbnailSnapCheckBox { get; private set; }

		// The overwrite's image row of the Display card: Choose... picks the file, its name shows with Remove beside it
		public Label PreventPreviewImageLabel { get; private set; }
		public Button PreventPreviewImageButton { get; private set; }
		public Label PreventPreviewImageNameLabel { get; private set; }
		public Button PreventPreviewImageClearButton { get; private set; }

		// The image file the page holds (empty: none), saved with the page's other values (MainFormPresenter.SaveSettings)
		private string _preventPreviewImage = string.Empty;

		// Test seam: answers the file dialog (the file held now in, the file picked or null out); the dialog is not shown
		internal Func<string, string> PreventPreviewImageDialogSeam { get; set; }

		// The "Other…" window's overwrite image of a character (IMainFormView.Characters.cs): (title, the file; empty: the colour,
		// no image), or null when the override is switched off
		public Action<string, string> CharacterPreventPreviewImageChanged { get; set; }

		public string PreventPreviewImage
		{
			get => this._preventPreviewImage;
			set
			{
				this._preventPreviewImage = value ?? string.Empty;
				this.UpdatePreventPreviewImageRow();
			}
		}

		private ToolTip _previewsToolTip;
		private TableLayoutPanel _previewsColumnsPanel;

		public Action<Size> ThumbnailMinimumSizeChanged { get; set; }
		public Action<Size> ThumbnailMaximumSizeChanged { get; set; }
		public Action<bool> EnableThumbnailSnapChanged { get; set; }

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

			this.OpacityLabel = thumbnailPanel.Controls["OpacityLabel"] as Label ?? new Label { Name = "OpacityLabel" };

			Control zoomSettingsPanel = this.ThumbnailTabPage.Controls.Find("ZoomSettingsPanel", true).FirstOrDefault()
				?? this.Controls.Find("ZoomSettingsPanel", true).FirstOrDefault();
			this.ZoomFactorLabel = zoomSettingsPanel?.Controls["ZoomFactorLabel"] as Label ?? new Label { Name = "ZoomFactorLabel" };
			this.ZoomAnchorLabel = zoomSettingsPanel?.Controls["ZoomAnchorLabel"] as Label ?? new Label { Name = "ZoomAnchorLabel" };

			this.OpacityLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.OpacityLabel", "Opacity:");
			this.ZoomFactorLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.ZoomFactorLabel", "Factor:");
			this.ZoomAnchorLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.ZoomAnchorLabel", "Anchor:");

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
				Text = this.PreviewsIntroText(),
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

			// Size: the same editor as the setup wizard's Previews screen, in its compact form
			this.InitSizeControls(displayFlow);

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
			this.PreventPreviewColorButton.AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.PreviewColor", "Preview color");
			this.PreventPreviewColorButton.Margin = new Padding(0, 1, 2, 0);

			preventRow.Controls.Add(this.PreventPreviewsCheckBox);
			preventRow.Controls.Add(this.DoNotDisplayPreviewColour);
			preventRow.Controls.Add(this.PreventPreviewColorButton);
			this.PreventPreviewsCheckBox.CheckedChanged += (s, e) => this.UpdatePreventPreviewEnabledState();
			this.UpdatePreventPreviewEnabledState();

			FlowLayoutPanel imageRow = this.BuildPreventPreviewImageRow();

			this.ShowThumbnailFramesCheckBox.AutoSize = true;
			this.ShowThumbnailFramesCheckBox.Margin = new Padding(2, 1, 2, 1);

			displayFlow.Controls.Add(opacityRow);
			displayFlow.Controls.Add(preventRow);
			displayFlow.Controls.Add(imageRow);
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
			// Group 5: Mouse on previews (MainForm.Previews.Mouse.cs)
			this.BuildMouseCard(leftFlow);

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

			this.ZoomFactorLabel.Margin = new Padding(0, 3, 2, 0);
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

			this.ZoomAnchorLabel.Margin = new Padding(0, 3, 2, 0);
			zoomAnchorRow.Controls.Add(this.ZoomAnchorLabel);
			// The anchor in words, a button that opens the window that changes it
			this.ZoomAnchorSummaryLabel = this.BuildZoomAnchorLine();
			this.ZoomAnchorSummaryLabel.Enabled = this.EnableThumbnailZoomCheckBox.Checked;
			zoomAnchorRow.Controls.Add(this.ZoomAnchorSummaryLabel);

			zoomFlow.Controls.Add(this.EnableThumbnailZoomCheckBox);
			zoomFlow.Controls.Add(zoomFactorRow);
			zoomFlow.Controls.Add(zoomAnchorRow);
			this.ZoomGroupBox.Controls.Add(zoomFlow);

			// Group 4: Advanced (shown only with Show advanced options on)
			this.AdvancedGroupBox = new GroupBox
			{
				Name = "AdvancedGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.AdvancedGroupBox", "Edge snapping"),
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

			advFlow.Controls.Add(this.EnableThumbnailSnapCheckBox);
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

		private void InitPreviewsToolTips()
		{
			this._previewsToolTip.SetToolTip(this.ThumbnailOpacityTrackBar, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailOpacityTrackBar.ToolTip",
				"Preview window opacity (20% to 100%). Default: 50%"));

			if (this.ThumbnailSizeEditor != null)
			{
				this._previewsToolTip.SetToolTip(this.ThumbnailSizeEditor.WidthBox, LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailsWidthNumericEdit.ToolTip",
					"Default preview width in pixels. Default: 384"));

				this._previewsToolTip.SetToolTip(this.ThumbnailSizeEditor.HeightBox, LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailsHeightNumericEdit.ToolTip",
					"Default preview height in pixels. Default: 216"));

				this._previewsToolTip.SetToolTip(this.ThumbnailSizeEditor.LockToggle, LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailSizeRatioLockToggle.ToolTip",
					"Lock aspect ratio when changing preview size. Default: Off"));

				this._previewsToolTip.SetToolTip(this.ThumbnailSizeEditor.SizeTrackBar, LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailScaleTrackBar.ToolTip",
					"Scale preview size while keeping aspect ratio."));
			}

			this._previewsToolTip.SetToolTip(this.PreventPreviewsCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.PreventPreviewsCheckBox.ToolTip",
				"Overwrite the live client picture with a solid color or an image. Default: Off"));

			this._previewsToolTip.SetToolTip(this.PreventPreviewColorButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.PreventPreviewColorButton.ToolTip",
				"Solid color shown when preview display is disabled. Default: Purple"));

			this._previewsToolTip.SetToolTip(this.PreventPreviewImageButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.PreventPreviewImageButton.ToolTip",
				"An image file shown in place of the color, stretched to fill the preview: any format Windows can open, animated ones too. A file that will not open shows the color. Default: none"));

			this._previewsToolTip.SetToolTip(this.PreventPreviewImageClearButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.PreventPreviewImageClearButton.ToolTip",
				"Show the color again in place of the image"));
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

			this._previewsToolTip.SetToolTip(this.ZoomAnchorSummaryLabel, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.ZoomAnchorPicker.ToolTip",
				"Corner or edge from which the zoomed preview expands. Default: NW"));

			this._previewsToolTip.SetToolTip(this.EnableThumbnailSnapCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ThumbnailTabPage.EnableThumbnailSnapCheckBox.ToolTip",
				"Snap previews to screen edges and to other preview windows when moving. Default: On"));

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

					this.RefreshPlaceLines();
					this.UpdateMultilineCheckBox(this.ShowThumbnailFramesCheckBox, contentW);
					this.UpdateMultilineCheckBox(this.PreventPreviewsCheckBox, contentW);
					this.UpdateMultilineCheckBox(this.ThumbnailSnapToGridCheckBox, contentW);
					this.UpdateMultilineCheckBox(this.EnableThumbnailZoomCheckBox, contentW);
					this.UpdateMultilineCheckBox(this.EnableThumbnailSnapCheckBox, contentW);
					if (this.PreviewsGroupBox != null)
					{
						this.UpdatePreviewsAndLayoutsCard(contentW);
					}
					if (this.MouseGroupBox != null)
					{
						this.UpdateMouseCard(contentW);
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
					shownCards.Add(this.MouseGroupBox);
					this.FitAndBalanceCards(this._previewsColumnsPanel, groupW, shownCards, this.ShowAdvancedOptions ? null : this.AdvancedGroupBox);
				}
				finally
				{
					ResumeRecursiveLayout(this._previewsColumnsPanel);
					thumbnailPanel.ResumeLayout(false);
					thumbnailPanel.PerformLayout();
				}

				int maxBottom = 0;
				foreach (GroupBox g in new[] { this.DisplayGroupBox, this.GridGroupBox, this.ZoomGroupBox, this.PreviewsGroupBox, this.AdvancedGroupBox, this.MouseGroupBox })
				{
					// The cards the layout placed count; Visible is false on a form never shown, so it cannot tell. The Advanced card is
					// the one the layout leaves out while the advanced options are off
					if (g != null && (g != this.AdvancedGroupBox || this.ShowAdvancedOptions))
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

		// The overwrite's image row, under the colour: "Image file", Choose..., the file's name and Remove (the last two only while a file
		// is picked). Like the colour, it is greyed while Overwrite previews is off. A label row of the card, so it starts where the
		// Opacity row starts and its label joins the card's label column (MainForm.Alignment.cs): Choose... stands under the slider
		private FlowLayoutPanel BuildPreventPreviewImageRow()
		{
			FlowLayoutPanel imageRow = new FlowLayoutPanel
			{
				Name = "PreventPreviewImageRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};

			this.PreventPreviewImageLabel = new Label
			{
				Name = "PreventPreviewImageLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.PreventPreviewImageLabel", "Image file"),
				AutoSize = true,
				Margin = new Padding(0, this.LogicalToDeviceUnits(5), 2, 0)
			};
			this.PreventPreviewImageButton = new Button
			{
				Name = "PreventPreviewImageButton",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.PreventPreviewImageButton", "Choose…"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 1, 4, 0)
			};
			// The file's name, cut with "..." when long; its tooltip is the whole path
			this.PreventPreviewImageNameLabel = new Label
			{
				AutoSize = false,
				AutoEllipsis = true,
				Size = new Size(this.LogicalToDeviceUnits(96), this.LogicalToDeviceUnits(22)),
				TextAlign = ContentAlignment.MiddleLeft,
				Margin = new Padding(0, 1, 4, 0),
				Visible = false
			};
			this.PreventPreviewImageClearButton = new Button
			{
				Name = "PreventPreviewImageClearButton",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.PreventPreviewImageClearButton", "Remove"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 1, 2, 0),
				Visible = false
			};

			this.PreventPreviewImageButton.Click += (s, e) => this.PickPreventPreviewImage();
			this.PreventPreviewImageClearButton.Click += (s, e) => this.SetPickedPreventPreviewImage(string.Empty);
			imageRow.Controls.Add(this.PreventPreviewImageLabel);
			imageRow.Controls.Add(this.PreventPreviewImageButton);
			imageRow.Controls.Add(this.PreventPreviewImageNameLabel);
			imageRow.Controls.Add(this.PreventPreviewImageClearButton);
			this.PreventPreviewsCheckBox.CheckedChanged += (s, e) => this.UpdatePreventPreviewImageRow();
			this.UpdatePreventPreviewImageRow();
			return imageRow;
		}

		// The row shows the file the page holds, and is greyed while Overwrite previews is off. Nothing while the page is not built
		private void UpdatePreventPreviewImageRow()
		{
			if (this.PreventPreviewImageButton == null)
			{
				return;
			}

			bool enabled = this.PreventPreviewsCheckBox.Checked;
			bool picked = this._preventPreviewImage.Length > 0;
			this.PreventPreviewImageLabel.Enabled = enabled;
			this.PreventPreviewImageButton.Enabled = enabled;
			this.PreventPreviewImageNameLabel.Enabled = enabled;
			this.PreventPreviewImageClearButton.Enabled = enabled;
			this.PreventPreviewImageNameLabel.Text = picked ? System.IO.Path.GetFileName(this._preventPreviewImage) : string.Empty;
			this.PreventPreviewImageNameLabel.Visible = picked;
			this.PreventPreviewImageClearButton.Visible = picked;
			this._previewsToolTip?.SetToolTip(this.PreventPreviewImageNameLabel, picked ? this._preventPreviewImage : null);
		}

		// Choose...: any file may be picked (the filter's second line is every file), as a file is judged by whether it decodes when a
		// preview shows it, not by its name; one that does not shows the colour, and the cycle log says why
		private void PickPreventPreviewImage()
		{
			string picked = this.AskPreventPreviewImage(this.PreventPreviewImageButton, this._preventPreviewImage);
			if (picked != null)
			{
				this.SetPickedPreventPreviewImage(picked);
			}
		}

		// The file dialog of an overwrite image, opened from the button (the Previews page's, or a character's in its "Other…"
		// window) and starting in the folder of the file held now: the file picked, or null when cancelled
		internal string AskPreventPreviewImage(Control button, string current)
		{
			string picked;
			if (this.PreventPreviewImageDialogSeam != null)
			{
				picked = this.PreventPreviewImageDialogSeam(current ?? string.Empty);
			}
			else
			{
				using (OpenFileDialog dialog = new OpenFileDialog())
				{
					dialog.Title = LocalizationExtensions.GetString($"{this.Name}.PreventPreviewImageDialog.Title", "Choose an image for the overwritten previews");
					dialog.Filter = LocalizationExtensions.GetString($"{this.Name}.PreventPreviewImageDialog.Filter",
						"Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.ico|All files (*.*)|*.*");
					dialog.CheckFileExists = true;
					if (!string.IsNullOrEmpty(current))
					{
						dialog.InitialDirectory = System.IO.Path.GetDirectoryName(current);
					}

					picked = (CommonDialogOfControl.Show(button, dialog) == DialogResult.OK) ? dialog.FileName : null;
				}
			}

			return string.IsNullOrEmpty(picked) ? null : picked;
		}

		// A pick or Remove by the user: the page's file is the setting, and the options are saved (the presenter tells the previews)
		private void SetPickedPreventPreviewImage(string path)
		{
			if (string.Equals(path, this._preventPreviewImage, StringComparison.Ordinal))
			{
				return;
			}

			this.PreventPreviewImage = path;
			this.OptionChanged_Handler(this.PreventPreviewImageButton, EventArgs.Empty);
		}
	}
}
