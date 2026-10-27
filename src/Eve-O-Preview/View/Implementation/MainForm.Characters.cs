using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, part 1 (settings GUI plan 4, step 8): the page itself (its intro line, the group "Known
	// characters" with the filter box, the Show filter, "+ Add character…" and the grid, which takes the page's height), the
	// rows the presenter pushes and the filter over them. The grid, its columns and its edits are in MainForm.CharactersGrid.cs;
	// each row's "Other…" button opens the character's own window (MainForm.CharacterOther.cs). It replaces the Active Clients
	// tab (its Hide preview ticks), the Hotkeys page's per-client rows and the ticks of the group member list
	public partial class MainForm
	{
		private const string CharactersKeyPrefix = ".ContentTabControl.CharactersTabPage.";

		private UserControl _charactersPage;
		private Panel _charactersPanel;
		private FlowLayoutPanel _charactersTopPanel;
		private FlowLayoutPanel _charactersToolbar;
		private ToolTip _charactersToolTip;
		private TextBox _charactersFilterBox;
		private ComboBox _charactersShowCombo;
		private Button _addCharacterButton;
		// The menu of "+ Add…": Character… and Application… (BuildCharactersAddMenu)
		private ContextMenuStrip _charactersAddMenu;
		private Button _characterMoveUpButton;
		private Button _characterMoveDownButton;
		private Button _coresButton;
		private Button _loginScreensWindowButton;
		private Button _cycleGroupsButton;
		private bool _suppressCharacterEvents;
		// The rows arrived while the page was hidden, or while the grid was in one of its own events: shown at the next chance
		private bool _charactersDirty;
		private IReadOnlyList<CharacterRow> _characterRows = Array.Empty<CharacterRow>();
		private IReadOnlyList<string> _cycleGroupNames = Array.Empty<string>();
		// The rows the grid shows: _characterRows through the filter box and the Show filter
		private readonly List<CharacterRow> _shownCharacterRows = new List<CharacterRow>();
		// A title to select when its row arrives ("+ Add character…")
		private string _characterTitleToSelect;
		// Incremented on each profile load/switch/reload so modal dialogs opened on MainForm drop edits across profile changes
		private int _charactersProfileLoads;

		private Label _charactersIntroLabel;
		private GroupBox _charactersGroupBox;
		private Label _charactersGroupColumnsHint;
		private Label _charactersFilterLabel;
		private Label _charactersShowLabel;

		public UserControl CharactersTabPage
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersPage;
			}
		}

		public Label CharactersIntroLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersIntroLabel;
			}
			private set => this._charactersIntroLabel = value;
		}

		public GroupBox CharactersGroupBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersGroupBox;
			}
			private set => this._charactersGroupBox = value;
		}

		public Label CharactersFilterLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersFilterLabel;
			}
			private set => this._charactersFilterLabel = value;
		}

		public TextBox CharactersFilterBox
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersFilterBox;
			}
		}

		public Label CharactersShowLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersShowLabel;
			}
			private set => this._charactersShowLabel = value;
		}

		internal int CharactersProfileLoads => this._charactersProfileLoads;

		public Button CycleGroupsButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._cycleGroupsButton;
			}
		}

		public ComboBox CharactersShowCombo
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersShowCombo;
			}
		}

		public Button AddCharacterButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._addCharacterButton;
			}
		}

		internal ContextMenuStrip CharactersAddMenu
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersAddMenu;
			}
		}

		public Button CharacterMoveUpButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterMoveUpButton;
			}
		}

		public Button CharacterMoveDownButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._characterMoveDownButton;
			}
		}

		public Button CoresWindowButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._coresButton;
			}
		}

		public Button LoginScreensWindowButton
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._loginScreensWindowButton;
			}
		}
		public IReadOnlyList<CharacterRow> CharacterRows => this._characterRows;
		public IReadOnlyList<CharacterRow> ShownCharacterRows => this._shownCharacterRows;
		public IReadOnlyList<string> CharacterCycleGroupNames => this._cycleGroupNames;

		public Action<string, bool> CharacterShowNameChanged { get; set; }
		public Action<string, string> CharacterLabelChanged { get; set; }
		// (title, hidden): the Hide preview column (the Active Clients tab's tick before it)
		public Action<string, bool> ThumbnailStateChanged { get; set; }
		public Action<string, bool> CharacterNeverAutoMinimizeChanged { get; set; }
		public Action<string> CharacterAddRequested { get; set; }
		public Action ApplicationAddRequested { get; set; }
		public void SelectCharacterOnNextPush(string title) => this._characterTitleToSelect = title;
		public Action<string, int> CharacterOrderMoveRequested { get; set; }
		// The presenter is to push the rows again (OnCharactersPageShown)
		public Action CharactersRefreshRequested { get; set; }
		public Action<int, List<string>> CycleGroupMembersAddRequested { get; set; }
		// (title, the indexes of the cycle groups the client is to be in): the "Groups" checklist
		public Action<string, List<int>> CharacterCycleGroupsSet { get; set; }
		public Action<int, string, int> CharacterCycleGroupPositionChanged { get; set; }

		// The Show filter's choices, in the order the list shows them
		private enum CharactersShown
		{
			All,
			Characters,
			OtherPrograms
		}

		internal string CharactersText(string keySuffix, string fallback)
		{
			return LocalizationExtensions.GetString($"{this.Name}{CharactersKeyPrefix}{keySuffix}", fallback);
		}

		private void InitCharactersPage()
		{
			this._charactersPage = new UserControl
			{
				Name = "CharactersTabPage",
				Text = "Characters",
				AutoScaleMode = AutoScaleMode.Dpi,
				AutoScaleDimensions = new SizeF(96F, 96F),
				AutoScroll = false,
				Margin = new Padding(0),
				Padding = new Padding(4),
				MinimumSize = new Size(this.LogicalToDeviceUnits(495), this.LogicalToDeviceUnits(345)),
				Size = new Size(this.LogicalToDeviceUnits(515), this.LogicalToDeviceUnits(345))
			};

			this._charactersPanel = new Panel
			{
				Name = "CharactersSettingsPanel",
				Dock = DockStyle.Fill,
				BorderStyle = BorderStyle.None,
				AutoScroll = false
			};
			this._charactersPage.Controls.Add(this._charactersPanel);
			this._charactersPanel.SuspendLayout();

			// --- Top panel: the intro line under the page title ---
			this._charactersTopPanel = new FlowLayoutPanel
			{
				Name = "CharactersTopFlowPanel",
				Dock = DockStyle.Top,
				Height = this.LogicalToDeviceUnits(26),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(2, 2, 2, 0),
				Margin = new Padding(0)
			};
			this._charactersIntroLabel = new Label
			{
				Name = "IntroLabel",
				Text = this.CharactersText("IntroLabel", "The characters and windows EVE-O knows, with their daily settings in one place."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			this._charactersTopPanel.Controls.Add(this._charactersIntroLabel);
			// "N characters added" after an import, in the intro's place (MainForm.CharacterImport.cs)
			this._charactersTopPanel.Controls.Add(this.BuildCharactersImportedLabel());

			// --- Group "Known characters": the toolbar row and the grid ---
			this._charactersGroupBox = new GroupBox
			{
				Name = "CharactersGroupBox",
				Text = this.CharactersText("CharactersGroupBox", "Known characters"),
				Dock = DockStyle.Fill,
				Padding = new Padding(this.LogicalToDeviceUnits(6), this.LogicalToDeviceUnits(2), this.LogicalToDeviceUnits(6), this.LogicalToDeviceUnits(6)),
				Margin = new Padding(2, 0, 2, 2)
			};

			this._charactersToolbar = new FlowLayoutPanel
			{
				Name = "CharactersToolbarFlowPanel",
				Dock = DockStyle.Top,
				// The buttons wrap onto a second row when a translation needs the room ("Login screens…" was cut at the right edge)
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(30)),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				WrapContents = true,
				Padding = new Padding(0, 2, 0, 2),
				Margin = new Padding(0)
			};

			this._charactersFilterLabel = new Label
			{
				Name = "CharactersFilterLabel",
				Text = this.CharactersText("CharactersFilterLabel", "Filter:"),
				AutoSize = true,
				Margin = new Padding(2, 5, 2, 0)
			};
			this._charactersFilterBox = new TextBox
			{
				Name = "CharactersFilterBox",
				Width = this.LogicalToDeviceUnits(90),
				Margin = new Padding(2, 1, 6, 0)
			};
			this._charactersFilterBox.TextChanged += (s, e) => this.RefreshShownCharacterRows();

			this._charactersShowLabel = new Label
			{
				Name = "CharactersShowLabel",
				Text = this.CharactersText("CharactersShowLabel", "Show:"),
				AutoSize = true,
				Margin = new Padding(2, 5, 2, 0)
			};
			this._charactersShowCombo = new ComboBox
			{
				Name = "CharactersShowCombo",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = this.LogicalToDeviceUnits(100),
				Margin = new Padding(2, 1, 6, 0)
			};
			this._charactersShowCombo.SelectedIndexChanged += (s, e) =>
			{
				if (!this._suppressCharacterEvents)
				{
					this.RefreshShownCharacterRows();
				}
			};

			this._addCharacterButton = new Button
			{
				Name = "AddCharacterButton",
				Text = this.CharactersText("AddCharacterButton", "+ Add…"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 0, 2, 0)
			};
			this._addCharacterButton.Click += (s, e) => this._charactersAddMenu.Show(this._addCharacterButton, new Point(0, this._addCharacterButton.Height));
			this._charactersAddMenu = this.BuildCharactersAddMenu();

			this._characterMoveUpButton = new Button
			{
				Name = "CharacterMoveUpButton",
				Text = this.CharactersText("CharacterMoveUpButton", "Move up"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 0, 2, 0),
				Enabled = false
			};
			this._characterMoveUpButton.Click += (s, e) => this.RunAfterClick(() => this.MoveSelectedCharacter(-1));

			this._characterMoveDownButton = new Button
			{
				Name = "CharacterMoveDownButton",
				Text = this.CharactersText("CharacterMoveDownButton", "Move down"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 0, 2, 0),
				Enabled = false
			};
			this._characterMoveDownButton.Click += (s, e) => this.RunAfterClick(() => this.MoveSelectedCharacter(1));

			// The two windows on top of the page: the cores (Enforce Core Affinity and the default mask) and the login screens
			this._coresButton = this.NewCharactersWindowButton("CoresWindowButton", "Cores…");
			this._coresButton.Click += (s, e) => this.ShowCoresWindow();
			this._loginScreensWindowButton = this.NewCharactersWindowButton("LoginScreensWindowButton", "Login screens…");
			this._loginScreensWindowButton.Click += (s, e) => this.ShowLoginScreensWindow();
			this._cycleGroupsButton = this.NewCharactersWindowButton("CycleGroupsWindowButton", "Cycle groups…");
			this._cycleGroupsButton.Click += (s, e) => this.ShowCycleGroupsWindow();

			this._charactersToolbar.Controls.Add(this._charactersFilterLabel);
			this._charactersToolbar.Controls.Add(this._charactersFilterBox);
			this._charactersToolbar.Controls.Add(this._charactersShowLabel);
			this._charactersToolbar.Controls.Add(this._charactersShowCombo);
			this._charactersToolbar.Controls.Add(this._addCharacterButton);
			this._charactersToolbar.Controls.Add(this._coresButton);
			this._charactersToolbar.Controls.Add(this._loginScreensWindowButton);
			this._charactersToolbar.Controls.Add(this._cycleGroupsButton);

			// Fill first, then the docked top row (the last added docks outermost)
			this._charactersGroupBox.Controls.Add(this.BuildCharactersGrid());
			this._charactersGroupBox.Controls.Add(this.BuildCharactersGroupColumnsHint());
			this._charactersGroupBox.Controls.Add(this.BuildCharacterForgetBar());
			this._charactersGroupBox.Controls.Add(this._charactersToolbar);

			this._charactersPanel.Controls.Add(this._charactersGroupBox);
			this._charactersPanel.Controls.Add(this._charactersTopPanel);
			this._charactersTopPanel.SendToBack();

			this.RefreshCharactersTexts();
			this._charactersPanel.ResumeLayout(true);

			// Coming back to the window from a preview or another program: the rows may be out of date (a preview was resized)
			this.Activated += (sender, e) => this.OnCharactersWindowActivated();
		}

		// One grey line under the grid: the group columns take a place number typed into the cell, which the cells do not say
		private Label BuildCharactersGroupColumnsHint()
		{
			this._charactersGroupColumnsHint = new Label
			{
				Name = "CharactersGroupColumnsHintLabel",
				Dock = DockStyle.Bottom,
				AutoSize = false,
				AutoEllipsis = true,
				Height = this.LogicalToDeviceUnits(20),
				TextAlign = ContentAlignment.MiddleLeft,
				Padding = new Padding(0, 2, 0, 0),
				ForeColor = SystemColors.GrayText
			};
			return this._charactersGroupColumnsHint;
		}

		public Label CharactersGroupColumnsHintLabel
		{
			get
			{
				this.EnsurePageBuilt("CharactersTabPage");
				return this._charactersGroupColumnsHint;
			}
		}

		private void RegisterCharactersPage()
		{
			this._charactersPage ??= new UserControl { Name = "CharactersTabPage" };
			this.RegisterPage(this._charactersPage, "CharactersTabPage", "Characters");
		}

		// The page is on screen after being shown: the rows are those of the presenter's last push, so the global values in them
		// (what an override that is off shows, and what one just switched on starts from) and a preview's own size may be out of
		// date. The presenter pushes them again, and the grid shows them
		private void OnCharactersPageShown()
		{
			this.CharactersRefreshRequested?.Invoke();
			this.RefreshCharactersIfDirty();
		}

		// The window was activated while the page is shown: the same refresh
		private void OnCharactersWindowActivated()
		{
			if ((this._charactersPage == null) || (this.CurrentPage != this._charactersPage))
			{
				return;
			}

			this.CharactersRefreshRequested?.Invoke();
		}

		// The rows and the cycle groups, pushed whole by the presenter (plan 9.2 rule 3: a hidden page isn't updated; the
		// grid shows them when the page is shown)
		public void SetCharacters(IReadOnlyList<CharacterRow> rows, IReadOnlyList<string> cycleGroupNames)
		{
			this._characterRows = rows ?? Array.Empty<CharacterRow>();
			this._cycleGroupNames = cycleGroupNames ?? Array.Empty<string>();
			this.ShowRowsInCharacterOther();
			this._charactersDirty = true;

			if ((this._charactersPage != null) && (this.CurrentPage == this._charactersPage) && (this._charactersGridEventDepth == 0))
			{
				// While a cell is being edited the rows wait: changing them would end the edit, and a presenter's push
				// drops what the edit then reports (UserEdit does nothing during a push), so a typed label would be lost.
				// CellEndEdit shows them (ShowCharactersPushedDuringEdit)
				this.RefreshCharactersIfDirty();
			}
			else if ((this._charactersGridEventDepth > 0) && this.IsHandleCreated)
			{
				// After the grid is done with its event: a rebuild inside one would set the current cell again from within
				// SetCurrentCellAddressCore, which the DataGridView refuses
				this.BeginInvoke(new Action(this.RefreshCharactersIfDirty));
			}
		}

		// The edit of a cell ended (kept or cancelled): the rows that arrived meanwhile are shown, once the grid is done with
		// its event (a rebuild inside one would set the current cell again from within SetCurrentCellAddressCore)
		private void ShowCharactersPushedDuringEdit()
		{
			if (this._charactersDirty && this.IsHandleCreated)
			{
				this.BeginInvoke(new Action(this.RefreshCharactersIfDirty));
			}
		}

		// A text cell (the label) is open for typing: the grid has an editing control then. A ticked check box cell stays "in
		// edit mode" as well, but with no editing control and nothing left to commit, and must not hold the rows back
		private bool CharactersTextEditIsOpen()
		{
			return (this._charactersGrid != null) && this._charactersGrid.IsCurrentCellInEditMode && (this._charactersGrid.EditingControl != null);
		}

		// The open label edit ends without its text being reported: the presenter is about to push the rows of another profile
		// (a profile hotkey, a reloaded profile file), and the text was typed for a row of the old one
		public void CancelCharactersEdit()
		{
			this._charactersProfileLoads++;
			this._characterOther?.CancelEdit();
			if (!this.CharactersTextEditIsOpen())
			{
				return;
			}

			bool suppress = this._suppressCharacterEvents;
			this._suppressCharacterEvents = true;
			try
			{
				this._charactersGrid.CancelEdit();
				this._charactersGrid.EndEdit();
			}
			finally
			{
				this._suppressCharacterEvents = suppress;
			}
		}

		private void RefreshCharactersIfDirty()
		{
			if (!this._charactersDirty || (this._charactersGrid == null) || (this._charactersGridEventDepth > 0) || this.CharactersTextEditIsOpen())
			{
				return;
			}

			this._charactersDirty = false;
			this.RebuildCycleGroupColumns();
			this.RefreshShownCharacterRows();
		}

		// The Show filter on "Other programs": the search's results of other programs' settings show their rows (GUI G7 step 3)
		internal void ShowOtherProgramRows()
		{
			if ((this._charactersShowCombo != null) && (this._charactersShowCombo.Items.Count > (int)CharactersShown.OtherPrograms))
			{
				this._charactersShowCombo.SelectedIndex = (int)CharactersShown.OtherPrograms;
			}
		}

		private CharactersShown ShownKind()
		{
			int index = this._charactersShowCombo?.SelectedIndex ?? 0;
			return (index >= 0) && (index <= (int)CharactersShown.OtherPrograms) ? (CharactersShown)index : CharactersShown.All;
		}

		// The filter box matches the label or the title in any case; the Show filter keeps characters (every EVE title) or
		// other programs' windows
		private static bool CharacterRowShown(CharacterRow row, string filter, CharactersShown shown)
		{
			if ((shown == CharactersShown.Characters) && (row.Kind == KnownCharacterKind.OtherProgram))
			{
				return false;
			}

			if ((shown == CharactersShown.OtherPrograms) && (row.Kind != KnownCharacterKind.OtherProgram))
			{
				return false;
			}

			return (filter.Length == 0)
				|| (row.Label.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0)
				|| (row.Title.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0);
		}

		private void RefreshShownCharacterRows()
		{
			if (this._charactersGrid == null)
			{
				return;
			}

			string filter = (this._charactersFilterBox?.Text ?? string.Empty).Trim();
			CharactersShown shown = this.ShownKind();
			List<CharacterRow> rows = new List<CharacterRow>();
			foreach (CharacterRow row in this._characterRows)
			{
				if (MainForm.CharacterRowShown(row, filter, shown))
				{
					rows.Add(row);
				}
			}

			this.RefreshCharactersGrid(rows);
		}

		// "+ Add…" (GUI G7 step 1): Character… (AddCharacterByName) and Application… (the presenter's AddApplication). One button
		// with a menu, not two buttons: the toolbar has no room for a second one in German at 100 %
		// (CharactersToolbar_FitsOnSingleRowWithoutWrapping_InEnglishAndGerman_At100And150Pct)
		private ContextMenuStrip BuildCharactersAddMenu()
		{
			ContextMenuStrip menu = new ContextMenuStrip { Name = "CharactersAddMenu", ShowItemToolTips = true };
			ToolStripMenuItem character = new ToolStripMenuItem { Name = "AddCharacterMenuItem" };
			character.Click += (s, e) => this.RunAfterClick(this.AddCharacterByName);
			ToolStripMenuItem application = new ToolStripMenuItem { Name = "AddApplicationMenuItem" };
			application.Click += (s, e) => this.RunAfterClick(() => this.ApplicationAddRequested?.Invoke());
			menu.Items.Add(character);
			menu.Items.Add(application);
			this.Disposed += (s, e) => menu.Dispose();
			return menu;
		}

		// "Character…" of "+ Add…" (plan 10.10 SHOULD-3): a row for an alt that hasn't logged in yet, under the title EVE - <name>
		private void AddCharacterByName()
		{
			int loads = this._charactersProfileLoads;
			string name = this.ShowTextInputDialog(
				this.CharactersText("AddCharacterPrompt", "Character name (its window is titled EVE - <name>):"),
				this.CharactersText("AddCharacterTitle", "Add character"), "");
			if (string.IsNullOrWhiteSpace(name) || (loads != this._charactersProfileLoads))
			{
				return;
			}

			this._characterTitleToSelect = KnownCharacters.TitleOfName(name.Trim());
			this.CharacterAddRequested?.Invoke(name.Trim());
		}

		// The texts that aren't a control's own (ApplyLocalization sets those): the Show filter's choices, the column headers
		// and the tooltips. Also called when the language changes
		private void RefreshCharactersTexts()
		{
			if (this._charactersShowCombo == null)
			{
				return;
			}

			bool suppress = this._suppressCharacterEvents;
			this._suppressCharacterEvents = true;
			int shown = Math.Max(0, this._charactersShowCombo.SelectedIndex);
			this._charactersShowCombo.Items.Clear();
			this._charactersShowCombo.Items.Add(this.CharactersText("ShowAll", "All"));
			this._charactersShowCombo.Items.Add(this.CharactersText("ShowCharacters", "Characters"));
			this._charactersShowCombo.Items.Add(this.CharactersText("ShowOtherPrograms", "Other programs"));
			this._charactersShowCombo.SelectedIndex = shown;
			this._suppressCharacterEvents = suppress;

			this._charactersGroupColumnsHint.Text = this.CharactersText("CharactersGroupColumnsHintLabel", "Type a place number in a group column (0 removes).");
			ToolStripItem addCharacter = this._charactersAddMenu.Items["AddCharacterMenuItem"];
			addCharacter.Text = this.CharactersText("AddCharacterMenuItem", "Character…");
			addCharacter.ToolTipText = this.CharactersText("AddCharacterMenuItem.ToolTip",
				"A row for a character that hasn't logged in yet, so its hotkey and cycle groups can be set before it does. Its window is titled EVE - <name>. Default: none");
			ToolStripItem addApplication = this._charactersAddMenu.Items["AddApplicationMenuItem"];
			addApplication.Text = this.CharactersText("AddApplicationMenuItem", "Application…");
			addApplication.ToolTipText = this.CharactersText("AddApplicationMenuItem.ToolTip",
				"A row for another program's window (a browser, Discord, a map): pick the program, then one of its open windows, or name its entry. Default: none");
			this._characterMoveUpButton.Text = this.CharactersText("CharacterMoveUpButton", "Move up");
			this._characterMoveDownButton.Text = this.CharactersText("CharacterMoveDownButton", "Move down");
			this._coresButton.Text = this.CharactersText("CoresWindowButton", "Cores…");
			this._loginScreensWindowButton.Text = this.CharactersText("LoginScreensWindowButton", "Login screens…");
			this._cycleGroupsButton.Text = this.CharactersText("CycleGroupsWindowButton", "Cycle groups…");
			this.RefreshCharactersGridTexts();
			this.InitCharactersToolTips();
			this.RefreshCharacterForgetTexts();
			this.RefreshCharacterImportTexts();
			this._charactersGrid?.Invalidate();
		}

		private Button NewCharactersWindowButton(string name, string defaultText)
		{
			return new Button
			{
				Name = name,
				Text = this.CharactersText(name, defaultText),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(26),
				MinimumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 0, 2, 0)
			};
		}

		private void MoveSelectedCharacter(int offset)
		{
			CharacterRow row = this.SelectedCharacterRow();
			if (row == null)
			{
				return;
			}

			this.CharacterOrderMoveRequested?.Invoke(row.Title, offset);
		}

		private void InitCharactersToolTips()
		{
			if (this._charactersFilterBox == null)
			{
				return;
			}

			this._charactersToolTip ??= FormToolTips.For(this);
			this._charactersToolTip.SetToolTip(this._charactersFilterBox, this.CharactersText("CharactersFilterBox.ToolTip",
				"Shows only the rows whose name contains this text. Default: empty"));
			this._charactersToolTip.SetToolTip(this._charactersShowCombo, this.CharactersText("CharactersShowCombo.ToolTip",
				"All rows, the EVE characters only, or the windows of other programs only. Default: All"));
			this._charactersToolTip.SetToolTip(this._addCharacterButton, this.CharactersText("AddCharacterButton.ToolTip",
				"Adds a row: Character… for a character that hasn't logged in yet, Application… for another program's window. Default: none"));
			this._charactersToolTip.SetToolTip(this._characterMoveUpButton, this.CharactersText("CharacterMoveUpButton.ToolTip",
				"Moves the selected character up in the character order. Default: alphabetical order"));
			this._charactersToolTip.SetToolTip(this._characterMoveDownButton, this.CharactersText("CharacterMoveDownButton.ToolTip",
				"Moves the selected character down in the character order. Default: alphabetical order"));
			this._charactersToolTip.SetToolTip(this._coresButton, this.CharactersText("CoresWindowButton.ToolTip",
				"Opens the window of the CPU cores: Enforce Core Affinity and the cores for characters without their own. Default: Enforce Core Affinity off"));
			this._charactersToolTip.SetToolTip(this._loginScreensWindowButton, this.CharactersText("LoginScreensWindowButton.ToolTip",
				"Opens the window of the login screens: their previews, the EVE launcher's log and the characters of its accounts, and the character names lookup. Default: Login screens are named EVE"));
			this._charactersToolTip.SetToolTip(this._cycleGroupsButton, this.CharactersText("CycleGroupsWindowButton.ToolTip",
				"Opens the cycle groups window to manage groups, keys, and order. Default: None"));
		}

		// The words after a row's name: what is known about the title besides its settings
		private string CharacterStatusText(CharacterRow row)
		{
			List<string> words = new List<string>();
			switch (row.Kind)
			{
				case KnownCharacterKind.FrontierCharacter:
					words.Add(this.CharactersText("StatusFrontier", "Frontier"));
					break;
				case KnownCharacterKind.LoginScreens:
					words.Add(this.CharactersText("StatusLoginScreens", "login screens"));
					break;
				case KnownCharacterKind.OtherProgram:
					words.Add(this.CharactersText("StatusOtherProgram", "other program"));
					break;
			}

			if (row.IsExample)
			{
				words.Add(this.CharactersText("StatusExample", "example"));
			}

			if (!row.IsOpen)
			{
				words.Add(this.CharactersText("StatusNotOpen", "not open"));
			}

			return (words.Count == 0) ? string.Empty : " (" + string.Join(", ", words) + ")";
		}
	}
}
