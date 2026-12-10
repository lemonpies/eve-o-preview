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
	// The "EVE-O files and logs" card (the design rule of 2026-11-26): the folders of the profiles and the app settings, debug mode and its
	// logs, Write a snapshot and Collect diagnostics. It was the Profiles page's second card, where it left the profile list no row at the
	// window's sizes; it is now in a window of its own (FilesAndLogsForm), which the Setup page's sixth launcher card opens, with the
	// controls, names and order it had. The card is made with the window when the button is clicked (the search chooses debug mode) and
	// disposed with it when it closes (plan 9.2 rule 1): nothing of it exists while the window is closed. What the presenter pushes
	// (SetStorageDetails, SetDebugMode) is kept here meanwhile, and the card shows it when it is made. Its locale keys are the Setup page's
	public partial class MainForm : IDebugModeView
	{
		// The Profiles card's widest content earlier gave the card its own limits: the Files and logs card is never narrower than it (this
		// file)
		private const int ProfilesCardMaxContent = 440;

		// The page whose locale block holds the card's texts
		private const string FilesAndLogsPage = "GeneralTabPage";

		// The open window, or null
		private FilesAndLogsForm _filesAndLogsWindow;

		// Test seam: runs the window in place of ShowDialog (null: shown modally). A test acts on the window while it is open, and no
		// window is shown
		internal Action<DialogBase> FilesAndLogsWindowRun = null;

		// The open window, or null
		internal FilesAndLogsForm FilesAndLogsWindow => this._filesAndLogsWindow;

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
		private FlowLayoutPanel _filesButtonRow;
		private FlowLayoutPanel _filesLogRow;
		private ToolTip _filesToolTip;
		// The card's row margins in logical px, kept at its first fit (ScaleFilesAndLogsMargins)
		private Dictionary<Control, Padding> _filesAndLogsMargins;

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

		// Debug mode's part of the card: the setting, what the logs hold, the folder with its size, and Delete the logs beside Open log
		// folder. The presenter wires it (MainFormPresenter.Profiles.cs)
		private CheckBox _debugModeCheckBox;
		private Label _debugModeNoteLabel;
		private Label _logFolderTitleLabel;
		private Label _logFolderPathLabel;
		private Label _logFolderSizeLabel;
		private Button _deleteLogsButton;
		private bool _debugModeOn;
		private string _logFolder = string.Empty;
		private long _logFolderBytes;

		public CheckBox DebugModeCheckBox => this._debugModeCheckBox;
		public Label LogFolderPathLabel => this._logFolderPathLabel;
		public Label LogFolderSizeLabel => this._logFolderSizeLabel;
		public Button DeleteLogsButton => this._deleteLogsButton;
		public Action<bool> DebugModeChanged { get; set; }
		public Action DeleteLogsRequested { get; set; }
		public Action DebugModeCardShown { get; set; }
		// Write a snapshot beside Delete the logs, and its line
		private Services.Diagnostics.SnapshotControls _snapshot;
		internal Services.Diagnostics.SnapshotControls Snapshot => this._snapshot;
		// Collect diagnostics under it; the presenter says which clients the profile has settings for, for the names to leave out
		private Services.Diagnostics.DiagnosticsControls _diagnostics;
		internal Services.Diagnostics.DiagnosticsControls Diagnostics => this._diagnostics;
		public Func<IReadOnlyList<string>> DiagnosticsClientTitles { get; set; }

		// The window as the button makes it: built with its card, wired, registered as the open one until it is disposed
		internal FilesAndLogsForm BuildFilesAndLogsWindow()
		{
			FilesAndLogsForm window = new FilesAndLogsForm(this);
			this.ThemeSettingsPopup(window);
			// A right click on the debug mode box resets it, through the card's own path (MainForm.ResetMenu.cs)
			this.AttachDebugModeResetMenu(this._debugModeCheckBox);
			this._filesAndLogsWindow = window;
			window.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._filesAndLogsWindow, window))
				{
					this._filesAndLogsWindow = null;
					this.ForgetFilesAndLogsCard();
				}

				this.RecreateIfWaiting();
			};

			// The folder's size is read again whenever the card is made, so a player sees what has built up since
			this.DebugModeCardShown?.Invoke();
			return window;
		}

		// The "EVE-O files and logs…" button was clicked (or the search chose debug mode): the window, until it is closed. focusControl:
		// the name of the control to focus, or null
		internal void ShowFilesAndLogsWindow(string focusControl = null)
		{
			if (this._filesAndLogsWindow != null)
			{
				return;
			}

			FilesAndLogsForm window = this.BuildFilesAndLogsWindow();
			this.RunPopup(window, this.FilesAndLogsWindowRun, focusControl);
		}

		// The card, its controls held in the fields above; its tooltips are on the window's own ToolTip, which is disposed with it
		internal GroupBox BuildFilesAndLogsCard(Form window)
		{
			this._filesAndLogsGroup = new GroupBox
			{
				Name = "FilesAndLogsGroupBox",
				Text = this.TabText(FilesAndLogsPage, "FilesAndLogsGroupBox", "EVE-O files and logs"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(Ui.Px(this, 6), Ui.Px(this, 4), Ui.Px(this, 6), Ui.Px(this, 6)),
				Margin = new Padding(Ui.Px(this, 3), Ui.Px(this, 4), Ui.Px(this, 3), Ui.Px(this, 2))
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
				Text = this.TabText(FilesAndLogsPage, "ProfilesFolderLabel", "Profiles folder:"),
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
				Text = this.TabText(FilesAndLogsPage, "AppSettingsFolderLabel", "App settings folder:"),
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
				Text = this.TabText(FilesAndLogsPage, "StorageSourceLabel", "Location chosen by:"),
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

			this._filesButtonRow = new FlowLayoutPanel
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
				Text = this.TabText(FilesAndLogsPage, "OpenFolderButton", "Open folder"),
				Width = Ui.Px(this, 105),
				Height = Ui.Px(this, 26),
				Margin = new Padding(0, 0, 6, 0)
			};
			this.KeepButtonWide(this._openFolderButton, Ui.Px(this, 105));
			// The presenter opens the folder (MainFormPresenter.OpenProfilesFolder, through OpenFolder); it always sets both actions
			this._openFolderButton.Click += (sender, e) => this.OpenProfilesFolderRequested?.Invoke();

			this._openLogFolderButton = new Button
			{
				Name = "OpenLogFolderButton",
				Text = this.TabText(FilesAndLogsPage, "OpenLogFolderButton", "Open log folder"),
				Width = Ui.Px(this, 120),
				Height = Ui.Px(this, 26),
				Margin = new Padding(0, 0, 6, 0)
			};
			this.KeepButtonWide(this._openLogFolderButton, Ui.Px(this, 120));
			this._openLogFolderButton.Click += (sender, e) => this.OpenLogFolderRequested?.Invoke();

			this._deleteLogsButton = new Button
			{
				Name = "DeleteLogsButton",
				Text = this.TabText(FilesAndLogsPage, "DeleteLogsButton", "Delete the logs"),
				Width = Ui.Px(this, 120),
				Height = Ui.Px(this, 26),
				Margin = new Padding(0, 0, 6, 0)
			};
			this.KeepButtonWide(this._deleteLogsButton, Ui.Px(this, 120));
			this._deleteLogsButton.Click += (sender, e) => this.DeleteLogsRequested?.Invoke();

			this._filesButtonRow.Controls.Add(this._openFolderButton);
			this._filesButtonRow.Controls.Add(this._openLogFolderButton);
			this._filesButtonRow.Controls.Add(this._deleteLogsButton);
			this._snapshot = new Services.Diagnostics.SnapshotControls(this, () => this._activeProfileName);
			this._filesButtonRow.Controls.Add(this._snapshot.Button);
			this._diagnostics = new Services.Diagnostics.DiagnosticsControls(this, () => this._profilesDirectory, () => this._activeProfileName,
				() => this._appSettingsDirectory, () => this.DiagnosticsClientTitles?.Invoke());

			this.BuildDebugModeControls();

			this._filesLogRow = new FlowLayoutPanel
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
				Text = this.TabText(FilesAndLogsPage, "LogFilesLabel", "Diagnostic logs:"),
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

			this._filesLogRow.Controls.Add(this._logFilesTitleLabel);
			this._filesLogRow.Controls.Add(this._logFilesListLabel);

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

			filesTable.Controls.Add(this._filesButtonRow, 0, 7);
			filesTable.SetColumnSpan(this._filesButtonRow, 2);

			filesTable.Controls.Add(this._filesLogRow, 0, 8);
			filesTable.SetColumnSpan(this._filesLogRow, 2);
			filesTable.Controls.Add(this._snapshot.Note, 0, 9);
			filesTable.SetColumnSpan(this._snapshot.Note, 2);
			filesTable.Controls.Add(this._diagnostics.Row, 0, 10);
			filesTable.SetColumnSpan(this._diagnostics.Row, 2);
			filesTable.Controls.Add(this._diagnostics.Note, 0, 11);
			filesTable.SetColumnSpan(this._diagnostics.Note, 2);

			this._filesAndLogsGroup.Controls.Add(filesTable);

			this._filesToolTip = FormToolTips.For(window);
			this.ApplyFilesAndLogsToolTips();
			this.UpdateStorageDetailsText();
			return this._filesAndLogsGroup;
		}

		// The card's tooltips in the window's language
		private void ApplyFilesAndLogsToolTips()
		{
			if (this._filesToolTip == null)
			{
				return;
			}

			string profilesFolderTip = this.TabText(FilesAndLogsPage, "ProfilesFolder.ToolTip", "Folder where profile configuration files are stored");
			this._filesToolTip.SetToolTip(this._profilesFolderTitleLabel, profilesFolderTip);
			this._filesToolTip.SetToolTip(this._profilesFolderPathLabel, profilesFolderTip);

			string appSettingsTip = this.TabText(FilesAndLogsPage, "AppSettingsFolder.ToolTip", "Folder where application-wide settings and launcher identity are stored");
			this._filesToolTip.SetToolTip(this._appSettingsFolderTitleLabel, appSettingsTip);
			this._filesToolTip.SetToolTip(this._appSettingsFolderPathLabel, appSettingsTip);

			string storageSourceTip = this.TabText(FilesAndLogsPage, "StorageSource.ToolTip", "How the configuration folder was selected");
			this._filesToolTip.SetToolTip(this._storageSourceTitleLabel, storageSourceTip);
			this._filesToolTip.SetToolTip(this._storageSourceValueLabel, storageSourceTip);

			this._filesToolTip.SetToolTip(this._openFolderButton, this.TabText(FilesAndLogsPage, "OpenFolderButton.ToolTip", "Open the profiles folder in Windows Explorer"));
			this._filesToolTip.SetToolTip(this._openLogFolderButton,
				this.TabText(FilesAndLogsPage, "OpenLogFolderButton.ToolTip", "Open the folder containing diagnostic CSV log files in Windows Explorer"));

			string logFilesTip = this.TabText(FilesAndLogsPage, "LogFiles.ToolTip", "Diagnostic CSV log files written by EVE-O Preview")
				+ Environment.NewLine + string.Join(Environment.NewLine, DiagnosticLogFileNames);
			this._filesToolTip.SetToolTip(this._logFilesTitleLabel, logFilesTip);
			this._filesToolTip.SetToolTip(this._logFilesListLabel, logFilesTip);

			this._filesToolTip.SetToolTip(this._debugModeCheckBox, this.TabText(FilesAndLogsPage, "DebugModeCheckBox.ToolTip", DebugModeToolTipEnglish));
			this._filesToolTip.SetToolTip(this._logFolderPathLabel, this._logFolder);
		}

		// The window's language or theme changed while it is open: the card's texts again, as they are made
		internal void ApplyFilesAndLogsTexts()
		{
			if (this._filesAndLogsGroup == null)
			{
				return;
			}

			LocalizationExtensions.ApplyLocalization(this._filesAndLogsGroup, $"{this.Name}.ContentTabControl.{FilesAndLogsPage}");
			this._logFilesListLabel.Text = this.LogFilesSummaryText();
			this.UpdateStorageDetailsText();
			this.ApplyFilesAndLogsToolTips();
		}

		// The card as wide as its widest row needs that can't wrap (the button row, the log line, the diagnostics row) and as its notes
		// need to wrap at their own width, and never narrower than the Profiles card's widest (ProfilesCardMaxContent): the long folder
		// paths end in "...". Again when its texts change, and when the window's font or DPI does (FilesAndLogsForm.OnFontChanged)
		internal void FitFilesAndLogsCard()
		{
			GroupBox card = this._filesAndLogsGroup;
			if (card == null)
			{
				return;
			}

			this.ScaleFilesAndLogsMargins(card);
			card.MinimumSize = Size.Empty;
			card.MaximumSize = Size.Empty;
			int frame = Math.Max(0, card.Width - card.DisplayRectangle.Width);
			int rows = Math.Max(this.RowNeed(this._filesButtonRow), Math.Max(this.RowNeed(this._filesLogRow), this.RowNeed(this._diagnostics.Row)));
			int notes = new[] { this._debugModeNoteLabel, this._logFolderSizeLabel, this._snapshot.Note, this._diagnostics.Note }
				.Max(note => note.GetPreferredSize(new Size(note.MaximumSize.Width, 0)).Width + note.Margin.Horizontal);
			int width = Math.Max(Ui.Px(this, ProfilesCardMaxContent), Math.Max(rows, notes)) + frame;
			card.MinimumSize = new Size(width, 0);
			card.MaximumSize = new Size(width, short.MaxValue);
		}

		// The card's row margins at the window's DPI (rule R6). The window is built in device units (AutoScaleMode.None), so nothing else
		// scales them: they are set from their logical values, kept at the first fit (once the window's look has given the check boxes their
		// row gap), so a fit again at the same DPI changes nothing and none is scaled twice. Until the window has a handle its card is in the
		// device units; then at the window's own DPI. The sizes taken from the DPI are not touched
		private void ScaleFilesAndLogsMargins(GroupBox card)
		{
			if (this._filesAndLogsMargins == null)
			{
				Control[] rows =
				{
					this._profilesFolderTitleLabel, this._profilesFolderPathLabel, this._appSettingsFolderTitleLabel, this._appSettingsFolderPathLabel,
					this._storageSourceTitleLabel, this._storageSourceValueLabel, this._filesButtonRow, this._openFolderButton, this._openLogFolderButton,
					this._deleteLogsButton, this._filesLogRow, this._logFilesTitleLabel, this._logFilesListLabel, this._debugModeCheckBox,
					this._logFolderTitleLabel, this._logFolderPathLabel, this._snapshot.Button, this._snapshot.Note, this._diagnostics.Button,
					this._diagnostics.LeaveNamesOut, this._diagnostics.Row, this._diagnostics.Note
				};
				this._filesAndLogsMargins = rows.ToDictionary(row => row, row => row.Margin);
			}

			Form window = card.FindForm();
			int dpi = ((window != null) && window.IsHandleCreated) ? window.DeviceDpi : Ui.Dpi(this);
			int Scaled(int logical) => (int)Math.Round(logical * (dpi / 96.0));
			foreach (KeyValuePair<Control, Padding> row in this._filesAndLogsMargins)
			{
				Padding logical = row.Value;
				row.Key.Margin = new Padding(Scaled(logical.Left), Scaled(logical.Top), Scaled(logical.Right), Scaled(logical.Bottom));
			}
		}

		// The window has closed: its card went with it
		private void ForgetFilesAndLogsCard()
		{
			this._filesAndLogsGroup = null;
			this._profilesFolderTitleLabel = null;
			this._profilesFolderPathLabel = null;
			this._appSettingsFolderTitleLabel = null;
			this._appSettingsFolderPathLabel = null;
			this._storageSourceTitleLabel = null;
			this._storageSourceValueLabel = null;
			this._openFolderButton = null;
			this._openLogFolderButton = null;
			this._logFilesTitleLabel = null;
			this._logFilesListLabel = null;
			this._filesButtonRow = null;
			this._filesLogRow = null;
			this._filesToolTip = null;
			this._debugModeCheckBox = null;
			this._debugModeNoteLabel = null;
			this._logFolderTitleLabel = null;
			this._logFolderPathLabel = null;
			this._logFolderSizeLabel = null;
			this._deleteLogsButton = null;
			this._snapshot = null;
			this._diagnostics = null;
			this._filesAndLogsMargins = null;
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
				this._storageSourceValueLabel.Text = this.TabText(FilesAndLogsPage, keySuffix, defaultText);
			}

			if (this._logFolderSizeLabel != null)
			{
				this._logFolderSizeLabel.Text = this.LogFolderSizeText();
			}
		}

		private const string DebugModeToolTipEnglish =
			"Writes diagnostic CSV logs to the log folder, for a bug report: send the folder. EVE-O writes no log while it is off; the crash dump is always written. It stays on until you turn it off, and EVE-O reminds you after 10 starts and 7 days. Default: Off";

		// The card's debug mode controls, with the values the presenter last showed; their rows are placed by BuildFilesAndLogsCard
		private void BuildDebugModeControls()
		{
			this._debugModeCheckBox = new CheckBox
			{
				Name = "DebugModeCheckBox",
				Text = this.TabText(FilesAndLogsPage, "DebugModeCheckBox", "Debug mode: write diagnostic logs"),
				AutoSize = true,
				Checked = this._debugModeOn,
				Margin = new Padding(0, 6, 0, 0)
			};
			this._debugModeCheckBox.CheckedChanged += (sender, e) => this.DebugModeChanged?.Invoke(this._debugModeCheckBox.Checked);

			this._debugModeNoteLabel = new Label
			{
				Name = "DebugModeNoteLabel",
				Text = this.TabText(FilesAndLogsPage, "DebugModeNoteLabel",
					"The logs hold character names, window titles, labels and process ids. Look at them before you send them."),
				AutoSize = true,
				MaximumSize = new Size(Ui.Px(this, 560), 0),
				Margin = new Padding(Ui.Px(this, 17), 0, 0, 3)
			};

			this._logFolderTitleLabel = new Label
			{
				Name = "LogFolderLabel",
				Text = this.TabText(FilesAndLogsPage, "LogFolderLabel", "Log folder:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 6, 3),
				TextAlign = ContentAlignment.MiddleLeft
			};

			this._logFolderPathLabel = new Label
			{
				Name = "LogFolderPathLabel",
				Text = this._logFolder,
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
				MaximumSize = new Size(Ui.Px(this, 560), 0),
				Margin = new Padding(Ui.Px(this, 17), 0, 0, 3)
			};
		}

		// Shown by the presenter: the setting, the folder and what it holds now; kept for the card while the window is closed
		public void SetDebugMode(bool on, string folder, long folderBytes)
		{
			this._debugModeOn = on;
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
				return this.TabText(FilesAndLogsPage, "LogFolderAbsent", absentEnglish);
			}

			return LocalizationExtensions.Format(this.TabText(FilesAndLogsPage, "LogFolderSize", sizeEnglish), sizeEnglish, this.SizeText(this._logFolderBytes));
		}

		// A size as the card and the reminder say it: KB below a megabyte, MB with one decimal from there
		internal string SizeText(long bytes)
		{
			const string kilobytesEnglish = "{0} KB";
			const string megabytesEnglish = "{0} MB";
			if (bytes < 1024 * 1024)
			{
				string kilobytes = ((bytes + 1023) / 1024).ToString("N0", System.Globalization.CultureInfo.CurrentCulture);
				return LocalizationExtensions.Format(this.TabText(FilesAndLogsPage, "SizeKilobytes", kilobytesEnglish), kilobytesEnglish, kilobytes);
			}

			string megabytes = (bytes / (1024.0 * 1024.0)).ToString("N1", System.Globalization.CultureInfo.CurrentCulture);
			return LocalizationExtensions.Format(this.TabText(FilesAndLogsPage, "SizeMegabytes", megabytesEnglish), megabytesEnglish, megabytes);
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

		// The width a row of controls needs on one line (a wrapping row: its widest control); the Files and logs window measures its rows with it
		private int RowNeed(Control row)
		{
			if (row == null)
			{
				return 0;
			}

			// An empty proposed size means "no limit", which would measure a wrapping row as one long line
			if (row is FlowLayoutPanel flow && flow.WrapContents)
			{
				return flow.Controls.Cast<Control>().Select(child => child.Width + child.Margin.Horizontal).DefaultIfEmpty(0).Max() + flow.Padding.Horizontal + flow.Margin.Horizontal;
			}

			return row.GetPreferredSize(Size.Empty).Width + row.Margin.Horizontal;
		}
	}
}
