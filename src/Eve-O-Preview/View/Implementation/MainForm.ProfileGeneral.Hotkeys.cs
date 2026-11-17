using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "General" page, part 5: the Global hotkeys card (GlobalHotkeysGroupBox). Relocated from the
	// retired Hotkeys page: Minimize all clients, Refresh all clients, Hide all previews (toggle), Toggle
	// hotkeys, ContextualDisable, and CaretDisable.
	public partial class MainForm
	{
		private Label _minimizeAllLabel;
		private Label _refreshAllLabel;
		private Label _hideAllPreviewsLabel;
		private Label _toggleHotkeysLabel;
		private FlowLayoutPanel _globalHotkeysFlow;
		private FlowLayoutPanel _minimizeRow;
		private FlowLayoutPanel _refreshRow;
		private FlowLayoutPanel _hideRow;
		private FlowLayoutPanel _toggleRow;
		// the width of a line of a row (0: the rows are not stacked). While it is set, a label takes the whole line, so its box and
		// Keys… button wrap under it, in all four rows alike
		private int _globalHotkeysStackedLineWidth;

		private void BuildGlobalHotkeysCard(FlowLayoutPanel column = null)
		{
			this.GlobalHotkeysGroupBox = this.CreateGroupBox(
				"GlobalHotkeysGroupBox", "Global hotkeys", new Padding(2, 0, 2, 1));

			this._globalHotkeysFlow = this.CreateGroupFlow();
			this._globalHotkeysFlow.Name = "GlobalHotkeysFlowPanel";

			FlowLayoutPanel CreateHotkeyRow(string name, Label label, HotkeyInputControl box, Button keysButton)
			{
				FlowLayoutPanel row = new FlowLayoutPanel
				{
					Name = name,
					FlowDirection = FlowDirection.LeftToRight,
					WrapContents = true,
					AutoSize = true,
					AutoSizeMode = AutoSizeMode.GrowAndShrink,
					Margin = new Padding(2, 0, 2, 0),
					Padding = new Padding(0)
				};
				row.Controls.Add(label);
				row.Controls.Add(box);
				row.Controls.Add(keysButton);
				return row;
			}

			void HookHotkeyLabel(Label label)
			{
				label.TextChanged += (s, e) => this.UpdateGlobalHotkeyLabelWidth(label);
			}

			this._minimizeAllLabel = new Label
			{
				Name = "MinimizeAllLabel",
				Text = this.ProfileGeneralText("MinimizeAllLabel", "Minimize all clients:"),
				AutoSize = true,
				Margin = new Padding(0, 4, 4, 0)
			};
			HookHotkeyLabel(this._minimizeAllLabel);

			this._minimizeAllControl = new HotkeyInputControl { Name = "MinimizeAllControl", Margin = new Padding(0, 0, 4, 0) };
			this._minimizeAllControl.HotkeyChanged += (s, e) =>
			{
				if (!this._suppressEvents && !this._suppressCycleEvents)
				{
					this.MinimizeAllHotkeyChanged?.Invoke(this._minimizeAllControl.Hotkey);
				}
			};
			Button minimizeKeysButton = this.CreateHotkeyListButton(ViewHotkeyList.MinimizeAll, this._minimizeAllControl);
			minimizeKeysButton.Margin = new Padding(0);
			this._minimizeRow = CreateHotkeyRow("MinimizeRow", this._minimizeAllLabel, this._minimizeAllControl, minimizeKeysButton);

			this._refreshAllLabel = new Label
			{
				Name = "RefreshAllLabel",
				Text = this.ProfileGeneralText("RefreshAllLabel", "Refresh all clients:"),
				AutoSize = true,
				Margin = new Padding(0, 4, 4, 0)
			};
			HookHotkeyLabel(this._refreshAllLabel);

			this._refreshAllControl = new HotkeyInputControl { Name = "RefreshAllControl", Margin = new Padding(0, 0, 4, 0) };
			this._refreshAllControl.HotkeyChanged += (s, e) =>
			{
				if (!this._suppressEvents && !this._suppressCycleEvents)
				{
					this.RefreshAllHotkeyChanged?.Invoke(this._refreshAllControl.Hotkey);
				}
			};
			Button refreshKeysButton = this.CreateHotkeyListButton(ViewHotkeyList.RefreshAll, this._refreshAllControl);
			refreshKeysButton.Margin = new Padding(0);
			this._refreshRow = CreateHotkeyRow("RefreshRow", this._refreshAllLabel, this._refreshAllControl, refreshKeysButton);

			this._hideAllPreviewsLabel = new Label
			{
				Name = "HideAllPreviewsLabel",
				Text = this.ProfileGeneralText("HideAllPreviewsLabel", "Hide all previews (toggle):"),
				AutoSize = true,
				Margin = new Padding(0, 4, 4, 0)
			};
			HookHotkeyLabel(this._hideAllPreviewsLabel);

			this._hideAllPreviewsControl = new HotkeyInputControl { Name = "HideAllPreviewsControl", Margin = new Padding(0, 0, 4, 0) };
			this._hideAllPreviewsControl.HotkeyChanged += (s, e) =>
			{
				if (!this._suppressEvents && !this._suppressCycleEvents)
				{
					this.HideAllPreviewsHotkeyChanged?.Invoke(this._hideAllPreviewsControl.Hotkey);
				}
			};
			Button hideKeysButton = this.CreateHotkeyListButton(ViewHotkeyList.HideAllPreviews, this._hideAllPreviewsControl);
			hideKeysButton.Margin = new Padding(0);
			this._hideRow = CreateHotkeyRow("HideRow", this._hideAllPreviewsLabel, this._hideAllPreviewsControl, hideKeysButton);

			this._toggleHotkeysLabel = new Label
			{
				Name = "ToggleHotkeysLabel",
				Text = this.ProfileGeneralText("ToggleHotkeysLabel", "Toggle hotkeys:"),
				AutoSize = true,
				Margin = new Padding(0, 4, 4, 0)
			};
			HookHotkeyLabel(this._toggleHotkeysLabel);

			this._toggleHotkeysControl = new HotkeyInputControl
			{
				Name = "ToggleHotkeysControl",
				HintPrefix = MainForm.ToggleHotkeysToolTipText,
				Margin = new Padding(0, 0, 4, 0)
			};
			this._toggleHotkeysControl.HotkeyChanged += (s, e) =>
			{
				if (!this._suppressEvents && !this._suppressCycleEvents)
				{
					this.ToggleHotkeysHotkeyChanged?.Invoke(this._toggleHotkeysControl.Hotkey);
				}
			};
			Button toggleKeysButton = this.CreateHotkeyListButton(ViewHotkeyList.ToggleHotkeys, this._toggleHotkeysControl);
			toggleKeysButton.Margin = new Padding(0);
			this._toggleRow = CreateHotkeyRow("ToggleRow", this._toggleHotkeysLabel, this._toggleHotkeysControl, toggleKeysButton);

			this._contextualDisableCheckBox = new CheckBox
			{
				Name = "ContextualDisableCheckBox",
				Text = this.ProfileGeneralText("ContextualDisableCheckBox", "Hotkeys are disabled when using other application than Eve and Eve-O-Preview"),
				AutoSize = true,
				Margin = new Padding(2, 0, 2, 0)
			};

			this._caretDisableCheckBox = new CheckBox
			{
				Name = "CaretDisableCheckBox",
				Text = this.ProfileGeneralText("CaretDisableCheckBox", "Hotkeys are disabled when typing is detected in supported text editors and browsers."),
				AutoSize = true,
				Margin = new Padding(2, 0, 2, 0)
			};

			EventHandler hotkeysOffChanged = (sender, e) =>
			{
				if (!this._suppressEvents && !this._suppressCycleEvents)
				{
					this.HotkeysOffSettingsChanged?.Invoke(this._caretDisableCheckBox.Checked, this._contextualDisableCheckBox.Checked);
				}
			};
			this._contextualDisableCheckBox.CheckedChanged += hotkeysOffChanged;
			this._caretDisableCheckBox.CheckedChanged += hotkeysOffChanged;

			this._globalHotkeysFlow.Controls.Add(this._minimizeRow);
			this._globalHotkeysFlow.Controls.Add(this._refreshRow);
			this._globalHotkeysFlow.Controls.Add(this._hideRow);
			this._globalHotkeysFlow.Controls.Add(this._toggleRow);
			this._globalHotkeysFlow.Controls.Add(this._contextualDisableCheckBox);
			this._globalHotkeysFlow.Controls.Add(this._caretDisableCheckBox);

			this.GlobalHotkeysGroupBox.Controls.Add(this._globalHotkeysFlow);
			if (column != null)
			{
				column.Controls.Add(this.GlobalHotkeysGroupBox);
			}
		}

		private void UpdateGlobalHotkeyLabelWidth(Label label)
		{
			if (label == null)
			{
				return;
			}

			Size text = TextRenderer.MeasureText(label.Text, label.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
			int needed = text.Width + this.LogicalToDeviceUnits(6);
			// The width the text needs, never the widest it has had: a longer text of another language would otherwise leave the label
			// (the row that wraps around it) wide after the change back
			label.AutoSize = false;
			label.Size = new Size(this._globalHotkeysStackedLineWidth > 0 ? Math.Max(needed, this._globalHotkeysStackedLineWidth - label.Margin.Horizontal) : needed, text.Height + this.LogicalToDeviceUnits(2));
		}

		private void UpdateGlobalHotkeysCardLayout(int contentW)
		{
			if (this.GlobalHotkeysGroupBox == null || this._globalHotkeysFlow == null)
			{
				return;
			}

			int boxHeight = this.LogicalToDeviceUnits(23);
			int minKeysWidth = this.LogicalToDeviceUnits(56);
			int boxWidth = this.LogicalToDeviceUnits(80);

			void LayoutRow(FlowLayoutPanel row, HotkeyInputControl box, ViewHotkeyList list)
			{
				if (row == null || box == null)
				{
					return;
				}

				// The card text's width, and the little the label's floor (UpdateGlobalHotkeyLabelWidth) adds to the English label, so the
				// rows of a language that fits still fit on one line
				row.MaximumSize = new Size(contentW + this.LogicalToDeviceUnits(6), 0);

				if (this._hotkeyListButtons.TryGetValue(list, out Button keys))
				{
					int keysWidth = Math.Max(minKeysWidth, keys.GetPreferredSize(Size.Empty).Width);
					keys.Size = new Size(keysWidth, boxHeight);
					box.Size = new Size(boxWidth, boxHeight);
				}
				else
				{
					box.Size = new Size(boxWidth, boxHeight);
				}
			}

			// Not stacked while the labels are measured at the width of their texts; decided below, once the rows' widths are known
			this._globalHotkeysStackedLineWidth = 0;
			// Each time, so the labels' size is the text's and the font's of now, whatever the window showed before (a language change)
			this.UpdateGlobalHotkeyLabelWidth(this._minimizeAllLabel);
			this.UpdateGlobalHotkeyLabelWidth(this._refreshAllLabel);
			this.UpdateGlobalHotkeyLabelWidth(this._hideAllPreviewsLabel);
			this.UpdateGlobalHotkeyLabelWidth(this._toggleHotkeysLabel);
			LayoutRow(this._minimizeRow, this._minimizeAllControl, ViewHotkeyList.MinimizeAll);
			LayoutRow(this._refreshRow, this._refreshAllControl, ViewHotkeyList.RefreshAll);
			LayoutRow(this._hideRow, this._hideAllPreviewsControl, ViewHotkeyList.HideAllPreviews);
			LayoutRow(this._toggleRow, this._toggleHotkeysControl, ViewHotkeyList.ToggleHotkeys);

			// the four labels are as wide as the widest, so the key boxes and the Keys… buttons stand in two columns; when the widest
			// row would then be wider than the card's text, every row stacks: its label takes the whole line, so its box and Keys…
			// button wrap under it at the card's left edge, in all four rows alike. A label at the width of its own text would let the
			// rows that still fit stay on one line and the others wrap, and the boxes would stand in three places
			Label[] labels = { this._minimizeAllLabel, this._refreshAllLabel, this._hideAllPreviewsLabel, this._toggleHotkeysLabel };
			FlowLayoutPanel[] rows = { this._minimizeRow, this._refreshRow, this._hideRow, this._toggleRow };
			if (labels.All(label => label != null) && rows.All(row => row != null))
			{
				int common = labels.Max(label => label.Width);
				int widest = rows.Max(row => common - row.Controls[0].Width + row.Controls.Cast<Control>().Sum(child => child.Width + child.Margin.Horizontal));
				int lineWidth = contentW + this.LogicalToDeviceUnits(6);
				this._globalHotkeysStackedLineWidth = widest <= lineWidth ? 0 : lineWidth;
				foreach (Label label in labels)
				{
					label.Width = this._globalHotkeysStackedLineWidth > 0 ? Math.Max(common, lineWidth - label.Margin.Horizontal) : common;
				}
			}

			this.UpdateMultilineCheckBox(this._contextualDisableCheckBox, contentW);
			this.UpdateMultilineCheckBox(this._caretDisableCheckBox, contentW);
		}

		private void SetGlobalHotkeysToolTips()
		{
			if (this._profileGeneralToolTip == null)
			{
				return;
			}

			if (this._contextualDisableCheckBox != null)
			{
				this._profileGeneralToolTip.SetToolTip(this._contextualDisableCheckBox, this.ProfileGeneralText(
					"ContextualDisableCheckBox.ToolTip", MainForm.ContextualDisableToolTipText));
			}

			if (this._caretDisableCheckBox != null)
			{
				this._profileGeneralToolTip.SetToolTip(this._caretDisableCheckBox, this.ProfileGeneralText(
					"CaretDisableCheckBox.ToolTip", MainForm.CaretDisableToolTipText));
			}

			if (this._toggleHotkeysControl != null)
			{
				this._toggleHotkeysControl.HintPrefix = this.ProfileGeneralText(
					"ToggleHotkeysInputControl.ToolTip", MainForm.ToggleHotkeysToolTipText);
			}
		}
	}
}
