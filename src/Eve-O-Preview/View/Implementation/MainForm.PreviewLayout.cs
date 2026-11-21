using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Where things sit on a preview…" window (PreviewLayoutForm): its button on the Overlay page and the main window's side of it. It is
	// the one place the seven places are changed (the pages show them in a line each); it reads and writes them here, and the presenter sees
	// a choice change and saves it. The Overlay page also hosts the same drawing, read only, in its Preview card: it shows the parts as the
	// page's settings draw them, at their places, and a click on a part opens the window with that part chosen
	public partial class MainForm
	{
		// The open window, or null
		private PreviewLayoutForm _previewLayoutWindow;

		public Button PreviewLayoutButton { get; private set; }

		// Test seam: runs the window in place of ShowDialog (null: shown modally). A test acts on the window while it is open, and no
		// window is shown
		internal Action<DialogBase> PreviewLayoutWindowRun { get; set; }

		// The open window, or null
		internal PreviewLayoutForm PreviewLayoutWindow => this._previewLayoutWindow;

		// The button of the Overlay page's top row, beside the intro line
		private Control BuildPreviewLayoutButton()
		{
			this.PreviewLayoutButton = new Button
			{
				Name = "PreviewLayoutButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(this.LogicalToDeviceUnits(12), 0, 2, 0)
			};
			this.PreviewLayoutButton.Click += (s, e) => this.ShowPreviewLayoutWindow();
			this.RefreshPreviewLayoutButton();
			return this.PreviewLayoutButton;
		}

		// The button's text and tooltip in the window's language; the tooltip once the page's tooltips exist
		private void RefreshPreviewLayoutButton()
		{
			if (this.PreviewLayoutButton == null)
			{
				return;
			}

			this.PreviewLayoutButton.Text = MainForm.GameLogText("PreviewLayoutButton", "Where things sit on a preview…");
			if (this._overlayToolTip != null)
			{
				this._overlayToolTip.SetToolTip(this.PreviewLayoutButton, MainForm.GameLogText("PreviewLayoutButton.ToolTip",
					"Opens a window with a drawn preview that shows where the character name, the label, the system name, the game log's icons, the aggression marker, the cycle group indicator and the zoom anchor sit, and lets you move each one. Default: none"));
				if (this.HostedPreview != null)
				{
					this._overlayToolTip.SetToolTip(this.HostedPreview, MainForm.GameLogText("HostedPreviewView.ToolTip",
						"A drawn preview with the parts as the settings of this page draw them, at the places they sit. Click a part to open the window that moves it. Default: none"));
				}
			}
		}

		// The Overlay page's Preview card: the drawn preview as the page's settings draw it, read only (the places are moved in the window)
		public GroupBox HostedPreviewGroupBox { get; private set; }
		internal PreviewPartsView HostedPreview { get; private set; }

		// The card, built with the Overlay page and divided into its columns with the other cards. The frame gives the view the card's width,
		// 2 px in like the rows of the other cards, and keeps its height; both size themselves from the view's design size, so the balance
		// measures the card right before the page's first layout (a frame of a set size measured its children, 0 high until then)
		private GroupBox BuildHostedPreviewCard()
		{
			this.HostedPreviewGroupBox = new GroupBox
			{
				Name = "HostedPreviewGroupBox",
				Text = MainForm.GameLogText("HostedPreviewGroupBox", "Preview"),
				Width = this.LogicalToDeviceUnits(260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 2, 2, 2)
			};
			Padding inset = new Padding(2, 1, 2, 1);
			Panel frame = new Panel
			{
				Name = "HostedPreviewFrame",
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = inset,
				Margin = new Padding(0)
			};
			this.HostedPreview = new PreviewPartsView
			{
				Name = "HostedPreviewView",
				Dock = DockStyle.Fill,
				AutoSize = true,
				DesignSize = new Size(this.LogicalToDeviceUnits(240), this.LogicalToDeviceUnits(135)),
				Margin = new Padding(0),
				Cursor = Cursors.Hand,
				AccessibleName = MainForm.GameLogText("PreviewLayoutWindowTitle", "Where things sit on a preview")
			};
			this.HostedPreview.MouseClick += (s, e) =>
			{
				if (e.Button == MouseButtons.Left)
				{
					this.HostedPreviewClicked(e.Location);
				}
			};
			frame.Controls.Add(this.HostedPreview);
			this.HostedPreviewGroupBox.Controls.Add(frame);
			this.RefreshHostedPreview();
			return this.HostedPreviewGroupBox;
		}

		// A click on the hosted preview: the window, with the clicked part chosen (or the part chosen last, off every part)
		internal void HostedPreviewClicked(Point point)
		{
			LayoutPart? part = this.HostedPreview?.PartAt(point);
			this.ShowPreviewLayoutWindow(part.HasValue ? PreviewLayoutForm.InfoOf(part.Value).RowName : null);
		}

		// The hosted preview draws what the page holds now: the places (RefreshPlaceLines) and the style (the page's pickers, HookHostedPreviewSources)
		internal void RefreshHostedPreview()
		{
			if (this.HostedPreview == null)
			{
				return;
			}

			Dictionary<LayoutPart, ZoomAnchor> places = new Dictionary<LayoutPart, ZoomAnchor>();
			foreach (LayoutPartInfo info in PreviewLayoutForm.Parts)
			{
				places[info.Part] = this.PlaceOf(info.Part);
			}

			this.HostedPreview.ShowPlaces(this.CurrentDummyStyle(), places);
		}

		// The pickers whose value the drawing takes: a change by the player or a value the presenter pushes (both go through the control) draws
		// the hosted preview again. The game log's icon size is set in its own window, which is modal: the main window's activation refreshes
		// the place lines and the preview when it closes
		private void HookHostedPreviewSources()
		{
			this.btnLabelFont.ValueChanged -= this.HostedPreviewSourceChanged;
			this.btnLabelFont.ValueChanged += this.HostedPreviewSourceChanged;
			this.OverlayLabelColorButton.ColorChanged -= this.HostedPreviewSourceChanged;
			this.OverlayLabelColorButton.ColorChanged += this.HostedPreviewSourceChanged;
			this.OverlayLabelOutlineColorButton.ColorChanged -= this.HostedPreviewSourceChanged;
			this.OverlayLabelOutlineColorButton.ColorChanged += this.HostedPreviewSourceChanged;
			this.OverlayLabelOutlineSizeNumericEdit.ValueChanged -= this.HostedPreviewSourceChanged;
			this.OverlayLabelOutlineSizeNumericEdit.ValueChanged += this.HostedPreviewSourceChanged;
			this.SystemNameLabelFontButton.ValueChanged -= this.HostedPreviewSourceChanged;
			this.SystemNameLabelFontButton.ValueChanged += this.HostedPreviewSourceChanged;
			this.SystemNameLabelColorButton.ColorChanged -= this.HostedPreviewSourceChanged;
			this.SystemNameLabelColorButton.ColorChanged += this.HostedPreviewSourceChanged;
			this.SystemNameLabelOutlineColorButton.ColorChanged -= this.HostedPreviewSourceChanged;
			this.SystemNameLabelOutlineColorButton.ColorChanged += this.HostedPreviewSourceChanged;
			this.SystemNameLabelOutlineSizeNumericEdit.ValueChanged -= this.HostedPreviewSourceChanged;
			this.SystemNameLabelOutlineSizeNumericEdit.ValueChanged += this.HostedPreviewSourceChanged;
			this.AgressionColorButton.ColorChanged -= this.HostedPreviewSourceChanged;
			this.AgressionColorButton.ColorChanged += this.HostedPreviewSourceChanged;
			this.AgressionSizeNumericEdit.ValueChanged -= this.HostedPreviewSourceChanged;
			this.AgressionSizeNumericEdit.ValueChanged += this.HostedPreviewSourceChanged;
			this.AlertThicknessNumericEdit.ValueChanged -= this.HostedPreviewSourceChanged;
			this.AlertThicknessNumericEdit.ValueChanged += this.HostedPreviewSourceChanged;
			// The swatch's own handler, added when it was made, has stored the colour by the time this one runs; the presenter's push stores it
			// before it sets the swatch
			this.AlertColorSwatches[MainForm.PreviewAlertSlot].ColorChanged -= this.HostedPreviewSourceChanged;
			this.AlertColorSwatches[MainForm.PreviewAlertSlot].ColorChanged += this.HostedPreviewSourceChanged;
		}

		private void HostedPreviewSourceChanged(object sender, EventArgs e)
		{
			this.RefreshHostedPreview();
		}

		// The cell a part sits in, from the setting that holds it. The presenter pushes the profile's values when a page is first shown, so
		// a page that has not been opened is built first. The icon row is always a corner: the overlay reads a side cell as its corner
		internal ZoomAnchor PreviewLayoutPlaceOf(LayoutPart part)
		{
			this.EnsurePreviewLayoutPages();
			return this.PlaceOf(part);
		}

		// The same, without building a page: what the pages' lines show
		private ZoomAnchor PlaceOf(LayoutPart part)
		{
			switch (part)
			{
				case LayoutPart.Name:
					return this._overlayLabelAnchor;
				case LayoutPart.Label:
					return this._clientLabelAnchor;
				case LayoutPart.SystemName:
					return this._systemNameLabelAnchor;
				case LayoutPart.IconRow:
					return OverlayLayout.IconCorner(this._gameLogChoices.IconAnchor);
				case LayoutPart.Aggression:
					return this._agressionAnchor;
				case LayoutPart.CycleGroup:
					return this._cycleGroupIndicatorAnchor;
				default:
					return this._thumbnailZoomAnchor;
			}
		}

		// A part put in a cell: the setting takes it and is reported as a click on its page picker was (nothing when the cell is the one it
		// holds)
		internal void SetPreviewLayoutPlace(LayoutPart part, ZoomAnchor cell)
		{
			this.EnsurePreviewLayoutPages();
			if (part == LayoutPart.IconRow)
			{
				this.GameLogChoicesEdited(choices => choices.IconAnchor = cell);
				this.RefreshPlaceLines();
				return;
			}

			if (this.PlaceOf(part) == cell)
			{
				return;
			}

			switch (part)
			{
				case LayoutPart.Name:
					this._overlayLabelAnchor = cell;
					break;
				case LayoutPart.Label:
					this._clientLabelAnchor = cell;
					break;
				case LayoutPart.SystemName:
					this._systemNameLabelAnchor = cell;
					break;
				case LayoutPart.Aggression:
					this._agressionAnchor = cell;
					break;
				case LayoutPart.CycleGroup:
					this._cycleGroupIndicatorAnchor = cell;
					break;
				default:
					this._thumbnailZoomAnchor = cell;
					break;
			}

			this.RefreshPlaceLines();
			if (this._suppressEvents)
			{
				return;
			}

			switch (part)
			{
				case LayoutPart.Label:
					this.ClientLabelAnchorChanged?.Invoke(cell);
					break;
				case LayoutPart.SystemName:
					this.SystemNameLabelAnchorChanged?.Invoke(cell);
					break;
				case LayoutPart.Aggression:
					this.AgressionAnchorChanged?.Invoke(cell);
					break;
				default:
					this.OptionChanged_Handler(this, EventArgs.Empty);
					break;
			}
		}

		// The Overlay page's line: where each part sits, in words and in a fixed order (the window's own order, without the zoom anchor).
		// Its panel is the row under the button's
		public Label PlaceLineLabel { get; private set; }

		private FlowLayoutPanel BuildPlaceLine()
		{
			this.PlaceLineLabel = new Label
			{
				Name = "PlaceLineLabel",
				AutoSize = true,
				UseMnemonic = false,
				Margin = new Padding(2, 2, 2, 2)
			};
			FlowLayoutPanel panel = new FlowLayoutPanel
			{
				Name = "OverlayPlaceLinePanel",
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				WrapContents = false,
				Padding = new Padding(2, 0, 2, 2),
				Margin = new Padding(0)
			};
			panel.Controls.Add(this.PlaceLineLabel);
			// The line is shown again when a dialog that may have changed the icon corner (the game log's events window) closes or a profile
			// is loaded, which do not pass through a setter here
			this.Activated += (s, e) => this.RefreshPlaceLines();
			this._pickersRow = panel;
			this.RefreshPlaceLines();
			return panel;
		}

		// The Previews page's line: the zoom anchor in words, as a flat button after its "Anchor:" label (a button, not a link: the card's
		// label column counts a row whose second control is not a label), which opens the window with its row chosen
		private Button BuildZoomAnchorLine()
		{
			Button line = new Button
			{
				Name = "ZoomAnchorSummaryLabel",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				UseMnemonic = false,
				FlatStyle = FlatStyle.Flat,
				Cursor = Cursors.Hand,
				Padding = new Padding(0),
				Margin = new Padding(0, 0, 2, 0)
			};
			line.Click += (s, e) => this.ShowPreviewLayoutWindow("PreviewLayoutZoomRow");
			this.ZoomAnchorSummaryLabel = line;
			this.RefreshPlaceLines();
			return line;
		}

		// Both lines in the window's language, from the places held now, and the hosted preview with them
		private void RefreshPlaceLines()
		{
			if (this.PlaceLineLabel != null)
			{
				this.PlaceLineLabel.Text = string.Join("  ·  ", PreviewLayoutForm.Parts
					.Where(info => info.Drawn)
					.Select(info => MainForm.GameLogText(info.RowName, info.English) + ": " + AnchorCellNames.Of(this.PlaceOf(info.Part))));
			}

			if (this.ZoomAnchorSummaryLabel != null)
			{
				this.ZoomAnchorSummaryLabel.Text = AnchorCellNames.Of(this._thumbnailZoomAnchor);
			}

			this.RefreshHostedPreview();
		}

		// The line wraps inside the page: it is as wide as the page leaves it
		private void FitPlaceLine(int pageWidth)
		{
			if (this.PlaceLineLabel != null)
			{
				this.PlaceLineLabel.MaximumSize = new Size(Math.Max(1, pageWidth - this.PlaceLineLabel.Margin.Horizontal - this.LogicalToDeviceUnits(8)), 0);
			}
		}

		// How the dummy draws the labels, the aggression dot and the icons: as the pages hold them
		internal DummyStyle PreviewLayoutStyle()
		{
			this.EnsurePreviewLayoutPages();
			return this.CurrentDummyStyle();
		}

		// The same from what the window holds now, without building a page: the hosted preview is built with the Overlay page itself
		private DummyStyle CurrentDummyStyle()
		{
			return new DummyStyle
			{
				Font = this.OverlayLabelFont ?? SystemFonts.DefaultFont,
				Fore = this.OverlayLabelColor,
				Outline = this.OverlayLabelOutlineColor,
				OutlineSize = this.OverlayLabelOutlineSize,
				SystemFont = this.SystemNameLabelFont ?? SystemFonts.DefaultFont,
				SystemFore = this.SystemNameLabelColor,
				SystemOutline = this.SystemNameLabelOutlineColor,
				SystemOutlineSize = this.SystemNameLabelOutlineSize,
				AggressionColor = this.AgressionColor,
				AggressionSize = this.AgressionSize,
				IconPercent = this._gameLogChoices.IconSizePercent,
				AlertColor = this.PreviewAlertColor(),
				AlertThickness = this.AlertThickness
			};
		}

		// The alert colour the drawn preview's border shows: the Decloak slot, the one slot of the alert colours EVE-O's own game log reads
		// (ThumbnailView.SetMarkers; its Under fire border takes the aggression colour). The other slots are reached only through the named
		// pipe
		private const int PreviewAlertSlot = EveOPreview.NamedPipe.Messages.PipeAlertClient.AlertTypeDecloak;

		private Color PreviewAlertColor()
		{
			Color[] alertColors = this._alertColors;
			return ((alertColors != null) && (alertColors.Length > MainForm.PreviewAlertSlot))
				? alertColors[MainForm.PreviewAlertSlot]
				: EveOPreview.Configuration.Implementation.ThumbnailLimits.AlertColorDecloakDefault;
		}

		private void EnsurePreviewLayoutPages()
		{
			this.EnsurePageBuilt(MainForm.OverlayPage);
			this.EnsurePageBuilt(MainForm.PreviewsPage);
		}

		// The window as the button makes it: built, wired, registered as the open one until it is disposed
		internal PreviewLayoutForm BuildPreviewLayoutWindow()
		{
			PreviewLayoutForm window = new PreviewLayoutForm(this);
			this.ThemeSettingsPopup(window);
			// A right click on a part's row resets its setting, as on the pages
			this.AttachResetMenusToWindow(window, SettingControlEntry.PreviewLayoutWindow);
			this._previewLayoutWindow = window;
			window.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._previewLayoutWindow, window))
				{
					this._previewLayoutWindow = null;
				}
			};
			return window;
		}

		// The button was clicked (or the search chose a setting of the window): the window, until it is closed.
		// focusControl: the name of the row to choose, or null
		internal void ShowPreviewLayoutWindow(string focusControl = null)
		{
			if (this._previewLayoutWindow != null)
			{
				return;
			}

			PreviewLayoutForm window = this.BuildPreviewLayoutWindow();
			PreviewLayoutRow row = window.Rows.FirstOrDefault(r => r.Name == focusControl);
			if (row != null)
			{
				window.SelectPart(row.Info.Part);
			}

			this.RunPopup(window, this.PreviewLayoutWindowRun, focusControl);
			this.RefreshPlaceLines();
		}
	}
}
