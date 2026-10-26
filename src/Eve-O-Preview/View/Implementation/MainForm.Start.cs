using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The Setup page (what is app-wide). Its page key and these names are still GeneralTabPage and "General..." from when it was the Start
	// page: not the General page, which is the profile-level page (MainForm.ProfileGeneral*.cs, key ProfileGeneralTabPage)
	public partial class MainForm
	{
		private Button SetupWizardButton;
		public Button StartSetupWizardButton => this.SetupWizardButton;
		private Button ImportCharactersButton;
		private GroupBox LanguageGroupBox;
		private GroupBox GettingStartedGroupBox;
		private Label SetupWizardDescriptionLabel;
		private Label ImportCharactersDescriptionLabel;
		private ToolTip _startPageToolTip;
		public Label StartIntroLabel { get; private set; }

		private void InitStartPage()
		{
			if (this.GeneralTabPage == null)
			{
				return;
			}

			this.GeneralTabPage.Text = "Setup";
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

			generalPanel.SuspendLayout();
			generalPanel.Controls.Clear();

			this._startPageToolTip = FormToolTips.For(this);

			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "StartTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(26),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 0),
				Margin = new Padding(0)
			};

			this.StartIntroLabel = new Label
			{
				Name = "StartIntroLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.IntroLabel",
					"Application language, theme, advanced options and getting started."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			topPanel.Controls.Add(this.StartIntroLabel);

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
			this.LanguageCombo.Width = this.LogicalToDeviceUnits(120);
			LanguageNames.Show(this.LanguageCombo);
			this.LanguageCombo.Margin = new Padding(2, 1, 16, 0);

			this.SetupWizardButton = new Button
			{
				Name = "SetupWizardButton",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.SetupWizardButton", "Setup wizard…"),
				Enabled = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(4, 1, 4, 0)
			};
			this.SetupWizardButton.Click += (s, e) => this.SetupWizardRequested?.Invoke();

			this.ImportCharactersButton = new Button
			{
				Name = "ImportCharactersButton",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.ImportCharactersButton", "Import characters…"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 1, 4, 0)
			};
			// The import dialog (MainForm.CharacterImport.cs), through the presenter
			this.ImportCharactersButton.Click += (s, e) => this.CharacterImportRequested?.Invoke();


			// Tooltips
			this._startPageToolTip.SetToolTip(this.SetupWizardButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.SetupWizardButton.ToolTip", "Open the setup wizard to configure basic settings"));
			this._startPageToolTip.SetToolTip(this.ImportCharactersButton, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.ImportCharactersButton.ToolTip",
				"Lists the characters EVE knows on this PC (file names only, nothing is opened) and brings the ones you tick onto the Characters page. Default: none"));

			// --- Columns panel: Language and look on the left, Getting started on the right ---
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

			// Group 1: Language and look
			this.LanguageGroupBox = new GroupBox
			{
				Name = "LanguageGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.LanguageGroupBox", "Language and look"),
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
			this.MinimizeToTrayCheckBox.CheckedChanged += (s, e) => this.UpdateCloseButtonToolTip();
			this.MinimizeToTrayCheckBox.AutoSize = true;

			Label themeLabel = savedThemeLabel ?? new Label { Name = "ThemeLabel" };
			themeLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeLabel", "Theme:");
			themeLabel.AutoSize = true;
			themeLabel.Margin = new Padding(2, this.LogicalToDeviceUnits(Ui.RowGap + 2), 2, 0);


			this._themeChoiceControl = new Controls.SegmentedChoiceControl(new[]
			{
				LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeComboBox.Dark", "Dark"),
				LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeComboBox.Light", "Light"),
				LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeComboBox.FollowWindows", "Follow Windows")
			})
			{
				Name = "ThemeSegmentedChoiceControl",
				Margin = new Padding(2, 0, 2, 0)
			};
			this._themeChoiceControl.SelectedIndex = (int)this._currentTheme;
			this._themeChoiceControl.SelectedIndexChanged += (s, e) =>
			{
				if (!this._suppressThemeEvents && this._themeChoiceControl.SelectedIndex >= 0)
				{
					AppTheme selected = (AppTheme)this._themeChoiceControl.SelectedIndex;
					this.Theme = selected;
					this.ThemeChanged?.Invoke(selected);
				}
			};

			// "Show advanced options" as the last line of the Language and look card (10.11 P10)
			this._showAdvancedCheckBox = new CheckBox
			{
				Name = "ShowAdvancedCheckBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.ShowAdvancedCheckBox", "Hide advanced options"),
				AutoSize = true,
				Margin = new Padding(2, this.LogicalToDeviceUnits(Ui.RowGap + 2), 2, 0)
			};
			this._showAdvancedCheckBox.CheckedChanged += (s, e) =>
			{
				if (this._suppressEvents)
				{
					return;
				}
				this.SyncShowAdvancedCheckBoxes(!this._showAdvancedCheckBox.Checked);
				this.ShowAdvancedOptionsChanged?.Invoke(!this._showAdvancedCheckBox.Checked);
				this.UpdateAdvancedOptionsUi();
			};

			this._startPageToolTip.SetToolTip(this._showAdvancedCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.ShowAdvancedCheckBox.ToolTip", "Hide advanced settings across all pages"));

			this._advancedSettingsDiffLabel = new Label
			{
				Name = "AdvancedSettingsDiffLabel",
				Text = string.Empty,
				AutoSize = true,
				Visible = false,
				ForeColor = SystemColors.HotTrack,
				Margin = new Padding(16, 2, 2, 2)
			};

			FlowLayoutPanel languageRow = new FlowLayoutPanel
			{
				Name = "LanguageRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0, 0, 0, this.LogicalToDeviceUnits(4))
			};
			languageRow.Controls.Add(this.LanguageLabel);
			languageRow.Controls.Add(this.LanguageCombo);
			windowFlow.Controls.Add(languageRow);
			windowFlow.Controls.Add(this.MinimizeToTrayCheckBox);
			windowFlow.Controls.Add(themeLabel);
			windowFlow.Controls.Add(this._themeChoiceControl);
			windowFlow.Controls.Add(this._showAdvancedCheckBox);
			windowFlow.Controls.Add(this._advancedSettingsDiffLabel);
			this.LanguageGroupBox.Controls.Add(windowFlow);

			leftFlow.Controls.Add(this.LanguageGroupBox);

			// --- Right Column: Getting started: the two buttons, each with a line saying what it does ---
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
			this.GettingStartedGroupBox = new GroupBox
			{
				Name = "GettingStartedGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.GettingStartedGroupBox", "Getting started"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 0, 2, 0)
			};
			FlowLayoutPanel startedFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			this.SetupWizardButton.Margin = new Padding(2, 2, 2, 0);
			this.ImportCharactersButton.Margin = new Padding(2, 2, 2, 0);
			this.SetupWizardDescriptionLabel = this.NewSetupDescription("SetupWizardDescriptionLabel",
				"Set up step by step, bring in settings from another program, or find your characters.");
			this.ImportCharactersDescriptionLabel = this.NewSetupDescription("ImportCharactersDescriptionLabel",
				"Brings the characters EVE knows on this PC onto the Characters page.");
			startedFlow.Controls.Add(this.SetupWizardButton);
			startedFlow.Controls.Add(this.SetupWizardDescriptionLabel);
			startedFlow.Controls.Add(this.ImportCharactersButton);
			startedFlow.Controls.Add(this.ImportCharactersDescriptionLabel);
			this.GettingStartedGroupBox.Controls.Add(startedFlow);
			rightFlow.Controls.Add(this.GettingStartedGroupBox);


			columnsPanel.Controls.Add(leftFlow, 0, 0);
			columnsPanel.Controls.Add(rightFlow, 1, 0);

			generalPanel.Controls.Add(columnsPanel);
			generalPanel.Controls.Add(topPanel);
			topPanel.SendToBack();
			columnsPanel.BringToFront();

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

			int contentW = Math.Min(groupW - this.LogicalToDeviceUnits(16), this.CardTextMaxWidth);

			this.UpdateMultilineCheckBox(this.MinimizeToTrayCheckBox, contentW);
			this.UpdateMultilineCheckBox(this._showAdvancedCheckBox, contentW);
			this.UpdateHintLabel(this.SetupWizardDescriptionLabel, contentW - this.LogicalToDeviceUnits(32));
			this.UpdateHintLabel(this.ImportCharactersDescriptionLabel, contentW - this.LogicalToDeviceUnits(32));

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
			// Narrow cards, each into the shorter column
			if (startCols is TableLayoutPanel startTable)
			{
				this.FitAndBalanceCards(startTable, groupW, new List<Control> { this.LanguageGroupBox, this.GettingStartedGroupBox });
				PerformRecursiveLayout(startCols);
			}
			generalPanel.PerformLayout();
		}

		private static bool IsLayoutContainer(Control control)
		{
			return control is TableLayoutPanel
				|| control is GroupBox
				|| (control is FlowLayoutPanel fp && (fp.FlowDirection == FlowDirection.TopDown || fp.WrapContents))
				|| (control is Panel && !(control is FlowLayoutPanel) && !(control is TableLayoutPanel));
		}

		private static void SuspendRecursiveLayout(Control parent)
		{
			if (parent == null)
			{
				return;
			}
			parent.SuspendLayout();
			foreach (Control child in parent.Controls)
			{
				if (child.HasChildren && IsLayoutContainer(child))
				{
					SuspendRecursiveLayout(child);
				}
			}
		}

		private static void ResumeRecursiveLayout(Control parent)
		{
			if (parent == null)
			{
				return;
			}
			foreach (Control child in parent.Controls)
			{
				if (child.HasChildren && IsLayoutContainer(child))
				{
					ResumeRecursiveLayout(child);
				}
			}
			parent.ResumeLayout(false);
			parent.PerformLayout();
		}

		private static void PerformRecursiveLayout(Control parent)
		{
			if (parent == null)
			{
				return;
			}
			foreach (Control child in parent.Controls)
			{
				if (child.HasChildren && IsLayoutContainer(child))
				{
					PerformRecursiveLayout(child);
				}
			}
			parent.PerformLayout();
		}

		internal void UpdateMultilineCheckBox(CheckBox box, int availableWidth)
		{
			if (box == null)
			{
				return;
			}

			Size max = new Size(availableWidth, 0);
			if (box.MaximumSize != max)
			{
				box.MaximumSize = max;
			}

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
				if (box.AutoSize)
				{
					box.AutoSize = false;
				}
				if (box.CheckAlign != ContentAlignment.TopLeft)
				{
					box.CheckAlign = ContentAlignment.TopLeft;
				}
				if (box.TextAlign != ContentAlignment.TopLeft)
				{
					box.TextAlign = ContentAlignment.TopLeft;
				}
				int h = Math.Max(this.LogicalToDeviceUnits(22), sz.Height + this.LogicalToDeviceUnits(8));
				Size targetSize = new Size(availableWidth, h);
				if (box.Size != targetSize)
				{
					box.Size = targetSize;
				}
			}
			else
			{
				if (!box.AutoSize)
				{
					box.AutoSize = true;
				}
				if (box.CheckAlign != ContentAlignment.MiddleLeft)
				{
					box.CheckAlign = ContentAlignment.MiddleLeft;
				}
				if (box.TextAlign != ContentAlignment.MiddleLeft)
				{
					box.TextAlign = ContentAlignment.MiddleLeft;
				}
			}
		}

		// The one line under a Setup button saying what it does
		private Label NewSetupDescription(string name, string english)
		{
			return new Label
			{
				Name = name,
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.{name}", english),
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(2, 2, 2, this.LogicalToDeviceUnits(8))
			};
		}

		internal void UpdateHintLabel(Label label, int targetWidth)
		{
			if (label == null)
			{
				return;
			}

			Size max = new Size(targetWidth, 0);
			if (label.MaximumSize != max)
			{
				label.MaximumSize = max;
			}
			if (!label.AutoSize)
			{
				label.AutoSize = true;
			}
		}
	}
}
