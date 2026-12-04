using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Controls;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Other…" window of the Characters page (settings GUI plan 10.11 P13, P14, P16): the settings of one character that have a
	// value, in a small window on top of the settings window (on DialogBase, like the wizard and the import dialog). It is made
	// when the "Other…" button of a row is clicked and disposed when it closes (plan 9.2 rule 1). Every setting is an override:
	// unticked it follows the global value ("no entry", and its control shows that value, greyed); ticked it is an entry, which
	// may equal the global value and is then still an entry. Switching it on reports the value the control shows, switching it
	// off reports null and the entry goes. The window reports through the main window's Character... actions, which the
	// presenter saves one edit at a time, and the presenter pushes the rows again: SetRow fills the controls from the new row.
	// This file builds the controls and their texts; the filling and the reports are in CharacterOtherForm.Edits.cs.
	internal sealed partial class CharacterOtherForm : SettingsPopup
	{
		private readonly MainForm _owner;
		private readonly ToolTip _toolTip = new ToolTip { AutoPopDelay = FormToolTips.PopDelay };
		// Changes only when the row's entry is renamed or made (Retitle)
		private string _characterTitle;
		// The row the window shows (the last push's row of the character), or null when the row is gone
		private CharacterRow _row;
		// Above zero while the controls are filled from a row: their events then report nothing
		private int _filling;
		// Counts the profile loads the window has seen (CancelEdit): a colour picked in a dialog that was opened before a load
		// belongs to the profile that was left. The epoch the open dialog started in, or -1 when none is open
		private int _epoch;
		private int _colorPickEpoch = -1;

		private FlowLayoutPanel _content;
		private Label _modeLabel;
		private TableLayoutPanel _overrides;
		private Label _timesLabel;
		private CardControl _savedGroup;
		private bool _layingOutCards;

		public CharacterOtherForm(MainForm owner, CharacterRow row)
		{
			// DialogBase's constructor suspended the layout
			this._owner = owner;
			this._row = row;
			this._characterTitle = row.Title;
			// Building the controls sets some (the checked radio): nothing is reported until the first Fill
			this._filling = 1;
			this.Name = "CharacterOtherForm";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this.LogicalToDeviceUnits(12));

			this._content = new FlowLayoutPanel
			{
				Name = "CharacterOtherContent",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};

			// An application row's own card first (GUI G7 step 2); a character's window has none
			this.AddApplicationCard(row);
			this._content.Controls.Add(this.BuildModeRow());
			this._content.Controls.Add(this.BuildOverrides());
			this._content.Controls.Add(this.BuildSavedGroup());
			// The close row is outside what Fill greys, so Close and Esc always work (also when the row is gone)
			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "CharacterOtherRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			root.Controls.Add(this._content);
			root.Controls.Add(this.BuildCloseRow());
			this.Controls.Add(root);

			this.ApplyTexts();
			// The V6 look of the settings window's pages (cards, button and input colors), then the sizes that depend on its font
			this._owner.StyleSettingsPopup(this);
			this.SizeCoreMaskPicker();
			this.SizeApplicationCard();
			this.SizeSavedCard();
			this.ResumeLayout(true);
			this.PerformLayout();
			this.Activated += (sender, e) => this.RefreshRowsUnlessTyping();
			this._filling = 0;
			this.Fill();
		}

		// The key of the character the window shows
		public string CharacterTitle => this._characterTitle;
		// The row the window shows now, or null
		public CharacterRow Row => this._row;

		public SegmentedButton PreviewGlobalRadio { get; private set; }
		public SegmentedButton PreviewPlainRadio { get; private set; }
		public SegmentedButton PreviewLiveRadio { get; private set; }
		public CheckBox PlainColorCheckBox { get; private set; }
		public ColorSwatch PlainColorSwatch { get; private set; }
		public CheckBox PreventPreviewImageCheckBox { get; private set; }
		public Button PreventPreviewImageButton { get; private set; }
		public Label PreventPreviewImageNameLabel { get; private set; }
		public Button PreventPreviewImageClearButton { get; private set; }
		public CheckBox HighlightColorCheckBox { get; private set; }
		public ColorSwatch HighlightColorSwatch { get; private set; }
		public CheckBox SizeCheckBox { get; private set; }
		public NumericUpDown SizeWidthNumeric { get; private set; }
		public NumericUpDown SizeHeightNumeric { get; private set; }
		public CheckBox ZoomAnchorCheckBox { get; private set; }
		public AnchorPicker ZoomAnchorPicker { get; private set; }
		public CheckBox CoreMaskCheckBox { get; private set; }
		public CoreMaskPicker CoreMaskPicker { get; private set; }
		public Label CoreMaskHintLabel { get; private set; }
		public CheckBox GameLogOptOutCheckBox { get; private set; }
		public Label OwnValueHeaderLabel { get; private set; }
		public Label PreviewPositionLabel { get; private set; }
		public Button ResetPreviewPositionButton { get; private set; }
		public Label WindowLayoutLabel { get; private set; }
		public Button ResetWindowLayoutButton { get; private set; }
		public Label ResetHintLabel { get; private set; }
		public Button CloseButton { get; private set; }

		private FlowLayoutPanel NewRow(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(6))
			};
		}

		// --- Preview mode: global, a plain colour, or live ---
		private Control BuildModeRow()
		{
			FlowLayoutPanel row = this.NewRow("CharacterPreviewModePanel");
			this._modeLabel = new Label { Name = "CharacterPreviewModeLabel", AutoSize = true, Margin = new Padding(0, this.U(4), this.U(6), 0) };
			this.PreviewGlobalRadio = this.NewPreviewModeRadio("CharacterPreviewGlobalRadio", CharacterPreviewMode.Global, SegmentPosition.First);
			this.PreviewPlainRadio = this.NewPreviewModeRadio("CharacterPreviewPlainRadio", CharacterPreviewMode.PlainColor, SegmentPosition.Middle);
			this.PreviewLiveRadio = this.NewPreviewModeRadio("CharacterPreviewLiveRadio", CharacterPreviewMode.Live, SegmentPosition.Last);
			this.PreviewGlobalRadio.Checked = true;
			row.Controls.AddRange(new Control[] { this._modeLabel, this.PreviewGlobalRadio, this.PreviewPlainRadio, this.PreviewLiveRadio });
			// The search focuses this panel (the registry's entry of the preview mode); the focus goes on to the radio that is checked
			row.GotFocus += (sender, e) => (new[] { this.PreviewGlobalRadio, this.PreviewPlainRadio, this.PreviewLiveRadio }).First(radio => radio.Checked).Select();
			this.ModePanel = row;
			return row;
		}

		public FlowLayoutPanel ModePanel { get; private set; }

		private SegmentedButton NewPreviewModeRadio(string name, CharacterPreviewMode mode, SegmentPosition position)
		{
			SegmentedButton radio = new SegmentedButton { Name = name, Position = position, Margin = new Padding(0) };
			radio.CheckedChanged += (sender, e) =>
			{
				if (radio.Checked)
				{
					this.Edit(row =>
					{
						row.Details.PreviewMode = mode;
						this._owner.CharacterPreviewModeChanged?.Invoke(row.Title, mode);
					});
				}
			};
			return radio;
		}

		// --- The overrides: a check box (the entry) in the first column, its value controls in the second ---
		private Control BuildOverrides()
		{
			this._overrides = new TableLayoutPanel
			{
				Name = "CharacterOtherOverrides",
				ColumnCount = 2,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(6))
			};
			this._overrides.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			this._overrides.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

			// The header over the check boxes: ticked, the row is this character's own value; unticked it shows the global one
			this.OwnValueHeaderLabel = new Label { Name = "CharacterOtherOwnValueHeader", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(0, 0, this.U(10), this.U(2)) };
			this._overrides.RowCount = 1;
			this._overrides.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			this._overrides.Controls.Add(this.OwnValueHeaderLabel, 0, 0);

			this.PlainColorCheckBox = this.NewCheckBox("CharacterPlainColorCheckBox");
			this.PlainColorSwatch = this.NewSwatch("CharacterPlainColorSwatch");
			this.WireColorOverride(this.PlainColorCheckBox, this.PlainColorSwatch, CharacterOverride.PlainColor,
				(row, color) =>
				{
					row.Details.PlainColor = color;
					this._owner.CharacterPlainColorChanged?.Invoke(row.Title, color);
				});
			this.AddOverrideRow(this.PlainColorCheckBox, this.PlainColorSwatch);

			// The overwrite's image: Choose... picks the file, Remove leaves the colour with no image; the row shows the entry's
			// file, or else the global one, by its name
			this.PreventPreviewImageCheckBox = this.NewCheckBox("CharacterPreventPreviewImageCheckBox");
			this.PreventPreviewImageButton = this.NewImageButton("CharacterPreventPreviewImageButton");
			this.PreventPreviewImageNameLabel = new Label
			{
				Name = "CharacterPreventPreviewImageNameLabel",
				AutoSize = false,
				AutoEllipsis = true,
				Size = new Size(this.U(120), this.U(22)),
				TextAlign = ContentAlignment.MiddleLeft,
				Margin = new Padding(0, 0, this.U(4), 0)
			};
			this.PreventPreviewImageClearButton = this.NewImageButton("CharacterPreventPreviewImageClearButton");
			this.PreventPreviewImageCheckBox.CheckedChanged += (sender, e) =>
			{
				this.ReportOverrideSwitch(this.PreventPreviewImageCheckBox, CharacterOverride.PreventPreviewImage, row =>
				{
					row.Details.PreventPreviewImage = null;
					this._owner.CharacterPreventPreviewImageChanged?.Invoke(row.Title, null);
				});
				this.UpdatePreventPreviewImageRow();
			};
			this.PreventPreviewImageButton.Click += (sender, e) => this.PickPreventPreviewImage();
			this.PreventPreviewImageClearButton.Click += (sender, e) => this.ReportPreventPreviewImage(string.Empty);
			FlowLayoutPanel imageRow = this.NewRow("CharacterPreventPreviewImageRow");
			imageRow.Controls.AddRange(new Control[] { this.PreventPreviewImageButton, this.PreventPreviewImageNameLabel, this.PreventPreviewImageClearButton });
			this.AddOverrideRow(this.PreventPreviewImageCheckBox, imageRow);

			this.HighlightColorCheckBox = this.NewCheckBox("CharacterHighlightColorCheckBox");
			this.HighlightColorSwatch = this.NewSwatch("CharacterHighlightColorSwatch");
			this.WireColorOverride(this.HighlightColorCheckBox, this.HighlightColorSwatch, CharacterOverride.HighlightColor,
				(row, color) =>
				{
					row.Details.HighlightColor = color;
					this._owner.CharacterHighlightColorChanged?.Invoke(row.Title, color);
				});
			this.AddOverrideRow(this.HighlightColorCheckBox, this.HighlightColorSwatch);

			// Preview size: width x height
			this.SizeCheckBox = this.NewCheckBox("CharacterSizeCheckBox");
			this.SizeWidthNumeric = this.NewNumeric("CharacterSizeWidthNumeric", "Preview width of this character");
			this.SizeHeightNumeric = this.NewNumeric("CharacterSizeHeightNumeric", "Preview height of this character");
			this._timesLabel = new Label { Name = "CharacterSizeTimesLabel", Text = "×", AutoSize = true, Margin = new Padding(0, this.U(4), this.U(4), 0) };
			this.SizeCheckBox.CheckedChanged += (sender, e) =>
			{
				bool on = this.SizeCheckBox.Checked;
				this.SizeWidthNumeric.Enabled = this.SizeHeightNumeric.Enabled = on && (this._row != null);
				this.ReportOverrideSwitch(this.SizeCheckBox, CharacterOverride.PreviewSize, row =>
				{
					row.Details.PreviewSize = null;
					this._owner.CharacterPreviewSizeChanged?.Invoke(row.Title, null);
				});
			};
			this.SizeWidthNumeric.ValueChanged += (sender, e) => this.ReportSize();
			this.SizeHeightNumeric.ValueChanged += (sender, e) => this.ReportSize();
			FlowLayoutPanel sizeRow = this.NewRow("CharacterSizeRow");
			sizeRow.Margin = Padding.Empty;
			sizeRow.Controls.AddRange(new Control[] { this.SizeWidthNumeric, this._timesLabel, this.SizeHeightNumeric });
			this.AddOverrideRow(this.SizeCheckBox, sizeRow);

			// Zoom anchor: the 3 x 3 picker
			this.ZoomAnchorCheckBox = this.NewCheckBox("CharacterZoomAnchorCheckBox");
			this.ZoomAnchorCheckBox.Margin = new Padding(0, this.U(20), this.U(10), this.U(6));
			this.ZoomAnchorPicker = new AnchorPicker
			{
				Name = "CharacterZoomAnchorPicker",
				CellToolTipHost = this._toolTip,
				Size = new Size(this.U(54), this.U(54)),
				Margin = new Padding(0, 0, 0, this.U(6)),
				Enabled = false,
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.CharacterZoomAnchor", "Zoom anchor of this character")
			};
			this.ZoomAnchorCheckBox.CheckedChanged += (sender, e) =>
			{
				this.ZoomAnchorPicker.Enabled = this.ZoomAnchorCheckBox.Checked && (this._row != null);
				this.ReportOverrideSwitch(this.ZoomAnchorCheckBox, CharacterOverride.ZoomAnchor, row =>
				{
					row.Details.ZoomAnchor = null;
					this._owner.CharacterZoomAnchorChanged?.Invoke(row.Title, null);
				});
			};
			this.ZoomAnchorPicker.ValueChanged += (sender, e) => this.ReportZoomAnchor();
			this.AddOverrideRow(this.ZoomAnchorCheckBox, this.ZoomAnchorPicker);

			// Core mask: the picker (its "All cores" is the empty text, never a mask of zeros) and why it may be greyed
			this.CoreMaskCheckBox = this.NewCheckBox("CharacterCoreMaskCheckBox");
			this.CoreMaskCheckBox.Margin = new Padding(0, this.U(2), this.U(10), this.U(6));
			this.CoreMaskPicker = new CoreMaskPicker(this._owner.CharacterOtherProcessorCount)
			{
				Name = "CharacterCoreMaskPicker",
				Margin = Padding.Empty,
				Enabled = false
			};
			this.CoreMaskHintLabel = new Label
			{
				Name = "CharacterCoreMaskHintLabel",
				AutoSize = true,
				Margin = new Padding(0, this.U(4), 0, 0),
				ForeColor = SystemColors.GrayText,
				Visible = false
			};
			FlowLayoutPanel coreColumn = new FlowLayoutPanel
			{
				Name = "CharacterCoreMaskColumn",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(6))
			};
			coreColumn.Controls.Add(this.CoreMaskPicker);
			coreColumn.Controls.Add(this.CoreMaskHintLabel);
			this.CoreMaskCheckBox.CheckedChanged += (sender, e) =>
			{
				this.CoreMaskPicker.Enabled = this.CoreMaskCheckBox.Checked && (this._row != null);
				this.ReportOverrideSwitch(this.CoreMaskCheckBox, CharacterOverride.CoreMask, row =>
				{
					row.Details.CoreMask = null;
					this._owner.CharacterCoreMaskChanged?.Invoke(row.Title, null);
				});
			};
			this.CoreMaskPicker.ValueChanged += (sender, e) =>
			{
				if (!this.CoreMaskPicker.CoreCheckBoxes.Any(box => box.Checked))
				{
					// No core ticked is not a mask: back to "All cores", as the default mask's picker does
					this.CoreMaskPicker.Value = string.Empty;
				}

				this.ReportCoreMask();
			};
			this.AddOverrideRow(this.CoreMaskCheckBox, coreColumn);

			// The game log's opt out: no value of its own, so the box has the row to itself. An EVE character's only (Fill hides it otherwise)
			this.GameLogOptOutCheckBox = this.NewCheckBox("CharacterGameLogOptOutCheckBox");
			this.GameLogOptOutCheckBox.CheckedChanged += (sender, e) => this.Edit(row =>
			{
				row.Details.GameLogOptedOut = this.GameLogOptOutCheckBox.Checked;
				this._owner.CharacterGameLogOptOutChanged?.Invoke(row.Title, this.GameLogOptOutCheckBox.Checked);
			});
			int optOutRow = this._overrides.RowCount++;
			this._overrides.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			this._overrides.Controls.Add(this.GameLogOptOutCheckBox, 0, optOutRow);
			this._overrides.SetColumnSpan(this.GameLogOptOutCheckBox, 2);
			return this._overrides;
		}

		private void AddOverrideRow(Control check, Control value)
		{
			int row = this._overrides.RowCount++;
			this._overrides.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			this._overrides.Controls.Add(check, 0, row);
			this._overrides.Controls.Add(value, 1, row);
		}

		private CheckBox NewCheckBox(string name)
		{
			return new CheckBox { Name = name, AutoSize = true, Margin = new Padding(0, this.U(2), this.U(10), this.U(6)) };
		}

		private ColorSwatch NewSwatch(string name)
		{
			return new ColorSwatch
			{
				Name = name,
				Size = new Size(this.U(48), this.U(20)),
				Margin = new Padding(0, this.U(1), 0, this.U(6)),
				Enabled = false,
				AccessibleName = name
			};
		}

		private Button NewImageButton(string name)
		{
			return new Button
			{
				Name = name,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(0, this.U(24)),
				Margin = new Padding(0, 0, this.U(4), 0),
				Enabled = false
			};
		}

		private NumericUpDown NewNumeric(string name, string accessibleName)
		{
			return new NumericUpDown
			{
				Name = name,
				Minimum = EveOPreview.Configuration.Implementation.ThumbnailLimits.MinThumbnailDimension,
				Maximum = EveOPreview.Configuration.Implementation.ThumbnailLimits.MaxThumbnailDimension,
				Increment = 1,
				Value = EveOPreview.Configuration.Implementation.ThumbnailLimits.MinThumbnailDimension,
				Width = this.U(64),
				Margin = new Padding(0, 0, this.U(4), 0),
				Enabled = false,
				AccessibleName = accessibleName
			};
		}

		// --- The saved places: whether the character has a saved preview position and client window layout, each with a reset ---
		private Control BuildSavedGroup()
		{
			// A V6 card like the settings window's. Its inner area depends on its own size, so it is sized by SizeSavedCard, not by AutoSize
			this._savedGroup = new CardControl
			{
				Name = "CharacterSavedPlacesGroup",
				Margin = new Padding(0, 0, 0, this.U(8))
			};
			TableLayoutPanel table = new TableLayoutPanel
			{
				Name = "CharacterSavedPlacesTable",
				ColumnCount = 2,
				RowCount = 3,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

			this.PreviewPositionLabel = new Label { Name = "CharacterPreviewPositionLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, this.U(4), this.U(14), this.U(4)) };
			this.ResetPreviewPositionButton = this.NewResetButton("CharacterResetPreviewButton", CharacterLayoutKind.PreviewPosition);
			this.WindowLayoutLabel = new Label { Name = "CharacterWindowLayoutLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, this.U(4), this.U(14), this.U(4)) };
			this.ResetWindowLayoutButton = this.NewResetButton("CharacterResetWindowButton", CharacterLayoutKind.WindowLayout);
			table.Controls.Add(this.PreviewPositionLabel, 0, 0);
			table.Controls.Add(this.ResetPreviewPositionButton, 1, 0);
			table.Controls.Add(this.WindowLayoutLabel, 0, 1);
			table.Controls.Add(this.ResetWindowLayoutButton, 1, 1);
			// Why the resets are greyed while the client is open (plan 3.11 rule 4): a disabled control shows no tooltip. The same
			// rule as Forget: an open client writes its places again as it is used
			this.ResetHintLabel = new Label { Name = "CharacterResetHintLabel", AutoSize = true, Visible = false, ForeColor = SystemColors.GrayText, Margin = new Padding(0, this.U(2), 0, 0) };
			table.Controls.Add(this.ResetHintLabel, 0, 2);
			table.SetColumnSpan(this.ResetHintLabel, 2);
			this._savedGroup.Controls.Add(table);
			return this._savedGroup;
		}

		private Button NewResetButton(string name, CharacterLayoutKind kind)
		{
			Button button = new Button
			{
				Name = name,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(70), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Anchor = AnchorStyles.Right,
				Margin = new Padding(0, this.U(2), 0, this.U(2)),
				Enabled = false
			};
			button.Click += (sender, e) => this.Edit(row => this._owner.CharacterLayoutResetRequested?.Invoke(row.Title, kind));
			return button;
		}

		private Control BuildCloseRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "CharacterOtherButtons",
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Anchor = AnchorStyles.Right,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.CloseButton = new Button
			{
				Name = "CharacterOtherCloseButton",
				DialogResult = DialogResult.Cancel,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(84), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Margin = Padding.Empty
			};
			// Shown modally, the button's DialogResult ends the window; shown modeless (the settings window's Characters page, so that
			// another character's "Other…" button stays usable) a DialogResult does not close it
			this.CloseButton.Click += (sender, e) =>
			{
				if (!this.Modal)
				{
					this.Close();
				}
			};
			row.Controls.Add(this.CloseButton);
			this.CancelButton = this.CloseButton;
			return row;
		}

		// The texts of the window in the language of the settings window, and the tooltips (each ends in "Default: ...")
		private void ApplyTexts()
		{
			this.UpdateTitle();
			this._modeLabel.Text = this.T("CharacterPreviewModePanel", "Preview mode");
			this.PreviewGlobalRadio.Text = this.T("PreviewModeGlobal", "Global");
			this.PreviewPlainRadio.Text = this.T("PreviewModePlain", "Plain preview");
			this.PreviewLiveRadio.Text = this.T("PreviewModeLive", "Live");
			foreach (SegmentedButton radio in new[] { this.PreviewGlobalRadio, this.PreviewPlainRadio, this.PreviewLiveRadio })
			{
				radio.AdjustSize();
			}

			string modeTip = this.T("CharacterPreviewModePanel.ToolTip",
				"How this character's preview looks: as the global setting says, a plain color in place of the picture, or the live picture. Default: Global");
			foreach (Control control in new Control[] { this._modeLabel, this.PreviewGlobalRadio, this.PreviewPlainRadio, this.PreviewLiveRadio })
			{
				this._toolTip.SetToolTip(control, modeTip);
			}

			this.SetOverrideTexts(this.PlainColorCheckBox, "Plain-preview color",
				"Tick to give this character its own color for a plain preview; unticked it uses the global one. Default: no override", this.PlainColorSwatch);
			this.SetOverrideTexts(this.PreventPreviewImageCheckBox, "Overwrite image",
				"Tick to give this character its own image for an overwritten preview, or none (Remove) so it shows the color; unticked it uses the global one. Default: no override",
				this.PreventPreviewImageButton, this.PreventPreviewImageClearButton);
			this.PreventPreviewImageButton.Text = this.T("CharacterPreventPreviewImageButton", "Choose…");
			this.PreventPreviewImageClearButton.Text = this.T("CharacterPreventPreviewImageClearButton", "Remove");
			this.UpdatePreventPreviewImageRow();
			this.SetOverrideTexts(this.HighlightColorCheckBox, "Highlight color",
				"Tick to give this character its own color for the border shown while its client is in front; unticked it uses the global one. Default: no override", this.HighlightColorSwatch);
			this.SetOverrideTexts(this.SizeCheckBox, "Preview size",
				"Tick to give this character's preview its own width and height; unticked it uses the global size. Default: no override", this.SizeWidthNumeric, this.SizeHeightNumeric);
			this.SetOverrideTexts(this.ZoomAnchorCheckBox, "Zoom anchor",
				"Tick to give this character's preview its own zoom anchor; unticked it uses the global one. Default: no override", this.ZoomAnchorPicker);
			this.SetOverrideTexts(this.CoreMaskCheckBox, "Core mask",
				"Tick to give this character's client its own CPU cores (needs Enforce Core Affinity on); unticked it uses the default mask. It is applied when the client opens or a profile is switched to. Default: no override", this.CoreMaskPicker);
			this.CoreMaskHintLabel.Text = this.T("CharacterCoreMaskHintLabel", "Applies to EVE clients only.");
			this.SetOverrideTexts(this.GameLogOptOutCheckBox, "Don't read this character's game log",
				"Tick to leave this character out of the game log, in every profile: its log files are not read, and its preview shows no marker and no system name from the log. Default: Off");
			this.OwnValueHeaderLabel.Text = this.T("OtherOwnValueHeader", "Own value");

			this._savedGroup.Text = this.T("OtherSavedGroup", "Saved places");
			this.ResetPreviewPositionButton.Text = this.T("OtherResetButton", "Reset");
			this.ResetWindowLayoutButton.Text = this.T("OtherResetButton", "Reset");
			this._toolTip.SetToolTip(this.ResetPreviewPositionButton, this.T("CharacterResetPreviewButton.ToolTip",
				"Removes only this character's saved preview position; its preview goes back to the default place the next time it appears. Default: none saved"));
			this._toolTip.SetToolTip(this.ResetWindowLayoutButton, this.T("CharacterResetWindowButton.ToolTip",
				"Removes only this character's saved client window position and size. Default: none saved"));
			this.ResetHintLabel.Text = this.T("OtherResetHintLabel", "Close the client first to reset.");
			this.CloseButton.Text = LocalizationExtensions.GetString("MainForm.DialogCloseButton", "Close");
			this.ApplyApplicationTexts();
			this.UpdateSavedTexts();
		}

		private void UpdateTitle()
		{
			this.Text = LocalizationExtensions.Format(this.T("OtherTitle", "Other settings of {0}"), "Other settings of {0}", this._row?.Label ?? this._characterTitle);
		}

		// A window shown beside the settings window (not modal) is centred on it; WinForms centres only modal forms on CenterParent. Run
		// base.OnLoad first so WinForms finishes initial load and auto-scaling before CenterToParent moves the window onto the monitor (so
		// WM_DPICHANGED fires on a loaded form, as modal CenterParent does). The screen keeps it on screen
		protected override void OnLoad(EventArgs e)
		{
			base.OnLoad(e);
			if (!this.Modal && (this.Owner != null) && (this.StartPosition == FormStartPosition.CenterParent))
			{
				this.CenterToParent();
			}
		}

		private string T(string key, string fallback)
		{
			return this._owner.CharactersText(key, fallback);
		}

		// A check box with its text and tooltip; the tooltip is also the one of the value controls it switches on
		private void SetOverrideTexts(CheckBox box, string defaultText, string defaultTip, params Control[] values)
		{
			box.Text = this.T(box.Name, defaultText);
			string tip = this.T(box.Name + ".ToolTip", defaultTip);
			this._toolTip.SetToolTip(box, tip);
			foreach (Control value in values)
			{
				if (value is ColorSwatch swatch)
				{
					swatch.ToolTipText = tip;
				}
				else
				{
					this._toolTip.SetToolTip(value, tip);
				}
			}
		}

		// "Preview position: saved" / "none saved", from the row's flags
		private void UpdateSavedTexts()
		{
			CharacterDetails details = this._row?.Details ?? new CharacterDetails();
			string saved = this.T("OtherSaved", "saved");
			string none = this.T("OtherNotSaved", "none saved");
			this.PreviewPositionLabel.Text = LocalizationExtensions.Format(this.T("OtherPreviewPositionLabel", "Preview position: {0}"), "Preview position: {0}", details.HasSavedPreviewPosition ? saved : none);
			this.WindowLayoutLabel.Text = LocalizationExtensions.Format(this.T("OtherWindowLayoutLabel", "Client window position and size: {0}"), "Client window position and size: {0}", details.HasSavedWindowLayout ? saved : none);
		}

		// The saved places card as large as its table and its inner padding and title need; again when the hint shows or goes
		private void SizeSavedCard()
		{
			TableLayoutPanel table = (TableLayoutPanel)this._savedGroup.Controls[0];
			Rectangle inner = this._savedGroup.DisplayRectangle;
			table.Location = inner.Location;
			Size need = table.GetPreferredSize(Size.Empty);
			int pad = inner.Left;
			// As wide as the window's content, like the other cards (ContentWidthBeside), and wider only when its own table needs it
			int rowsWidth = this.ContentWidthBeside(this._savedGroup);
			this._savedGroup.Size = new Size(Math.Max(need.Width + 2 * pad, rowsWidth), inner.Top + need.Height + pad);
		}

		// The core mask picker as high as its cores need, up to four rows (then it scrolls): a picker taller than its cores shows an
		// empty scroll bar track, a dark stub in the dark look. Run after the font is set
		private void SizeCoreMaskPicker()
		{
			this.FitCoreMaskPicker(this.CoreMaskPicker, 300);
		}

		// Keep the self-sizing picker, overrides table, and application/saved cards synced to current contents on every layout pass,
		// so any scaling pass (whether through Form.Scale or child scaling) leaves cards and dialog single-scaled
		protected override void OnLayout(LayoutEventArgs levent)
		{
			if (!this._layingOutCards && this.CoreMaskPicker != null && this._overrides != null && this._content != null && this._savedGroup != null)
			{
				this._layingOutCards = true;
				try
				{
					this.CoreMaskPicker.PerformLayout();
					this.CoreMaskPicker.Parent?.PerformLayout();
					Size overridesPreferred = this._overrides.GetPreferredSize(Size.Empty);
					if (this._overrides.Size != overridesPreferred)
					{
						this._overrides.Size = overridesPreferred;
					}

					this._overrides.PerformLayout();
					this._content.PerformLayout();
					this.SizeApplicationCard();
					this.SizeSavedCard();
					this._content.PerformLayout();
				}
				finally
				{
					this._layingOutCards = false;
				}
			}

			base.OnLayout(levent);
		}

		// Typed size numbers are taken whichever way the window closes: Esc and the title bar's X skip the validation that Close
		// causes, and a typed text reaches ValueChanged (and the presenter) only when it is taken in, which reading Value does. So
		// is an application row's typed entry text (CharacterOtherForm.Application.cs)
		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			this.TakeTypedApplicationTexts();
			this.TakeTypedSizes();
			base.OnFormClosing(e);
		}

		// Also run before the window is closed for another character's (MainForm.ShowCharacterOther)
		internal void TakeTypedSizes()
		{
			if (this._row != null)
			{
				_ = this.SizeWidthNumeric.Value;
				_ = this.SizeHeightNumeric.Value;
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._toolTip.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
