using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private string _activeProfileName;
		// Profiles tab + tray submenu.
		private ListBox _profilesList;
		private Button _profileNewButton;
		private Button _profileRenameButton;
		private Button _profileActivateButton;
		private Button _profileDeleteButton;
		private Label _activeProfileLabel;
		private ToolStripMenuItem _profilesTrayMenuItem;
		private HotkeyInputControl _profileHotkeyControl;
		private Label IconLabel;
		private ComboBox IconCombo;
		private PictureBox IconPreviewBox;

		public ListBox ProfilesList => this._profilesList;
		public Button ProfileNewButton => this._profileNewButton;
		public Button ProfileRenameButton => this._profileRenameButton;
		public Label ActiveProfileLabel => this._activeProfileLabel;
		public HotkeyInputControl ProfileHotkeyControl => this._profileHotkeyControl;
		public Label ProfilesIntroLabel { get; private set; }
		public GroupBox ProfilesGroupBox { get; private set; }

		// Files and logs group
		private GroupBox _filesAndLogsGroup;
		private Label _profilesFolderTitleLabel;
		private Label _profilesFolderPathLabel;
		private Label _appSettingsFolderTitleLabel;
		private Label _appSettingsFolderPathLabel;
		private Label _storageSourceTitleLabel;
		private Label _storageSourceValueLabel;
		private Button _openFolderButton;
		private Button _openLogFolderButton;
		private Label _logFilesTitleLabel;
		private Label _logFilesListLabel;
		private ToolTip _filesToolTip;

		private string _profilesDirectory;
		private string _appSettingsDirectory;
		private StorageLocationSource _storageSource;

		public GroupBox FilesAndLogsGroupBox => this._filesAndLogsGroup;
		public Label ProfilesFolderTitleLabel => this._profilesFolderTitleLabel;
		public Label ProfilesFolderPathLabel => this._profilesFolderPathLabel;
		public Label AppSettingsFolderTitleLabel => this._appSettingsFolderTitleLabel;
		public Label AppSettingsFolderPathLabel => this._appSettingsFolderPathLabel;
		public Label StorageSourceTitleLabel => this._storageSourceTitleLabel;
		public Label StorageSourceValueLabel => this._storageSourceValueLabel;
		public Button OpenFolderButton => this._openFolderButton;
		public Button OpenLogFolderButton => this._openLogFolderButton;
		public Label LogFilesTitleLabel => this._logFilesTitleLabel;
		public Label LogFilesListLabel => this._logFilesListLabel;
		public ToolTip FilesToolTip => this._filesToolTip;

		public Action<string> FolderOpener { get; set; }
		public Action OpenProfilesFolderRequested { get; set; }
		public Action OpenLogFolderRequested { get; set; }

		// The eleven diagnostic CSV logs EVE-O writes next to the exe, one CsvLog each (git grep -n "new CsvLog(" -- src)
		private static readonly string[] DiagnosticLogFileNames = new string[]
		{
			"EVE-O-Preview-import.csv",
			"EVE-O-Preview-cycle.csv",
			"EVE-O-Preview-hotkeys.csv",
			"EVE-O-Preview-mouse-hotkeys.csv",
			"EVE-O-Preview-animation.csv",
			"EVE-O-Preview-priority.csv",
			"EVE-O-Preview-exclusions.csv",
			"EVE-O-Preview-identity.csv",
			"EVE-O-Preview-windows.csv",
			"EVE-O-Preview-prewarm.csv",
			"EVE-O-Preview-previews.csv"
		};
		private const string LogFilesListEnglish = "EVE-O-Preview-*.csv in the log folder ({0} logs)";

		internal sealed class IconChoiceItem
		{
			public string Id { get; }
			public string DisplayName { get; }
			public IconChoiceItem(string id, string displayName) { this.Id = id; this.DisplayName = displayName; }
			public override string ToString() => this.DisplayName;
			public override bool Equals(object obj) =>
				obj is IconChoiceItem other ? string.Equals(this.Id, other.Id, StringComparison.OrdinalIgnoreCase) :
				obj is string str && (string.Equals(this.Id, str, StringComparison.OrdinalIgnoreCase) || string.Equals(this.DisplayName, str, StringComparison.OrdinalIgnoreCase));
			public override int GetHashCode() => this.Id != null ? StringComparer.OrdinalIgnoreCase.GetHashCode(this.Id) : 0;
		}

		private static readonly IconChoiceItem[] KnownIcons = new IconChoiceItem[]
		{
			new IconChoiceItem("IconDefault", "Default"),
			new IconChoiceItem("IconAmber", "Amber"),
			new IconChoiceItem("IconBlue", "Blue"),
			new IconChoiceItem("IconCherry", "Cherry"),
			new IconChoiceItem("IconDal", "Teal (Dal)"),
			new IconChoiceItem("IconDark", "Dark"),
			new IconChoiceItem("IconMint", "Mint"),
			new IconChoiceItem("IconPurple", "Purple"),
			new IconChoiceItem("IconUrns", "Urns")
		};

		// --- Profiles tab + tray submenu ---
		private void InitProfilesTab()
		{
			FlowLayoutPanel activeProfileTopPanel = new FlowLayoutPanel
			{
				Name = "ActiveProfileTopPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(34),
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = false,
				Padding = new Padding(2),
				Margin = new Padding(0)
			};

			this._activeProfileLabel = new Label
			{
				Name = "ActiveProfileLabel",
				Text = "Active profile:",
				AutoSize = true,
				Margin = new Padding(3, 7, 12, 3)
			};

			this.IconLabel = new Label
			{
				Name = "ProfileIconLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.ProfileIconLabel", "Profile icon:"),
				AutoSize = true,
				Margin = new Padding(8, 7, 2, 3)
			};

			this.IconCombo = new ComboBox
			{
				Name = "IconCombo",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = this.LogicalToDeviceUnits(110),
				Margin = new Padding(2, 3, 4, 3)
			};
			this.IconCombo.Items.AddRange(KnownIcons);
			this.IconCombo.SelectedItem = this._appIcon.Name ?? AppIcon.DEFAULT_NAME;
			this.IconCombo.SelectedIndexChanged += this.IconCombo_SelectedIndexChanged;

			this.IconPreviewBox = new PictureBox
			{
				Name = "IconPreviewBox",
				Size = new Size(16, 16),
				SizeMode = PictureBoxSizeMode.CenterImage,
				Margin = new Padding(2, 6, 8, 3)
			};
			this.UpdateIconPreview(this._appIcon.Name);

			ToolTip iconToolTip = FormToolTips.For(this);
			string iconTip = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfilesTabPage.ProfileIcon.ToolTip",
				"The colour that shows which profile is active in the window's top-left corner, the taskbar and the tray");
			iconToolTip.SetToolTip(this.IconCombo, iconTip);
			iconToolTip.SetToolTip(this.IconLabel, iconTip);

			activeProfileTopPanel.Controls.Add(this._activeProfileLabel);
			activeProfileTopPanel.Controls.Add(this.IconLabel);
			activeProfileTopPanel.Controls.Add(this.IconCombo);
			activeProfileTopPanel.Controls.Add(this.IconPreviewBox);

			this._profilesList = new ListBox
			{
				Dock = DockStyle.Fill,
				IntegralHeight = false
			};
			this._profilesList.DoubleClick += (sender, e) => this.RunAfterClick(this.RaiseActivateSelected);
			this._profilesList.SelectedIndexChanged += (sender, e) =>
			{
				this.UpdateProfileActionButtons();
				string selected = this._profilesList.SelectedItem?.ToString();
				if (!string.IsNullOrEmpty(selected))
				{
					this._profileHotkeyControl.Enabled = true;
					this.ProfileSelected?.Invoke(selected);
				}
				else
				{
					this._profileHotkeyControl.Enabled = false;
					this._profileHotkeyControl.SetHotkeySilently(Keys.None);
				}
			};

			Panel hotkeyPanel = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = 32,
				Padding = new Padding(3)
			};

			Label hotkeyLabel = new Label
			{
				Name = "ProfileHotkeyLabel",
				Text = "Profile hotkey:",
				Location = new Point(3, 7),
				Size = new Size(150, 20),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._profileHotkeyControl = new HotkeyInputControl
			{
				Name = "ProfileHotkeyInputControl",
				Location = new Point(156, 5),
				Size = new Size(200, 23),
				Enabled = false
			};
			this._profileHotkeyControl.HotkeyChanged += (sender, e) =>
			{
				string selected = this._profilesList.SelectedItem?.ToString();
				if (!string.IsNullOrEmpty(selected))
				{
					this.ProfileHotkeyChanged?.Invoke(selected, this._profileHotkeyControl.Hotkey);
				}
			};

			hotkeyPanel.Controls.Add(hotkeyLabel);
			hotkeyPanel.Controls.Add(this._profileHotkeyControl);

			FlowLayoutPanel buttons = new FlowLayoutPanel
			{
				Dock = DockStyle.Bottom,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true
			};

			Button activateButton = new Button { Name = "ProfileActivateButton", Text = "Activate", Size = new Size(90, 32), Margin = new Padding(3) };
			this.KeepButtonWide(activateButton, 90);
			activateButton.Click += (sender, e) => this.RunAfterClick(this.RaiseActivateSelected);
			this._profileActivateButton = activateButton;

			Button newButton = new Button { Name = "ProfileNewButton", Text = "New", Size = new Size(70, 32), Margin = new Padding(3) };
			this.KeepButtonWide(newButton, 70);
			newButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileNewRequested?.Invoke());
			this._profileNewButton = newButton;

			Button renameButton = new Button { Name = "ProfileRenameButton", Text = "Rename", Size = new Size(70, 32), Margin = new Padding(3) };
			this.KeepButtonWide(renameButton, 70);
			renameButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				if (this._profilesList.SelectedItem != null)
				{
					this.ProfileRenameRequested?.Invoke(this._profilesList.SelectedItem.ToString());
				}
			});
			this._profileRenameButton = renameButton;

			Button deleteButton = new Button { Name = "ProfileDeleteButton", Text = "Delete", Size = new Size(70, 32), Margin = new Padding(3) };
			this.KeepButtonWide(deleteButton, 70);
			this._profileDeleteButton = deleteButton;
			deleteButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				string selected = this._profilesList.SelectedItem?.ToString();
				if (!string.IsNullOrEmpty(selected))
				{
					string prompt = LocalizationExtensions.Format(
						this.TabText("ProfilesTabPage", "DeletePrompt", "Delete profile \"{0}\"? This cannot be undone."),
						"Delete profile \"{0}\"? This cannot be undone.",
						selected);
					string title = this.TabText("ProfilesTabPage", "DeleteTitle", "Delete Profile");
					if (this.ShowConfirmDialog(prompt, title))
					{
						this.ProfileDeleteRequested?.Invoke(selected);
					}
				}
			});

			Button importButton = new Button { Name = "ProfileImportButton", Text = "Import", Size = new Size(80, 32), Margin = new Padding(3) };
			this.KeepButtonWide(importButton, 80);
			importButton.Click += (sender, e) => this.HandleImportButtonClick(importButton);

			Button exportButton = new Button { Name = "ProfileExportButton", Text = "Export Active", Size = new Size(110, 32), Margin = new Padding(3) };
			this.KeepButtonWide(exportButton, 110);
			exportButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileExportRequested?.Invoke());

			Button resetButton = new Button { Name = "ProfileResetButton", Text = "Reset Active to Defaults", Size = new Size(200, 32), Margin = new Padding(3) };
			this.KeepButtonWide(resetButton, 200);
			resetButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileResetRequested?.Invoke());

			buttons.Controls.Add(activateButton);
			buttons.Controls.Add(newButton);
			buttons.Controls.Add(renameButton);
			buttons.Controls.Add(deleteButton);
			buttons.Controls.Add(importButton);
			buttons.SetFlowBreak(importButton, true);
			buttons.Controls.Add(exportButton);
			buttons.Controls.Add(resetButton);

			this._filesAndLogsGroup = new GroupBox
			{
				Name = "FilesAndLogsGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.FilesAndLogsGroupBox", "Files and logs"),
				Dock = DockStyle.Bottom,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(this.LogicalToDeviceUnits(6), this.LogicalToDeviceUnits(4), this.LogicalToDeviceUnits(6), this.LogicalToDeviceUnits(6)),
				Margin = new Padding(this.LogicalToDeviceUnits(3), this.LogicalToDeviceUnits(4), this.LogicalToDeviceUnits(3), this.LogicalToDeviceUnits(2))
			};

			TableLayoutPanel filesTable = new TableLayoutPanel
			{
				Name = "FilesAndLogsTable",
				Dock = DockStyle.Top,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 2,
				RowCount = 5,
				Margin = new Padding(0),
				Padding = new Padding(0)
			};
			filesTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			filesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

			this._profilesFolderTitleLabel = new Label
			{
				Name = "ProfilesFolderLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.ProfilesFolderLabel", "Profiles folder:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 6, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._profilesFolderPathLabel = new Label
			{
				Name = "ProfilesFolderPathLabel",
				Text = string.Empty,
				AutoEllipsis = true,
				AutoSize = true,
				Dock = DockStyle.Fill,
				Margin = new Padding(0, 3, 0, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._appSettingsFolderTitleLabel = new Label
			{
				Name = "AppSettingsFolderLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.AppSettingsFolderLabel", "App settings folder:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 6, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._appSettingsFolderPathLabel = new Label
			{
				Name = "AppSettingsFolderPathLabel",
				Text = string.Empty,
				AutoEllipsis = true,
				AutoSize = true,
				Dock = DockStyle.Fill,
				Margin = new Padding(0, 3, 0, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._storageSourceTitleLabel = new Label
			{
				Name = "StorageSourceLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.StorageSourceLabel", "Location chosen by:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 6, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._storageSourceValueLabel = new Label
			{
				Name = "StorageSourceValueLabel",
				Text = string.Empty,
				AutoSize = true,
				Dock = DockStyle.Fill,
				Margin = new Padding(0, 3, 0, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			FlowLayoutPanel buttonRow = new FlowLayoutPanel
			{
				Name = "FilesAndLogsButtonRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 3, 0, 3)
			};

			this._openFolderButton = new Button
			{
				Name = "OpenFolderButton",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.OpenFolderButton", "Open folder"),
				Width = this.LogicalToDeviceUnits(105),
				Height = this.LogicalToDeviceUnits(28),
				Margin = new Padding(0, 0, 6, 0)
			};
			this.KeepButtonWide(this._openFolderButton, this.LogicalToDeviceUnits(105));
			this._openFolderButton.Click += (sender, e) =>
			{
				if (this.OpenProfilesFolderRequested != null)
				{
					this.OpenProfilesFolderRequested();
				}
				else
				{
					this.OpenFolder(this._profilesDirectory);
				}
			};

			this._openLogFolderButton = new Button
			{
				Name = "OpenLogFolderButton",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.OpenLogFolderButton", "Open log folder"),
				Width = this.LogicalToDeviceUnits(120),
				Height = this.LogicalToDeviceUnits(28),
				Margin = new Padding(0, 0, 6, 0)
			};
			this.KeepButtonWide(this._openLogFolderButton, this.LogicalToDeviceUnits(120));
			this._openLogFolderButton.Click += (sender, e) =>
			{
				if (this.OpenLogFolderRequested != null)
				{
					this.OpenLogFolderRequested();
				}
				else
				{
					this.OpenFolder(AppContext.BaseDirectory);
				}
			};

			buttonRow.Controls.Add(this._openFolderButton);
			buttonRow.Controls.Add(this._openLogFolderButton);

			FlowLayoutPanel logRow = new FlowLayoutPanel
			{
				Name = "FilesAndLogsLogRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 3, 0, 1)
			};

			this._logFilesTitleLabel = new Label
			{
				Name = "LogFilesLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.LogFilesLabel", "Diagnostic logs:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 6, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			// The key is not the control name: ApplyLocalization sets every label from the key named after it, which would
			// put the raw "{0}" text back over the formatted count
			this._logFilesListLabel = new Label
			{
				Name = "LogFilesSummaryLabel",
				Text = LocalizationExtensions.Format(
					this.TabText("ProfilesTabPage", "LogFilesSummary", LogFilesListEnglish), LogFilesListEnglish, DiagnosticLogFileNames.Length),
				AutoEllipsis = true,
				AutoSize = true,
				Margin = new Padding(0, 3, 0, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			logRow.Controls.Add(this._logFilesTitleLabel);
			logRow.Controls.Add(this._logFilesListLabel);

			filesTable.Controls.Add(this._profilesFolderTitleLabel, 0, 0);
			filesTable.Controls.Add(this._profilesFolderPathLabel, 1, 0);
			filesTable.Controls.Add(this._appSettingsFolderTitleLabel, 0, 1);
			filesTable.Controls.Add(this._appSettingsFolderPathLabel, 1, 1);
			filesTable.Controls.Add(this._storageSourceTitleLabel, 0, 2);
			filesTable.Controls.Add(this._storageSourceValueLabel, 1, 2);

			filesTable.Controls.Add(buttonRow, 0, 3);
			filesTable.SetColumnSpan(buttonRow, 2);

			filesTable.Controls.Add(logRow, 0, 4);
			filesTable.SetColumnSpan(logRow, 2);

			this._filesAndLogsGroup.Controls.Add(filesTable);

			this._filesToolTip = FormToolTips.For(this);
			string profilesFolderTip = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfilesTabPage.ProfilesFolder.ToolTip",
				"Folder where profile configuration files are stored");
			this._filesToolTip.SetToolTip(this._profilesFolderTitleLabel, profilesFolderTip);
			this._filesToolTip.SetToolTip(this._profilesFolderPathLabel, profilesFolderTip);

			string appSettingsTip = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfilesTabPage.AppSettingsFolder.ToolTip",
				"Folder where application-wide settings and launcher identity are stored");
			this._filesToolTip.SetToolTip(this._appSettingsFolderTitleLabel, appSettingsTip);
			this._filesToolTip.SetToolTip(this._appSettingsFolderPathLabel, appSettingsTip);

			string storageSourceTip = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfilesTabPage.StorageSource.ToolTip",
				"How the configuration folder was selected");
			this._filesToolTip.SetToolTip(this._storageSourceTitleLabel, storageSourceTip);
			this._filesToolTip.SetToolTip(this._storageSourceValueLabel, storageSourceTip);

			string openFolderTip = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfilesTabPage.OpenFolderButton.ToolTip",
				"Open the profiles folder in Windows Explorer");
			this._filesToolTip.SetToolTip(this._openFolderButton, openFolderTip);

			string openLogFolderTip = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfilesTabPage.OpenLogFolderButton.ToolTip",
				"Open the folder containing diagnostic CSV log files in Windows Explorer");
			this._filesToolTip.SetToolTip(this._openLogFolderButton, openLogFolderTip);

			string logFilesTip = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfilesTabPage.LogFiles.ToolTip",
				"Diagnostic CSV log files written by EVE-O Preview")
				+ Environment.NewLine + string.Join(Environment.NewLine, DiagnosticLogFileNames);
			this._filesToolTip.SetToolTip(this._logFilesTitleLabel, logFilesTip);
			this._filesToolTip.SetToolTip(this._logFilesListLabel, logFilesTip);

			this.UpdateStorageDetailsText();

			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "ProfilesTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(20),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 0),
				Margin = new Padding(0)
			};

			this.ProfilesIntroLabel = new Label
			{
				Name = "ProfilesIntroLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.IntroLabel",
					"Manage profiles, assign hotkeys and icons, and view configuration files and logs."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			topPanel.Controls.Add(this.ProfilesIntroLabel);

			GroupBox profilesGroup = new GroupBox
			{
				Name = "ProfilesGroupBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.ProfilesGroupBox", "Profiles"),
				Dock = DockStyle.Fill
			};
			this.ProfilesGroupBox = profilesGroup;

			profilesGroup.Controls.Add(this._profilesList);
			profilesGroup.Controls.Add(hotkeyPanel);
			profilesGroup.Controls.Add(buttons);
			profilesGroup.Controls.Add(activeProfileTopPanel);
			activeProfileTopPanel.SendToBack();
			this._profilesList.BringToFront();

			UserControl profilesPage = new UserControl
			{
				Name = "ProfilesTabPage",
				Dock = DockStyle.Fill,
				AutoScroll = true,
				MinimumSize = new Size(400, 345)
			};
			profilesPage.SuspendLayout();
			profilesPage.AutoScaleMode = AutoScaleMode.Dpi;
			profilesPage.AutoScaleDimensions = new SizeF(96F, 96F);
			profilesPage.Padding = new Padding(6);

			profilesPage.Controls.Add(profilesGroup);
			profilesPage.Controls.Add(this._filesAndLogsGroup);
			profilesPage.Controls.Add(topPanel);
			topPanel.SendToBack();
			this._filesAndLogsGroup.SendToBack();
			profilesGroup.BringToFront();

			profilesPage.ResumeLayout(false);
			profilesPage.PerformLayout();

			this._profilesPage = profilesPage;
		}

		public void SetStorageDetails(string profilesDirectory, string appSettingsDirectory, StorageLocationSource storageSource)
		{
			this._profilesDirectory = profilesDirectory;
			this._appSettingsDirectory = appSettingsDirectory;
			this._storageSource = storageSource;
			this.UpdateStorageDetailsText();
		}

		private void UpdateStorageDetailsText()
		{
			if (this._profilesFolderPathLabel != null)
			{
				this._profilesFolderPathLabel.Text = this._profilesDirectory ?? string.Empty;
			}

			if (this._appSettingsFolderPathLabel != null)
			{
				this._appSettingsFolderPathLabel.Text = this._appSettingsDirectory ?? string.Empty;
			}

			if (this._storageSourceValueLabel != null)
			{
				string keySuffix;
				string defaultText;
				switch (this._storageSource)
				{
					case StorageLocationSource.UserAppdata:
						keySuffix = "StorageSourceUserAppdata";
						defaultText = "Command-line argument (--userappdata)";
						break;
					case StorageLocationSource.DefaultAppData:
						keySuffix = "StorageSourceDefault";
						defaultText = "Default (AppData)";
						break;
					case StorageLocationSource.AutomaticAppDataFallback:
						keySuffix = "StorageSourceFallback";
						defaultText = "Automatic AppData fallback";
						break;
					case StorageLocationSource.ApplicationDirectory:
					default:
						keySuffix = "StorageSourceApplication";
						defaultText = "Application folder";
						break;
				}
				this._storageSourceValueLabel.Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.{keySuffix}", defaultText);
			}
		}

		public virtual void OpenFolder(string path)
		{
			if (this.FolderOpener != null)
			{
				this.FolderOpener(path);
				return;
			}

			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			try
			{
				if (Directory.Exists(path))
				{
					Process.Start(new ProcessStartInfo
					{
						FileName = path,
						UseShellExecute = true
					});
				}
			}
			catch (Exception)
			{
				// Ignore failure to open folder in explorer (e.g. headless or explorer disabled)
			}
		}

		private void RaiseActivateSelected()
		{
			if (this._profilesList?.SelectedItem != null)
			{
				this.ProfileActivateRequested?.Invoke(this._profilesList.SelectedItem.ToString());
			}
		}

		public void SetProfiles(IReadOnlyList<string> names, string activeName)
		{
			if (this._profilesList != null)
			{
				this._profilesList.BeginUpdate();
				this._profilesList.Items.Clear();
				foreach (string name in names)
				{
					this._profilesList.Items.Add(name);
				}
				this._profilesList.SelectedItem = activeName;
				this._profilesList.EndUpdate();
			}

			if (this._activeProfileComboBox != null)
			{
				this._suppressProfileComboEvents = true;
				this._activeProfileComboBox.BeginUpdate();
				this._activeProfileComboBox.Items.Clear();
				foreach (string name in names)
				{
					this._activeProfileComboBox.Items.Add(name);
				}
				this._activeProfileComboBox.SelectedItem = activeName;
				this._activeProfileComboBox.EndUpdate();
				this._suppressProfileComboEvents = false;
			}

			this._activeProfileName = activeName;
			this.UpdateProfileActionButtons();
			this.RefreshActiveProfileLabel();

			this.RebuildProfilesTrayMenu(names, activeName);
		}

		// "Active profile: <name>", in the window's language. The label has no name of its own: ApplyLocalization would
		// replace its text with the text without the profile's name
		private void RefreshActiveProfileLabel()
		{
			if (this._activeProfileLabel != null)
			{
				this._activeProfileLabel.Text = LocalizationExtensions.Format(this.TabText("ProfilesTabPage", "ActiveProfileText", "Active profile: {0}"), "Active profile: {0}", this._activeProfileName);
			}

			if (this._activeProfileTopLabel != null)
			{
				this._activeProfileTopLabel.Text = LocalizationExtensions.GetString("MainForm.ActiveProfileLabel", "Active profile:");
				this.UpdateTopBarLayout();
			}
		}

		private void RebuildProfilesTrayMenu(IReadOnlyList<string> names, string activeName)
		{
			if (this.NotifyIcon?.ContextMenuStrip == null)
			{
				return;
			}

			if (this._profilesTrayMenuItem == null)
			{
				this._profilesTrayMenuItem = new ToolStripMenuItem(LocalizationExtensions.GetString($"{this.Name}.ProfilesTrayMenuItem", "Profiles")) { Name = "ProfilesTrayMenuItem" };
				this.NotifyIcon.ContextMenuStrip.Items.Insert(0, this._profilesTrayMenuItem);
			}

			this._profilesTrayMenuItem.DropDownItems.Clear();
			foreach (string name in names)
			{
				string captured = name;
				ToolStripMenuItem item = new ToolStripMenuItem(name)
				{
					Checked = string.Equals(name, activeName, StringComparison.OrdinalIgnoreCase)
				};
				item.Click += (sender, e) => this.ProfileActivateRequested?.Invoke(captured);
				this._profilesTrayMenuItem.DropDownItems.Add(item);
			}
		}

		public string PromptForProfileName()
		{
			return this.ShowTextInputDialog(this.TabText("ProfilesTabPage", "NewProfilePrompt", "Profile name:"),
				this.TabText("ProfilesTabPage", "NewProfileTitle", "New Profile"), "");
		}

		public string PromptForProfileRename(string currentName)
		{
			return this.ShowTextInputDialog(this.TabText("ProfilesTabPage", "RenameProfilePrompt", "New profile name:"),
				this.TabText("ProfilesTabPage", "RenameProfileTitle", "Rename Profile"), currentName ?? "");
		}

		public void SelectProfileInList(string name)
		{
			if (this._profilesList != null && !string.IsNullOrEmpty(name))
			{
				this._profilesList.SelectedItem = name;
			}
		}

		public void SetProfileHotkey(string profileName, Keys hotkey)
		{
			if (string.Equals(this._profilesList?.SelectedItem?.ToString(), profileName, StringComparison.OrdinalIgnoreCase))
			{
				this._profileHotkeyControl?.SetHotkeySilently(hotkey);
			}
		}

		public bool PromptResetToDefaults()
		{
			string profileName = this._activeProfileName ?? "current";
			string prompt = LocalizationExtensions.Format(
				this.TabText("ProfilesTabPage", "ResetPrompt", "Reset profile \"{0}\" to default settings? This cannot be undone."),
				"Reset profile \"{0}\" to default settings? This cannot be undone.",
				profileName);
			return this.ShowConfirmDialog(
				prompt,
				this.TabText("ProfilesTabPage", "ResetTitle", "Reset to Defaults"));
		}

		public string PromptExportPath()
		{
			using (SaveFileDialog dialog = new SaveFileDialog())
			{
				dialog.Title = this.TabText("ProfilesTabPage", "ExportTitle", "Export Configuration");
				dialog.Filter = "EVE-O Preview config (*.json)|*.json|All files (*.*)|*.*";
				dialog.FileName = "eve-o-preview-config.json";
				return (this.ShowCommonDialog(dialog) == DialogResult.OK) ? dialog.FileName : null;
			}
		}

		public string PromptImportPath()
		{
			using (OpenFileDialog dialog = new OpenFileDialog())
			{
				dialog.Title = this.TabText("ProfilesTabPage", "ImportTitle", "Import Configuration");
				dialog.Filter = "EVE-O Preview config (*.json)|*.json|EVE-X-Preview (*.json)|EVE-X-Preview.json|EVE MultiPreview (*.json)|EVE MultiPreview.json|EVE-APM Preview (*.ini)|*.ini|All files (*.*)|*.*";
				dialog.CheckFileExists = true;
				return (this.ShowCommonDialog(dialog) == DialogResult.OK) ? dialog.FileName : null;
			}
		}

		public string PromptImportFolder()
		{
			using (FolderBrowserDialog dialog = new FolderBrowserDialog())
			{
				dialog.Description = this.TabText("ProfilesTabPage", "ImportFolderTitle", "Select a folder containing profiles (such as an EVE-APM profiles folder)");
				return (this.ShowCommonDialog(dialog) == DialogResult.OK) ? dialog.SelectedPath : null;
			}
		}

		internal ContextMenuStrip LastImportMenu { get; private set; }

		private void HandleImportButtonClick(Button importButton)
		{
			this.LastImportMenu?.Dispose();
			IReadOnlyList<Configuration.Import.DiscoveredConfigFile> files = this.DiscoveredImportFilesRequested?.Invoke();
			ContextMenuStrip menu = new ContextMenuStrip();
			this.LastImportMenu = menu;
			menu.Closed += (s, e) =>
			{
				if (System.Threading.SynchronizationContext.Current != null)
				{
					System.Threading.SynchronizationContext.Current.Post(_ => menu.Dispose(), null);
				}
				else
				{
					menu.Dispose();
				}
			};
			if (files != null && files.Count > 0)
			{
				foreach (Configuration.Import.DiscoveredConfigFile file in files)
				{
					string capturedPath = file.Path;
					ToolStripMenuItem item = new ToolStripMenuItem($"{file.Path} ({file.LastModified:yyyy-MM-dd HH:mm})");
					item.Click += (s, e) => this.RunAfterClick(() => this.ProfileImportRequested?.Invoke(capturedPath));
					menu.Items.Add(item);
				}
				menu.Items.Add(new ToolStripSeparator());
			}

			ToolStripMenuItem otherItem = new ToolStripMenuItem(this.TabText("ProfilesTabPage", "ImportOtherFile", "Other file..."));
			otherItem.Click += (s, e) => this.RunAfterClick(() =>
			{
				string path = this.PromptImportPath();
				if (!string.IsNullOrEmpty(path))
				{
					this.ProfileImportRequested?.Invoke(path);
				}
			});
			menu.Items.Add(otherItem);

			ToolStripMenuItem folderItem = new ToolStripMenuItem(this.TabText("ProfilesTabPage", "ImportOtherFolder", "Other folder..."));
			folderItem.Click += (s, e) => this.RunAfterClick(() =>
			{
				string folder = this.PromptImportFolder();
				if (!string.IsNullOrEmpty(folder))
				{
					this.ProfileImportRequested?.Invoke(folder);
				}
			});
			menu.Items.Add(folderItem);

			menu.Show(importButton, new Point(0, importButton.Height));
		}

		public ProfileImportChoice PromptProfileImportPreview(Configuration.Import.ProfileImportReport report, string defaultName, Func<string, bool> isNameTaken)
		{
			using (ProfileImportDialog dialog = new ProfileImportDialog(report, defaultName, isNameTaken, this))
			{
				this.StyleSettingsPopup(dialog);
				this.ThemeSettingsPopup(dialog);
				return (this.ShowModalDialog(dialog) == DialogResult.OK) ? dialog.Choice : null;
			}
		}

		public Action<string> ProfileActivateRequested { get; set; }
		public Action ProfileNewRequested { get; set; }
		public Action<string> ProfileRenameRequested { get; set; }
		public Action<string> ProfileDeleteRequested { get; set; }
		public Action ProfileResetRequested { get; set; }
		public Action ProfileExportRequested { get; set; }
		public Action<string> ProfileImportRequested { get; set; }
		public Func<IReadOnlyList<Configuration.Import.DiscoveredConfigFile>> DiscoveredImportFilesRequested { get; set; }
		public Action<string> ProfileSelected { get; set; }
		public Action<string, Keys> ProfileHotkeyChanged { get; set; }

		private void IconCombo_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (this._suppressEvents)
			{
				return;
			}

			string selected = (this.IconCombo.SelectedItem as IconChoiceItem)?.Id ?? this.IconCombo.SelectedItem?.ToString();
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
