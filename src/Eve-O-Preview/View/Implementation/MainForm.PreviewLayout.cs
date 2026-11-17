using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// The "Where things sit on a preview…" window (PreviewLayoutForm): its button on the Overlay page and the main window's side of it. The
	// places it shows are the settings of the pages' own pickers (and the game log's icon corner), which it reads and writes here, so a
	// choice made in the window goes the way a click on a picker of a page goes: the presenter sees the picker change and saves it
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

		// The row under the pickers of the Character label card that holds the button
		private Control BuildPreviewLayoutButtonRow()
		{
			this.PreviewLayoutButton = new Button
			{
				Name = "PreviewLayoutButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 2, 2, 2)
			};
			this.PreviewLayoutButton.Click += (s, e) => this.ShowPreviewLayoutWindow();
			this.RefreshPreviewLayoutButton();

			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "PreviewLayoutButtonRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 2, 0, 1)
			};
			row.Controls.Add(this.PreviewLayoutButton);
			return row;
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
			}
		}

		// The cell a part sits in, from the setting that holds it. The pages' pickers exist once their pages are built, so a page that has
		// not been opened is built first (it then shows the profile's values). The icon row is always a corner: the overlay reads a side
		// cell as its corner
		internal ZoomAnchor PreviewLayoutPlaceOf(LayoutPart part)
		{
			this.EnsurePreviewLayoutPages();
			switch (part)
			{
				case LayoutPart.Name:
					return this.OverlayLabelAnchorPicker.Value;
				case LayoutPart.Label:
					return this.ClientLabelAnchorPicker.Value;
				case LayoutPart.SystemName:
					return this.SystemNameLabelAnchorPicker.Value;
				case LayoutPart.IconRow:
					return OverlayLayout.IconCorner(this._gameLogChoices.IconAnchor);
				case LayoutPart.Aggression:
					return this.AgressionAnchorPicker.Value;
				case LayoutPart.CycleGroup:
					return this.CycleGroupIndicatorAnchorPicker.Value;
				default:
					return this.ZoomAnchorPicker.Value;
			}
		}

		// A part put in a cell: the picker of the setting takes it, which raises the same change a click on it does
		internal void SetPreviewLayoutPlace(LayoutPart part, ZoomAnchor cell)
		{
			this.EnsurePreviewLayoutPages();
			switch (part)
			{
				case LayoutPart.Name:
					this.OverlayLabelAnchorPicker.Value = cell;
					break;
				case LayoutPart.Label:
					this.ClientLabelAnchorPicker.Value = cell;
					break;
				case LayoutPart.SystemName:
					this.SystemNameLabelAnchorPicker.Value = cell;
					break;
				case LayoutPart.IconRow:
					this.GameLogChoicesEdited(choices => choices.IconAnchor = cell);
					break;
				case LayoutPart.Aggression:
					this.AgressionAnchorPicker.Value = cell;
					break;
				case LayoutPart.CycleGroup:
					this.CycleGroupIndicatorAnchorPicker.Value = cell;
					break;
				default:
					this.ZoomAnchorPicker.Value = cell;
					break;
			}
		}

		// How the dummy draws the labels, the aggression dot and the icons: as the pages hold them
		internal DummyStyle PreviewLayoutStyle()
		{
			this.EnsurePreviewLayoutPages();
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
				IconPercent = this._gameLogChoices.IconSizePercent
			};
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
		}
	}
}
