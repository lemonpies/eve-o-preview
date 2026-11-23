using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// When the panel lists the characters, set by its host. ScanButton: on its Scan button, as the "Import characters…" dialog and the
	// standalone "Bring characters in" screen do. ScanOnShow: as the setup wizard's Characters screen is first shown, without the intro,
	// the lookup box and the "look up now" bar (the way ticked on the wizard's first screen says the lookup happens)
	public enum CharacterImportPanelMode
	{
		ScanButton,
		ScanOnShow
	}

	// The character import panel (settings GUI plan 4.7, 4.8): one control, hosted by the "Import characters…" dialog, the standalone
	// "Bring characters in" screen and the setup wizard's Characters screen (step 13b). It shows what the presenter pushes
	// (CharacterImportState) and reports what the user does; it lists nothing itself and opens no file: the listing, the names and
	// the bringing in are the presenter's and the CharacterImport services'. Before Look is clicked it says what the import does (4.8
	// item 1); after it, the rows found, grouped by settings folder with a tick per group, a filter box from FilterThreshold rows, "n of
	// m named" and where the lookup stands, and the Bring in and Continue without the rest buttons. The wizard's mode (Mode) asks for
	// the listing itself (ListOnShow). The grid is in CharacterImportPanel.Grid.cs
	public partial class CharacterImportPanel : UserControl
	{
		public const string KeyPrefix = "MainForm.CharacterImport.";
		// From this many characters the filter box is shown (plan 4.8 item 2)
		public const int FilterThreshold = 20;

		private readonly TableLayoutPanel _layout;
		private readonly FlowLayoutPanel _lookupRow;
		private readonly FlowLayoutPanel _esiBar;
		private readonly FlowLayoutPanel _filterRow;
		private readonly FlowLayoutPanel _bottomRow;
		private readonly ToolTip _toolTip = new ToolTip { AutoPopDelay = FormToolTips.PopDelay };
		private CharacterImportState _state = new CharacterImportState();
		private bool _suppressEvents;
		private CharacterImportPanelMode _mode = CharacterImportPanelMode.ScanButton;
		// The wizard's mode asked for the listing (ListOnShow): it asks once for the panel's life
		private bool _listedOnShow;
		// The labels in the wizard's muted grey (MarkMuted), coloured when the wizard applies its look (ApplyMutedColors)
		private readonly List<Label> _muted = new List<Label>();

		public Label IntroLabel { get; }
		public CheckBox LookupCheckBox { get; }
		public Button LookButton { get; }
		public Label StatusLabel { get; }
		public Label HintLabel { get; }
		public FlowLayoutPanel EsiBar => this._esiBar;
		public Button EsiLookupNowButton { get; }
		public Label EsiLookupPrivacyLabel { get; }
		public Label FilterLabel { get; }
		public TextBox FilterBox { get; }
		public Button TickAllNamedButton { get; }
		public Button UntickAllButton { get; }
		public Label ProgressLabel { get; }
		public Button BringInButton { get; }
		public Button ContinueButton { get; }

		public Action LookRequested { get; set; }
		public Action EsiLookupNowRequested { get; set; }
		public Action<bool> LookupChanged { get; set; }
		public Action<IReadOnlyList<ImportedCharacterEntry>> TicksChanged { get; set; }
		public Action<long, string, string> NameTyped { get; set; }
		public Action BringInRequested { get; set; }
		public Action ContinueRequested { get; set; }

		// The state last pushed
		public CharacterImportState State => this._state;

		// When the panel lists (CharacterImportPanelMode); the host sets it once, after building the panel
		public CharacterImportPanelMode Mode
		{
			get => this._mode;
			set
			{
				this._mode = value;
				this.RefreshTexts();
				this.ShowState(this._state);
			}
		}

		private bool ScansOnShow => this._mode == CharacterImportPanelMode.ScanOnShow;

		public static string ImportText(string key, string english)
		{
			return LocalizationExtensions.GetString(CharacterImportPanel.KeyPrefix + key, english);
		}

		// A label in the wizard's muted grey. It starts as the system's grey, which the main window's Import characters
		// dialog (MainForm.StyleV6.cs) takes as the sign of a hint; the wizard's ApplyMutedColors gives it the palette's
		private Label MarkMuted(Label label)
		{
			label.ForeColor = SystemColors.GrayText;
			this._muted.Add(label);
			return label;
		}

		// Called by the wizard when its look is applied again
		internal void ApplyMutedColors()
		{
			Color muted = WizardForm.MutedColor();
			foreach (Label label in this._muted)
			{
				label.ForeColor = muted;
			}
		}

		public CharacterImportPanel()
		{
			this.SuspendLayout();
			this.Name = "CharacterImportPanel";
			this.AutoScaleMode = AutoScaleMode.Dpi;
			this.AutoScaleDimensions = new SizeF(96F, 96F);
			this.Padding = new Padding(8, 8, 8, 4);
			// No minimum size of its own: the dialog's MinimumSize keeps it large enough, and a panel that insists on more than the dialog
			// has pushed its bottom row under the dialog's Close row (CH1)

			this._layout = new TableLayoutPanel
			{
				Name = "ImportLayout",
				Dock = DockStyle.Fill,
				ColumnCount = 1,
				RowCount = 7,
				Margin = new Padding(0),
				Padding = new Padding(0)
			};
			this._layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
			for (int row = 0; row < 7; row++)
			{
				this._layout.RowStyles.Add((row == 6) ? new RowStyle(SizeType.Percent, 100F) : new RowStyle(SizeType.AutoSize));
			}

			this.IntroLabel = new Label { Name = "IntroLabel", AutoSize = true, Margin = new Padding(0, 0, 0, 6) };

			// The check box and the Scan button always one under the other (CH6): in a wrapping row the button sat beside the check box
			// at a wide dialog and under it at a narrow one, and beside it read as a part of the tick
			this._lookupRow = CharacterImportPanel.CreateRow("LookupRow");
			this._lookupRow.FlowDirection = FlowDirection.TopDown;
			this._lookupRow.WrapContents = false;
			this.LookupCheckBox = new CheckBox { Name = "LookupCheckBox", AutoSize = true, Margin = new Padding(0, 4, 10, 0) };
			this.LookupCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppressEvents)
				{
					this.LookupChanged?.Invoke(this.LookupCheckBox.Checked);
				}
			};
			this.LookButton = this.CreateButton("LookButton", 200);
			this.LookButton.Click += (sender, e) => this.LookRequested?.Invoke();
			this._lookupRow.Controls.Add(this.LookupCheckBox);
			this._lookupRow.Controls.Add(this.LookButton);

			this.StatusLabel = new Label { Name = "StatusLabel", AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
			this.HintLabel = this.MarkMuted(new Label { Name = "HintLabel", AutoSize = true, Margin = new Padding(0, 2, 0, 4) });

			this._esiBar = CharacterImportPanel.CreateRow("EsiBar");
			this._esiBar.Margin = new Padding(0, 2, 0, 4);
			this.EsiLookupNowButton = this.CreateButton("EsiLookupNowButton", 220);
			this.EsiLookupNowButton.Click += (sender, e) => this.TriggerEsiLookupNow();
			this.EsiLookupPrivacyLabel = this.MarkMuted(new Label
			{
				Name = "EsiLookupPrivacyLabel",
				AutoSize = true,
				Margin = new Padding(4, 6, 0, 0)
			});
			this._esiBar.Controls.Add(this.EsiLookupNowButton);
			this._esiBar.Controls.Add(this.EsiLookupPrivacyLabel);

			this._filterRow = CharacterImportPanel.CreateRow("FilterRow");
			this.FilterLabel = new Label { Name = "FilterLabel", AutoSize = true, Margin = new Padding(0, 6, 2, 0) };
			this.FilterBox = new TextBox { Name = "FilterBox", Width = this.LogicalToDeviceUnits(140), Margin = new Padding(2, 2, 10, 0) };
			this.FilterBox.TextChanged += (sender, e) => this.RefreshShownItems();
			this.TickAllNamedButton = this.CreateButton("TickAllNamedButton", 100);
			this.TickAllNamedButton.Click += (sender, e) => this.TickAllNamed();
			this.UntickAllButton = this.CreateButton("UntickAllButton", 80);
			this.UntickAllButton.Click += (sender, e) => this.UntickAll();
			this._filterRow.Controls.Add(this.FilterLabel);
			this._filterRow.Controls.Add(this.FilterBox);
			this._filterRow.Controls.Add(this.TickAllNamedButton);
			this._filterRow.Controls.Add(this.UntickAllButton);

			DataGridView grid = this.BuildGrid();
			grid.Margin = new Padding(0, 2, 0, 4);

			this._bottomRow = CharacterImportPanel.CreateRow("BottomRow");
			this.ProgressLabel = new Label { Name = "ProgressLabel", AutoSize = true, Margin = new Padding(0, 7, 12, 0) };
			this.BringInButton = this.CreateButton("BringInButton", 90);
			this.BringInButton.Click += (sender, e) => this.BringInRequested?.Invoke();
			this.ContinueButton = this.CreateButton("ContinueButton", 150);
			this.ContinueButton.Click += (sender, e) => this.ContinueRequested?.Invoke();
			this._bottomRow.Controls.Add(this.ProgressLabel);
			this._bottomRow.Controls.Add(this.BringInButton);
			this._bottomRow.Controls.Add(this.ContinueButton);

			this._layout.Controls.Add(this.IntroLabel, 0, 0);
			this._layout.Controls.Add(this._lookupRow, 0, 1);
			this._layout.Controls.Add(this.StatusLabel, 0, 2);
			this._layout.Controls.Add(this.HintLabel, 0, 3);
			this._layout.Controls.Add(this._esiBar, 0, 4);
			this._layout.Controls.Add(this._filterRow, 0, 5);
			this._layout.Controls.Add(grid, 0, 6);
			// The progress line and Bring in dock at the bottom of the panel, outside the table: the grid gets what is left, so the row
			// that does the import is never the part that gives (CH1: at 150 % it was cut to a few pixels under the grid). Fill first,
			// then the docked row (the last added docks outermost)
			this._bottomRow.Dock = DockStyle.Bottom;
			this.Controls.Add(this._layout);
			this.Controls.Add(this._bottomRow);

			this.RefreshTexts();
			this.ShowState(this._state);
			this.ResumeLayout(false);
		}

		private static FlowLayoutPanel CreateRow(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Dock = DockStyle.Fill,
				Margin = new Padding(0),
				Padding = new Padding(0)
			};
		}

		private Button CreateButton(string name, int logicalMinimumWidth)
		{
			return new Button
			{
				Name = name,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.LogicalToDeviceUnits(logicalMinimumWidth), this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(0, 1, 6, 1)
			};
		}

		// The labels wrap to the panel's width
		protected override void OnLayout(LayoutEventArgs e)
		{
			// The constructor's first properties lay the control out before the labels exist
			if (this.HintLabel != null)
			{
				int width = Math.Max(this.LogicalToDeviceUnits(200), this.ClientSize.Width - this.Padding.Horizontal - this.LogicalToDeviceUnits(4));
				this.IntroLabel.MaximumSize = new Size(width, 0);
				this.StatusLabel.MaximumSize = new Size(width, 0);
				this.HintLabel.MaximumSize = new Size(width, 0);
				this.LookupCheckBox.MaximumSize = new Size(width, 0);
				if (this.EsiLookupPrivacyLabel != null)
				{
					this.EsiLookupPrivacyLabel.MaximumSize = new Size(width, 0);
				}
			}

			base.OnLayout(e);

			this.SnapGridToWholeRows();
		}

		private void SnapGridToWholeRows()
		{
			if (this.Grid == null || !this.Found || this.Grid.Height <= 0)
			{
				return;
			}

			int rowHeight = this.Grid.RowTemplate.Height;
			if (rowHeight <= 0)
			{
				rowHeight = this.LogicalToDeviceUnits(22);
			}

			int headersHeight = this.Grid.ColumnHeadersVisible ? this.Grid.ColumnHeadersHeight : 0;
			int baselineBottom = this.LogicalToDeviceUnits(4);
			int rawAvailable = this.Grid.ClientSize.Height + (this.Grid.Margin.Bottom - baselineBottom) - headersHeight;
			if (rawAvailable > rowHeight)
			{
				int remainder = rawAvailable % rowHeight;
				int targetBottom = baselineBottom + remainder;
				if (this.Grid.Margin.Bottom != targetBottom)
				{
					this.Grid.Margin = new Padding(0, this.Grid.Margin.Top, 0, targetBottom);
				}
			}
		}

		// The texts in the window's language (the texts that follow the state are set in ShowState)
		public void RefreshTexts()
		{
			this.IntroLabel.Text = CharacterImportPanel.ImportText("IntroLabel",
				"EVE-O lists the file names core_char_<id>.dat under %LOCALAPPDATA%\\CCP\\EVE\\*\\settings_*\\. It opens no file. Only the ids go to CCP's ESI, and only if the box below is ticked.");
			this.LookupCheckBox.Text = CharacterImportPanel.ImportText("LookupCheckBox", "Look up the names at CCP's ESI (character ids only, over the internet)");
			this._toolTip.SetToolTip(this.LookupCheckBox, CharacterImportPanel.ImportText("LookupCheckBox.ToolTip",
				"The same setting as in the Login screens… window of the Characters page. EVE-O asks CCP's public ESI (esi.evetech.net, POST /universe/names/) for the names of the ids it found; only the ids are sent. Off: the names come from what EVE-O knows already, or you type them. Default: Off"));
			this.LookButton.Text = CharacterImportPanel.ImportText("LookButton", "Scan EVE settings folder");
			this._toolTip.SetToolTip(this.LookButton, CharacterImportPanel.ImportText("LookButton.ToolTip",
				"Lists the file names now. Nothing is listed before you click. Default: none"));
			// The wizard's mode shows neither the intro nor the button: what was listed is said on the status line's tooltip instead
			this._toolTip.SetToolTip(this.StatusLabel, this.ScansOnShow ? CharacterImportPanel.ImportText("WizardStatusLabel.ToolTip",
				"Listed when this page opened: the file names core_char_<id>.dat under %LOCALAPPDATA%\\CCP\\EVE\\*\\settings_*\\. EVE-O opens no file; only the ids go to CCP's ESI, for the names.")
				: null);
			this.EsiLookupNowButton.Text = CharacterImportPanel.ImportText("EsiLookupNowButton", "Look up these names via CCP's ESI now");
			this._toolTip.SetToolTip(this.EsiLookupNowButton, CharacterImportPanel.ImportText("EsiLookupNowButton.ToolTip",
				"Turns on character name lookup at CCP's public ESI and requests names for the unnamed characters now. Default: none"));
			this.EsiLookupPrivacyLabel.Text = CharacterImportPanel.ImportText("EsiLookupPrivacyLabel", "Sends only character ids to esi.evetech.net");
			this.FilterLabel.Text = CharacterImportPanel.ImportText("FilterLabel", "Filter:");
			this._toolTip.SetToolTip(this.FilterBox, CharacterImportPanel.ImportText("FilterBox.ToolTip",
				"Shows only the rows whose name or id contains this text. Default: empty"));
			this.TickAllNamedButton.Text = CharacterImportPanel.ImportText("TickAllNamedButton", "Tick all named");
			this._toolTip.SetToolTip(this.TickAllNamedButton, CharacterImportPanel.ImportText("TickAllNamedButton.ToolTip",
				"Ticks every row that has a name. Default: nothing of yours is ticked"));
			this.UntickAllButton.Text = CharacterImportPanel.ImportText("UntickAllButton", "Untick all");
			this._toolTip.SetToolTip(this.UntickAllButton, CharacterImportPanel.ImportText("UntickAllButton.ToolTip",
				"Unticks every row but the characters that are open or on the page already. Default: nothing of yours is ticked"));
			this.BringInButton.Text = CharacterImportPanel.ImportText("BringInButton", "Bring in");
			this._toolTip.SetToolTip(this.BringInButton, CharacterImportPanel.ImportText("BringInButton.ToolTip",
				"The ticked, named characters go to the Characters page, where their hotkeys and groups can be set. A ticked row without a name holds it back: type its name, untick it, or use Continue without the rest. Default: none"));
			this.ContinueButton.Text = CharacterImportPanel.ImportText("ContinueButton", "Continue without the rest");
			this._toolTip.SetToolTip(this.ContinueButton, CharacterImportPanel.ImportText("ContinueButton.ToolTip",
				"Brings in the ticked characters that have a name now, leaves the ticked rows without one out, and stops waiting for ESI. Default: none"));
			this.RefreshGridTexts();
			this.ShowStateTexts();
		}

		// The presenter's push: everything the panel shows follows it. Raises nothing
		public void ShowState(CharacterImportState state)
		{
			this._state = state ?? new CharacterImportState();
			this._suppressEvents = true;
			try
			{
				this.LookupCheckBox.Checked = this._state.LookupOn;
			}
			finally
			{
				this._suppressEvents = false;
			}

			bool found = this.Found;
			// The wizard's mode leaves out the rows above the status line: the intro, the lookup box with the Scan button, and the bar
			this.IntroLabel.Visible = !this.ScansOnShow;
			this._lookupRow.Visible = !this.ScansOnShow;
			this.StatusLabel.Visible = this._state.Listed || this._state.Scanning;
			this._esiBar.Visible = this.EsiBarShowing;
			this._filterRow.Visible = found && (this._state.CharacterCount >= CharacterImportPanel.FilterThreshold);
			this.Grid.Visible = found;
			this.ProgressLabel.Visible = found;
			this.BringInButton.Visible = found;
			this.ContinueButton.Visible = this.NamesPending;
			this.ShowStateTexts();
			this.RefreshShownItems();
			this.UpdateButtons();

			if (this._state.Listed)
			{
				// When hosted in a standalone DialogBase (which starts small), expand the window once items are listed
				// and set BringInButton as AcceptButton; WizardForm (620x520) is already larger than 440 and unaffected.
				Form form = this.FindForm();
				if (form is DialogBase dialog && dialog.ClientSize.Height < this.LogicalToDeviceUnits(440))
				{
					dialog.ClientSize = new Size(Math.Max(dialog.ClientSize.Width, this.LogicalToDeviceUnits(600)), this.LogicalToDeviceUnits(480));
					dialog.MinimumSize = new Size(this.LogicalToDeviceUnits(500), this.LogicalToDeviceUnits(440));
					dialog.AcceptButton = this.BringInButton;
				}
			}
		}

		// Look was clicked and at least one character was found
		private bool Found => this._state.Listed && (this._state.CharacterCount > 0);

		// ESI lookup bar is showing above the grid (never in the wizard's mode)
		private bool EsiBarShowing => !this.ScansOnShow && this.Found && !this._state.LookupOn && (this._state.NamedCount < this._state.TotalCount);

		// Names are still pending lookup from ESI (M15)
		private bool NamesPending => this.Found && this._state.LookupOn && (this._state.NamedCount < this._state.TotalCount) && (this._state.Phase == CharacterImportLookupPhase.Asking || this._state.Phase == CharacterImportLookupPhase.Failed);

		private void ShowStateTexts()
		{
			CharacterImportState state = this._state;
			string truncated = (state.Listed && state.ListTruncated) ? " " + CharacterImportPanel.ImportText("StatusTruncated", "(The list stopped at its limit of folders and files.)") : string.Empty;
			this.StatusLabel.Text = state.Scanning ? CharacterImportPanel.ImportText("StatusScanning", "Looking through the EVE settings folders…")
				: !state.Listed ? string.Empty
				: (this.Found && this.ScansOnShow) ? LocalizationExtensions.Format(CharacterImportPanel.ImportText("WizardStatusFound", "{0} unique characters found."), "{0} unique characters found.", state.CharacterCount) + truncated
				: this.Found ? LocalizationExtensions.Format(CharacterImportPanel.ImportText("StatusFound", "{0} file names in {1} folders: {2} characters"), "{0} file names in {1} folders: {2} characters", state.FileNameCount, state.FolderCount, state.CharacterCount) + truncated
				: LocalizationExtensions.Format(CharacterImportPanel.ImportText("StatusNothing",
					"No EVE profile folders under {0}. EVE is not installed for this Windows user, or keeps its settings elsewhere. Characters appear on the page as they log in."), "No EVE profile folders under {0}. EVE is not installed for this Windows user, or keeps its settings elsewhere. Characters appear on the page as they log in.", state.RootPath);
			string hint = this.HintText();
			bool showHint = (hint != null) && !this.EsiBarShowing;
			this.HintLabel.Text = showHint ? hint : string.Empty;
			this.HintLabel.Visible = showHint;
			this.ProgressLabel.Text = LocalizationExtensions.Format(CharacterImportPanel.ImportText("ProgressLabel", "{0} of {1} named"), "{0} of {1} named", state.NamedCount, state.TotalCount);
		}

		// Where the names stand (plan 4.8 item 3), or null when there is nothing to say
		private string HintText()
		{
			CharacterImportState state = this._state;
			if (!this.Found)
			{
				return null;
			}

			switch (state.Phase)
			{
				case CharacterImportLookupPhase.Asking:
					return LocalizationExtensions.Format(CharacterImportPanel.ImportText("HintAsking", "Asking ESI for {0} names…"), "Asking ESI for {0} names…", state.AskingCount);
				case CharacterImportLookupPhase.Failed:
					return CharacterImportPanel.ImportText("HintFailed", "ESI did not answer (no network): type the names or try again later");
				case CharacterImportLookupPhase.NotKnown:
					return LocalizationExtensions.Format(CharacterImportPanel.ImportText("HintNotKnown", "{0} named, {1} not known to ESI: type their names, or leave them unticked"), "{0} named, {1} not known to ESI: type their names, or leave them unticked", state.NamedCount, state.NotKnownCount);
				case CharacterImportLookupPhase.Done:
					return null;
				default:
					if (state.NamedCount >= state.TotalCount)
					{
						return null;
					}

					// The wizard's mode shows no lookup box to tick
					return this.ScansOnShow
						? CharacterImportPanel.ImportText("WizardHintLookupOff", "Some rows have no name yet: type their names, or leave them unticked.")
						: CharacterImportPanel.ImportText("HintLookupOff", "Tick the lookup above to get names from CCP's ESI, or type them.");
			}
		}

		private void UpdateButtons()
		{
			IReadOnlyList<CharacterImportRowView> rows = this._state.Rows;
			bool found = this.Found;
			int tickedNew = rows.Count(row => row.Ticked && row.HasName && !row.IsLocked);
			int tickedUnnamed = rows.Count(row => row.Ticked && !row.HasName);
			this.LookButton.Enabled = !this._state.Scanning;
			this.BringInButton.Enabled = found && (tickedNew > 0) && (tickedUnnamed == 0);
			bool pending = this.NamesPending;
			this.ContinueButton.Visible = pending;
			this.ContinueButton.Enabled = pending;
			this.TickAllNamedButton.Enabled = found && rows.Any(row => row.HasName && !row.Ticked);
			this.UntickAllButton.Enabled = found && rows.Any(row => row.Ticked && !row.IsLocked);
			this.EsiLookupNowButton.Enabled = found && !this._state.LookupOn && (this._state.NamedCount < this._state.TotalCount);
		}

		// The wizard's Characters screen is shown: in the wizard's mode the characters are listed now, without a click, the first time
		// only; Back and Next into the screen again find the list as it was. The way ticked on the wizard's first screen says EVE-O reads
		// the file names and asks CCP's ESI for the names, and Next there was the player starting it, so the lookup is turned on with it,
		// through the panel's own box as a tick would (the box is not shown in this mode). Raises nothing in the other mode
		public void ListOnShow()
		{
			if (!this.ScansOnShow || this._listedOnShow)
			{
				return;
			}

			this._listedOnShow = true;
			if (!this.LookupCheckBox.Checked)
			{
				this.LookupCheckBox.Checked = true;
			}

			this.LookRequested?.Invoke();
		}

		public void TriggerEsiLookupNow()
		{
			this.EsiLookupNowRequested?.Invoke();
			if (!this.LookupCheckBox.Checked)
			{
				this.LookupCheckBox.Checked = true;
			}
			else
			{
				this.LookupChanged?.Invoke(true);
			}
		}

		private void TickAllNamed()
		{
			foreach (CharacterImportRowView row in this._state.Rows.Where(row => row.HasName))
			{
				row.Ticked = true;
			}

			this.ReportTicks();
		}

		private void UntickAll()
		{
			foreach (CharacterImportRowView row in this._state.Rows.Where(row => !row.IsLocked))
			{
				row.Ticked = false;
			}

			this.ReportTicks();
		}

		// Every ticked key goes to the presenter after a change of the ticks
		private void ReportTicks()
		{
			this.Grid.Invalidate();
			this.UpdateButtons();
			this.TicksChanged?.Invoke(this._state.Rows.Where(row => row.Ticked).Select(row => row.Key).ToList());
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._toolTip.Dispose();
				this._groupFont?.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
