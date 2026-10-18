using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private Button SetupWizardButton;
		private Button ImportCharactersButton;
		private GroupBox WindowGroupBox;
		private GroupBox SwitchingGroupBox;
		private GroupBox PreviewsGroupBox;
		private GroupBox OtherGroupBox;
		private ToolTip _startPageToolTip;

		private void InitStartPage()
		{
			if (this.GeneralTabPage == null)
			{
				return;
			}

			this.GeneralTabPage.Text = "Start";
			this.GeneralTabPage.AutoScroll = false;

			Panel generalPanel = this.GeneralTabPage.Controls["GeneralSettingsPanel"] as Panel;
			if (generalPanel == null)
			{
				generalPanel = new Panel
				{
					Name = "GeneralSettingsPanel",
					Dock = DockStyle.Fill,
					BorderStyle = BorderStyle.None,
					AutoScroll = false
				};
				this.GeneralTabPage.Controls.Add(generalPanel);
			}

			Label savedThemeLabel = generalPanel.Controls["ThemeLabel"] as Label;
			Label savedAnimLabel = generalPanel.Controls["animationStyleLabel"] as Label;
			Label savedCapLabel = generalPanel.Controls["captionBarStyleLabel"] as Label;

			generalPanel.SuspendLayout();
			generalPanel.Controls.Clear();

			this._startPageToolTip = new ToolTip();

			// --- Top Panel: Language, Icon, and Entry Buttons ---
			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "StartTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(26),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 0, 2, 0),
				Margin = new Padding(0)
			};

			if (this.LanguageLabel == null)
			{
				this.LanguageLabel = new Label { Name = "LanguageLabel" };
			}
			this.LanguageLabel.Text = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.LanguageLabel", "Language:");
			this.LanguageLabel.AutoSize = true;
			this.LanguageLabel.Margin = new Padding(2, 4, 2, 0);

			if (this.LanguageCombo == null)
			{
				this.LanguageCombo = new ComboBox { Name = "LanguageCombo" };
			}
			this.LanguageCombo.DropDownStyle = ComboBoxStyle.DropDownList;
			this.LanguageCombo.Width = this.LogicalToDeviceUnits(80);
			this.LanguageCombo.Margin = new Padding(2, 1, 16, 0);

			this.SetupWizardButton = new Button
			{
				Name = "SetupWizardButton",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.SetupWizardButton", "Setup wizard…"),
				Enabled = false,
				AutoSize = true,
				Height = this.LogicalToDeviceUnits(22),
				Margin = new Padding(4, 1, 4, 0)
			};

			this.ImportCharactersButton = new Button
			{
				Name = "ImportCharactersButton",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.ImportCharactersButton", "Import characters…"),
				Enabled = false,
				AutoSize = true,
				Height = this.LogicalToDeviceUnits(22),
				Margin = new Padding(2, 1, 4, 0)
			};

			topPanel.Controls.Add(this.LanguageLabel);
			topPanel.Controls.Add(this.LanguageCombo);
			topPanel.Controls.Add(this.SetupWizardButton);
			topPanel.Controls.Add(this.ImportCharactersButton);

			// Tooltips
			this._startPageToolTip.SetToolTip(this.SetupWizardButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.SetupWizardButton.ToolTip", "Open the setup wizard to configure basic settings"));
			this._startPageToolTip.SetToolTip(this.ImportCharactersButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.ImportCharactersButton.ToolTip", "Import character settings from EVE Online client data"));

			// --- Columns Panel (Left and Right) ---
			TableLayoutPanel columnsPanel = new TableLayoutPanel
			{
				Name = "StartColumnsPanel",
				Dock = DockStyle.Fill,
				ColumnCount = 2,
				RowCount = 1,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			columnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			columnsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
			columnsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

			// --- Left Column ---
			FlowLayoutPanel leftFlow = new FlowLayoutPanel
			{
				Name = "StartLeftFlowPanel",
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = false,
				AutoScroll = false,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Group 1: Window
			this.WindowGroupBox = new GroupBox
			{
				Name = "WindowGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.WindowGroupBox", "Window"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 0, 2, 0)
			};

			FlowLayoutPanel windowFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.MinimizeToTrayCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.MinimizeToTrayCheckBox.AutoSize = true;

			FlowLayoutPanel themeRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 0, 2, 0)
			};

			Label themeLabel = savedThemeLabel ?? new Label { Name = "ThemeLabel" };
			themeLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeLabel", "Theme:");
			themeLabel.AutoSize = true;
			themeLabel.Margin = new Padding(2, 3, 2, 0);

			if (this._themeComboBox == null)
			{
				this._themeComboBox = new ComboBox
				{
					Name = "ThemeComboBox",
					DropDownStyle = ComboBoxStyle.DropDownList,
					Width = this.LogicalToDeviceUnits(120),
					Margin = new Padding(2, 0, 2, 0)
				};
			}

			themeRow.Controls.Add(themeLabel);
			themeRow.Controls.Add(this._themeComboBox);

			windowFlow.Controls.Add(this.MinimizeToTrayCheckBox);
			windowFlow.Controls.Add(themeRow);
			this.WindowGroupBox.Controls.Add(windowFlow);

			// Group 2: Switching
			this.SwitchingGroupBox = new GroupBox
			{
				Name = "SwitchingGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.SwitchingGroupBox", "Switching"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 1, 2, 0)
			};

			FlowLayoutPanel switchingFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.MinimizeInactiveClientsCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.MinimizeInactiveClientsCheckBox.AutoSize = true;
			this.UnminimizeNextInCycleCheckBox.Margin = new Padding(12, 0, 2, 0);
			this.UnminimizeNextInCycleCheckBox.AutoSize = true;
			this.UseLazyMinimizeCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.UseLazyMinimizeCheckBox.AutoSize = true;
			this.HideActiveClientThumbnailCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.HideActiveClientThumbnailCheckBox.AutoSize = true;

			switchingFlow.Controls.Add(this.MinimizeInactiveClientsCheckBox);
			switchingFlow.Controls.Add(this.UnminimizeNextInCycleCheckBox);
			switchingFlow.Controls.Add(this.UseLazyMinimizeCheckBox);
			switchingFlow.Controls.Add(this.HideActiveClientThumbnailCheckBox);
			this.SwitchingGroupBox.Controls.Add(switchingFlow);

			// Advanced switch at bottom of right column
			FlowLayoutPanel advFlow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 0, 2, 0)
			};

			this._showAdvancedCheckBox = new CheckBox
			{
				Name = "ShowAdvancedCheckBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.ShowAdvancedCheckBox", "Show advanced options"),
				AutoSize = true,
				Margin = new Padding(2, 0, 2, 0)
			};
			this._showAdvancedCheckBox.CheckedChanged += (s, e) =>
			{
				if (this._suppressEvents)
				{
					return;
				}
				this.ShowAdvancedOptionsChanged?.Invoke(this._showAdvancedCheckBox.Checked);
				this.UpdateAdvancedOptionsUi();
			};

			this._startPageToolTip.SetToolTip(this._showAdvancedCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.ShowAdvancedCheckBox.ToolTip", "Show advanced settings across all pages"));

			this._advancedSettingsDiffLabel = new Label
			{
				Name = "AdvancedSettingsDiffLabel",
				Text = string.Empty,
				AutoSize = true,
				Visible = false,
				ForeColor = SystemColors.HotTrack,
				Margin = new Padding(16, 2, 2, 2)
			};

			advFlow.Controls.Add(this._showAdvancedCheckBox);
			advFlow.Controls.Add(this._advancedSettingsDiffLabel);

			// Animation, caption, GPU boost, and affinity rows in left column
			FlowLayoutPanel animRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				Margin = new Padding(2, 0, 2, 0)
			};
			Label animLabel = savedAnimLabel ?? new Label { Name = "animationStyleLabel" };
			animLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.animationStyleLabel", "Animation Style:");
			animLabel.AutoSize = true;
			animLabel.Margin = new Padding(2, 3, 2, 0);
			this.AnimationStyleCombo.Width = this.LogicalToDeviceUnits(120);
			this.AnimationStyleCombo.Margin = new Padding(2, 0, 2, 0);
			animRow.Controls.Add(animLabel);
			animRow.Controls.Add(this.AnimationStyleCombo);

			FlowLayoutPanel capRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				Margin = new Padding(2, 0, 2, 0)
			};
			Label capLabel = savedCapLabel ?? new Label { Name = "captionBarStyleLabel" };
			capLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.captionBarStyleLabel", "Caption Bar:");
			capLabel.AutoSize = true;
			capLabel.Margin = new Padding(2, 3, 2, 0);
			this.CaptionOnClientsStyleCombo.Width = this.LogicalToDeviceUnits(120);
			this.CaptionOnClientsStyleCombo.Margin = new Padding(2, 0, 2, 0);
			capRow.Controls.Add(capLabel);
			capRow.Controls.Add(this.CaptionOnClientsStyleCombo);

			this.PriorityBoostFrontGpuCheckBox.AutoSize = true;
			this.PriorityBoostFrontGpuCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.CoreAffinityCheckBox.AutoSize = true;
			this.CoreAffinityCheckBox.Margin = new Padding(2, 0, 2, 0);

			leftFlow.Controls.Add(this.WindowGroupBox);
			leftFlow.Controls.Add(this.SwitchingGroupBox);
			leftFlow.Controls.Add(animRow);
			leftFlow.Controls.Add(capRow);
			leftFlow.Controls.Add(this.PriorityBoostFrontGpuCheckBox);
			leftFlow.Controls.Add(this.CoreAffinityCheckBox);

			// --- Right Column ---
			FlowLayoutPanel rightFlow = new FlowLayoutPanel
			{
				Name = "StartRightFlowPanel",
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = false,
				AutoScroll = false,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			// Group 3: Previews and layouts
			this.PreviewsGroupBox = new GroupBox
			{
				Name = "PreviewsGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.PreviewsGroupBox", "Previews and layouts"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 0, 2, 0)
			};

			FlowLayoutPanel previewsFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.ShowThumbnailsAlwaysOnTopCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.ShowThumbnailsAlwaysOnTopCheckBox.AutoSize = true;
			this.HideThumbnailsOnLostFocusCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.HideThumbnailsOnLostFocusCheckBox.AutoSize = true;
			this.EnableClientLayoutTrackingCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.EnableClientLayoutTrackingCheckBox.AutoSize = true;
			this.EnablePerClientThumbnailsLayoutsCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.EnablePerClientThumbnailsLayoutsCheckBox.AutoSize = true;

			previewsFlow.Controls.Add(this.ShowThumbnailsAlwaysOnTopCheckBox);
			previewsFlow.Controls.Add(this.HideThumbnailsOnLostFocusCheckBox);
			previewsFlow.Controls.Add(this.EnableClientLayoutTrackingCheckBox);
			previewsFlow.Controls.Add(this.EnablePerClientThumbnailsLayoutsCheckBox);
			this.PreviewsGroupBox.Controls.Add(previewsFlow);

			// Temporary Group: Other options (login/character/system options to move in future steps)
			this.OtherGroupBox = new GroupBox
			{
				Name = "OtherGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.OtherGroupBox", "Other options"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 1, 2, 0)
			};

			FlowLayoutPanel otherFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.KeepCharacterAfterLogOffCheckBox.AutoSize = true;
			this.KeepCharacterAfterLogOffCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.TellLoginScreensApartCheckBox.AutoSize = true;
			this.TellLoginScreensApartCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.TellLoginScreensApartHintLabel.AutoSize = true;
			this.TellLoginScreensApartHintLabel.Margin = new Padding(16, 0, 2, 0);
			this.LoginScreensButton.Height = this.LogicalToDeviceUnits(20);
			this.LoginScreensButton.Margin = new Padding(2, 0, 2, 0);
			this.LookUpCharacterNamesCheckBox.AutoSize = true;
			this.LookUpCharacterNamesCheckBox.Margin = new Padding(2, 0, 2, 0);
			this.LookUpCharacterNamesHintLabel.AutoSize = true;
			this.LookUpCharacterNamesHintLabel.Margin = new Padding(16, 0, 2, 0);

			otherFlow.Controls.Add(this.KeepCharacterAfterLogOffCheckBox);
			otherFlow.Controls.Add(this.TellLoginScreensApartCheckBox);
			otherFlow.Controls.Add(this.TellLoginScreensApartHintLabel);
			otherFlow.Controls.Add(this.LoginScreensButton);
			otherFlow.Controls.Add(this.LookUpCharacterNamesCheckBox);
			otherFlow.Controls.Add(this.LookUpCharacterNamesHintLabel);
			this.OtherGroupBox.Controls.Add(otherFlow);

			rightFlow.Controls.Add(this.PreviewsGroupBox);
			rightFlow.Controls.Add(this.OtherGroupBox);
			rightFlow.Controls.Add(advFlow);

			columnsPanel.Controls.Add(leftFlow, 0, 0);
			columnsPanel.Controls.Add(rightFlow, 1, 0);

			generalPanel.Controls.Add(columnsPanel);
			generalPanel.Controls.Add(topPanel);

			this.UpdateStartPageLayout(generalPanel, columnsPanel);
			generalPanel.ResumeLayout(true);
		}

		private void UpdateStartPageLayout(Panel generalPanel, Control startCols)
		{
			FlowLayoutPanel leftFlow = startCols?.Controls["StartLeftFlowPanel"] as FlowLayoutPanel;
			FlowLayoutPanel rightFlow = startCols?.Controls["StartRightFlowPanel"] as FlowLayoutPanel;
			if (leftFlow == null || rightFlow == null || generalPanel == null)
			{
				return;
			}

			int availW = generalPanel.ClientSize.Width;
			if (availW <= 0)
			{
				availW = this.LogicalToDeviceUnits(560);
			}

			int colW = Math.Max(this.LogicalToDeviceUnits(235), availW / 2 - this.LogicalToDeviceUnits(4));
			int groupW = colW - this.LogicalToDeviceUnits(6);

			leftFlow.Margin = new Padding(0);
			rightFlow.Margin = new Padding(0);

			if (this.WindowGroupBox != null)
			{
				this.WindowGroupBox.Width = groupW;
				this.WindowGroupBox.MaximumSize = new Size(groupW, 0);
			}
			if (this.SwitchingGroupBox != null)
			{
				this.SwitchingGroupBox.Width = groupW;
				this.SwitchingGroupBox.MaximumSize = new Size(groupW, 0);
			}

			if (this.PreviewsGroupBox != null)
			{
				this.PreviewsGroupBox.Width = groupW;
				this.PreviewsGroupBox.MaximumSize = new Size(groupW, 0);
			}
			if (this.OtherGroupBox != null)
			{
				this.OtherGroupBox.Width = groupW;
				this.OtherGroupBox.MaximumSize = new Size(groupW, 0);
			}

			int contentW = groupW - this.LogicalToDeviceUnits(16);

			this.UpdateMultilineCheckBox(this.MinimizeToTrayCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.MinimizeInactiveClientsCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.UnminimizeNextInCycleCheckBox, contentW - this.LogicalToDeviceUnits(12));
			this.UpdateMultilineCheckBox(this.UseLazyMinimizeCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.HideActiveClientThumbnailCheckBox, contentW);

			this.UpdateMultilineCheckBox(this.PriorityBoostFrontGpuCheckBox, groupW - this.LogicalToDeviceUnits(4));
			this.UpdateMultilineCheckBox(this.CoreAffinityCheckBox, groupW - this.LogicalToDeviceUnits(4));

			this.UpdateMultilineCheckBox(this.ShowThumbnailsAlwaysOnTopCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.HideThumbnailsOnLostFocusCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.EnableClientLayoutTrackingCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.EnablePerClientThumbnailsLayoutsCheckBox, contentW);

			this.UpdateMultilineCheckBox(this.KeepCharacterAfterLogOffCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.TellLoginScreensApartCheckBox, contentW);
			this.UpdateMultilineCheckBox(this.LookUpCharacterNamesCheckBox, contentW);

			this.UpdateMultilineCheckBox(this._showAdvancedCheckBox, groupW - this.LogicalToDeviceUnits(4));

			int hintPad = this.LogicalToDeviceUnits(16);
			int hintW = contentW - hintPad;
			this.UpdateHintLabel(this.TellLoginScreensApartHintLabel, hintW);
			this.UpdateHintLabel(this.LookUpCharacterNamesHintLabel, hintW);

			if (this._advancedSettingsDiffLabel != null)
			{
				this.UpdateHintLabel(this._advancedSettingsDiffLabel, contentW);
			}

			if (this.LanguageLabel != null)
			{
				this.LanguageLabel.MaximumSize = new Size(this.LogicalToDeviceUnits(120), 0);
				this.LanguageLabel.AutoSize = true;
			}

			PerformRecursiveLayout(startCols);
			generalPanel.PerformLayout();
		}

		private static void PerformRecursiveLayout(Control parent)
		{
			if (parent == null)
			{
				return;
			}
			foreach (Control child in parent.Controls)
			{
				if (child.HasChildren)
				{
					PerformRecursiveLayout(child);
				}
			}
			parent.PerformLayout();
		}

		private void UpdateMultilineCheckBox(CheckBox box, int availableWidth)
		{
			if (box == null)
			{
				return;
			}

			box.MaximumSize = new Size(availableWidth, 0);

			int glyphW = this.LogicalToDeviceUnits(22);
			int textW = Math.Max(10, availableWidth - glyphW);
			Size singleLine = TextRenderer.MeasureText(box.Text, box.Font);
			if (singleLine.Width + glyphW > availableWidth)
			{
				Size sz = TextRenderer.MeasureText(
					box.Text,
					box.Font,
					new Size(textW, int.MaxValue),
					TextFormatFlags.WordBreak);
				box.AutoSize = false;
				box.CheckAlign = ContentAlignment.TopLeft;
				box.TextAlign = ContentAlignment.TopLeft;
				int h = Math.Max(this.LogicalToDeviceUnits(22), sz.Height + this.LogicalToDeviceUnits(8));
				box.Size = new Size(availableWidth, h);
			}
			else
			{
				box.AutoSize = true;
				box.CheckAlign = ContentAlignment.MiddleLeft;
				box.TextAlign = ContentAlignment.MiddleLeft;
			}
		}

		private void UpdateHintLabel(Label label, int targetWidth)
		{
			if (label == null)
			{
				return;
			}

			label.MaximumSize = new Size(targetWidth, 0);
			label.AutoSize = true;
		}
	}
}
