using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// Debug mode's card and its reminder, as the presenter sees them; wired as ILaunchGroupsView is, so IMainFormView keeps its
	// members
	public interface IDebugModeView
	{
		Action<bool> DebugModeChanged { get; set; }
		Action DeleteLogsRequested { get; set; }
		// The Profiles page was shown: the card's folder size is read again
		Action DebugModeCardShown { get; set; }
		// The clients the active profile has settings for ("EVE - Name"), asked for when Collect diagnostics leaves character names
		// out. A default member, like the view's others: a view with no card ignores it
		Func<IReadOnlyList<string>> DiagnosticsClientTitles { get => null; set { } }
		void SetDebugMode(bool on, string folder, long folderBytes);
		void ShowDebugModeReminder(int days, int sessions, long folderBytes, Action<Services.Implementation.DebugModeReminderChoice> chosen);
	}

	public partial class MainForm : IDebugModeView
	{
		private string _activeProfileName;
		// Profiles tab + tray submenu.
		private ListBox _profilesList;
		private Button _profileNewButton;
		private Button _profileDuplicateButton;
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
		public Button ProfileDuplicateButton => this._profileDuplicateButton;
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

		public Action OpenProfilesFolderRequested { get; set; }
		public Action OpenLogFolderRequested { get; set; }

		// The diagnostic CSV logs debug mode writes, from the logs' own list (DiagnosticLogs.All), so a new log is listed by itself
		private static readonly string[] DiagnosticLogFileNames = DiagnosticLogs.All.ToArray();
		private const string LogFilesListEnglish = "EVE-O-Preview-*.csv in the log folder ({0} logs)";

		// Debug mode's part of the Files and logs card: the setting, what the logs hold, the folder with its size, and Delete the
		// logs beside Open log folder. The presenter wires it (MainFormPresenter.Profiles.cs)
		private CheckBox _debugModeCheckBox;
		private Label _debugModeNoteLabel;
		private Label _logFolderTitleLabel;
		private Label _logFolderPathLabel;
		private Label _logFolderSizeLabel;
		private Button _deleteLogsButton;
		private string _logFolder = string.Empty;
		private long _logFolderBytes;

		public CheckBox DebugModeCheckBox => this._debugModeCheckBox;
		public Label LogFolderPathLabel => this._logFolderPathLabel;
		public Label LogFolderSizeLabel => this._logFolderSizeLabel;
		public Button DeleteLogsButton => this._deleteLogsButton;
		public Action<bool> DebugModeChanged { get; set; }
		public Action DeleteLogsRequested { get; set; }
		public Action DebugModeCardShown { get; set; }
		// Write a snapshot beside Delete the logs, and its line, the card's last row
		private Services.Diagnostics.SnapshotControls _snapshot;
		internal Services.Diagnostics.SnapshotControls Snapshot => this._snapshot;
		// Collect diagnostics under it; the presenter says which clients the profile has settings for, for the names to leave out
		private Services.Diagnostics.DiagnosticsControls _diagnostics;
		internal Services.Diagnostics.DiagnosticsControls Diagnostics => this._diagnostics;
		public Func<IReadOnlyList<string>> DiagnosticsClientTitles { get; set; }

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
				// this row, the list, the hotkey row, the buttons and the files card all start at the card's content edge (no
				// padding or margin at the left)
				Padding = new Padding(0, 2, 2, 2),
				Margin = new Padding(0)
			};

			this._activeProfileLabel = new Label
			{
				Name = "ActiveProfileLabel",
				Text = "Active profile:",
				AutoSize = true,
				Margin = new Padding(0, 7, 12, 3)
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
			this.IconCombo.Items.AddRange(this.BuildIconChoices());
			this.FitIconComboWidth();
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
				Location = new Point(0, 7),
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
				WrapContents = true,
				Margin = new Padding(0)
			};

			// The margins of the buttons: the first of each row starts at the card's content edge, and the gap between two buttons is 6 px
			Button activateButton = new Button { Name = "ProfileActivateButton", Text = "Activate", Size = new Size(90, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(activateButton, 90);
			activateButton.Click += (sender, e) => this.RunAfterClick(this.RaiseActivateSelected);
			this._profileActivateButton = activateButton;

			Button newButton = new Button { Name = "ProfileNewButton", Text = "New", Size = new Size(70, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(newButton, 70);
			newButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileNewRequested?.Invoke());
			this._profileNewButton = newButton;

			Button duplicateButton = new Button { Name = "ProfileDuplicateButton", Text = "Duplicate", Size = new Size(85, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(duplicateButton, 85);
			duplicateButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileDuplicateRequested?.Invoke());
			this._profileDuplicateButton = duplicateButton;

			Button renameButton = new Button { Name = "ProfileRenameButton", Text = "Rename", Size = new Size(70, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(renameButton, 70);
			renameButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				if (this._profilesList.SelectedItem != null)
				{
					this.ProfileRenameRequested?.Invoke(this._profilesList.SelectedItem.ToString());
				}
			});
			this._profileRenameButton = renameButton;

			Button deleteButton = new Button { Name = "ProfileDeleteButton", Text = "Delete", Size = new Size(70, 26), Margin = new Padding(0, 3, 6, 3) };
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

			Button importButton = new Button { Name = "ProfileImportButton", Text = "Import", Size = new Size(80, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(importButton, 80);
			importButton.Click += (sender, e) => this.HandleImportButtonClick(importButton);

			Button exportButton = new Button { Name = "ProfileExportButton", Text = "Export Active", Size = new Size(110, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(exportButton, 110);
			exportButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileExportRequested?.Invoke());

			Button resetButton = new Button { Name = "ProfileResetButton", Text = "Reset Active to Defaults", Size = new Size(200, 26), Margin = new Padding(0, 3, 6, 3) };
			this.KeepButtonWide(resetButton, 200);
			resetButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileResetRequested?.Invoke());

			buttons.Controls.Add(activateButton);
			buttons.Controls.Add(newButton);
			buttons.Controls.Add(duplicateButton);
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
				RowCount = 12,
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
				Height = this.LogicalToDeviceUnits(26),
				Margin = new Padding(0, 0, 6, 0)
			};
			this.KeepButtonWide(this._openFolderButton, this.LogicalToDeviceUnits(105));
			// The presenter opens the folder (MainFormPresenter.OpenProfilesFolder, through OpenFolder); it always sets both actions
			this._openFolderButton.Click += (sender, e) => this.OpenProfilesFolderRequested?.Invoke();

			this._openLogFolderButton = new Button
			{
				Name = "OpenLogFolderButton",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.OpenLogFolderButton", "Open log folder"),
				Width = this.LogicalToDeviceUnits(120),
				Height = this.LogicalToDeviceUnits(26),
				Margin = new Padding(0, 0, 6, 0)
			};
			this.KeepButtonWide(this._openLogFolderButton, this.LogicalToDeviceUnits(120));
			this._openLogFolderButton.Click += (sender, e) => this.OpenLogFolderRequested?.Invoke();

			this._deleteLogsButton = new Button
			{
				Name = "DeleteLogsButton",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.DeleteLogsButton", "Delete the logs"),
				Width = this.LogicalToDeviceUnits(120),
				Height = this.LogicalToDeviceUnits(26),
				Margin = new Padding(0, 0, 6, 0)
			};
			this.KeepButtonWide(this._deleteLogsButton, this.LogicalToDeviceUnits(120));
			this._deleteLogsButton.Click += (sender, e) => this.DeleteLogsRequested?.Invoke();

			buttonRow.Controls.Add(this._openFolderButton);
			buttonRow.Controls.Add(this._openLogFolderButton);
			buttonRow.Controls.Add(this._deleteLogsButton);
			this._snapshot = new Services.Diagnostics.SnapshotControls(this, () => this._activeProfileName);
			buttonRow.Controls.Add(this._snapshot.Button);
			this._diagnostics = new Services.Diagnostics.DiagnosticsControls(this, () => this._profilesDirectory, () => this._activeProfileName,
				() => this._appSettingsDirectory, () => this.DiagnosticsClientTitles?.Invoke());

			this.BuildDebugModeControls();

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
				Text = this.LogFilesSummaryText(),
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

			filesTable.Controls.Add(this._debugModeCheckBox, 0, 3);
			filesTable.SetColumnSpan(this._debugModeCheckBox, 2);
			filesTable.Controls.Add(this._debugModeNoteLabel, 0, 4);
			filesTable.SetColumnSpan(this._debugModeNoteLabel, 2);
			filesTable.Controls.Add(this._logFolderTitleLabel, 0, 5);
			filesTable.Controls.Add(this._logFolderPathLabel, 1, 5);
			filesTable.Controls.Add(this._logFolderSizeLabel, 0, 6);
			filesTable.SetColumnSpan(this._logFolderSizeLabel, 2);

			filesTable.Controls.Add(buttonRow, 0, 7);
			filesTable.SetColumnSpan(buttonRow, 2);

			filesTable.Controls.Add(logRow, 0, 8);
			filesTable.SetColumnSpan(logRow, 2);
			filesTable.Controls.Add(this._snapshot.Note, 0, 9);
			filesTable.SetColumnSpan(this._snapshot.Note, 2);
			filesTable.Controls.Add(this._diagnostics.Row, 0, 10);
			filesTable.SetColumnSpan(this._diagnostics.Row, 2);
			filesTable.Controls.Add(this._diagnostics.Note, 0, 11);
			filesTable.SetColumnSpan(this._diagnostics.Note, 2);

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

			this._filesToolTip.SetToolTip(this._debugModeCheckBox, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfilesTabPage.DebugModeCheckBox.ToolTip", DebugModeToolTipEnglish));
			this.UpdateStorageDetailsText();

			FlowLayoutPanel topPanel = new FlowLayoutPanel
			{
				Name = "ProfilesTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(20),
				AutoSize = false,
				WrapContents = false,
				// The page's padding carries Ui.PageContentInset on this page (ApplyV6PageStyle), where the other pages' intro lines carry it
				Padding = new Padding(0, 2, 2, 0),
				Margin = new Padding(0)
			};

			this.ProfilesIntroLabel = new Label
			{
				Name = "ProfilesIntroLabel",
				Text = this.ProfilesIntroText(),
				AutoSize = true,
				Margin = new Padding(0, 2, 2, 0)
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
			// Docked cards ignore their margins, so the gap every other page has between its stacked cards (Ui.GroupGap) is a docked strip here
			Panel cardGap = new Panel { Name = "ProfilesCardGap", Dock = DockStyle.Bottom, Height = this.LogicalToDeviceUnits(Ui.GroupGap), BackColor = Color.Transparent };
			profilesPage.Controls.Add(cardGap);
			profilesPage.Controls.Add(this._filesAndLogsGroup);
			profilesPage.Controls.Add(topPanel);
			topPanel.SendToBack();
			cardGap.SendToBack();
			this._filesAndLogsGroup.SendToBack();
			profilesGroup.BringToFront();

			profilesPage.ResumeLayout(false);
			profilesPage.PerformLayout();

			// The page stays tall enough for a few rows of the profile list; a window shorter than that scrolls the page
			new Services.Diagnostics.ProfilesPageFloor(profilesPage, profilesGroup, this._profilesList,
				new Control[] { topPanel, cardGap, this._filesAndLogsGroup }, profilesPage.MinimumSize.Height, this.UpdatePageHostLayout).Update();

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

			if (this._logFolderSizeLabel != null)
			{
				this._logFolderSizeLabel.Text = this.LogFolderSizeText();
			}
		}

		private const string DebugModeToolTipEnglish =
			"Writes diagnostic CSV logs to the log folder, for a bug report: send the folder. EVE-O writes no log while it is off; the crash dump is always written. It stays on until you turn it off, and EVE-O reminds you after 10 starts and 7 days. Default: Off";

		// The card's debug mode controls; their rows are placed by InitProfilesTab
		private void BuildDebugModeControls()
		{
			this._debugModeCheckBox = new CheckBox
			{
				Name = "DebugModeCheckBox",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.DebugModeCheckBox", "Debug mode: write diagnostic logs"),
				AutoSize = true,
				Margin = new Padding(0, 6, 0, 0)
			};
			this._debugModeCheckBox.CheckedChanged += (sender, e) => this.DebugModeChanged?.Invoke(this._debugModeCheckBox.Checked);

			this._debugModeNoteLabel = new Label
			{
				Name = "DebugModeNoteLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.DebugModeNoteLabel",
					"The logs hold character names, window titles, labels and process ids. Look at them before you send them."),
				AutoSize = true,
				MaximumSize = new Size(this.LogicalToDeviceUnits(560), 0),
				Margin = new Padding(this.LogicalToDeviceUnits(17), 0, 0, 3)
			};

			this._logFolderTitleLabel = new Label
			{
				Name = "LogFolderLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ProfilesTabPage.LogFolderLabel", "Log folder:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 6, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._logFolderPathLabel = new Label
			{
				Name = "LogFolderPathLabel",
				Text = string.Empty,
				AutoEllipsis = true,
				AutoSize = true,
				Dock = DockStyle.Fill,
				Margin = new Padding(0, 3, 0, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			// What the folder holds now, under the path; named apart from its keys, as the log summary is: ApplyLocalization would put
			// a raw "{0}" text over it
			this._logFolderSizeLabel = new Label
			{
				Name = "LogFolderSizeLabel",
				Text = this.LogFolderSizeText(),
				AutoSize = true,
				MaximumSize = new Size(this.LogicalToDeviceUnits(560), 0),
				Margin = new Padding(this.LogicalToDeviceUnits(17), 0, 0, 3)
			};

			// The size is read again whenever the page comes up, so a player sees what has built up since
			this._filesAndLogsGroup.VisibleChanged += (sender, e) =>
			{
				if (this._filesAndLogsGroup.Visible)
				{
					this.DebugModeCardShown?.Invoke();
				}
			};
		}

		// Shown by the presenter: the setting, the folder and what it holds now
		public void SetDebugMode(bool on, string folder, long folderBytes)
		{
			this._logFolder = folder ?? string.Empty;
			this._logFolderBytes = folderBytes;
			if (this._debugModeCheckBox != null)
			{
				this._debugModeCheckBox.Checked = on;
			}

			if (this._logFolderPathLabel != null)
			{
				this._logFolderPathLabel.Text = this._logFolder;
				this._filesToolTip?.SetToolTip(this._logFolderPathLabel, this._logFolder);
			}

			if (this._logFolderSizeLabel != null)
			{
				this._logFolderSizeLabel.Text = this.LogFolderSizeText();
			}
		}

		// "The logs take 38.2 MB now.", or that the folder is not there yet
		private string LogFolderSizeText()
		{
			const string sizeEnglish = "The logs take {0} now.";
			const string absentEnglish = "Not made yet: debug mode has written nothing.";
			if ((this._logFolderBytes <= 0) && ((this._logFolder.Length == 0) || !Directory.Exists(this._logFolder)))
			{
				return this.TabText(ProfilesPage, "LogFolderAbsent", absentEnglish);
			}

			return LocalizationExtensions.Format(this.TabText(ProfilesPage, "LogFolderSize", sizeEnglish), sizeEnglish, this.SizeText(this._logFolderBytes));
		}

		// A size as the card and the reminder say it: KB below a megabyte, MB with one decimal from there
		internal string SizeText(long bytes)
		{
			const string kilobytesEnglish = "{0} KB";
			const string megabytesEnglish = "{0} MB";
			if (bytes < 1024 * 1024)
			{
				string kilobytes = ((bytes + 1023) / 1024).ToString("N0", System.Globalization.CultureInfo.CurrentCulture);
				return LocalizationExtensions.Format(this.TabText(ProfilesPage, "SizeKilobytes", kilobytesEnglish), kilobytesEnglish, kilobytes);
			}

			string megabytes = (bytes / (1024.0 * 1024.0)).ToString("N1", System.Globalization.CultureInfo.CurrentCulture);
			return LocalizationExtensions.Format(this.TabText(ProfilesPage, "SizeMegabytes", megabytesEnglish), megabytesEnglish, megabytes);
		}

		public void OpenFolder(string path)
		{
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
			this.SetProfiles(names, activeName, null);
		}

		public void SetProfiles(IReadOnlyList<string> names, string activeName, IReadOnlyDictionary<string, string> icons)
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

			this._activeProfileName = activeName;
			this.SetProfileIconsRowProfiles(names, activeName, icons);
			this.UpdateProfileActionButtons();
			this.RefreshActiveProfileLabel();

			this.RebuildProfilesTrayMenu(names, activeName);
			this.UpdateTopBarLayout();
		}

		// "Active profile: <name>", in the window's language. The label has no name of its own: ApplyLocalization would
		// replace its text with the text without the profile's name
		private void RefreshActiveProfileLabel()
		{
			if (this._activeProfileLabel != null)
			{
				this._activeProfileLabel.Text = LocalizationExtensions.Format(this.TabText("ProfilesTabPage", "ActiveProfileText", "Active profile: {0}"), "Active profile: {0}", this._activeProfileName);
			}

			this.UpdateTopBarLayout();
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

		public Action<string> ProfileActivateRequested { get; set; }
		public Action ProfileNewRequested { get; set; }
		public Action ProfileDuplicateRequested { get; set; }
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
