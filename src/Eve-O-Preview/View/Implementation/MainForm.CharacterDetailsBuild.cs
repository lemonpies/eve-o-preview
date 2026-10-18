using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Characters" page, part 4: the controls of the detail panel (see MainForm.CharacterDetails.cs), created once, the
	// first time the page is shown with the Advanced switch on. Two columns under the grid: the preview and the colours, size
	// and CPU boost on the left, the zoom anchor and the core mask on the right.
	public partial class MainForm
	{
		// The height of the panel in logical pixels: the taller column (the zoom anchor and the core mask) and the group's title
		private const int CharacterDetailsHeight = 154;
		// The widest the left column of the panel is in logical pixels
		private const int CharacterDetailsLeftWidth = 292;

		private void BuildCharacterDetails()
		{
			int u(int logical) => this.LogicalToDeviceUnits(logical);

			this._characterDetailsGroup = new GroupBox
			{
				Name = "CharacterDetailsGroupBox",
				Dock = DockStyle.Bottom,
				Height = u(MainForm.CharacterDetailsHeight),
				Padding = new Padding(u(6), u(2), u(6), u(2)),
				Margin = new Padding(2, 2, 2, 0)
			};
			this._characterDetailsGroup.SuspendLayout();

			FlowLayoutPanel left = this.NewDetailsColumn("CharacterDetailsLeftPanel");
			left.Dock = DockStyle.Left;
			left.Width = u(MainForm.CharacterDetailsLeftWidth);
			left.TabIndex = 0;
			FlowLayoutPanel right = this.NewDetailsColumn("CharacterDetailsRightPanel");
			right.Dock = DockStyle.Fill;
			// The left column first in the tab order, though the Fill panel is added first (it docks last)
			right.TabIndex = 1;

			// --- Preview mode: global, a plain colour, or live ---
			FlowLayoutPanel modeRow = this.NewDetailsRow("CharacterPreviewModePanel");
			Label modeLabel = new Label { Name = "CharacterPreviewModeLabel", AutoSize = true, Margin = new Padding(0, u(4), u(6), 0) };
			this.CharacterPreviewGlobalRadio = this.NewPreviewModeRadio("CharacterPreviewGlobalRadio", CharacterPreviewMode.Global);
			this.CharacterPreviewPlainRadio = this.NewPreviewModeRadio("CharacterPreviewPlainRadio", CharacterPreviewMode.PlainColor);
			this.CharacterPreviewLiveRadio = this.NewPreviewModeRadio("CharacterPreviewLiveRadio", CharacterPreviewMode.Live);
			this.CharacterPreviewGlobalRadio.Checked = true;
			modeRow.Controls.AddRange(new Control[] { modeLabel, this.CharacterPreviewGlobalRadio, this.CharacterPreviewPlainRadio, this.CharacterPreviewLiveRadio });
			this.CharacterPreviewModePanel = modeRow;
			// The search focuses the panel (its registry entry is the panel); the focus goes on to the radio that is checked
			modeRow.GotFocus += (s, e) => (new[] { this.CharacterPreviewGlobalRadio, this.CharacterPreviewPlainRadio, this.CharacterPreviewLiveRadio }).First(radio => radio.Checked).Select();
			left.Controls.Add(modeRow);

			// --- The two colours: a check box (the entry) and a swatch ---
			this.CharacterPlainColorCheckBox = this.NewDetailsCheckBox("CharacterPlainColorCheckBox");
			this.CharacterPlainColorSwatch = this.NewDetailsSwatch("CharacterPlainColorSwatch");
			this.WireCharacterColorOverride(this.CharacterPlainColorCheckBox, this.CharacterPlainColorSwatch, CharacterOverride.PlainColor,
				(row, color) =>
				{
					row.Details.PlainColor = color;
					this.CharacterPlainColorChanged?.Invoke(row.Title, color);
				});
			this.AddDetailsRow(left, this.CharacterPlainColorCheckBox, this.CharacterPlainColorSwatch);

			this.CharacterHighlightColorCheckBox = this.NewDetailsCheckBox("CharacterHighlightColorCheckBox");
			this.CharacterHighlightColorSwatch = this.NewDetailsSwatch("CharacterHighlightColorSwatch");
			this.WireCharacterColorOverride(this.CharacterHighlightColorCheckBox, this.CharacterHighlightColorSwatch, CharacterOverride.HighlightColor,
				(row, color) =>
				{
					row.Details.HighlightColor = color;
					this.CharacterHighlightColorChanged?.Invoke(row.Title, color);
				});
			this.AddDetailsRow(left, this.CharacterHighlightColorCheckBox, this.CharacterHighlightColorSwatch);

			// --- Preview size: width x height ---
			this.CharacterSizeCheckBox = this.NewDetailsCheckBox("CharacterSizeCheckBox");
			this.CharacterSizeWidthNumeric = this.NewDetailsNumeric("CharacterSizeWidthNumeric");
			this.CharacterSizeHeightNumeric = this.NewDetailsNumeric("CharacterSizeHeightNumeric");
			this.CharacterSizeWidthNumeric.AccessibleName = "Preview width of this character";
			this.CharacterSizeHeightNumeric.AccessibleName = "Preview height of this character";
			Label times = new Label { Name = "CharacterSizeTimesLabel", Text = "×", AutoSize = true, Margin = new Padding(0, u(4), u(4), 0) };
			this.CharacterSizeCheckBox.CheckedChanged += (s, e) =>
			{
				bool on = this.CharacterSizeCheckBox.Checked;
				this.CharacterSizeWidthNumeric.Enabled = this.CharacterSizeHeightNumeric.Enabled = on && (this._characterDetailsRow != null);
				this.ReportCharacterOverrideSwitch(this.CharacterSizeCheckBox, CharacterOverride.PreviewSize, row =>
				{
					row.Details.PreviewSize = null;
					this.CharacterPreviewSizeChanged?.Invoke(row.Title, null);
				});
			};
			this.CharacterSizeWidthNumeric.ValueChanged += (s, e) => this.ReportCharacterSize();
			this.CharacterSizeHeightNumeric.ValueChanged += (s, e) => this.ReportCharacterSize();
			this.AddDetailsRow(left, this.CharacterSizeCheckBox, this.CharacterSizeWidthNumeric, times, this.CharacterSizeHeightNumeric);

			// --- Always CPU boost: a plain setting of the title, no global value to follow ---
			this.CharacterAlwaysCpuCheckBox = this.NewDetailsCheckBox("CharacterAlwaysCpuCheckBox");
			this.CharacterAlwaysCpuCheckBox.CheckedChanged += (s, e) => this.CharacterDetailEdit(row =>
			{
				row.Details.AlwaysCpu = this.CharacterAlwaysCpuCheckBox.Checked;
				this.CharacterAlwaysCpuChanged?.Invoke(row.Title, row.Details.AlwaysCpu);
			});
			this.AddDetailsRow(left, this.CharacterAlwaysCpuCheckBox);

			// --- Zoom anchor: a check box and the 3 x 3 picker ---
			this.CharacterZoomAnchorCheckBox = this.NewDetailsCheckBox("CharacterZoomAnchorCheckBox");
			this.CharacterZoomAnchorCheckBox.Margin = new Padding(0, u(20), u(6), 0);
			this.CharacterZoomAnchorPicker = new AnchorPicker
			{
				Name = "CharacterZoomAnchorPicker",
				Size = new Size(u(54), u(54)),
				Margin = new Padding(0, 0, 0, u(2)),
				Enabled = false,
				AccessibleName = "Zoom anchor of this character"
			};
			this.CharacterZoomAnchorCheckBox.CheckedChanged += (s, e) =>
			{
				this.CharacterZoomAnchorPicker.Enabled = this.CharacterZoomAnchorCheckBox.Checked && (this._characterDetailsRow != null);
				this.ReportCharacterOverrideSwitch(this.CharacterZoomAnchorCheckBox, CharacterOverride.ZoomAnchor, row =>
				{
					row.Details.ZoomAnchor = null;
					this.CharacterZoomAnchorChanged?.Invoke(row.Title, null);
				});
			};
			this.CharacterZoomAnchorPicker.ValueChanged += (s, e) => this.ReportCharacterZoomAnchor();

			// --- Core mask: a check box beside the anchor's, and the picker under both (its "All cores" is the empty text, never
			// a mask of zeros) ---
			this.CharacterCoreMaskCheckBox = this.NewDetailsCheckBox("CharacterCoreMaskCheckBox");
			this.CharacterCoreMaskCheckBox.Margin = new Padding(u(14), u(20), u(6), 0);
			// Why the core mask is greyed for another program's window (plan 3.11 rule 4): a disabled control shows no tooltip
			this.CharacterCoreMaskHintLabel = new Label
			{
				Name = "CharacterCoreMaskHintLabel",
				AutoSize = false,
				Size = new Size(u(112), u(16)),
				AutoEllipsis = true,
				Margin = new Padding(0, u(22), 0, 0),
				ForeColor = SystemColors.GrayText,
				Visible = false
			};
			this.AddDetailsRow(right, this.CharacterZoomAnchorCheckBox, this.CharacterZoomAnchorPicker, this.CharacterCoreMaskCheckBox, this.CharacterCoreMaskHintLabel);
			this.CharacterCoreMaskPicker = new CoreMaskPicker
			{
				Name = "CharacterCoreMaskPicker",
				Margin = Padding.Empty,
				Enabled = false
			};
			this.CharacterCoreMaskPicker.Size = new Size(u(244), u(72));
			this.CharacterCoreMaskCheckBox.CheckedChanged += (s, e) =>
			{
				this.CharacterCoreMaskPicker.Enabled = this.CharacterCoreMaskCheckBox.Checked && (this._characterDetailsRow != null);
				this.ReportCharacterOverrideSwitch(this.CharacterCoreMaskCheckBox, CharacterOverride.CoreMask, row =>
				{
					row.Details.CoreMask = null;
					this.CharacterCoreMaskChanged?.Invoke(row.Title, null);
				});
			};
			this.CharacterCoreMaskPicker.ValueChanged += (s, e) =>
			{
				if (!this.CharacterCoreMaskPicker.CoreCheckBoxes.Any(box => box.Checked))
				{
					// No core ticked is not a mask: back to "All cores", as the default mask's picker does
					this.CharacterCoreMaskPicker.Value = string.Empty;
				}

				this.ReportCharacterCoreMask();
			};
			right.Controls.Add(this.CharacterCoreMaskPicker);

			this._characterDetailsGroup.Controls.Add(right);
			this._characterDetailsGroup.Controls.Add(left);
			this._characterDetailsGroup.ResumeLayout(true);

			this._charactersPanel.Controls.Add(this._characterDetailsGroup);
			this._characterDetailsGroup.SendToBack();

			this.RefreshCharacterDetailsTexts();
			if (MainForm.NeedsDarkThemeFallback())
			{
				if (this.IsEffectiveDarkTheme())
				{
					this.ApplyDarkFallbackTheme(this._characterDetailsGroup);
				}
				else
				{
					this.ApplyLightFallbackTheme(this._characterDetailsGroup);
				}
			}
		}

		private FlowLayoutPanel NewDetailsColumn(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
		}

		private FlowLayoutPanel NewDetailsRow(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.LogicalToDeviceUnits(1))
			};
		}

		private void AddDetailsRow(FlowLayoutPanel column, params Control[] controls)
		{
			FlowLayoutPanel row = this.NewDetailsRow(null);
			row.Controls.AddRange(controls);
			column.Controls.Add(row);
		}

		private CheckBox NewDetailsCheckBox(string name)
		{
			return new CheckBox { Name = name, AutoSize = true, Margin = new Padding(0, this.LogicalToDeviceUnits(2), this.LogicalToDeviceUnits(6), 0) };
		}

		private ColorSwatch NewDetailsSwatch(string name)
		{
			return new ColorSwatch
			{
				Name = name,
				Size = new Size(this.LogicalToDeviceUnits(48), this.LogicalToDeviceUnits(20)),
				Margin = new Padding(0, this.LogicalToDeviceUnits(1), 0, 0),
				Enabled = false,
				AccessibleName = name
			};
		}

		private NumericUpDown NewDetailsNumeric(string name)
		{
			return new NumericUpDown
			{
				Name = name,
				Minimum = ThumbnailLimits.MinThumbnailDimension,
				Maximum = ThumbnailLimits.MaxThumbnailDimension,
				Increment = 1,
				Value = ThumbnailLimits.MinThumbnailDimension,
				Width = this.LogicalToDeviceUnits(64),
				Margin = new Padding(0, 0, this.LogicalToDeviceUnits(4), 0),
				Enabled = false
			};
		}

		private RadioButton NewPreviewModeRadio(string name, CharacterPreviewMode mode)
		{
			RadioButton radio = new RadioButton { Name = name, AutoSize = true, Margin = new Padding(0, this.LogicalToDeviceUnits(2), this.LogicalToDeviceUnits(4), 0) };
			radio.CheckedChanged += (s, e) =>
			{
				if (radio.Checked)
				{
					this.CharacterDetailEdit(row =>
					{
						row.Details.PreviewMode = mode;
						this.CharacterPreviewModeChanged?.Invoke(row.Title, mode);
					});
				}
			};
			return radio;
		}

		// An override's check box was ticked or cleared. Ticked, the presenter writes the entry from the global value that applies
		// now (the panel's copy of it is as old as the last push); cleared, the entry goes (the view's row follows at the push)
		private void ReportCharacterOverrideSwitch(CheckBox box, CharacterOverride which, Action<CharacterRow> cleared)
		{
			this.CharacterDetailEdit(row =>
			{
				if (box.Checked)
				{
					this.CharacterOverrideSwitchedOn?.Invoke(row.Title, which);
				}
				else
				{
					cleared(row);
				}
			});
		}

		// The check box switches the entry on or off (ReportCharacterOverrideSwitch); the swatch reports a new colour while the
		// entry is on. A colour picked in a dialog that was opened before the profile changed is dropped: it was picked for a
		// row of the profile that was left (the same rule as for a number typed in the size boxes, CancelCharacterDetailsEdit)
		private void WireCharacterColorOverride(CheckBox box, ColorSwatch swatch, CharacterOverride which, Action<CharacterRow, Color?> report)
		{
			box.CheckedChanged += (s, e) =>
			{
				swatch.Enabled = box.Checked && (this._characterDetailsRow != null);
				this.ReportCharacterOverrideSwitch(box, which, row => report(row, null));
			};
			swatch.ColorPicking += (s, e) => this._characterColorPickEpoch = this._characterDetailsEpoch;
			swatch.ColorChanged += (s, e) =>
			{
				if (this._characterDetailsFilling > 0)
				{
					return;
				}

				bool profileChanged = (this._characterColorPickEpoch >= 0) && (this._characterColorPickEpoch != this._characterDetailsEpoch);
				this._characterColorPickEpoch = -1;
				if (profileChanged)
				{
					this.UpdateCharacterDetails();
				}
				else if (box.Checked)
				{
					this.CharacterDetailEdit(row => report(row, swatch.Value));
				}
			};
		}

		// The value controls report only while their override is on: they are greyed otherwise and change only when filled
		private void ReportCharacterSize()
		{
			if (!this.CharacterSizeCheckBox.Checked)
			{
				return;
			}

			this.CharacterDetailEdit(row =>
			{
				Size size = new Size((int)this.CharacterSizeWidthNumeric.Value, (int)this.CharacterSizeHeightNumeric.Value);
				row.Details.PreviewSize = size;
				this.CharacterPreviewSizeChanged?.Invoke(row.Title, size);
			});
		}

		private void ReportCharacterZoomAnchor()
		{
			if (!this.CharacterZoomAnchorCheckBox.Checked)
			{
				return;
			}

			this.CharacterDetailEdit(row =>
			{
				ViewZoomAnchor anchor = ViewZoomAnchorConverter.Convert(this.CharacterZoomAnchorPicker.Value);
				row.Details.ZoomAnchor = anchor;
				this.CharacterZoomAnchorChanged?.Invoke(row.Title, anchor);
			});
		}

		private void ReportCharacterCoreMask()
		{
			if (!this.CharacterCoreMaskCheckBox.Checked)
			{
				return;
			}

			this.CharacterDetailEdit(row =>
			{
				string mask = this.CharacterCoreMaskPicker.Value;
				row.Details.CoreMask = mask;
				this.CharacterCoreMaskChanged?.Invoke(row.Title, mask);
			});
		}

		// The texts of the panel in the window's language, and the tooltips (each ends in "Default: ..."). Also called when
		// the language changes
		private void RefreshCharacterDetailsTexts()
		{
			if (this._characterDetailsGroup == null)
			{
				return;
			}

			this._charactersToolTip ??= new ToolTip();
			string mode = this.CharactersText("CharacterPreviewModePanel", "Preview mode");
			this.CharacterDetailsControl("CharacterPreviewModeLabel").Text = mode;
			this.CharacterPreviewGlobalRadio.Text = this.CharactersText("PreviewModeGlobal", "Global");
			this.CharacterPreviewPlainRadio.Text = this.CharactersText("PreviewModePlain", "Plain color");
			this.CharacterPreviewLiveRadio.Text = this.CharactersText("PreviewModeLive", "Live");
			string modeTip = this.CharactersText("CharacterPreviewModePanel.ToolTip",
				"How this character's preview looks: as the global setting says, a plain color in place of the picture, or the live picture. Default: Global");
			foreach (Control control in new Control[] { this.CharacterDetailsControl("CharacterPreviewModeLabel"), this.CharacterPreviewGlobalRadio, this.CharacterPreviewPlainRadio, this.CharacterPreviewLiveRadio })
			{
				this._charactersToolTip.SetToolTip(control, modeTip);
			}

			this.SetDetailsOverrideTexts(this.CharacterPlainColorCheckBox, "Plain-preview color",
				"Tick to give this character its own color for a plain preview; unticked it uses the global one. Default: no override", this.CharacterPlainColorSwatch);
			this.SetDetailsOverrideTexts(this.CharacterHighlightColorCheckBox, "Highlight color",
				"Tick to give this character its own color for the border shown while its client is in front; unticked it uses the global one. Default: no override", this.CharacterHighlightColorSwatch);
			this.SetDetailsOverrideTexts(this.CharacterSizeCheckBox, "Preview size",
				"Tick to give this character's preview its own width and height; unticked it uses the global size. Default: no override", this.CharacterSizeWidthNumeric, this.CharacterSizeHeightNumeric);
			this.SetDetailsOverrideTexts(this.CharacterZoomAnchorCheckBox, "Zoom anchor",
				"Tick to give this character's preview its own zoom anchor; unticked it uses the global one. Default: no override", this.CharacterZoomAnchorPicker);
			this.SetDetailsOverrideTexts(this.CharacterCoreMaskCheckBox, "Core mask",
				"Tick to give this character's client its own CPU cores (needs Enforce Core Affinity on); unticked it uses the default mask. It is applied when the client opens or a profile is switched to. Default: no override", this.CharacterCoreMaskPicker);
			this.SetDetailsOverrideTexts(this.CharacterAlwaysCpuCheckBox, "Always CPU boost",
				"With the priority boost on, this client keeps its CPU boost even when it is not in front or next in the cycle. Default: Off");

			this.CharacterCoreMaskHintLabel.Text = this.CharactersText("CharacterCoreMaskHintLabel", "Applies to EVE clients only.");
			this.UpdateCharacterDetails();
		}

		private Control CharacterDetailsControl(string name)
		{
			return this._characterDetailsGroup.Controls.Find(name, true)[0];
		}

		// A check box with its text and tooltip; the tooltip is also the one of the value controls it switches on
		private void SetDetailsOverrideTexts(CheckBox box, string defaultText, string defaultTip, params Control[] values)
		{
			box.Text = this.CharactersText(box.Name, defaultText);
			string tip = this.CharactersText(box.Name + ".ToolTip", defaultTip);
			this._charactersToolTip.SetToolTip(box, tip);
			foreach (Control value in values)
			{
				if (value is ColorSwatch swatch)
				{
					swatch.ToolTipText = tip;
				}
				else
				{
					this._charactersToolTip.SetToolTip(value, tip);
				}
			}
		}
	}
}
