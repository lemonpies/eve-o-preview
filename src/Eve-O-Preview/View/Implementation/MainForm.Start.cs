using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The Setup page: a short header and one launcher card for each of the setup wizard, "Bring characters in…", the character import, the
	// configuration import, the "Preferences and look…" window and the "EVE-O files and logs…" window, each with a line saying what it does
	// and its button, and the "Hide advanced options" box (Setup design note; the answers, 2026-10-26). The settings that were on the page
	// (Language, Theme, Minimize to system tray) are in the Preferences window (PreferencesForm). Its page key and these names are still
	// GeneralTabPage and "General..." from when it was the Start page: not the General page, which is the profile-level page
	// (MainForm.ProfileGeneral*.cs, key ProfileGeneralTabPage)
	public partial class MainForm
	{
		private Button SetupWizardButton;
		public Button StartSetupWizardButton => this.SetupWizardButton;
		private Button BringCharactersInButton;
		public Button StartBringCharactersInButton => this.BringCharactersInButton;
		private Button ImportCharactersButton;
		private Button ImportConfigButton;
		public Button StartImportConfigButton => this.ImportConfigButton;
		private Button PreferencesButton;
		public Button StartPreferencesButton => this.PreferencesButton;
		private Button FilesAndLogsWindowButton;
		public Button StartFilesAndLogsButton => this.FilesAndLogsWindowButton;
		private GroupBox SetupWizardGroupBox;
		private GroupBox BringCharactersInGroupBox;
		private GroupBox ImportCharactersGroupBox;
		private GroupBox ImportConfigGroupBox;
		private GroupBox PreferencesGroupBox;
		private GroupBox FilesAndLogsWindowGroupBox;
		private Label SetupWizardDescriptionLabel;
		private Label BringCharactersInDescriptionLabel;
		private Label ImportCharactersDescriptionLabel;
		private Label ImportConfigDescriptionLabel;
		private Label PreferencesDescriptionLabel;
		private Label FilesAndLogsWindowDescriptionLabel;
		// "Hide advanced options" and the line that says how many advanced settings differ from their default
		private FlowLayoutPanel _startAdvancedPanel;
		private ToolTip _startPageToolTip;
		public Label StartTitleLabel { get; private set; }
		public Label StartIntroLabel { get; private set; }

		// What the Setup page lays out in its columns, in design order: the launcher cards, then the advanced box
		private List<Control> StartPageItems()
		{
			return new List<Control>
			{
				this.SetupWizardGroupBox, this.BringCharactersInGroupBox, this.ImportCharactersGroupBox, this.ImportConfigGroupBox, this.PreferencesGroupBox,
				this.FilesAndLogsWindowGroupBox, this._startAdvancedPanel
			};
		}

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

			generalPanel.SuspendLayout();
			generalPanel.Controls.Clear();

			this._startPageToolTip = FormToolTips.For(this);

			// --- Header: the title and the line under it ---
			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "StartTopFlowPanel",
				Dock = DockStyle.Top,
				FlowDirection = FlowDirection.TopDown,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, this.LogicalToDeviceUnits(4)),
				Margin = new Padding(0)
			};
			this.StartTitleLabel = new Label
			{
				Name = "StartTitleLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.StartTitleLabel", "Setup and configuration tools"),
				Font = MainForm.BodyBoldFont,
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			this.StartIntroLabel = new Label
			{
				Name = "StartIntroLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.StartIntroLabel",
					"Launch guided wizards to bring in characters and configure your setup. Day-to-day settings can be adjusted on the General and Previews pages."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			topPanel.Controls.Add(this.StartTitleLabel);
			topPanel.Controls.Add(this.StartIntroLabel);

			// --- The launcher cards: a card is its title, a line saying what its button does, and the button ---
			this.SetupWizardButton = this.NewLauncherButton("SetupWizardButton", "Setup wizard…");
			this.SetupWizardButton.Click += (s, e) => this.SetupWizardRequested?.Invoke();
			this.BringCharactersInButton = this.NewLauncherButton("BringCharactersInButton", "Bring characters in…");
			// The wizard's first screen and the character screen of its way, on their own (MainForm.Wizard.cs, through the presenter)
			this.BringCharactersInButton.Click += (s, e) => this.BringCharactersInRequested?.Invoke();
			this.ImportCharactersButton = this.NewLauncherButton("ImportCharactersButton", "Import characters…");
			// The import dialog (MainForm.CharacterImport.cs), through the presenter
			this.ImportCharactersButton.Click += (s, e) => this.CharacterImportRequested?.Invoke();
			this.ImportConfigButton = this.NewLauncherButton("ImportConfigButton", "Import configuration…");
			// The Profiles page's Import: the profile files found on this PC and "Other file…" and "Other folder…" under the button, then the
			// preview of what comes over (MainForm.Profiles.Dialogs.cs, through the presenter's ImportConfiguration)
			this.ImportConfigButton.Click += (s, e) => this.HandleImportButtonClick(this.ImportConfigButton);
			this.PreferencesButton = this.NewLauncherButton("PreferencesButton", "Preferences and look…");
			this.PreferencesButton.Click += (s, e) => this.ShowPreferencesWindow();
			// The Files and logs card that was on the Profiles page, in a window of its own (MainForm.FilesAndLogs.cs)
			this.FilesAndLogsWindowButton = this.NewLauncherButton("FilesAndLogsWindowButton", "EVE-O files and logs…");
			this.FilesAndLogsWindowButton.Click += (s, e) => this.ShowFilesAndLogsWindow();

			this.SetupWizardDescriptionLabel = this.NewSetupDescription("SetupWizardDescriptionLabel",
				"Set up step by step, bring in settings from another program, or find your characters.");
			this.BringCharactersInDescriptionLabel = this.NewSetupDescription("BringCharactersInDescriptionLabel",
				"Find your characters on this PC, bring in the settings of another program, or add characters by hand.");
			this.ImportCharactersDescriptionLabel = this.NewSetupDescription("ImportCharactersDescriptionLabel",
				"Brings the characters EVE knows on this PC onto the Characters page.");
			this.ImportConfigDescriptionLabel = this.NewSetupDescription("ImportConfigDescriptionLabel",
				"Brings in the settings of an EVE-O Preview or EVE-APM profile as a new profile.");
			this.PreferencesDescriptionLabel = this.NewSetupDescription("PreferencesDescriptionLabel",
				"Language, theme and minimizing to the system tray.");
			this.FilesAndLogsWindowDescriptionLabel = this.NewSetupDescription("FilesAndLogsWindowDescriptionLabel",
				"The profile and settings folders, debug mode and its logs, a snapshot and the diagnostics zip.");

			this.SetupWizardGroupBox = this.NewLauncherCard("SetupWizardGroupBox", "Setup wizard", this.SetupWizardDescriptionLabel, this.SetupWizardButton);
			this.BringCharactersInGroupBox = this.NewLauncherCard("BringCharactersInGroupBox", "Bring characters in", this.BringCharactersInDescriptionLabel, this.BringCharactersInButton);
			this.ImportCharactersGroupBox = this.NewLauncherCard("ImportCharactersGroupBox", "Import characters", this.ImportCharactersDescriptionLabel, this.ImportCharactersButton);
			this.ImportConfigGroupBox = this.NewLauncherCard("ImportConfigGroupBox", "Import configuration", this.ImportConfigDescriptionLabel, this.ImportConfigButton);
			this.PreferencesGroupBox = this.NewLauncherCard("PreferencesGroupBox", "Preferences and look", this.PreferencesDescriptionLabel, this.PreferencesButton);
			this.FilesAndLogsWindowGroupBox = this.NewLauncherCard("FilesAndLogsWindowGroupBox", "EVE-O files and logs", this.FilesAndLogsWindowDescriptionLabel, this.FilesAndLogsWindowButton);

			// --- "Hide advanced options": the one setting, with the same text on Setup, General and the wizard's Done screen ---
			this._showAdvancedCheckBox = new CheckBox
			{
				Name = "ShowAdvancedCheckBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.GeneralTabPage.ShowAdvancedCheckBox", "Hide advanced options"),
				AutoSize = true,
				// the panel has the cards' margin, so with none of its own the box starts at the cards' left edge
				Margin = new Padding(0, this.LogicalToDeviceUnits(Ui.RowGap + 2), 2, 0)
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

			this._advancedSettingsDiffLabel = new Label
			{
				Name = "AdvancedSettingsDiffLabel",
				Text = string.Empty,
				AutoSize = true,
				Visible = false,
				ForeColor = SystemColors.HotTrack,
				Margin = new Padding(16, 2, 2, 2)
			};

			this._startAdvancedPanel = new FlowLayoutPanel
			{
				Name = "StartAdvancedPanel",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(this.LogicalToDeviceUnits(Ui.GroupGap / 2))
			};
			this._startAdvancedPanel.Controls.Add(this._showAdvancedCheckBox);
			this._startAdvancedPanel.Controls.Add(this._advancedSettingsDiffLabel);

			this.RefreshStartToolTips();

			// --- Two columns, the cards balanced between them ---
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

			columnsPanel.Controls.Add(this.NewStartColumn("StartLeftFlowPanel"), 0, 0);
			columnsPanel.Controls.Add(this.NewStartColumn("StartRightFlowPanel"), 1, 0);

			generalPanel.Controls.Add(columnsPanel);
			generalPanel.Controls.Add(topPanel);
			topPanel.SendToBack();
			columnsPanel.BringToFront();

			this.UpdateStartPageLayout(generalPanel, columnsPanel);
			generalPanel.ResumeLayout(true);
		}

		private FlowLayoutPanel NewStartColumn(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = false,
				AutoScroll = false,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
		}

		// A launcher button: 26 px high, as wide as its text needs
		private Button NewLauncherButton(string name, string english)
		{
			return new Button
			{
				Name = name,
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.{name}", english),
				Enabled = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 0, 2, 2)
			};
		}

		// A card: its title, the line saying what it does and its button, one under the other
		private GroupBox NewLauncherCard(string name, string english, Label description, Button button)
		{
			GroupBox card = new GroupBox
			{
				Name = name,
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.{name}", english),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 0, 2, 0)
			};
			FlowLayoutPanel content = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};
			content.Controls.Add(description);
			content.Controls.Add(button);
			card.Controls.Add(content);
			return card;
		}

		// The tooltips of the Setup page's buttons and its box; again when the language changes
		private void RefreshStartToolTips()
		{
			if (this._startPageToolTip == null)
			{
				return;
			}

			string page = $"{this.Name}.ContentTabControl.GeneralTabPage";
			this._startPageToolTip.SetToolTip(this.SetupWizardButton, LocalizationExtensions.GetString(
				$"{page}.SetupWizardButton.ToolTip", "Open the setup wizard to configure basic settings"));
			this._startPageToolTip.SetToolTip(this.BringCharactersInButton, LocalizationExtensions.GetString(
				$"{page}.BringCharactersInButton.ToolTip",
				"Opens a small window to find your characters on this PC, bring in the settings of another program, or add characters by hand, and then the Characters page. Nothing is saved until you confirm in it, and Cancel changes nothing"));
			this._startPageToolTip.SetToolTip(this.ImportCharactersButton, LocalizationExtensions.GetString(
				$"{page}.ImportCharactersButton.ToolTip",
				"Lists the characters EVE knows on this PC (file names only, nothing is opened) and brings the ones you tick onto the Characters page. Default: none"));
			this._startPageToolTip.SetToolTip(this.ImportConfigButton, LocalizationExtensions.GetString(
				$"{page}.ImportConfigButton.ToolTip",
				"Lists the profile files found on this PC, or lets you pick a file or a folder, and shows what comes over before anything is saved. It becomes a new profile; the active one is not changed"));
			this._startPageToolTip.SetToolTip(this.PreferencesButton, LocalizationExtensions.GetString(
				$"{page}.PreferencesButton.ToolTip",
				"Opens a small window with the language, the theme (dark, light or follow Windows) and Minimize to system tray"));
			this._startPageToolTip.SetToolTip(this.FilesAndLogsWindowButton, LocalizationExtensions.GetString(
				$"{page}.FilesAndLogsWindowButton.ToolTip",
				"Opens a small window with the profiles and app settings folders, debug mode and its logs, Write a snapshot and Collect diagnostics"));
			this._startPageToolTip.SetToolTip(this._showAdvancedCheckBox, LocalizationExtensions.GetString(
				$"{page}.ShowAdvancedCheckBox.ToolTip", "Hide advanced settings across all pages"));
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

			// The header's line runs the width of the page
			this.UpdateHintLabel(this.StartIntroLabel, Math.Max(this.LogicalToDeviceUnits(200), availW - this.LogicalToDeviceUnits(12)));
			this.UpdateMultilineCheckBox(this._showAdvancedCheckBox, contentW);
			foreach (Label description in new[]
			{
				this.SetupWizardDescriptionLabel, this.BringCharactersInDescriptionLabel, this.ImportCharactersDescriptionLabel, this.ImportConfigDescriptionLabel,
				this.PreferencesDescriptionLabel, this.FilesAndLogsWindowDescriptionLabel
			})
			{
				this.UpdateHintLabel(description, contentW - this.LogicalToDeviceUnits(8));
			}

			if (this._advancedSettingsDiffLabel != null)
			{
				this.UpdateHintLabel(this._advancedSettingsDiffLabel, contentW);
			}

			PerformRecursiveLayout(startCols);
			// Narrow cards, each into the shorter column
			if (startCols is TableLayoutPanel startTable)
			{
				this.FitAndBalanceCards(startTable, groupW, this.StartPageItems());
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

		// The one line in a Setup card saying what its button does
		private Label NewSetupDescription(string name, string english)
		{
			return new Label
			{
				Name = name,
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.{name}", english),
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(2, 2, 2, this.LogicalToDeviceUnits(6))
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
