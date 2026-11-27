using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The places of the parts that sit on a preview, and the two windows that show them. The Overlay page's Position dropdowns and its
	// Dummy preview window change the places of the page's components; the "Where things sit on a preview…" window (PreviewLayoutForm),
	// which the Previews page's zoom anchor line and the search open, still changes every place, the cycle group indicator's and the zoom
	// anchor's with them. All of them read and write the places here, and the presenter sees a change and saves it
	public partial class MainForm
	{
		// The open "Where things sit" window, or null
		private PreviewLayoutForm _previewLayoutWindow;
		// The open Dummy preview window, or null
		private DummyPreviewForm _dummyPreviewWindow;
		// Where the Dummy preview window was when it closed last, while EVE-O runs: it opens there again
		private Rectangle? _dummyPreviewBounds;

		// Test seam: runs the window in place of ShowDialog (null: shown modally). A test acts on the window while it is open, and no
		// window is shown
		internal Action<DialogBase> PreviewLayoutWindowRun { get; set; }

		// Test seam: takes the place of the Dummy preview window's Show (null: shown beside the settings window). No window is shown
		internal Action<Form> DummyPreviewWindowShow { get; set; }

		// The open windows, or null
		internal PreviewLayoutForm PreviewLayoutWindow => this._previewLayoutWindow;
		internal DummyPreviewForm DummyPreviewWindow => this._dummyPreviewWindow;

		public Button OpenDummyPreviewButton { get; private set; }

		// The Overlay page's Position dropdowns, by the part each places
		private readonly Dictionary<LayoutPart, ComboBox> _positionPickers = new Dictionary<LayoutPart, ComboBox>();

		// The nine cells in the dropdown's order (top left to bottom right, row by row), and the four corners the status events take
		private static readonly ZoomAnchor[] AllCells =
		{
			ZoomAnchor.NW, ZoomAnchor.N, ZoomAnchor.NE, ZoomAnchor.W, ZoomAnchor.C, ZoomAnchor.E, ZoomAnchor.SW, ZoomAnchor.S, ZoomAnchor.SE
		};

		private static readonly ZoomAnchor[] Corners = { ZoomAnchor.NW, ZoomAnchor.NE, ZoomAnchor.SW, ZoomAnchor.SE };

		internal static IReadOnlyList<ZoomAnchor> CellsOf(LayoutPart part)
		{
			return (part == LayoutPart.IconRow) ? MainForm.Corners : MainForm.AllCells;
		}

		// The Position dropdown of a component: its cells' names, the choice the place the main window holds
		private ComboBox BuildPositionPicker(LayoutPart part, string name)
		{
			ComboBox picker = new ComboBox
			{
				Name = name,
				DropDownStyle = ComboBoxStyle.DropDownList,
				Margin = new Padding(2, 1, 2, 1)
			};
			this._positionPickers[part] = picker;
			this.FillPositionPicker(part);
			picker.SelectedIndexChanged += (s, e) =>
			{
				int index = picker.SelectedIndex;
				if (!this._suppressEvents && (index >= 0))
				{
					this.SetPreviewLayoutPlace(part, MainForm.CellsOf(part)[index]);
				}
			};
			return picker;
		}

		// The dropdown's cell names in the window's language, and its choice
		private void FillPositionPicker(LayoutPart part)
		{
			ComboBox picker = this._positionPickers[part];
			this.SetWithoutEvents(() =>
			{
				picker.Items.Clear();
				foreach (ZoomAnchor cell in MainForm.CellsOf(part))
				{
					picker.Items.Add(AnchorCellNames.Of(cell));
				}
			});
			// As wide as its longest cell name needs in the window's language, and never narrower than the page drew it
			Font font = (picker.Parent != null) ? picker.Font : this.Font;
			int widest = picker.Items.Cast<object>().Max(item => TextRenderer.MeasureText(item.ToString(), font, new Size(int.MaxValue, int.MaxValue),
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width);
			picker.Width = Math.Max(this.LogicalToDeviceUnits(96), widest + this.LogicalToDeviceUnits(30));
			this.ShowPositionPicker(part);
		}

		private void ShowPositionPicker(LayoutPart part)
		{
			if (!this._positionPickers.TryGetValue(part, out ComboBox picker))
			{
				return;
			}

			int index = MainForm.CellsOf(part).ToList().IndexOf(this.PlaceOf(part));
			if (picker.SelectedIndex != index)
			{
				this.SetWithoutEvents(() => picker.SelectedIndex = index);
			}
		}

		// The cell a part sits in, from the setting that holds it. The presenter pushes the profile's values when a page is first shown, so
		// a page that has not been opened is built first. The icon row is always a corner: the overlay reads a side cell as its corner
		internal ZoomAnchor PreviewLayoutPlaceOf(LayoutPart part)
		{
			this.EnsurePreviewLayoutPages();
			return this.PlaceOf(part);
		}

		// The same, without building a page: what the dropdowns and the windows show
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
				case LayoutPart.CycleGroup:
					return this._cycleGroupIndicatorAnchor;
				default:
					return this._thumbnailZoomAnchor;
			}
		}

		// A part put in a cell (a dropdown, a drag in the Dummy preview window or the "Where things sit" window): the setting takes it and
		// is reported as the player's edit (nothing when the cell is the one it holds)
		internal void SetPreviewLayoutPlace(LayoutPart part, ZoomAnchor cell)
		{
			this.EnsurePreviewLayoutPages();
			if (part == LayoutPart.IconRow)
			{
				if (this._gameLogChoices.IconAnchor != cell)
				{
					this.GameLogChoicesEdited(choices => choices.IconAnchor = cell);
				}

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
				default:
					this.OptionChanged_Handler(this, EventArgs.Empty);
					break;
			}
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

		// The places held now, everywhere they show: the zoom anchor's line, the Overlay page's dropdowns and the Dummy preview window
		private void RefreshPlaceLines()
		{
			if (this.ZoomAnchorSummaryLabel != null)
			{
				this.ZoomAnchorSummaryLabel.Text = AnchorCellNames.Of(this._thumbnailZoomAnchor);
			}

			foreach (LayoutPart part in this._positionPickers.Keys)
			{
				this.ShowPositionPicker(part);
			}

			this.RefreshDummyPreview();
		}

		// How the dummy draws the labels and the icons: as the pages hold them
		internal DummyStyle PreviewLayoutStyle()
		{
			this.EnsurePreviewLayoutPages();
			return this.CurrentDummyStyle();
		}

		// The same from what the window holds now, without building a page
		private DummyStyle CurrentDummyStyle()
		{
			return new DummyStyle
			{
				Font = this.OverlayLabelFont ?? SystemFonts.DefaultFont,
				Fore = this.OverlayLabelColor,
				Outline = this.OverlayLabelOutlineColor,
				OutlineSize = this.OverlayLabelOutlineSize,
				LabelFont = this.ClientLabelFont ?? SystemFonts.DefaultFont,
				LabelFore = this.ClientLabelColor,
				LabelOutline = this.ClientLabelOutlineColor,
				LabelOutlineSize = this.ClientLabelOutlineSize,
				SystemFont = this.SystemNameLabelFont ?? SystemFonts.DefaultFont,
				SystemFore = this.SystemNameLabelColor,
				SystemOutline = this.SystemNameLabelOutlineColor,
				SystemOutlineSize = this.SystemNameLabelOutlineSize,
				IconPercent = this._gameLogChoices.IconSizePercent
			};
		}

		private void EnsurePreviewLayoutPages()
		{
			this.EnsurePageBuilt(MainForm.OverlayPage);
			this.EnsurePageBuilt(MainForm.PreviewsPage);
		}

		// The "Where things sit" window as the zoom anchor's line makes it: built, wired, registered as the open one until it is disposed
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

		// The zoom anchor's line was clicked (or the search chose a setting of the window): the window, until it is closed.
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

		// The Overlay page's Open dummy preview button: two rows high in the page's last column
		private Button BuildOpenDummyPreviewButton()
		{
			this.OpenDummyPreviewButton = new Button
			{
				Name = "OpenDummyPreviewButton",
				Text = MainForm.GameLogText("OpenDummyPreviewButton", "Open dummy preview"),
				AutoSize = false,
				Size = new Size(this.LogicalToDeviceUnits(96), this.LogicalToDeviceUnits(52)),
				Margin = new Padding(this.LogicalToDeviceUnits(8), 2, 2, 2),
				Anchor = AnchorStyles.Top | AnchorStyles.Left
			};
			this.OpenDummyPreviewButton.Click += (s, e) => this.ShowDummyPreviewWindow();
			return this.OpenDummyPreviewButton;
		}

		// The button was clicked: the window, beside the settings window, or where it was when it closed last; an open one comes to the front
		internal void ShowDummyPreviewWindow()
		{
			if (this._dummyPreviewWindow != null)
			{
				this._dummyPreviewWindow.Activate();
				return;
			}

			DummyPreviewForm window = this.BuildDummyPreviewWindow();
			if (this.DummyPreviewWindowShow != null)
			{
				this.DummyPreviewWindowShow(window);
			}
			else
			{
				window.Show(this);
			}
		}

		// The window as the button makes it: built, placed, registered as the open one until it is disposed
		internal DummyPreviewForm BuildDummyPreviewWindow()
		{
			DummyPreviewForm window = new DummyPreviewForm(this);
			this.ThemeSettingsPopup(window);
			this._dummyPreviewWindow = window;
			window.Bounds = this._dummyPreviewBounds ?? new Rectangle(
				new Point(this.Right - window.Width - this.LogicalToDeviceUnits(24), this.Top + this.LogicalToDeviceUnits(80)), window.Size);
			window.FormClosing += (sender, e) => this._dummyPreviewBounds = window.Bounds;
			window.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._dummyPreviewWindow, window))
				{
					this._dummyPreviewWindow = null;
				}
			};
			return window;
		}

		// The window goes with the page: when another page is shown, the settings window is hidden, or it closes (KeptOpenWindows)
		internal void CloseDummyPreviewWindow()
		{
			DummyPreviewForm window = this._dummyPreviewWindow;
			if ((window == null) || window.IsDisposed)
			{
				return;
			}

			this._dummyPreviewBounds = window.Bounds;
			window.Dispose();
		}

		// The texts of the Overlay page that its controls' names do not set, in the window's language: the cells of the dropdowns, the
		// colour choices and the reader's status
		private void RefreshOverlayPageTexts()
		{
			foreach (LayoutPart part in this._positionPickers.Keys.ToList())
			{
				this.FillPositionPicker(part);
			}

			this.RefreshGameLogTexts();
		}

		// The page's settings changed: the open window draws them
		private void RefreshDummyPreview()
		{
			this._dummyPreviewWindow?.ShowValues();
		}

		// What the Dummy preview window draws: the page's look, only the components it has on, spread apart, and the bleed of the effect
		// whose toggle is on
		internal DummyStyle DummyPreviewStyle(GameLogMarkerKind? effect)
		{
			DummyStyle style = this.CurrentDummyStyle();
			style.Shown = this.DummyPreviewParts();
			style.Spread = true;
			style.Bleed = effect.HasValue ? this.StatusEffectLook(effect.Value) : null;
			return style;
		}

		internal Dictionary<LayoutPart, ZoomAnchor> DummyPreviewPlaces()
		{
			Dictionary<LayoutPart, ZoomAnchor> places = new Dictionary<LayoutPart, ZoomAnchor>();
			foreach (LayoutPart part in Enum.GetValues(typeof(LayoutPart)))
			{
				places[part] = this.PlaceOf(part);
			}

			return places;
		}

		// The page's components that are on: the character name, the system name and the status events while the game log is read, and
		// the custom label. With the character name off a real preview's overlay is label-only (ThumbnailView.IsLabelOnlyOverlay): it
		// paints the custom label and nothing else, so the window draws the same
		internal List<LayoutPart> DummyPreviewParts()
		{
			List<LayoutPart> parts = new List<LayoutPart>();
			if (this.ShowThumbnailOverlays)
			{
				parts.Add(LayoutPart.Name);
			}

			if (this.ShowThumbnailOverlays && this._gameLogChoices.Enabled && this._gameLogChoices.SystemName)
			{
				parts.Add(LayoutPart.SystemName);
			}

			if (this.ClientLabelEnabled)
			{
				parts.Add(LayoutPart.Label);
			}

			if (this.ShowThumbnailOverlays && this._gameLogChoices.Enabled)
			{
				parts.Add(LayoutPart.IconRow);
			}

			return parts;
		}

		// The effects the window has a toggle for: those the page ticks, while the status effects, the game log and the overlay are on
		internal IReadOnlyList<GameLogMarkerKind> DummyPreviewEffects()
		{
			if (!this.ShowThumbnailOverlays || !this._gameLogChoices.Enabled || !this._gameLogChoices.StatusBleed)
			{
				return Array.Empty<GameLogMarkerKind>();
			}

			return MainForm.StatusEffectRows.Where(row => row.Get(this._gameLogChoices)).Select(row => row.Kind).ToList();
		}

		// The pickers whose value the drawing takes: a change by the player or a value the presenter pushes (both go through the control)
		// draws the open window again
		private void HookDummyPreviewSources()
		{
			foreach (FontButton font in new[] { this.btnLabelFont, this.SystemNameLabelFontButton, this.ClientLabelFontButton })
			{
				font.ValueChanged -= this.DummyPreviewSourceChanged;
				font.ValueChanged += this.DummyPreviewSourceChanged;
			}

			foreach (ColorSwatch swatch in new[]
			{
				this.OverlayLabelColorButton, this.OverlayLabelOutlineColorButton, this.SystemNameLabelColorButton,
				this.SystemNameLabelOutlineColorButton, this.ClientLabelColorButton, this.ClientLabelOutlineColorButton
			})
			{
				swatch.ColorChanged -= this.DummyPreviewSourceChanged;
				swatch.ColorChanged += this.DummyPreviewSourceChanged;
			}

			foreach (NumericUpDown outline in new[] { this.OverlayLabelOutlineSizeNumericEdit, this.SystemNameLabelOutlineSizeNumericEdit, this.ClientLabelOutlineSizeNumericEdit })
			{
				outline.ValueChanged -= this.DummyPreviewSourceChanged;
				outline.ValueChanged += this.DummyPreviewSourceChanged;
			}

			foreach (CheckBox box in new[] { this.ShowThumbnailOverlaysCheckBox, this.ClientLabelEnabledCheckBox })
			{
				box.CheckedChanged -= this.DummyPreviewSourceChanged;
				box.CheckedChanged += this.DummyPreviewSourceChanged;
			}
		}

		private void DummyPreviewSourceChanged(object sender, EventArgs e)
		{
			this.RefreshDummyPreview();
		}
	}
}
