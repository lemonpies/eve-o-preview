using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// The game log's settings (game-log design 4.1): the card of the Overlay page (the main switch, the language note, the status line and
	// the "Which events…" button) and that window (GameLogEventsForm), which the Setup page opens too. The window is made when a button is
	// clicked and disposed when it closes (plan 9.2 rule 1): the main window keeps the values and what the reader reported last, and the
	// card and the window show them
	public partial class MainForm
	{
		private GameLogChoices _gameLogChoices = new GameLogChoices();
		private GameLogReport _gameLogReport = GameLogReport.NotReading;
		// The open window, or null
		private GameLogEventsForm _gameLogEventsWindow;

		public GroupBox GameLogGroupBox { get; private set; }
		public CheckBox GameLogEnabledCheckBox { get; private set; }
		public Label GameLogNoteLabel { get; private set; }
		public Label GameLogStatusLabel { get; private set; }
		public Button GameLogEventsButton { get; private set; }

		// Test seam: runs the window in place of ShowDialog (null: shown modally). A test acts on the window while it is open, and no
		// window is shown
		internal Action<DialogBase> GameLogEventsWindowRun { get; set; }

		// The open window, or null
		internal GameLogEventsForm GameLogEventsWindow => this._gameLogEventsWindow;

		internal GameLogReport GameLogReportShown => this._gameLogReport;

		public Action<GameLogChoices> GameLogChoicesChanged { get; set; }
		public Action<string, bool> CharacterGameLogOptOutChanged { get; set; }

		public GameLogChoices GameLogChoices
		{
			get => this._gameLogChoices.Copy();
			set
			{
				this._gameLogChoices = (value ?? new GameLogChoices()).Copy();
				this.ShowGameLogChoices();
			}
		}

		// An edit of the card or the window, or a reset: shown in both, and reported
		internal void GameLogChoicesEdited(Action<GameLogChoices> edit)
		{
			edit(this._gameLogChoices);
			this.ShowGameLogChoices();
			this.GameLogChoicesChanged?.Invoke(this._gameLogChoices.Copy());
		}

		private void ShowGameLogChoices()
		{
			if ((this.GameLogEnabledCheckBox != null) && (this.GameLogEnabledCheckBox.Checked != this._gameLogChoices.Enabled))
			{
				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.GameLogEnabledCheckBox.Checked = this._gameLogChoices.Enabled;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}

			this._gameLogEventsWindow?.ShowValues();
		}

		public void ShowGameLogReport(GameLogReport report)
		{
			this._gameLogReport = report ?? GameLogReport.NotReading;
			this.RefreshGameLogStatus();
			this._gameLogEventsWindow?.ShowReport();
		}

		internal static string GameLogText(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.OverlayTabPage.{key}", fallback);
		}

		// "Log folder found: yes; clients bound: 3", or that nothing is read
		private void RefreshGameLogStatus()
		{
			if (this.GameLogStatusLabel == null)
			{
				return;
			}

			if (!this._gameLogReport.Reading)
			{
				this.GameLogStatusLabel.Text = MainForm.GameLogText("GameLogStatusOff", "The game logs are not read.");
				return;
			}

			const string english = "Log folder found: {0}; clients bound: {1}";
			this.GameLogStatusLabel.Text = LocalizationExtensions.Format(MainForm.GameLogText("GameLogStatus", english), english,
				MainForm.GameLogYesNo(this._gameLogReport.FolderFound), this._gameLogReport.ClientsBound);
		}

		internal static string GameLogYesNo(bool value)
		{
			return value ? MainForm.GameLogText("GameLogYes", "yes") : MainForm.GameLogText("GameLogNo", "no");
		}

		// The card, built with the Overlay page
		private GroupBox BuildGameLogCard()
		{
			this.GameLogGroupBox = new GroupBox
			{
				Name = "GameLogGroupBox",
				Text = MainForm.GameLogText("GameLogGroupBox", "Game log"),
				Width = this.LogicalToDeviceUnits(260),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 2, 2, 2)
			};

			FlowLayoutPanel flow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			this.GameLogEnabledCheckBox = new CheckBox
			{
				Name = "GameLogEnabledCheckBox",
				Text = MainForm.GameLogText("GameLogEnabledCheckBox", "Read EVE's game logs"),
				Checked = this._gameLogChoices.Enabled,
				AutoSize = true,
				Margin = new Padding(2, 1, 2, 1)
			};
			this.GameLogEnabledCheckBox.CheckedChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.GameLogChoicesEdited(choices => choices.Enabled = this.GameLogEnabledCheckBox.Checked);
				}
			};

			this.GameLogNoteLabel = new Label
			{
				Name = "GameLogNoteLabel",
				Text = MainForm.GameLogText("GameLogNoteLabel", "Game log markers read EVE's English log text. In another language of the game client some or all markers may not show."),
				AutoSize = true,
				ForeColor = SystemColors.GrayText,
				Margin = new Padding(2, 2, 2, 2)
			};
			this.GameLogStatusLabel = new Label { Name = "GameLogStatusLabel", AutoSize = true, Margin = new Padding(2, 2, 2, 2) };
			this.RefreshGameLogStatus();

			this.GameLogEventsButton = this.NewGameLogEventsButton("GameLogEventsButton");
			this.GameLogEventsButton.Text = MainForm.GameLogText("GameLogEventsButton", "Which events…");

			flow.Controls.Add(this.GameLogEnabledCheckBox);
			flow.Controls.Add(this.GameLogNoteLabel);
			flow.Controls.Add(this.GameLogStatusLabel);
			flow.Controls.Add(this.GameLogEventsButton);
			this.GameLogGroupBox.Controls.Add(flow);
			return this.GameLogGroupBox;
		}

		// A button that opens the window: 26 px high, as wide as its text needs
		private Button NewGameLogEventsButton(string name)
		{
			Button button = new Button
			{
				Name = name,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 2, 2, 2)
			};
			button.Click += (s, e) => this.ShowGameLogEventsWindow();
			return button;
		}

		private void InitGameLogToolTips()
		{
			this._overlayToolTip.SetToolTip(this.GameLogEnabledCheckBox, MainForm.GameLogText("GameLogEnabledCheckBox.ToolTip",
				"Reads EVE's log files, read only, for the system name and the markers on the previews; nothing leaves this PC. Off, the reader does not start. Default: On"));
			this._overlayToolTip.SetToolTip(this.GameLogEventsButton, MainForm.GameLogText("GameLogEventsButton.ToolTip",
				"Opens a small window with one tick box per event, the icon row, the counts and the log folder. Default: none"));
		}

		// The window as the buttons make it: built, wired, registered as the open one until it is disposed
		internal GameLogEventsForm BuildGameLogEventsWindow()
		{
			GameLogEventsForm window = new GameLogEventsForm(this);
			this.ThemeSettingsPopup(window);
			// A right click on a setting in the window resets it, as on the pages
			this.AttachResetMenusToWindow(window, SettingControlEntry.GameLogEventsWindow);
			this._gameLogEventsWindow = window;
			window.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._gameLogEventsWindow, window))
				{
					this._gameLogEventsWindow = null;
				}
			};
			return window;
		}

		// A "Which events…" button was clicked (or the search chose a setting inside the window): the window, until it is closed.
		// focusControl: the name of the control to focus, or null
		internal void ShowGameLogEventsWindow(string focusControl = null)
		{
			if (this._gameLogEventsWindow != null)
			{
				return;
			}

			GameLogEventsForm window = this.BuildGameLogEventsWindow();
			this.RunPopup(window, this.GameLogEventsWindowRun, focusControl);
		}
	}
}
