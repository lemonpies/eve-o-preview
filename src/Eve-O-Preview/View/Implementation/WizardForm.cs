using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The setup wizard (settings GUI plan 3.10, step 13b): one modal form on DialogBase with Back, Next, Skip setup and Finish. The first
	// screen asks for the language and the theme and holds the privacy notice and the two boxes; took its ways away, so the screens that
	// follow are one list (WizardFlow), the settings window's Characters page first, where its top row brings characters and settings. It is
	// created when it is needed and disposed after (plan 9.2 rules 1 and 8), and it holds no setting: every choice is reported to the window
	// (the Action properties), which hands it to the presenter, which writes it through the same methods the pages use. The screens are in
	// WizardForm.Start.cs (found config, start), WizardForm.Screens.cs, WizardForm.Login.cs, WizardForm.CycleGroups.cs and
	// WizardForm.OverlayPage.cs (the settings window's Characters and Overlay pages, lent to it), the texts in WizardForm.Texts.cs. It
	// follows the settings window's theme (DialogBase)
	public sealed partial class WizardForm : DialogBase
	{
		public const string KeyPrefix = "MainForm.Wizard.";
		// Wide and tall enough for the screens' texts to wrap without a scroll bar at 150 % (the texts say what each choice does). As tall as the
		// settings window's page host at its default size (the window less the top bar and the footer), so the wizard covers it
		public static readonly Size LogicalClientSize = new Size(720, Ui.CompactWindowHeight - Ui.TopBarHeight - Ui.FooterHeight);

		private readonly WizardState _state;
		private readonly Control[] _screens = new Control[Enum.GetValues(typeof(WizardScreenId)).Length];
		private readonly Panel _host;
		private readonly Label _titleLabel;
		private readonly Label _stepLabel;
		private readonly Font _titleFont;
		// The labels and choices that wrap to the width of the screen (see ApplyWidths), and the hints under a choice (indented)
		private readonly List<Control> _wrapping = new List<Control>();
		private readonly List<Control> _hints = new List<Control>();
		// Every label in the one muted grey (MarkMuted), taken again when the look is (ApplyMutedColors)
		private readonly List<Label> _muted = new List<Label>();
		// How many characters the footer counts as brought in or typed (ShowImported)
		private int _importedCounted;
		private IReadOnlyList<WizardScreenId> _flow = WizardFlow.Screens;
		private int _screen;
		private bool _suppress;

		public Button BackButton { get; }
		public Button NextButton { get; }
		public Button SkipButton { get; }
		public Button FinishButton { get; }
		// "N characters brought in", at the footer's left, after the Characters page's imports or Add character…
		public Label ImportedLabel { get; }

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
		// Next on the Cycle groups screen (a group the wizard made that still has no key gets the default pair)
		public Action GroupsNext { get; set; }
		// The Done screen's note on the keys the groups got by themselves (null or empty: none)
		public Func<string> CycleKeysNoticeRequested { get; set; }
		public Action<WizardPreviewSize> PreviewSizeChosen { get; set; }
		public Action<int> OpacityChosen { get; set; }
		public Action<bool> SnapChosen { get; set; }
		public Action<bool> ShowAdvancedChosen { get; set; }
		public Func<IReadOnlyList<string>> SummaryRequested { get; set; }

		// The place of the screen shown in the wizard's screens (0 for the first), and which screen it is
		public int Screen => this._screen;
		public WizardScreenId CurrentScreen => this._flow[this._screen];
		// The wizard's screens, in order (only the Found screen while the first start's offer is open)
		public IReadOnlyList<WizardScreenId> Flow => this._flow;
		// Finish was pressed (Skip setup, Esc and the close box leave it false). the window lands on no page of its own for it, so the
		// presenter no longer reads it; the settings window stays on the page it showed when the wizard opened
		public bool IsFinished { get; private set; }

		private void MarkFinished()
		{
			this.IsFinished = true;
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
			this.Name = "WizardForm";
			this.ClientSize = WizardForm.LogicalClientSize;
			this.Padding = Padding.Empty;
			this._titleFont = new Font(this.Font.FontFamily, this.Font.Size + 3F, FontStyle.Bold);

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
			this.BackButton.Click += (sender, e) => this.ShowScreen(this._screen - 1);
			this.NextButton.Click += (sender, e) => this.GoNext();
			this.FinishButton.Click += (sender, e) => this.MarkFinished();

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
			this.BuildLoginScreen(state);
			this.BuildCycleGroupsScreen();
			this.BuildSwitchingScreen(state);
			this.BuildPreviewsScreen(state);
			this.BuildOverlayPageScreen();
			this.BuildDoneScreen(state);
			if (!string.IsNullOrEmpty(state.FoundPath))
			{
				// A config of 9.x.x.x or newer was found at the first start: its offer comes before the first page
				this._flow = new[] { WizardScreenId.Found };
			}

			// The fill first, then the docked rows (the last added docks outermost)
			this.Controls.Add(this._host);
			this.Controls.Add(header);
			this.Controls.Add(footer);

			// Every screen is built above, so every check box and radio button the wizard has is in the tree now (none is made later)
			WizardForm.AttachDisabledText(this);

			this.RefreshTexts();
			this.ShowScreen(0);
			this.ResumeLayout(false);
			this.PerformLayout();
		}

		// A disabled check box or radio button paints its text in the palette's disabled colour, as the settings window's do (the system's
		// own is near-black on the dark window, and the Login screens' second box is disabled while the first is off). The light theme is
		// not touched: DisabledBoxText paints only on the dark palette. Reaches the boxes inside a screen's own panels too (the Login screens
		// screen's Dotlan section)
		private static void AttachDisabledText(Control parent)
		{
			foreach (Control child in parent.Controls)
			{
				if ((child is CheckBox) || (child is RadioButton))
				{
					DisabledBoxText.Attach((ButtonBase)child);
				}

				WizardForm.AttachDisabledText(child);
			}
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

		// Shows one screen (the index is clamped to the wizard's screens) with the buttons that belong to it
		public void ShowScreen(int index)
		{
			// Read before the screens change: the Done screen was already the one shown
			bool wasOnDone = this._screens[(int)WizardScreenId.Done].Visible;
			this._screen = Math.Min(Math.Max(index, 0), this._flow.Count - 1);
			WizardScreenId id = this.CurrentScreen;
			if (id != WizardScreenId.CharactersPage)
			{
				// The Characters page goes back to the settings window as soon as its screen is left (WizardForm.CycleGroups.cs)
				this.ReturnGroupsPage();
			}

			if (id != WizardScreenId.OverlayPage)
			{
				// So does the Overlay page (WizardForm.OverlayPage.cs)
				this.ReturnOverlayPage();
			}

			for (int i = 0; i < this._screens.Length; i++)
			{
				this._screens[i].Visible = i == (int)id;
			}

			if (id != WizardScreenId.OverlayPage)
			{
				// The window takes back the size it had before it grew for the Overlay page, laid out for the screen shown now
				this.TakeBackSizeBeforeOverlayPage();
			}

			bool done = id == WizardScreenId.Done;
			this.BackButton.Visible = this._screen > 0;
			// The found config screen has its own two buttons; Skip setup leaves
			this.NextButton.Visible = !done && (id != WizardScreenId.Found);
			this.SkipButton.Visible = !done;
			this.FinishButton.Visible = done;
			// Enter is Next (Finish on the last screen); on Found screen, Enter does not advance
			this.AcceptButton = (id == WizardScreenId.Found) ? null : (done ? this.FinishButton : this.NextButton);
			// Esc leaves: it skips the setup, or finishes it on the last screen (confirmation past first screen intercepted in ProcessCmdKey)
			this.CancelButton = done ? (IButtonControl)this.FinishButton : this.SkipButton;

			if (done)
			{
				this.ShowSummary();
			}

			if (id == WizardScreenId.LoginScreens)
			{
				this.PrimeLoginScreen();
			}

			if (id == WizardScreenId.Previews)
			{
				this.PrimePreviewSize();
			}

			if (id == WizardScreenId.CharactersPage)
			{
				this.PrimeCycleGroups();
			}

			if (id == WizardScreenId.OverlayPage)
			{
				this.PrimeOverlayPage();
			}

			this.ImportedLabel.Visible = (id == WizardScreenId.CharactersPage) && (this._importedCounted > 0);
			this.RefreshScreenTexts();
			this.ApplyWidths();
			if (id == WizardScreenId.OverlayPage)
			{
				// The window's own layout measures the lent page in its host and grows for what it lacks (OnLayout, GrowToOverlayPage)
				this.PerformLayout();
			}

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
		// control of the screen that holds the focus is left alone. The Start screen has nothing to choose before Next by design, so Next
		// takes the focus there too (after a choice on the Found screen as well). On other screens the screen's own button would be wrong:
		// Enter would press it instead of moving on
		internal void SettleFocus(bool wasOnDone = false)
		{
			Control active = this.ActiveControl;
			bool inFooter = ReferenceEquals(active, this.SkipButton) || ReferenceEquals(active, this.BackButton)
				|| ReferenceEquals(active, this.NextButton) || ReferenceEquals(active, this.FinishButton);
			// The Done screen shown now (Next on the screen before it) hides the focused button, and the focus may fall on a control of the
			// screen: it goes to Finish. A control the player picked while the screen was already shown keeps it (wasOnDone). any control of
			// the screen, now that its "Where next?" choices, where the focus fell before, are gone
			bool strayOnDone = (this.CurrentScreen == WizardScreenId.Done) && !wasOnDone && (active != null)
				&& this._screens[(int)WizardScreenId.Done].Contains(active);
			if ((active != null) && !inFooter && !strayOnDone)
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

			if (target != null)
			{
				this.ActiveControl = target;
			}
		}

		// Next: the Login screens screen hands over what it shows (it starts ticked, so Next accepts that), the Characters page says it was
		// answered (a group the wizard made that still has no key gets the default pair), and the Previews screen of a fresh profile writes
		// the size it showed. The first page asks nothing by design: an import that needs a refused game log feature asks at its own button
		// on the Characters page (MainFormPresenter.ConfirmGameLogFeaturesBack)
		private void GoNext()
		{
			this.CommitActiveNumericUpDown();
			WizardScreenId leaving = this.CurrentScreen;
			if (leaving == WizardScreenId.LoginScreens)
			{
				this.ReportLogin();
			}

			if (leaving == WizardScreenId.CharactersPage)
			{
				this.GroupsNext?.Invoke();
			}

			if (leaving == WizardScreenId.Previews)
			{
				this.PreviewSizeNext();
			}

			this.ShowScreen(this._screen + 1);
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
				// The lent Characters and Overlay pages are the settings window's: they go back before the wizard's controls are disposed with it
				this.ReturnGroupsPage();
				this.ReturnOverlayPage();
				this._titleFont.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
