using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private Label IconLabel;
		private ComboBox IconCombo;
		private PictureBox IconPreviewBox;
		private Button SetupWizardButton;
		private Button ImportCharactersButton;
		private GroupBox WindowGroupBox;
		private GroupBox SwitchingGroupBox;
		private GroupBox PreviewsGroupBox;
		private GroupBox OtherGroupBox;
		private ToolTip _startPageToolTip;

		private static readonly string[] KnownIconNames = new string[]
		{
			"IconDefault",
			"IconAmber",
			"IconBlue",
			"IconCherry",
			"IconDal",
			"IconDark",
			"IconMint",
			"IconPurple",
			"IconUrns"
		};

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
				Height = this.LogicalToDeviceUnits(28),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 1, 2, 1),
				Margin = new Padding(0)
			};

			if (this.LanguageLabel == null)
			{
				this.LanguageLabel = new Label { Name = "LanguageLabel" };
			}
			this.LanguageLabel.Text = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.LanguageLabel", "Language:");
			this.LanguageLabel.AutoSize = true;
			this.LanguageLabel.Margin = new Padding(2, 6, 2, 2);

			if (this.LanguageCombo == null)
			{
				this.LanguageCombo = new ComboBox { Name = "LanguageCombo" };
			}
			this.LanguageCombo.DropDownStyle = ComboBoxStyle.DropDownList;
			this.LanguageCombo.Width = this.LogicalToDeviceUnits(80);
			this.LanguageCombo.Margin = new Padding(2, 2, 8, 2);

			this.IconLabel = new Label
			{
				Name = "IconLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.IconLabel", "Icon:"),
				AutoSize = true,
				Margin = new Padding(4, 6, 2, 2)
			};

			this.IconCombo = new ComboBox
			{
				Name = "IconCombo",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = this.LogicalToDeviceUnits(95),
				Margin = new Padding(2, 2, 4, 2)
			};
			this.IconCombo.Items.AddRange(KnownIconNames);
			this.IconCombo.SelectedItem = this._appIcon.Name ?? AppIcon.DEFAULT_NAME;
			this.IconCombo.SelectedIndexChanged += this.IconCombo_SelectedIndexChanged;

			this.IconPreviewBox = new PictureBox
			{
				Name = "IconPreviewBox",
				Size = new Size(16, 16),
				SizeMode = PictureBoxSizeMode.CenterImage,
				Margin = new Padding(2, 5, 8, 2)
			};
			this.UpdateIconPreview(this._appIcon.Name);

			this.SetupWizardButton = new Button
			{
				Name = "SetupWizardButton",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.SetupWizardButton", "Setup wizard…"),
				Enabled = false,
				AutoSize = true,
				Height = this.LogicalToDeviceUnits(24),
				Margin = new Padding(4, 2, 4, 2)
			};

			this.ImportCharactersButton = new Button
			{
				Name = "ImportCharactersButton",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.ImportCharactersButton", "Import characters…"),
				Enabled = false,
				AutoSize = true,
				Height = this.LogicalToDeviceUnits(24),
				Margin = new Padding(2, 2, 4, 2)
			};

			topPanel.Controls.Add(this.LanguageLabel);
			topPanel.Controls.Add(this.LanguageCombo);
			topPanel.Controls.Add(this.IconLabel);
			topPanel.Controls.Add(this.IconCombo);
			topPanel.Controls.Add(this.IconPreviewBox);
			topPanel.Controls.Add(this.SetupWizardButton);
			topPanel.Controls.Add(this.ImportCharactersButton);

			// Tooltips
			this._startPageToolTip.SetToolTip(this.IconCombo, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.GeneralTabPage.IconCombo.ToolTip", "Icon of the window and tray"));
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
				AutoScroll = false,
				Padding = new Padding(1),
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
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(4),
				Margin = new Padding(2)
			};

			FlowLayoutPanel windowFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(2),
				Margin = new Padding(0)
			};

			this.MinimizeToTrayCheckBox.Margin = new Padding(2);
			this.MinimizeToTrayCheckBox.AutoSize = true;

			FlowLayoutPanel themeRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2)
			};

			Label themeLabel = savedThemeLabel ?? new Label { Name = "ThemeLabel" };
			themeLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeLabel", "Theme:");
			themeLabel.AutoSize = true;
			themeLabel.Margin = new Padding(2, 5, 2, 2);

			if (this._themeComboBox == null)
			{
				this._themeComboBox = new ComboBox
				{
					Name = "ThemeComboBox",
					DropDownStyle = ComboBoxStyle.DropDownList,
					Width = this.LogicalToDeviceUnits(120),
					Margin = new Padding(2)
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
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(4),
				Margin = new Padding(2)
			};

			FlowLayoutPanel switchingFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(2),
				Margin = new Padding(0)
			};

			this.MinimizeInactiveClientsCheckBox.Margin = new Padding(2);
			this.MinimizeInactiveClientsCheckBox.AutoSize = true;
			this.UnminimizeNextInCycleCheckBox.Margin = new Padding(12, 1, 2, 1);
			this.UnminimizeNextInCycleCheckBox.AutoSize = true;
			this.UseLazyMinimizeCheckBox.Margin = new Padding(2);
			this.UseLazyMinimizeCheckBox.AutoSize = true;
			this.HideActiveClientThumbnailCheckBox.Margin = new Padding(2);
			this.HideActiveClientThumbnailCheckBox.AutoSize = true;

			switchingFlow.Controls.Add(this.MinimizeInactiveClientsCheckBox);
			switchingFlow.Controls.Add(this.UnminimizeNextInCycleCheckBox);
			switchingFlow.Controls.Add(this.UseLazyMinimizeCheckBox);
			switchingFlow.Controls.Add(this.HideActiveClientThumbnailCheckBox);
			this.SwitchingGroupBox.Controls.Add(switchingFlow);

			// Advanced switch at bottom of left column
			FlowLayoutPanel advFlow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(4, 8, 2, 2)
			};

			this._showAdvancedCheckBox = new CheckBox
			{
				Name = "ShowAdvancedCheckBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.ShowAdvancedCheckBox", "Show advanced options"),
				AutoSize = true,
				Margin = new Padding(2)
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
				Margin = new Padding(2)
			};
			Label animLabel = savedAnimLabel ?? new Label { Name = "animationStyleLabel" };
			animLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.animationStyleLabel", "Animation Style:");
			animLabel.AutoSize = true;
			animLabel.Margin = new Padding(2, 5, 2, 2);
			this.AnimationStyleCombo.Width = this.LogicalToDeviceUnits(120);
			this.AnimationStyleCombo.Margin = new Padding(2);
			animRow.Controls.Add(animLabel);
			animRow.Controls.Add(this.AnimationStyleCombo);

			FlowLayoutPanel capRow = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				Margin = new Padding(2)
			};
			Label capLabel = savedCapLabel ?? new Label { Name = "captionBarStyleLabel" };
			capLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.captionBarStyleLabel", "Caption Bar:");
			capLabel.AutoSize = true;
			capLabel.Margin = new Padding(2, 5, 2, 2);
			this.CaptionOnClientsStyleCombo.Width = this.LogicalToDeviceUnits(120);
			this.CaptionOnClientsStyleCombo.Margin = new Padding(2);
			capRow.Controls.Add(capLabel);
			capRow.Controls.Add(this.CaptionOnClientsStyleCombo);

			this.PriorityBoostFrontGpuCheckBox.AutoSize = true;
			this.PriorityBoostFrontGpuCheckBox.Margin = new Padding(2, 1, 2, 1);
			this.CoreAffinityCheckBox.AutoSize = true;
			this.CoreAffinityCheckBox.Margin = new Padding(2, 1, 2, 1);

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
				AutoScroll = false,
				Padding = new Padding(1),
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
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(4),
				Margin = new Padding(2)
			};

			FlowLayoutPanel previewsFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(2),
				Margin = new Padding(0)
			};

			this.ShowThumbnailsAlwaysOnTopCheckBox.Margin = new Padding(2);
			this.ShowThumbnailsAlwaysOnTopCheckBox.AutoSize = true;
			this.HideThumbnailsOnLostFocusCheckBox.Margin = new Padding(2);
			this.HideThumbnailsOnLostFocusCheckBox.AutoSize = true;
			this.EnableClientLayoutTrackingCheckBox.Margin = new Padding(2);
			this.EnableClientLayoutTrackingCheckBox.AutoSize = true;
			this.EnablePerClientThumbnailsLayoutsCheckBox.Margin = new Padding(2);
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
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(4),
				Margin = new Padding(2)
			};

			FlowLayoutPanel otherFlow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(2),
				Margin = new Padding(0)
			};

			this.KeepCharacterAfterLogOffCheckBox.AutoSize = true;
			this.KeepCharacterAfterLogOffCheckBox.Margin = new Padding(2);
			this.TellLoginScreensApartCheckBox.AutoSize = true;
			this.TellLoginScreensApartCheckBox.Margin = new Padding(2);
			this.TellLoginScreensApartHintLabel.AutoSize = false;
			this.TellLoginScreensApartHintLabel.Size = new Size(this.LogicalToDeviceUnits(220), this.LogicalToDeviceUnits(26));
			this.TellLoginScreensApartHintLabel.Margin = new Padding(16, 1, 2, 2);
			this.LoginScreensButton.Height = this.LogicalToDeviceUnits(24);
			this.LoginScreensButton.Margin = new Padding(2);
			this.LookUpCharacterNamesCheckBox.AutoSize = true;
			this.LookUpCharacterNamesCheckBox.Margin = new Padding(2);
			this.LookUpCharacterNamesHintLabel.AutoSize = false;
			this.LookUpCharacterNamesHintLabel.Size = new Size(this.LogicalToDeviceUnits(220), this.LogicalToDeviceUnits(26));
			this.LookUpCharacterNamesHintLabel.Margin = new Padding(16, 1, 2, 2);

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

			generalPanel.ResumeLayout(true);
		}

		private void IconCombo_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (this._suppressEvents)
			{
				return;
			}

			string selected = this.IconCombo.SelectedItem?.ToString();
			if (!string.IsNullOrEmpty(selected))
			{
				this.IconName = selected;
				this.UpdateIconPreview(selected);
				this.OptionChanged_Handler(sender, e);
			}
		}

		private void UpdateIconPreview(string iconName)
		{
			if (this.IconPreviewBox == null)
			{
				return;
			}

			try
			{
				string name = string.IsNullOrEmpty(iconName) ? AppIcon.DEFAULT_NAME : iconName;
				object res = Properties.Resources.ResourceManager.GetObject(name);
				if (res is Icon icon)
				{
					using (icon)
					using (Icon smallIcon = new Icon(icon, new Size(16, 16)))
					{
						Bitmap bmp = smallIcon.ToBitmap();
						this.IconPreviewBox.Image?.Dispose();
						this.IconPreviewBox.Image = bmp;
					}
				}
				else if (res is byte[] bytes)
				{
					using var ms = new System.IO.MemoryStream(bytes);
					using Icon iconFromStream = new Icon(ms);
					using Icon smallIcon = new Icon(iconFromStream, new Size(16, 16));
					Bitmap bmp = smallIcon.ToBitmap();
					this.IconPreviewBox.Image?.Dispose();
					this.IconPreviewBox.Image = bmp;
				}
			}
			catch (Exception)
			{
				// Ignore icon load failure
			}
		}
	}
}
