using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The setup wizard (settings GUI plan 3.10, step 13b; the ways: wizard redesign step 2): one modal form on DialogBase with
	// Back, Next, Skip setup and Finish. The first screen asks for the language, the theme and how to start; the way ticked there
	// decides which screens follow (WizardFlow). It is created when it is needed and disposed after (plan 9.2 rules 1 and 8), and it
	// holds no setting: every choice is reported to the window (the Action properties), which hands it to the presenter, which writes
	// it through the same methods the pages use. The Characters screen is the CharacterImportPanel of step 12c as it is. The screens
	// are in WizardForm.Start.cs (found config, start, bring in), WizardForm.Screens.cs, WizardForm.Login.cs,
	// WizardForm.CycleGroups.cs and WizardForm.CycleKeys.cs, the texts in WizardForm.Texts.cs. It follows the settings window's theme (DialogBase). The Setup page's
	// "Bring characters in..." shows the same form with only the first screen's ways and the character screen of the way ticked
	// (WizardState.BringCharactersInOnly, WizardForm.Standalone.cs)
	public sealed partial class WizardForm : DialogBase
	{
		public const string KeyPrefix = "MainForm.Wizard.";
		// Wide and tall enough for the screens' texts to wrap without a scroll bar at 150 % (the texts say what each choice does). As tall as the
		// settings window's page host at its default size (the window less the top bar and the footer), so the wizard covers it
		public static readonly Size LogicalClientSize = new Size(720, Ui.CompactWindowHeight - Ui.TopBarHeight - Ui.FooterHeight);
		private static readonly ConditionalWeakTable<WizardState, object> FinishedStates = new ConditionalWeakTable<WizardState, object>();

		private readonly WizardState _state;
		private readonly Control[] _screens = new Control[Enum.GetValues(typeof(WizardScreenId)).Length];
		private readonly Panel _host;
		private readonly Label _titleLabel;
		private readonly Label _stepLabel;
		private readonly Font _titleFont;
		private readonly Font _boldFont;
		// The labels and choices that wrap to the width of the screen (see ApplyWidths), and the hints under a choice (indented)
		private readonly List<Control> _wrapping = new List<Control>();
		private readonly List<Control> _hints = new List<Control>();
		// Every label in the one muted grey (MarkMuted), taken again when the look is (ApplyMutedColors)
		private readonly List<Label> _muted = new List<Label>();
		private List<string> _importTitles = new List<string>();
		// How many of them the footer counts as brought in or typed (ShowImported)
		private int _importedCounted;
		private IReadOnlyList<WizardScreenId> _flow = WizardFlow.Screens(WizardWay.None);
		private int _screen;
		private bool _suppress;

		public Button BackButton { get; }
		public Button NextButton { get; }
		public Button SkipButton { get; }
		public Button FinishButton { get; }
		// "N characters brought in", at the footer's left, after the import panel's Bring in
		public Label ImportedLabel { get; }

		public Action<WizardWay> WayChosen { get; set; }
		public Action<string> ManualCharacterAdded { get; set; }
		public Func<IReadOnlyList<string>> LiveClientsRequested { get; set; }
		// The Bring in settings screen: the picked file of the list (its path), or null for "Other file"; "Other folder"; the files found
		public Action<string> BringInRequested { get; set; }
		public Action BringInFolderRequested { get; set; }
		public Func<IReadOnlyList<EveOPreview.Configuration.Import.DiscoveredConfigFile>> ImportFilesRequested { get; set; }
		// The found config screen's Use these settings: true when they were brought in (the wizard closes), false when that failed
		public Func<bool> FoundUseRequested { get; set; }
		public Func<bool> FoundKeepRequested { get; set; }
		public Func<bool> FoundDeleteRequested { get; set; }
		internal Func<string, string, bool, bool?> ConfirmDialogSeam = null;
		// The window's fallback look for a form it runs (MainForm.ThemeSettingsPopup): the wizard and its confirm prompt take it. null: none
		internal Action<Form> PopupTheming = null;
		public Action<bool, bool> LoginChosen { get; set; }
		public Action<bool> HideActiveChosen { get; set; }
		public Action<bool> HighlightActiveChosen { get; set; }
		public Action<bool> PortableChosen { get; set; }
		public Action<string> LanguageChosen { get; set; }
		public Action<AppTheme> ThemeChosen { get; set; }
		public Action<WizardSwitchingChoice> SwitchingChosen { get; set; }
		public Action<bool> PreviewsOnTopChosen { get; set; }
		// (row, isForward, key): a key into a Cycle keys row's box; the row is the group's place in the profile's groups
		public Action<int, bool, Keys> CycleKeyChosen { get; set; }
		// Next on the Cycle keys screen (a group the wizard made with both boxes empty is Skip)
		public Action CycleKeysNext { get; set; }
		// The Done screen's note on the keys the groups got by themselves (null or empty: none)
		public Func<string> CycleKeysNoticeRequested { get; set; }
		public Action<WizardPreviewSize> PreviewSizeChosen { get; set; }
		public Action<int> OpacityChosen { get; set; }
		public Action<bool> SnapChosen { get; set; }
		public Action<bool> ShowAdvancedChosen { get; set; }
		// A choice of the Done screen's "Where next?" list: the key of its page (the wizard closes as finished)
		public Action<string> OpenPageRequested { get; set; }
		// The key of the page Finish goes to, which the list marks as recommended
		public Func<string> RecommendedPageRequested { get; set; }
		public Func<IReadOnlyList<string>> SummaryRequested { get; set; }

		// The place of the screen shown in the screens of the way (0 for the first), and which screen it is
		public int Screen => this._screen;
		public WizardScreenId CurrentScreen => this._flow[this._screen];
		// The screens of the way ticked on the first screen, in order (only the first screen before one is ticked)
		public IReadOnlyList<WizardScreenId> Flow => this._flow;
		public WizardWay Way { get; private set; }
		public bool IsFinished { get; private set; }
		// The panel is built with the form; the window wires its events (MainForm.BuildSetupWizard)
		public CharacterImportPanel ImportPanel { get; private set; }

		internal static bool ConsumeFinished(WizardState state)
		{
			return (state != null) && WizardForm.FinishedStates.Remove(state);
		}

		private void MarkFinished()
		{
			this.IsFinished = true;
			if (this._state != null)
			{
				WizardForm.FinishedStates.Remove(this._state);
				WizardForm.FinishedStates.Add(this._state, new object());
			}
		}

		public static string WizardText(string key, string english)
		{
			return LocalizationExtensions.GetString(WizardForm.KeyPrefix + key, english);
		}

		public WizardForm(WizardState state)
		{
			// DialogBase's constructor suspended the layout
			this._state = state ?? new WizardState();
			state = this._state;
			this._standalone = state.BringCharactersInOnly;
			this.Name = "WizardForm";
			this.ClientSize = WizardForm.LogicalClientSize;
			this.Padding = Padding.Empty;
			this._titleFont = new Font(this.Font.FontFamily, this.Font.Size + 3F, FontStyle.Bold);
			this._boldFont = new Font(this.Font, FontStyle.Bold);

			this._host = new Panel { Name = "WizardHost", Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };

			this._titleLabel = new Label { Name = "TitleLabel", AutoSize = true, Font = this._titleFont, Margin = new Padding(0, 8, 0, 0) };
			this._stepLabel = new Label { Name = "StepLabel", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, 10, 0, 0) };
			TableLayoutPanel header = new TableLayoutPanel
			{
				Name = "WizardHeader",
				Dock = DockStyle.Top,
				ColumnCount = 2,
				RowCount = 1,
				Height = this.LogicalToDeviceUnits(44),
				Padding = new Padding(12, 0, 12, 0)
			};
			header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
			header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			header.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
			header.Controls.Add(this._titleLabel, 0, 0);
			header.Controls.Add(this._stepLabel, 1, 0);

			this.ImportedLabel = this.MarkMuted(new Label { Name = "ImportedLabel", AutoSize = true, Visible = false, Anchor = AnchorStyles.Left });
			this.SkipButton = this.CreateButton("SkipButton", DialogResult.Cancel);
			this.BackButton = this.CreateButton("BackButton", DialogResult.None);
			this.NextButton = this.CreateButton("NextButton", DialogResult.None);
			this.FinishButton = this.CreateButton("FinishButton", DialogResult.OK);
			this.BackButton.Click += (sender, e) =>
			{
				// The place before the screen shown, whether or not the screen shown is still in the steps
				this.RefreshFlow();
				this.ShowScreen(this._screen - 1);
			};
			this.NextButton.Click += (sender, e) => this.GoNext();
			this.FinishButton.Click += (sender, e) =>
			{
				// On the standalone screen's by hand screen, Finish is what adds the names (nothing was added before)
				this.FlushStagedNames();
				this.MarkFinished();
			};

			FlowLayoutPanel buttons = new FlowLayoutPanel
			{
				Name = "WizardButtons",
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Anchor = AnchorStyles.Right,
				Margin = new Padding(0)
			};
			// Added from the right: Next (or Finish) is at the far right, then Back, then Skip setup
			buttons.Controls.Add(this.NextButton);
			buttons.Controls.Add(this.FinishButton);
			buttons.Controls.Add(this.BackButton);
			buttons.Controls.Add(this.SkipButton);
			// Tab runs along the footer as it reads, left to right: Skip setup, Back, Finish, Next (the flow lays out by the add order)
			this.SkipButton.TabIndex = 0;
			this.BackButton.TabIndex = 1;
			this.FinishButton.TabIndex = 2;
			this.NextButton.TabIndex = 3;

			TableLayoutPanel footer = new TableLayoutPanel
			{
				Name = "WizardFooter",
				Dock = DockStyle.Bottom,
				ColumnCount = 2,
				RowCount = 1,
				Height = this.LogicalToDeviceUnits(46),
				Padding = new Padding(12, 0, 12, 0)
			};
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
			footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
			footer.Controls.Add(this.ImportedLabel, 0, 0);
			footer.Controls.Add(buttons, 1, 0);

			this.BuildFoundScreen(state);
			this.BuildStartScreen(state);
			this.BuildBringInScreen();
			this.BuildSetupByHandScreen();
			this.BuildCharactersScreen(state);
			this.BuildLoginScreen(state);
			this.BuildCycleGroupsScreen();
			this.BuildSwitchingScreen(state);
			this.BuildCycleKeysScreen(state);
			this.BuildPreviewsScreen(state);
			this.BuildGameLogScreen(state);
			this.BuildDoneScreen(state);
			if (this._standalone)
			{
				this.ConfigureStandalone();
			}
			else if (!string.IsNullOrEmpty(state.FoundPath))
			{
				// A config of 9.x.x.x or newer was found at the first start: its offer comes before the ways
				this._flow = new[] { WizardScreenId.Found };
			}

			// The fill first, then the docked rows (the last added docks outermost)
			this.Controls.Add(this._host);
			this.Controls.Add(header);
			this.Controls.Add(footer);

			this.RefreshTexts();
			this.ShowScreen(0);
			this.ResumeLayout(false);
			this.PerformLayout();
		}

		private Button CreateButton(string name, DialogResult result)
		{
			return new Button
			{
				Name = name,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.LogicalToDeviceUnits(84), this.LogicalToDeviceUnits(26)),
				MaximumSize = new Size(0, this.LogicalToDeviceUnits(26)),
				Margin = new Padding(6, 0, 0, 0),
				DialogResult = result
			};
		}

		// Shows one screen of the way (the index is clamped to the way's screens) with the buttons that belong to it
		public void ShowScreen(int index)
		{
			// Read before the screens change: the Done screen was already the one shown
			bool wasOnDone = this._screens[(int)WizardScreenId.Done].Visible;
			this._screen = Math.Min(Math.Max(index, 0), this._flow.Count - 1);
			WizardScreenId id = this.CurrentScreen;
			for (int i = 0; i < this._screens.Length; i++)
			{
				this._screens[i].Visible = i == (int)id;
			}

			bool done = id == WizardScreenId.Done;
			this.BackButton.Visible = this._screen > 0;
			// The found config screen has its own two buttons; Skip setup leaves
			this.NextButton.Visible = !done && (id != WizardScreenId.Found);
			this.NextButton.Enabled = (id != WizardScreenId.Start) || (this.Way != WizardWay.None);
			this.SkipButton.Visible = !done;
			this.FinishButton.Visible = done;
			// Enter is Next (Finish on the last screen); on Found screen, Enter does not advance
			this.AcceptButton = (id == WizardScreenId.Found) ? null : (done ? this.FinishButton : this.NextButton);
			// Esc leaves: it skips the setup, or finishes it on the last screen (confirmation past first screen intercepted in ProcessCmdKey)
			this.CancelButton = done ? (IButtonControl)this.FinishButton : this.SkipButton;
			if (this._standalone)
			{
				this.ApplyStandaloneButtons();
			}

			if (done)
			{
				this.ShowSummary();
				// The recommended page is read again each time the screen is shown (the characters may have changed)
				this.RefreshWhereNextTexts();
			}

			if (id == WizardScreenId.LoginScreens)
			{
				this.PrimeLoginScreen();
			}

			if (id == WizardScreenId.Previews)
			{
				this.PrimePreviewSize();
			}

			if (id == WizardScreenId.CycleGroups)
			{
				this.PrimeCycleGroups();
			}

			if (id == WizardScreenId.CycleKeys)
			{
				this.PrimeCycleKeys();
			}

			if (id == WizardScreenId.BringIn)
			{
				this.FillBringInList();
			}

			if (id == WizardScreenId.SetupByHand)
			{
				this.PrimeSetupByHand();
			}

			this.ImportedLabel.Visible = (id == WizardScreenId.Characters) && (this._importedCounted > 0);
			this.RefreshScreenTexts();
			this.ApplyWidths();
			// The constructor shows the first screen before there is a handle, where there is no focus to settle
			if (this.IsHandleCreated)
			{
				this.SettleFocus(wasOnDone);
			}
		}

		// Hiding the focused control of the screen left sends the focus to the footer's first tab stop, which is Skip setup, and Enter or
		// Space on it closes the wizard without the question Esc asks. So when the focus is nowhere or on a footer button, it goes to the
		// button that moves on (Next, or Finish on the last screen), never into the new screen: Enter there would press that screen's first
		// button instead of moving on. The Found screen has no such button, so the focus goes to its first choice. A name box or any other
		// control of the screen that holds the focus is left alone. The Start screen with no way ticked (as after a choice on the Found
		// screen) has Next disabled, so no button moves on either: the focus goes to its first control, the language box, where Enter or Space does
		// nothing harmful, unlike on Skip setup. A way's radio button would be wrong: focus ticks it and so picks a way for the player. On
		// other screens the screen's own button would be wrong: Enter would press it instead of moving on
		internal void SettleFocus(bool wasOnDone = false)
		{
			Control active = this.ActiveControl;
			bool inFooter = ReferenceEquals(active, this.SkipButton) || ReferenceEquals(active, this.BackButton)
				|| ReferenceEquals(active, this.NextButton) || ReferenceEquals(active, this.FinishButton);
			// The Done screen shown now (Next on the screen before it) hides the focused button, and the focus may fall on its first Where-next
				// choice: it goes to Finish. A choice the player picked while the screen was already shown keeps it (wasOnDone)
				bool strayChoice = (this.CurrentScreen == WizardScreenId.Done) && !wasOnDone && (active is Button choice) && this.IsWhereNextChoice(choice);
				if ((active != null) && !inFooter && !strayChoice)
			{
				return;
			}

			Control target = null;
			if (this.CurrentScreen == WizardScreenId.Found)
			{
				target = this.FoundUseButton;
			}
			else if (this.AcceptButton is Button accept && accept.Enabled)
			{
				target = accept;
			}
			else if (this.CurrentScreen == WizardScreenId.Start)
			{
				target = this.LanguageCombo;
			}

			if (target != null)
			{
				this.ActiveControl = target;
			}
		}

		// Next: the Characters screen brings in the ticked characters, the Login screens screen hands over what it shows (it starts ticked on the Find my characters way, so Next accepts that),
		// the Cycle keys screen says it was answered (a group the wizard made with both boxes empty is Skip), and the Previews screen of a fresh profile writes the size it showed
		private void GoNext()
		{
			this.CommitActiveNumericUpDown();
			WizardScreenId leaving = this.CurrentScreen;
			if (leaving == WizardScreenId.LoginScreens)
			{
				this.ReportLogin();
			}

			if (leaving == WizardScreenId.CycleKeys)
			{
				this.CycleKeysNext?.Invoke();
			}

			// Next does what the panel's Continue does: the ticked rows with a name come in, the ticked ones without are left out (the
			// standalone screen has its own Finish and no second way out)
			if ((leaving == WizardScreenId.Characters) && !this._standalone)
			{
				this.ImportPanel.ContinueRequested?.Invoke();
			}

			if (leaving == WizardScreenId.Previews)
			{
				this.PreviewSizeNext();
			}

			if (leaving == WizardScreenId.GameLog)
			{
				this.ReportGameLogFolder();
			}

			bool stays = this.RefreshFlow();
			this.ShowScreen(stays ? this._screen + 1 : this._screen);
		}

		// Whether a character was brought in, typed or is open: the Cycle groups screen is in the steps from then on
		private bool CharactersExist()
		{
			return (this._importTitles.Count > 0) || ((this.CharactersRequested?.Invoke()?.Count ?? 0) > 0);
		}

		// The screens of the way as they are now: the Cycle groups screen comes and goes with the characters. The screen shown stays the
		// one shown (its place in the steps changes). false: it is not in the steps any more (the characters went while it was shown), and
		// the place now holds the screen that followed it
		private bool RefreshFlow()
		{
			if (this._standalone || (this.Way == WizardWay.None))
			{
				return true;
			}

			IReadOnlyList<WizardScreenId> flow = WizardFlow.Screens(this.Way, this.CharactersExist());
			if (flow.SequenceEqual(this._flow))
			{
				return true;
			}

			WizardScreenId current = this.CurrentScreen;
			this._flow = flow;
			int at = flow.ToList().IndexOf(current);
			if (at < 0)
			{
				this._screen = Math.Min(this._screen, flow.Count - 1);
				return false;
			}

			this._screen = at;
			return true;
		}

		// A way ticked on the first screen: the screens after it are the way's
		private void SelectWay(WizardWay way)
		{
			if (this._suppress || (way == this.Way))
			{
				return;
			}

			this.Way = way;
			this._flow = this._standalone ? WizardFlow.CharactersOnly(way) : WizardFlow.Screens(way, this.CharactersExist());
			this.ShowScreen(0);
			this.WayChosen?.Invoke(way);
		}

		// The labels and choices wrap to the screen's width
		private void ApplyWidths()
		{
			if ((this._host == null) || (this._wrapping.Count == 0))
			{
				return;
			}

			int width = Math.Max(this.LogicalToDeviceUnits(240), this.ClientSize.Width - this._host.Padding.Horizontal - this.LogicalToDeviceUnits(10));
			foreach (Control control in this._wrapping)
			{
				control.MaximumSize = new Size(width, 0);
			}

			foreach (Control hint in this._hints)
			{
				hint.MaximumSize = new Size(width - hint.Margin.Left, 0);
			}

			this.ApplyWhereNextWidths(width);

			this.GrowToScreen();
		}

		// The window grows taller by what the screen shown lacks when its texts wrap to more lines than the 520 logical pixels hold (the
		// notes of a brought-in profile, a language with longer words): the rows that take the height they need would otherwise run past the
		// bottom of the window. The height the screen has is worked out from the window's own size (not from the screen, whose size is only
		// right after a layout), so the window is not grown on a stale measure; once it is shown only. It never grows past the work area, and
		// a screen that fits leaves the window as it is
		private void GrowToScreen()
		{
			if (!this.IsHandleCreated || !(this._screens[(int)this.CurrentScreen] is TableLayoutPanel screen))
			{
				return;
			}

			int available = this.ClientSize.Height - this._host.Padding.Vertical;
			foreach (Control docked in this.Controls)
			{
				if ((docked.Dock == DockStyle.Top) || (docked.Dock == DockStyle.Bottom))
				{
					available -= docked.Height;
				}
			}

			screen.PerformLayout();
			int[] heights = screen.GetRowHeights();
			int needed = 0;
			for (int row = 0; (row < heights.Length) && (row < screen.RowStyles.Count); row++)
			{
				if (screen.RowStyles[row].SizeType == SizeType.AutoSize)
				{
					needed += heights[row];
				}
			}

			int missing = needed - available;
			Rectangle workArea = System.Windows.Forms.Screen.FromControl(this).WorkingArea;
			if (workArea.Height > 0)
			{
				missing = Math.Min(missing, workArea.Height - this.Height);
			}

			if (missing > 0)
			{
				this.ClientSize = new Size(this.ClientSize.Width, this.ClientSize.Height + missing);
				if ((workArea.Height > 0) && (this.Bottom > workArea.Bottom))
				{
					this.Top = Math.Max(workArea.Top, workArea.Bottom - this.Height);
				}
			}
		}

		// The window may have grown (GrowToScreen) on the monitor it sat on before it was placed; placed on the parent's monitor, which
		// can have a shorter work area, its footer could lie past the bottom. So once, when it is shown (still unseen: the first-show gate
		// reveals it after), the grown height is cut to the work area it is on, and the window is moved up if it reaches past the bottom
		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			this.ClampToWorkArea(System.Windows.Forms.Screen.FromControl(this).WorkingArea);
		}

		// Only a height the window grew is taken back (never below the logical height it starts with), and the top moves only when the
		// bottom is past the work area, so a window the player dragged is not pulled back
		internal void ClampToWorkArea(Rectangle workArea)
		{
			if (workArea.Height <= 0)
			{
				return;
			}

			int floor = this.LogicalToDeviceUnits(WizardForm.LogicalClientSize.Height);
			int over = this.Height - workArea.Height;
			if (over > 0)
			{
				int height = Math.Max(floor, this.ClientSize.Height - over);
				this.ClientSize = new Size(this.ClientSize.Width, height);
			}

			if (this.Bottom > workArea.Bottom)
			{
				this.Top = Math.Max(workArea.Top, workArea.Bottom - this.Height);
			}
		}

		protected override void OnLayout(LayoutEventArgs levent)
		{
			this.ApplyWidths();
			base.OnLayout(levent);
		}

		// The enabled button of the screen shown that has the focus, or null. The form's ActiveControl stops at a nested UserControl (the
		// character import panel), so the search goes down through each container's own ActiveControl. Footer buttons are not in the host
		internal Button FocusedScreenButton()
		{
			Control focused = this.ActiveControl;
			while ((focused is ContainerControl container) && (container.ActiveControl != null))
			{
				focused = container.ActiveControl;
			}

			return (focused is Button button) && button.Enabled && this._host.Contains(button) ? button : null;
		}

		// What a footer button does, as its click does (PerformClick does nothing on a window that is not shown, so Enter does not use it)
		private void PressFooterButton(Button button)
		{
			if (button == this.BackButton)
			{
				// The place before the screen shown, whether or not the screen shown is still in the steps
				this.RefreshFlow();
				this.ShowScreen(this._screen - 1);
			}
			else if (button == this.NextButton)
			{
				this.GoNext();
			}
			else if (button == this.FinishButton)
			{
				this.FlushStagedNames();
				this.MarkFinished();
				this.DialogResult = DialogResult.OK;
				this.Close();
			}
			else
			{
				// Skip setup: as its click does, without the question Esc asks
				this.DialogResult = DialogResult.Cancel;
				this.Close();
			}
		}

		// The footer button that has the focus (Back, Skip, Next or Finish) and can be pressed, or null
		internal Button FocusedFooterButton()
		{
			Button focused = this.ActiveControl as Button;
			bool inFooter = ReferenceEquals(focused, this.SkipButton) || ReferenceEquals(focused, this.BackButton)
				|| ReferenceEquals(focused, this.NextButton) || ReferenceEquals(focused, this.FinishButton);
			return (inFooter && focused.Enabled) ? focused : null;
		}

		// Reads the Value of a focused NumericUpDown so that the text typed in it is parsed and its ValueChanged runs (the walk of
		// MainForm.CommitActiveNumericUpDown, which sits in a file outside this task's paths)
		private void CommitActiveNumericUpDown()
		{
			Control active = this;
			while ((active is ContainerControl container) && (container.ActiveControl != null) && !ReferenceEquals(container.ActiveControl, active))
			{
				active = container.ActiveControl;
			}

			for (Control control = active; control != null; control = control.Parent)
			{
				if (control is NumericUpDown numeric)
				{
					_ = numeric.Value;
					break;
				}
			}
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			Keys keyCode = keyData & Keys.KeyCode;
			if (keyCode == Keys.Enter)
			{
				// A number typed in a box is parsed only when the box validates or its Value is read; this runs before the control sees the key
				this.CommitActiveNumericUpDown();

				if (this.IsKeyBoxFocused())
				{
					return true;
				}

				// With the name box empty Enter is not swallowed: it falls through to the accept button (Next, or Finish in standalone mode)
				if ((this.CurrentScreen == WizardScreenId.SetupByHand) && (this.ManualNameTextBox != null)
					&& (this.ManualNameTextBox.Focused || ReferenceEquals(this.ActiveControl, this.ManualNameTextBox))
					&&!string.IsNullOrWhiteSpace(this.ManualNameTextBox.Text))
				{
					this.AddManualName();
					return true;
				}

				// Enter in the group name box renames the group, as the manual name box adds its name
				if ((this.CurrentScreen == WizardScreenId.CycleGroups) && this.GroupNameBox.Focused)
				{
					if (this.GroupRenameButton.Enabled)
					{
						this.GroupRenameButton.PerformClick();
					}

					return true;
				}

				// Enter on a focused choice of the Done screen's list is that choice, not Finish
				if (this.ActiveControl is Button focused && this.IsWhereNextChoice(focused))
				{
					focused.PerformClick();
					return true;
				}

				// Enter on any other focused button of the screen (a panel's button, "+ Add", a group's button) presses that button,
				// as it does in a standard dialog
					// A focused footer button is pressed too: Back goes back, Skip skips. Only with no button focused
					// is Enter the default button, Next (Finish on the last screen)
				Button footerButton = this.FocusedFooterButton();
					if (footerButton != null)
					{
						this.PressFooterButton(footerButton);
						return true;
					}

					Button screenButton = this.FocusedScreenButton();
				if (screenButton != null)
				{
					screenButton.PerformClick();
					return true;
				}

				if (this.AcceptButton is Button accept && accept.Enabled)
				{
					if (accept == this.NextButton)
					{
						this.GoNext();
						return true;
					}
					else if (accept == this.FinishButton)
					{
						this.FlushStagedNames();
						this.MarkFinished();
						this.DialogResult = DialogResult.OK;
						this.Close();
						return true;
					}
					else
					{
						accept.PerformClick();
						return true;
					}
				}
			}
			else if (keyCode == Keys.Escape)
			{
				if (this._standalone)
				{
					// Nothing is saved before the player confirms, so leaving needs no question
					this.DialogResult = DialogResult.Cancel;
					this.Close();
					return true;
				}

				if (this.IsPastFirstScreen())
				{
					string message = WizardForm.WizardText("ConfirmLeave", "Leave the setup? What you set stays.");
					string title = WizardForm.WizardText("ConfirmLeaveTitle", "Leave setup");
					if (this.AskConfirmation(message, title, defaultNo: false))
					{
						this.DialogResult = DialogResult.Cancel;
						this.Close();
					}

					return true;
				}
				else
				{
					this.DialogResult = DialogResult.Cancel;
					this.Close();
					return true;
				}
			}

			return base.ProcessCmdKey(ref msg, keyData);
		}

		internal bool AskConfirmation(string message, string title, bool defaultNo = false)
		{
			if (this.ConfirmDialogSeam != null)
			{
				bool? seamResult = this.ConfirmDialogSeam(message, title, defaultNo);
				if (seamResult.HasValue)
				{
					return seamResult.Value;
				}
			}

			using (DialogBase dialog = this.BuildConfirmDialog(message, title, defaultNo))
			{
				return dialog.ShowDialog(this) == DialogResult.Yes;
			}
		}

		private DialogBase BuildConfirmDialog(string message, string title, bool defaultNo)
		{
			string body = message ?? string.Empty;
			int textHeight = Math.Max(40, TextRenderer.MeasureText(body, this.Font, new Size(this.LogicalToDeviceUnits(356), int.MaxValue), TextFormatFlags.WordBreak).Height + 8);
			int buttonTop = this.LogicalToDeviceUnits(14) + textHeight + this.LogicalToDeviceUnits(12);
			int width = this.LogicalToDeviceUnits(380);
			int height = buttonTop + this.LogicalToDeviceUnits(40);

			DialogBase dialog = new DialogBase
			{
				Text = title,
				ClientSize = new Size(width, height),
				StartPosition = FormStartPosition.CenterParent
			};

			Label label = new Label
			{
				Name = "PromptMessageLabel",
				Text = body,
				Location = new Point(this.LogicalToDeviceUnits(12), this.LogicalToDeviceUnits(14)),
				Size = new Size(this.LogicalToDeviceUnits(356), textHeight),
				AutoSize = false
			};
			Button yesButton = new Button
			{
				Name = "YesButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogYesButton", "Yes"),
				DialogResult = DialogResult.Yes,
				Location = new Point(width - this.LogicalToDeviceUnits(166), buttonTop),
				Size = new Size(this.LogicalToDeviceUnits(75), this.LogicalToDeviceUnits(26))
			};
			Button noButton = new Button
			{
				Name = "NoButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogNoButton", "No"),
				DialogResult = DialogResult.No,
				Location = new Point(width - this.LogicalToDeviceUnits(87), buttonTop),
				Size = new Size(this.LogicalToDeviceUnits(75), this.LogicalToDeviceUnits(26))
			};

			dialog.Controls.Add(label);
			dialog.Controls.Add(yesButton);
			dialog.Controls.Add(noButton);
			dialog.AcceptButton = defaultNo ? noButton : yesButton;
			dialog.CancelButton = noButton;
			if (defaultNo)
			{
				dialog.Shown += (s, e) => noButton.Focus();
			}

			dialog.ResumeLayout(false);
			dialog.PerformLayout();
			// The prompt is a form of its own, so it takes the fallback look as the window's other prompts do
			this.PopupTheming?.Invoke(dialog);
			return dialog;
		}

		// The grey of every hint and note: the palette's muted text, the system's grey only in high contrast, where the system's colours rule
		internal static Color MutedColor()
		{
			return SystemInformation.HighContrast ? SystemColors.GrayText : Ui.CurrentPalette.MutedText;
		}

		// A label in the muted grey: set here, and set again by ApplyMutedColors when the theme changes
		private Label MarkMuted(Label label)
		{
			label.ForeColor = WizardForm.MutedColor();
			this._muted.Add(label);
			return label;
		}

		// The fallback pass colours every label alike, the muted ones included, so the muted grey goes on after it
		private void ApplyMutedColors()
		{
			Color muted = WizardForm.MutedColor();
			foreach (Label label in this._muted)
			{
				label.ForeColor = muted;
			}

			this.ImportPanel?.ApplyMutedColors();
		}

		// The look of the form as the theme gives it: the fallback colours where the system's can't dark the controls, the muted greys, and
		// the caption (the handle's own creation does the caption when the form is not shown yet)
		internal void ApplyLook()
		{
			this.PopupTheming?.Invoke(this);
			this.ApplyMutedColors();
			this.ApplyCaptionTheme();
		}

		// The theme changed while the wizard is open (the Start screen's own picker, the tray's Dark Mode, the Preferences window)
		internal void ReapplyLook()
		{
			this.ApplyLook();
			this.PerformLayout();
		}

		private bool IsPastFirstScreen()
		{
			return (this.CurrentScreen != WizardScreenId.Found) && (this.CurrentScreen != WizardScreenId.Start);
		}

		public void SetShowAdvancedOptions(bool showAdvanced)
		{
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				if (this.ShowAdvancedCheckBox != null && (this.ShowAdvancedCheckBox.Checked != !showAdvanced))
				{
					this.ShowAdvancedCheckBox.Checked = !showAdvanced;
				}
			}
			finally
			{
				this._suppress = previous;
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._titleFont.Dispose();
				this._boldFont.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
