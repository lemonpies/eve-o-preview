using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, part 1 (settings GUI plan 4, step 8): the page itself (its intro line, the group "Known
	// characters" with the filter box, the Show filter, "+ Add character…" and the grid), the rows the presenter pushes and
	// the filter over them. The grid, its columns and its edits are in MainForm.CharactersGrid.cs. It replaces the Active
	// Clients tab (its Hide preview ticks), the Hotkeys page's per-client rows and the ticks of the group member list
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
		private bool _suppressCharacterEvents;
		// The rows arrived while the page was hidden, or while the grid was in one of its own events: shown at the next chance
		private bool _charactersDirty;
		private IReadOnlyList<CharacterRow> _characterRows = Array.Empty<CharacterRow>();
		private IReadOnlyList<string> _cycleGroupNames = Array.Empty<string>();
		// The rows the grid shows: _characterRows through the filter box and the Show filter
		private readonly List<CharacterRow> _shownCharacterRows = new List<CharacterRow>();
		// A title to select when its row arrives ("+ Add character…")
		private string _characterTitleToSelect;

		public UserControl CharactersTabPage => this._charactersPage;
		public Label CharactersIntroLabel { get; private set; }
		public GroupBox CharactersGroupBox { get; private set; }
		public Label CharactersFilterLabel { get; private set; }
		public TextBox CharactersFilterBox => this._charactersFilterBox;
		public Label CharactersShowLabel { get; private set; }
		public ComboBox CharactersShowCombo => this._charactersShowCombo;
		public Button AddCharacterButton => this._addCharacterButton;
		public IReadOnlyList<CharacterRow> CharacterRows => this._characterRows;
		public IReadOnlyList<CharacterRow> ShownCharacterRows => this._shownCharacterRows;
		public IReadOnlyList<string> CharacterCycleGroupNames => this._cycleGroupNames;

		public Action<string, string> CharacterAliasChanged { get; set; }
		// (title, hidden): the Hide preview column (the Active Clients tab's tick before it)
		public Action<string, bool> ThumbnailStateChanged { get; set; }
		public Action<string, bool> CharacterNeverAutoMinimizeChanged { get; set; }
		public Action<string> CharacterAddRequested { get; set; }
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

		private string CharactersText(string keySuffix, string fallback)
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
			this.CharactersIntroLabel = new Label
			{
				Name = "IntroLabel",
				Text = this.CharactersText("IntroLabel", "The characters and windows EVE-O knows, with their daily settings in one place."),
				AutoSize = true,
				Margin = new Padding(2, 2, 2, 0)
			};
			this._charactersTopPanel.Controls.Add(this.CharactersIntroLabel);
			// "N characters added" after an import, in the intro's place (MainForm.CharacterImport.cs)
			this._charactersTopPanel.Controls.Add(this.BuildCharactersImportedLabel());

			// --- Group "Known characters": the toolbar row and the grid ---
			this.CharactersGroupBox = new GroupBox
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
				Height = this.LogicalToDeviceUnits(30),
				AutoSize = false,
				WrapContents = false,
				Padding = new Padding(0, 2, 0, 2),
				Margin = new Padding(0)
			};

			this.CharactersFilterLabel = new Label
			{
				Name = "CharactersFilterLabel",
				Text = this.CharactersText("CharactersFilterLabel", "Filter:"),
				AutoSize = true,
				Margin = new Padding(2, 5, 2, 0)
			};
			this._charactersFilterBox = new TextBox
			{
				Name = "CharactersFilterBox",
				Width = this.LogicalToDeviceUnits(140),
				Margin = new Padding(2, 1, 10, 0)
			};
			this._charactersFilterBox.TextChanged += (s, e) => this.RefreshShownCharacterRows();

			this.CharactersShowLabel = new Label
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
				Width = this.LogicalToDeviceUnits(120),
				Margin = new Padding(2, 1, 10, 0)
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
				Text = this.CharactersText("AddCharacterButton", "+ Add character…"),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Height = this.LogicalToDeviceUnits(23),
				Margin = new Padding(2, 0, 2, 0)
			};
			this._addCharacterButton.Click += (s, e) => this.AddCharacterByName();

			this._charactersToolbar.Controls.Add(this.CharactersFilterLabel);
			this._charactersToolbar.Controls.Add(this._charactersFilterBox);
			this._charactersToolbar.Controls.Add(this.CharactersShowLabel);
			this._charactersToolbar.Controls.Add(this._charactersShowCombo);
			this._charactersToolbar.Controls.Add(this._addCharacterButton);

			// Fill first, then the docked top row (the last added docks outermost)
			this.CharactersGroupBox.Controls.Add(this.BuildCharactersGrid());
			this.CharactersGroupBox.Controls.Add(this.BuildCharacterForgetBar());
			this.CharactersGroupBox.Controls.Add(this._charactersToolbar);

			this._charactersPanel.Controls.Add(this.CharactersGroupBox);
			this._charactersPanel.Controls.Add(this._charactersTopPanel);
			this._charactersTopPanel.SendToBack();

			this.RefreshCharactersTexts();
			this._charactersPanel.ResumeLayout(true);

			// Coming back to the window from a preview or another program: the rows may be out of date (a preview was resized)
			this.Activated += (sender, e) => this.OnCharactersWindowActivated();
		}

		private void RegisterCharactersPage()
		{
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

		// The window was activated while the page is shown: the same refresh. Not while one of the size boxes is the active
		// control: a push would put the row's value over a number typed there
		private void OnCharactersWindowActivated()
		{
			if ((this._charactersPage == null) || (this.CurrentPage != this._charactersPage) || this.CharacterSizeBoxIsActive())
			{
				return;
			}

			this.CharactersRefreshRequested?.Invoke();
		}

		private bool CharacterSizeBoxIsActive()
		{
			Control active = this;
			while ((active is ContainerControl container) && (container.ActiveControl != null) && !ReferenceEquals(container.ActiveControl, active))
			{
				active = container.ActiveControl;
			}

			for (Control control = active; control != null; control = control.Parent)
			{
				if (ReferenceEquals(control, this.CharacterSizeWidthNumeric) || ReferenceEquals(control, this.CharacterSizeHeightNumeric))
				{
					return true;
				}
			}

			return false;
		}

		// The rows and the cycle groups, pushed whole by the presenter (plan 9.2 rule 3: a hidden page isn't updated; the
		// grid shows them when the page is shown)
		public void SetCharacters(IReadOnlyList<CharacterRow> rows, IReadOnlyList<string> cycleGroupNames)
		{
			this._characterRows = rows ?? Array.Empty<CharacterRow>();
			this._cycleGroupNames = cycleGroupNames ?? Array.Empty<string>();
			this._charactersDirty = true;

			if ((this._charactersPage != null) && (this.CurrentPage == this._charactersPage) && (this._charactersGridEventDepth == 0))
			{
				// While a cell is being edited the rows wait: changing them would end the edit, and a presenter's push
				// drops what the edit then reports (UserEdit does nothing during a push), so a typed alias would be lost.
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

		// A text cell (the alias) is open for typing: the grid has an editing control then. A ticked check box cell stays "in
		// edit mode" as well, but with no editing control and nothing left to commit, and must not hold the rows back
		private bool CharactersTextEditIsOpen()
		{
			return (this._charactersGrid != null) && this._charactersGrid.IsCurrentCellInEditMode && (this._charactersGrid.EditingControl != null);
		}

		// The open alias edit ends without its text being reported: the presenter is about to push the rows of another profile
		// (a profile hotkey, a reloaded profile file), and the text was typed for a row of the old one
		public void CancelCharactersEdit()
		{
			this.CancelCharacterDetailsEdit();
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

		// "+ Add character…" (plan 10.10 SHOULD-3): a row for an alt that hasn't logged in yet, under the title EVE - <name>
		private void AddCharacterByName()
		{
			string name = this.ShowTextInputDialog(
				this.CharactersText("AddCharacterPrompt", "Character name (its window is titled EVE - <name>):"),
				this.CharactersText("AddCharacterTitle", "Add character"), "");
			if (string.IsNullOrWhiteSpace(name))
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

			this.RefreshCharactersGridTexts();
			this.InitCharactersToolTips();
			this.RefreshCharacterForgetTexts();
			this.RefreshCharacterImportTexts();
			this.RefreshCharacterDetailsTexts();
			this._charactersGrid?.Invalidate();
		}

		private void InitCharactersToolTips()
		{
			if (this._charactersFilterBox == null)
			{
				return;
			}

			this._charactersToolTip ??= new ToolTip();
			this._charactersToolTip.SetToolTip(this._charactersFilterBox, this.CharactersText("CharactersFilterBox.ToolTip",
				"Shows only the rows whose name contains this text. Default: empty"));
			this._charactersToolTip.SetToolTip(this._charactersShowCombo, this.CharactersText("CharactersShowCombo.ToolTip",
				"All rows, the EVE characters only, or the windows of other programs only. Default: All"));
			this._charactersToolTip.SetToolTip(this._addCharacterButton, this.CharactersText("AddCharacterButton.ToolTip",
				"A row for a character that hasn't logged in yet, so its hotkey and cycle groups can be set before it does. Its window is titled EVE - <name>. Default: none"));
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
