using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The setup wizard (settings GUI plan 3.10, step 13b): one modal form on DialogBase, five screens (Welcome, Characters,
	// Switching, Previews, Done), Back, Next, Skip setup and Finish. It is created when it is needed and disposed after (plan 9.2
	// rules 1 and 8), and it holds no setting: every choice is reported to the window (the Action properties), which hands it to the
	// presenter, which writes it through the same methods the pages use. Screen 2 is the CharacterImportPanel of step 12c as it is.
	// The screens are in WizardForm.Screens.cs, the texts in WizardForm.Texts.cs. Built plainly in today's look: the settings
	// window's restyle does not touch it
	public sealed partial class WizardForm : DialogBase
	{
		public const string KeyPrefix = "MainForm.Wizard.";
		public const int ScreenCount = 5;
		// About 520 x 400 (the plan), a little more so the Switching screen's texts have their room
		public static readonly Size LogicalClientSize = new Size(540, 440);
		private static readonly ConditionalWeakTable<WizardState, object> FinishedStates = new ConditionalWeakTable<WizardState, object>();

		private readonly WizardState _state;
		private readonly Panel[] _screens = new Panel[WizardForm.ScreenCount];
		private readonly Panel _host;
		private readonly Label _titleLabel;
		private readonly Label _stepLabel;
		private readonly Font _titleFont;
		// The labels and choices that wrap to the width of the screen (see ApplyWidths)
		private readonly List<Control> _wrapping = new List<Control>();
		private List<string> _importTitles = new List<string>();
		private int _screen;
		private bool _suppress;

		public Button BackButton { get; }
		public Button NextButton { get; }
		public Button SkipButton { get; }
		public Button FinishButton { get; }
		// "N characters brought in", at the footer's left, after the import panel's Bring in
		public Label ImportedLabel { get; }

		public Action<string> LanguageChosen { get; set; }
		public Action<AppTheme> ThemeChosen { get; set; }
		public Action<WizardSwitchingChoice> SwitchingChosen { get; set; }
		public Action<bool> PreviewsOnTopChosen { get; set; }
		public Action<bool> CycleGroupChosen { get; set; }
		public Action<bool, Keys> CycleKeyChosen { get; set; }
		public Action<WizardPreviewSize> PreviewSizeChosen { get; set; }
		public Action<int> OpacityChosen { get; set; }
		public Action<bool> SnapChosen { get; set; }
		public Action<bool> ShowAdvancedChosen { get; set; }
		public Action OpenCharactersRequested { get; set; }
		public Func<IReadOnlyList<string>> SummaryRequested { get; set; }

		// The screen shown, 0 to 4
		public int Screen => this._screen;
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

			this.ImportedLabel = new Label { Name = "ImportedLabel", AutoSize = true, Visible = false, Anchor = AnchorStyles.Left, ForeColor = SystemColors.HotTrack };
			this.SkipButton = this.CreateButton("SkipButton", DialogResult.Cancel);
			this.BackButton = this.CreateButton("BackButton", DialogResult.None);
			this.NextButton = this.CreateButton("NextButton", DialogResult.None);
			this.FinishButton = this.CreateButton("FinishButton", DialogResult.OK);
			this.BackButton.Click += (sender, e) => this.ShowScreen(this._screen - 1);
			this.NextButton.Click += (sender, e) => this.ShowScreen(this._screen + 1);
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

			this.BuildScreen1(state);
			this.BuildScreen2(state);
			this.BuildScreen3(state);
			this.BuildScreen4(state);
			this.BuildScreen5(state);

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
				Margin = new Padding(6, 0, 0, 0),
				DialogResult = result
			};
		}

		// Shows one screen (clamped to 0 to 4) with the buttons that belong to it
		public void ShowScreen(int index)
		{
			int last = WizardForm.ScreenCount - 1;
			this._screen = Math.Min(Math.Max(index, 0), last);
			for (int i = 0; i < this._screens.Length; i++)
			{
				this._screens[i].Visible = i == this._screen;
			}

			this.BackButton.Visible = this._screen > 0;
			this.NextButton.Visible = this._screen < last;
			this.SkipButton.Visible = this._screen < last;
			this.FinishButton.Visible = this._screen == last;
			// Esc leaves: it skips the setup, or finishes it on the last screen
			this.CancelButton = (this._screen == last) ? this.FinishButton : this.SkipButton;
			if (this._screen == last)
			{
				this.ShowSummary();
			}

			this.ImportedLabel.Visible = (this._screen == 1) && (this._importTitles.Count > 0);
			this.RefreshScreenTexts();
			this.ApplyWidths();
		}

		// The labels and choices wrap to the screen's width
		private void ApplyWidths()
		{
			if ((this._host == null) || (this._wrapping.Count == 0))
			{
				return;
			}

			int width = Math.Max(this.LogicalToDeviceUnits(240), this._host.ClientSize.Width - this._host.Padding.Horizontal - this.LogicalToDeviceUnits(10));
			foreach (Control control in this._wrapping)
			{
				control.MaximumSize = new Size(width, 0);
			}
		}

		protected override void OnLayout(LayoutEventArgs levent)
		{
			this.ApplyWidths();
			base.OnLayout(levent);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._titleFont.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
