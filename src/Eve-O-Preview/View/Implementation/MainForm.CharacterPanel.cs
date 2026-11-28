using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Characters" page, the third column's character part (the drawing of 2026-11-24, docs/owner/characters-page-third-column-2026-11-24.png):
	// under the custom label and the row's tick boxes (MainForm.CharactersSettingsPanel.cs, MainForm.CharacterPanelTicks.cs), top to bottom, the
	// client state, the preview mode with what a plain preview shows, the own value overrides, the core mask, what the character does not show, its
	// login screen opt out and its saved places. Nothing here is per group. The long sections fold (the preview mode by design, the overrides, the
	// core
		// mask, the not-shown list, the saved places), closed at first, so that the panel fits the page at its default size with no scroll bar (the
		// design rule of 2026-11-20; MainForm.CharacterPanelFolds.cs). The part is made the first time a character is
	// picked (plan 9.2 rule 1: a page that is visited with nobody picked pays nothing for it); this file builds it, the sections that hold
	// lists are in MainForm.CharacterPanelSections.cs, and the filling and the reports in MainForm.CharacterPanelFill.cs. Every edit goes
	// to the presenter by the "Other…" window's path (the Character... actions), and the presenter's push of the rows fills it again
	public partial class MainForm
	{
		// The value controls of a tick box stand under its text, in from the column's edge by about the box's glyph
		private const int CharacterPanelIndent = 20;

		private FlowLayoutPanel _characterPanelPart;
		private Label _characterStateLabel;
		private Button _characterModeButton;
		private FlowLayoutPanel _characterModeRow;
		private SegmentedButton _characterGlobalRadio;
		private SegmentedButton _characterPlainRadio;
		private SegmentedButton _characterLiveRadio;
		private FlowLayoutPanel _characterPlainBlock;
		private Label _characterPlainShowsLabel;
		private SegmentedButton _characterPlainColorRadio;
		private SegmentedButton _characterPlainImageRadio;
		private CheckBox _characterPlainColorCheckBox;
		private ColorSwatch _characterPlainColorSwatch;
		private FlowLayoutPanel _characterImageRow;
		private Button _characterImageButton;
		private Label _characterImageNameLabel;
		private Button _characterOverridesButton;
		private CheckBox _characterHighlightCheckBox;
		private ColorSwatch _characterHighlightSwatch;
		private CheckBox _characterSizeCheckBox;
		private NumericUpDown _characterSizeWidthNumeric;
		private NumericUpDown _characterSizeHeightNumeric;
		private Label _characterSizeTimesLabel;
		private CheckBox _characterZoomAnchorCheckBox;
		private AnchorPicker _characterZoomAnchorPicker;
		// Above zero while the part is filled from a row: its controls' events then report nothing
		private int _characterPanelFilling;
		// The profile loads (_charactersProfileLoads) a colour dialog was opened in, or -1: a colour picked for the profile that was left is dropped
		private int _characterPanelColorPickLoads = -1;

		// The refusals only the column edits (IMainFormView.Characters.cs); the other edits are the "Other…" window's actions
		public Action<string, string, bool> CharacterMarkerRefusedChanged { get; set; }
		public Action<string, bool> CharacterHideSystemNameChanged { get; set; }
		public Action<string, bool> CharacterNoLoginSupportChanged { get; set; }

		internal FlowLayoutPanel CharacterPanelPart => this._characterPanelPart;
		internal Label CharacterStateLabel => this._characterStateLabel;
		internal Button CharacterModeButton => this._characterModeButton;
		internal SegmentedButton CharacterGlobalRadio => this._characterGlobalRadio;
		internal SegmentedButton CharacterPlainRadio => this._characterPlainRadio;
		internal SegmentedButton CharacterLiveRadio => this._characterLiveRadio;
		internal FlowLayoutPanel CharacterPlainBlock => this._characterPlainBlock;
		internal SegmentedButton CharacterPlainColorRadio => this._characterPlainColorRadio;
		internal SegmentedButton CharacterPlainImageRadio => this._characterPlainImageRadio;
		internal CheckBox CharacterPlainColorCheckBox => this._characterPlainColorCheckBox;
		internal ColorSwatch CharacterPlainColorSwatch => this._characterPlainColorSwatch;
		internal Button CharacterImageButton => this._characterImageButton;
		internal Label CharacterImageNameLabel => this._characterImageNameLabel;
		internal Button CharacterOverridesButton => this._characterOverridesButton;
		internal CheckBox CharacterHighlightCheckBox => this._characterHighlightCheckBox;
		internal ColorSwatch CharacterHighlightSwatch => this._characterHighlightSwatch;
		internal CheckBox CharacterSizeCheckBox => this._characterSizeCheckBox;
		internal NumericUpDown CharacterSizeWidthNumeric => this._characterSizeWidthNumeric;
		internal NumericUpDown CharacterSizeHeightNumeric => this._characterSizeHeightNumeric;
		internal CheckBox CharacterZoomAnchorCheckBox => this._characterZoomAnchorCheckBox;
		internal AnchorPicker CharacterZoomAnchorPicker => this._characterZoomAnchorPicker;

		// The character part, made once, the first time a character is picked, and styled as the page was
		private void EnsureCharacterPanelPart()
		{
			if (this._characterPanelPart != null)
			{
				return;
			}

			this._characterPanelFilling++;
			try
			{
				this._charactersToolTip ??= FormToolTips.For(this);
				this._characterPanelPart = new FlowLayoutPanel
				{
					Name = "CharacterPanelPart",
					FlowDirection = FlowDirection.TopDown,
					WrapContents = false,
					AutoSize = true,
					AutoSizeMode = AutoSizeMode.GrowAndShrink,
					Padding = new Padding(0),
					Margin = new Padding(0)
				};

				this._characterStateLabel = this.NewCharacterPanelLabel("CharacterPanelStateLabel", false);
				this._characterPanelPart.Controls.Add(this._characterStateLabel);
				this.BuildCharacterPanelMode();
				this.BuildCharacterPanelOverrides();
				this.BuildCharacterPanelCores();
				this.BuildCharacterPanelNotShown();
				this.BuildCharacterPanelSaved();
				this._characterSettingsPanel.Controls.Add(this._characterPanelPart);
				// The character's actions (MainForm.CharactersSettingsActions.cs) stay under the whole of its settings
				this._characterSettingsPanel.Controls.SetChildIndex(this._characterActionsPanel, this._characterSettingsPanel.Controls.Count - 1);

				this.StyleCharacterPanelPart();
				this.RefreshCharacterPanelTexts();
				this.FitSettingsPanelWidths();
			}
			finally
			{
				this._characterPanelFilling--;
			}
		}

		// The page was styled before the part existed: the same look now, and again with the page on a theme change (the part is in it)
		private void StyleCharacterPanelPart()
		{
			foreach (Control control in MainForm.GetAllControls(this._characterPanelPart))
			{
				this.StyleV6Control(control);
			}

			if (MainForm.NeedsDarkThemeFallback())
			{
				if (this.IsEffectiveDarkTheme())
				{
					this.ApplyDarkFallbackTheme(this._characterPanelPart);
				}
				else
				{
					this.ApplyLightFallbackTheme(this._characterPanelPart);
				}
			}
		}

		private Label NewCharacterPanelLabel(string name, bool header)
		{
			return new Label
			{
				Name = name,
				AutoSize = true,
				Font = header ? MainForm.BodyBoldFont : MainForm.BodyFont,
				Margin = new Padding(0, header ? this.LogicalToDeviceUnits(8) : 0, 0, this.LogicalToDeviceUnits(4))
			};
		}

		private CheckBox NewCharacterPanelCheckBox(string name)
		{
			return new CheckBox
			{
				Name = name,
				AutoSize = true,
				Margin = new Padding(0, this.LogicalToDeviceUnits(2), 0, this.LogicalToDeviceUnits(2))
			};
		}

		// A row of value controls under a tick box's text
		private FlowLayoutPanel NewCharacterPanelValueRow(string name, params Control[] controls)
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(this.LogicalToDeviceUnits(MainForm.CharacterPanelIndent), 0, 0, this.LogicalToDeviceUnits(4))
			};
			row.Controls.AddRange(controls);
			return row;
		}

		private SegmentedButton NewCharacterPanelSegment(string name, SegmentPosition position)
		{
			return new SegmentedButton { Name = name, Position = position, Margin = new Padding(0) };
		}

		private ColorSwatch NewCharacterPanelSwatch(string name)
		{
			return new ColorSwatch
			{
				Name = name,
				Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20)),
				Margin = new Padding(0, this.LogicalToDeviceUnits(1), 0, 0),
				AccessibleName = name
			};
		}

		// --- Preview mode, a section that folds: Global, Plain preview or Live, and under it what a plain preview shows: a colour or an image.
		// It folds by design put the row's tick boxes above it, which left the column no room for it open; its header names the mode ---
		private void BuildCharacterPanelMode()
		{
			this._characterGlobalRadio = this.NewCharacterPanelModeRadio("CharacterPanelGlobalRadio", CharacterPreviewMode.Global, SegmentPosition.First);
			this._characterPlainRadio = this.NewCharacterPanelModeRadio("CharacterPanelPlainRadio", CharacterPreviewMode.PlainColor, SegmentPosition.Middle);
			this._characterLiveRadio = this.NewCharacterPanelModeRadio("CharacterPanelLiveRadio", CharacterPreviewMode.Live, SegmentPosition.Last);
			this._characterGlobalRadio.Checked = true;
			this._characterModeRow = this.NewCharacterPanelValueRow("CharacterPanelModeRow", this._characterGlobalRadio, this._characterPlainRadio, this._characterLiveRadio);
			this._characterModeRow.Margin = new Padding(0, 0, 0, this.LogicalToDeviceUnits(6));

			// The plain preview's question: its two answers are one choice, the colour (PerClientPreventPreviewColor, an override of the
			// global colour) or the image (PerClientPreventPreviewImage, the overwrite image)
			this._characterPlainShowsLabel = this.NewCharacterPanelLabel("CharacterPanelPlainShowsLabel", false);
			this._characterPlainColorRadio = this.NewCharacterPanelSegment("CharacterPanelPlainColorRadio", SegmentPosition.First);
			this._characterPlainImageRadio = this.NewCharacterPanelSegment("CharacterPanelPlainImageRadio", SegmentPosition.Last);
			this._characterPlainColorRadio.Checked = true;
			this._characterPlainColorRadio.CheckedChanged += (sender, e) =>
			{
				if (this._characterPlainColorRadio.Checked)
				{
					this.ReportCharacterPlainShowsColor();
				}
			};
			this._characterPlainImageRadio.CheckedChanged += (sender, e) =>
			{
				if (this._characterPlainImageRadio.Checked)
				{
					this.PickCharacterImage(true);
				}
			};
			FlowLayoutPanel showsRow = this.NewCharacterPanelValueRow("CharacterPanelPlainShowsRow", this._characterPlainColorRadio, this._characterPlainImageRadio);

			this._characterPlainColorCheckBox = this.NewCharacterPanelCheckBox("CharacterPanelPlainColorCheckBox");
			this._characterPlainColorSwatch = this.NewCharacterPanelSwatch("CharacterPanelPlainColorSwatch");
			this.WireCharacterPanelColor(this._characterPlainColorCheckBox, this._characterPlainColorSwatch, CharacterOverride.PlainColor,
				(row, color) =>
				{
					row.Details.PlainColor = color;
					this.CharacterPlainColorChanged?.Invoke(row.Title, color);
				});
			FlowLayoutPanel colorRow = this.NewCharacterPanelValueRow("CharacterPanelPlainColorRow", this._characterPlainColorSwatch);

			this._characterImageButton = this.NewCharactersWindowButton("CharacterPanelImageButton", "Choose…");
			this._characterImageButton.Click += (sender, e) => this.PickCharacterImage(false);
			this._characterImageNameLabel = new Label
			{
				Name = "CharacterPanelImageNameLabel",
				AutoSize = false,
				AutoEllipsis = true,
				TextAlign = ContentAlignment.MiddleLeft,
				Size = new Size(this.LogicalToDeviceUnits(100), this.LogicalToDeviceUnits(26)),
				Margin = new Padding(0)
			};
			this._characterImageRow = this.NewCharacterPanelValueRow("CharacterPanelImageRow", this._characterImageButton, this._characterImageNameLabel);

			this._characterPlainBlock = new FlowLayoutPanel
			{
				Name = "CharacterPanelPlainBlock",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			this._characterPlainBlock.Controls.AddRange(new Control[] { this._characterPlainShowsLabel, showsRow, this._characterPlainColorCheckBox, colorRow, this._characterImageRow });

			FlowLayoutPanel body = this.NewCharacterPanelSection("CharacterPanelModeBody");
			body.Controls.AddRange(new Control[] { this._characterModeRow, this._characterPlainBlock });
			this._characterModeButton = this.NewCharacterPanelFold("CharacterPanelModeButton", "CharacterPreviewModePanel", "Preview mode", body, this.CharacterPanelModeText);
			this._characterPanelPart.Controls.AddRange(new Control[] { this._characterModeButton, body });
		}

		// The mode picked, which the folded section's header names
		private string CharacterPanelModeText()
		{
			return this._characterPlainRadio.Checked ? this._characterPlainRadio.Text : this._characterLiveRadio.Checked ? this._characterLiveRadio.Text : this._characterGlobalRadio.Text;
		}

		private SegmentedButton NewCharacterPanelModeRadio(string name, CharacterPreviewMode mode, SegmentPosition position)
		{
			SegmentedButton radio = this.NewCharacterPanelSegment(name, position);
			radio.CheckedChanged += (sender, e) =>
			{
				if (radio.Checked)
				{
					this.CharacterPanelEdit(row =>
					{
						row.Details.PreviewMode = mode;
						this.CharacterPreviewModeChanged?.Invoke(row.Title, mode);
					});
					this.ShowCharacterPlainBlock(mode);
					this.RefreshCharacterFoldTexts();
				}
			};
			return radio;
		}

		// --- The own value overrides: a tick box (this character has its own value) with its value under it; unticked, the value shown is
		// the global one in force. The value controls are never greyed: a value set while the box is unticked is the character's own from then
		private void BuildCharacterPanelOverrides()
		{
			this._characterHighlightCheckBox = this.NewCharacterPanelCheckBox("CharacterPanelHighlightCheckBox");
			this._characterHighlightSwatch = this.NewCharacterPanelSwatch("CharacterPanelHighlightSwatch");
			this.WireCharacterPanelColor(this._characterHighlightCheckBox, this._characterHighlightSwatch, CharacterOverride.HighlightColor,
				(row, color) =>
				{
					row.Details.HighlightColor = color;
					this.CharacterHighlightColorChanged?.Invoke(row.Title, color);
				});
			FlowLayoutPanel highlightRow = this.NewCharacterPanelValueRow("CharacterPanelHighlightRow", this._characterHighlightSwatch);

			this._characterSizeCheckBox = this.NewCharacterPanelCheckBox("CharacterPanelSizeCheckBox");
			this._characterSizeWidthNumeric = this.NewCharacterPanelNumeric("CharacterPanelSizeWidthNumeric");
			this._characterSizeHeightNumeric = this.NewCharacterPanelNumeric("CharacterPanelSizeHeightNumeric");
			this._characterSizeTimesLabel = new Label { Name = "CharacterPanelSizeTimesLabel", Text = "×", AutoSize = true, Margin = new Padding(0, this.LogicalToDeviceUnits(4), this.LogicalToDeviceUnits(4), 0) };
			this._characterSizeCheckBox.CheckedChanged += (sender, e) => this.ReportCharacterOverrideSwitch(this._characterSizeCheckBox, CharacterOverride.PreviewSize, row =>
			{
				row.Details.PreviewSize = null;
				this.CharacterPreviewSizeChanged?.Invoke(row.Title, null);
			});
			this._characterSizeWidthNumeric.ValueChanged += (sender, e) => this.ReportCharacterSize();
			this._characterSizeHeightNumeric.ValueChanged += (sender, e) => this.ReportCharacterSize();
			FlowLayoutPanel sizeRow = this.NewCharacterPanelValueRow("CharacterPanelSizeRow", this._characterSizeWidthNumeric, this._characterSizeTimesLabel, this._characterSizeHeightNumeric);

			this._characterZoomAnchorCheckBox = this.NewCharacterPanelCheckBox("CharacterPanelZoomAnchorCheckBox");
			this._characterZoomAnchorPicker = new AnchorPicker
			{
				Name = "CharacterPanelZoomAnchorPicker",
				CellToolTipHost = this._charactersToolTip,
				Size = new Size(this.LogicalToDeviceUnits(54), this.LogicalToDeviceUnits(54)),
				Margin = new Padding(0),
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.CharacterZoomAnchor", "Zoom anchor of this character")
			};
			this._characterZoomAnchorCheckBox.CheckedChanged += (sender, e) => this.ReportCharacterOverrideSwitch(this._characterZoomAnchorCheckBox, CharacterOverride.ZoomAnchor, row =>
			{
				row.Details.ZoomAnchor = null;
				this.CharacterZoomAnchorChanged?.Invoke(row.Title, null);
			});
			this._characterZoomAnchorPicker.ValueChanged += (sender, e) => this.ReportCharacterZoomAnchor();
			FlowLayoutPanel zoomRow = this.NewCharacterPanelValueRow("CharacterPanelZoomAnchorRow", this._characterZoomAnchorPicker);

			FlowLayoutPanel body = this.NewCharacterPanelSection("CharacterPanelOverridesBody");
			body.Controls.AddRange(new Control[]
			{
				this._characterHighlightCheckBox, highlightRow,
				this._characterSizeCheckBox, sizeRow,
				this._characterZoomAnchorCheckBox, zoomRow
			});
			this._characterOverridesButton = this.NewCharacterPanelFold("CharacterPanelOverridesButton", "OwnValueOverridesLabel", "Own value overrides", body);
			this._characterPanelPart.Controls.AddRange(new Control[] { this._characterOverridesButton, body });
		}

		private NumericUpDown NewCharacterPanelNumeric(string name)
		{
			return new NumericUpDown
			{
				Name = name,
				Minimum = EveOPreview.Configuration.Implementation.ThumbnailLimits.MinThumbnailDimension,
				Maximum = EveOPreview.Configuration.Implementation.ThumbnailLimits.MaxThumbnailDimension,
				Increment = 1,
				Value = EveOPreview.Configuration.Implementation.ThumbnailLimits.MinThumbnailDimension,
				Width = this.LogicalToDeviceUnits(64),
				Margin = new Padding(0, 0, this.LogicalToDeviceUnits(4), 0)
			};
		}
	}
}
