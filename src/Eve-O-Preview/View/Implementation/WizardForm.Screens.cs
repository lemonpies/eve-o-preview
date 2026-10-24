using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The five screens of the setup wizard (settings GUI plan 3.10): what each asks, and the choices it reports
	public sealed partial class WizardForm
	{
		private Label _welcomeLabel;
		private Label _languageLabel;
		private Label _themeLabel;
		private Label _switchingIntroLabel;
		private Label _previewsIntroLabel;
		private Label _opacityLabel;
		private Label _forwardLabel;
		private Label _backLabel;
		private Label _doneIntroLabel;
		private FlowLayoutPanel _groupPanel;
		private bool _opacityDragging;

		// Screen 1
		public ComboBox LanguageCombo { get; private set; }
		public ComboBox ThemeCombo { get; private set; }
		// Screen 3
		public RadioButton SwitchMinimizeRadio { get; private set; }
		public RadioButton SwitchKeepOpenRadio { get; private set; }
		public RadioButton SwitchLaterRadio { get; private set; }
		public CheckBox OnTopCheckBox { get; private set; }
		public Label GroupNoneLabel { get; private set; }
		public CheckBox GroupCheckBox { get; private set; }
		public HotkeyInputControl ForwardKeyBox { get; private set; }
		public HotkeyInputControl BackKeyBox { get; private set; }
		public Label KeysHintLabel { get; private set; }
		// Screen 4
		public RadioButton SizeSmallRadio { get; private set; }
		public RadioButton SizeMediumRadio { get; private set; }
		public RadioButton SizeLargeRadio { get; private set; }
		public TrackBar OpacityTrackBar { get; private set; }
		public Label OpacityValueLabel { get; private set; }
		public CheckBox SnapCheckBox { get; private set; }
		// Screen 5
		public ListBox SummaryList { get; private set; }
		public CheckBox ShowAdvancedCheckBox { get; private set; }
		public Button OpenCharactersButton { get; private set; }

		// A screen of the wizard, by its index (0 to 4)
		public Control ScreenAt(int index)
		{
			return this._screens[index];
		}

		// A screen: one column of rows that take the height they need, on the host
		private TableLayoutPanel NewScreen(int index, string name)
		{
			TableLayoutPanel screen = new TableLayoutPanel
			{
				Name = name,
				Dock = DockStyle.Fill,
				ColumnCount = 1,
				Margin = new Padding(0),
				Padding = new Padding(0)
			};
			screen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
			this._screens[index] = screen;
			this._host.Controls.Add(screen);
			return screen;
		}

		private static void AddRow(TableLayoutPanel screen, Control control, bool fill = false)
		{
			screen.RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100F) : new RowStyle(SizeType.AutoSize));
			screen.RowCount = screen.RowStyles.Count;
			screen.Controls.Add(control, 0, screen.RowCount - 1);
		}

		private Label NewWrappingLabel(string name)
		{
			Label label = new Label { Name = name, AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
			this._wrapping.Add(label);
			return label;
		}

		private RadioButton NewRadio(string name, bool wrap)
		{
			RadioButton radio = new RadioButton { Name = name, AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
			if (wrap)
			{
				this._wrapping.Add(radio);
			}

			return radio;
		}

		private CheckBox NewCheckBox(string name)
		{
			CheckBox box = new CheckBox { Name = name, AutoSize = true, Margin = new Padding(0, 4, 0, 6) };
			this._wrapping.Add(box);
			return box;
		}

		private FlowLayoutPanel NewRow(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 0, 0, 6),
				Padding = new Padding(0)
			};
		}

		// Screen 1, Welcome: the language (applied at once, so the rest is translated) and the theme
		private void BuildScreen1(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(0, "WelcomeScreen");
			this._welcomeLabel = this.NewWrappingLabel("WelcomeLabel");

			this._languageLabel = new Label { Name = "LanguageLabel", AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
			this.LanguageCombo = new ComboBox { Name = "LanguageCombo", DropDownStyle = ComboBoxStyle.DropDownList, Width = this.LogicalToDeviceUnits(150), Margin = new Padding(0, 2, 0, 0) };
			LanguageNames.Show(this.LanguageCombo);
			foreach (string language in LocalizationExtensions.GetLanguages())
			{
				this.LanguageCombo.Items.Add(language);
			}

			this.LanguageCombo.SelectedItem = state.Language;
			this.LanguageCombo.SelectedIndexChanged += (sender, e) =>
			{
				if (!this._suppress && (this.LanguageCombo.SelectedItem != null))
				{
					// The window applies the language while it handles this: the texts are read again after it
					this.LanguageChosen?.Invoke((string)this.LanguageCombo.SelectedItem);
					this.RefreshTexts();
				}
			};
			FlowLayoutPanel languageRow = this.NewRow("LanguageRow");
			languageRow.Controls.Add(this._languageLabel);
			languageRow.Controls.Add(this.LanguageCombo);

			this._themeLabel = new Label { Name = "ThemeLabel", AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
			this.ThemeCombo = new ComboBox { Name = "ThemeCombo", DropDownStyle = ComboBoxStyle.DropDownList, Width = this.LogicalToDeviceUnits(150), Margin = new Padding(0, 2, 0, 0) };
			this.FillThemeItems((int)state.Theme);
			this.ThemeCombo.SelectedIndexChanged += (sender, e) =>
			{
				if (!this._suppress && (this.ThemeCombo.SelectedIndex >= 0))
				{
					this.ThemeChosen?.Invoke((AppTheme)this.ThemeCombo.SelectedIndex);
				}
			};
			FlowLayoutPanel themeRow = this.NewRow("ThemeRow");
			themeRow.Controls.Add(this._themeLabel);
			themeRow.Controls.Add(this.ThemeCombo);

			WizardForm.AddRow(screen, this._welcomeLabel);
			WizardForm.AddRow(screen, languageRow);
			WizardForm.AddRow(screen, themeRow);
			WizardForm.AddRow(screen, new Panel { Name = "WelcomeFill", Margin = new Padding(0) }, true);
		}

		// Screen 2, Characters: the import panel of step 12c as it is (its ESI box is the panel's own)
		private void BuildScreen2(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(1, "CharactersScreen");
			this.ImportPanel = new CharacterImportPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
			this.ImportPanel.ShowState(state.Import);
			WizardForm.AddRow(screen, this.ImportPanel, true);
		}

		// Screen 3, Switching: how inactive clients are handled, the previews' place, and one cycle group of the characters
		// brought in (a forward and a back key; none if nothing was brought in)
		private void BuildScreen3(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(2, "SwitchingScreen");
			this._switchingIntroLabel = this.NewWrappingLabel("SwitchingIntroLabel");

			this.SwitchMinimizeRadio = this.NewRadio("SwitchMinimizeRadio", true);
			this.SwitchKeepOpenRadio = this.NewRadio("SwitchKeepOpenRadio", true);
			this.SwitchLaterRadio = this.NewRadio("SwitchLaterRadio", true);
			// Nothing is chosen for the player: Decide later is the one that is ticked, and writes nothing
			this.SwitchLaterRadio.Checked = true;
			this.SwitchMinimizeRadio.CheckedChanged += (sender, e) => this.SwitchingPicked(this.SwitchMinimizeRadio, WizardSwitchingChoice.MinimizeAndPrepare);
			this.SwitchKeepOpenRadio.CheckedChanged += (sender, e) => this.SwitchingPicked(this.SwitchKeepOpenRadio, WizardSwitchingChoice.KeepOpen);
			this.SwitchLaterRadio.CheckedChanged += (sender, e) => this.SwitchingPicked(this.SwitchLaterRadio, WizardSwitchingChoice.DecideLater);

			this.OnTopCheckBox = this.NewCheckBox("OnTopCheckBox");
			this.OnTopCheckBox.Checked = state.PreviewsOnTop;
			this.OnTopCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.PreviewsOnTopChosen?.Invoke(this.OnTopCheckBox.Checked);
				}
			};

			this.GroupNoneLabel = this.NewWrappingLabel("GroupNoneLabel");
			this.GroupNoneLabel.ForeColor = SystemColors.GrayText;
			this.GroupCheckBox = this.NewCheckBox("GroupCheckBox");
			this.GroupCheckBox.CheckedChanged += (sender, e) =>
			{
				this.ForwardKeyBox.Enabled = this.GroupCheckBox.Checked;
				this.BackKeyBox.Enabled = this.GroupCheckBox.Checked;
				if (!this._suppress)
				{
					this.CycleGroupChosen?.Invoke(this.GroupCheckBox.Checked);
				}
			};

			this._forwardLabel = new Label { Name = "ForwardLabel", AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
			this.ForwardKeyBox = this.NewKeyBox("ForwardKeyBox", state.ForwardKey, true);
			this._backLabel = new Label { Name = "BackLabel", AutoSize = true, Margin = new Padding(16, 6, 8, 0) };
			this.BackKeyBox = this.NewKeyBox("BackKeyBox", state.BackwardKey, false);
			FlowLayoutPanel keysRow = this.NewRow("KeysRow");
			keysRow.Controls.Add(this._forwardLabel);
			keysRow.Controls.Add(this.ForwardKeyBox);
			keysRow.Controls.Add(this._backLabel);
			keysRow.Controls.Add(this.BackKeyBox);
			this.KeysHintLabel = this.NewWrappingLabel("KeysHintLabel");
			this.KeysHintLabel.ForeColor = SystemColors.GrayText;

			// The group's rows exist only once characters were brought in
			this._groupPanel = new FlowLayoutPanel
			{
				Name = "GroupPanel",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0),
				Padding = new Padding(0),
				Visible = false
			};
			this._groupPanel.Controls.Add(this.GroupCheckBox);
			this._groupPanel.Controls.Add(keysRow);
			this._groupPanel.Controls.Add(this.KeysHintLabel);
			this.ForwardKeyBox.Enabled = false;
			this.BackKeyBox.Enabled = false;

			WizardForm.AddRow(screen, this._switchingIntroLabel);
			WizardForm.AddRow(screen, this.SwitchMinimizeRadio);
			WizardForm.AddRow(screen, this.SwitchKeepOpenRadio);
			WizardForm.AddRow(screen, this.SwitchLaterRadio);
			WizardForm.AddRow(screen, this.OnTopCheckBox);
			WizardForm.AddRow(screen, this.GroupNoneLabel);
			WizardForm.AddRow(screen, this._groupPanel);
			WizardForm.AddRow(screen, new Panel { Name = "SwitchingFill", Margin = new Padding(0) }, true);
		}

		private HotkeyInputControl NewKeyBox(string name, Keys key, bool isForward)
		{
			HotkeyInputControl box = new HotkeyInputControl { Name = name, Width = this.LogicalToDeviceUnits(110), Margin = new Padding(0, 2, 0, 0) };
			box.SetHotkeySilently(key);
			box.HotkeyChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.CycleKeyChosen?.Invoke(isForward, box.Hotkey);
				}
			};
			return box;
		}

		private void SwitchingPicked(RadioButton radio, WizardSwitchingChoice choice)
		{
			if (radio.Checked && !this._suppress)
			{
				this.SwitchingChosen?.Invoke(choice);
			}
		}

		// Screen 4, Previews: the size, the opacity and snap to grid
		private void BuildScreen4(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(3, "PreviewsScreen");
			this._previewsIntroLabel = this.NewWrappingLabel("PreviewsIntroLabel");

			this.SizeSmallRadio = this.NewRadio("SizeSmallRadio", false);
			this.SizeMediumRadio = this.NewRadio("SizeMediumRadio", false);
			this.SizeLargeRadio = this.NewRadio("SizeLargeRadio", false);
			this.SizeSmallRadio.Checked = state.PreviewSize == WizardPreviewSize.Small;
			this.SizeMediumRadio.Checked = state.PreviewSize == WizardPreviewSize.Medium;
			this.SizeLargeRadio.Checked = state.PreviewSize == WizardPreviewSize.Large;
			this.SizeSmallRadio.CheckedChanged += (sender, e) => this.SizePicked(this.SizeSmallRadio, WizardPreviewSize.Small);
			this.SizeMediumRadio.CheckedChanged += (sender, e) => this.SizePicked(this.SizeMediumRadio, WizardPreviewSize.Medium);
			this.SizeLargeRadio.CheckedChanged += (sender, e) => this.SizePicked(this.SizeLargeRadio, WizardPreviewSize.Large);

			this._opacityLabel = new Label { Name = "OpacityLabel", AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
			this.OpacityTrackBar = new TrackBar
			{
				Name = "OpacityTrackBar",
				Minimum = ThumbnailLimits.OpacityMin,
				Maximum = ThumbnailLimits.OpacityMax,
				TickFrequency = 10,
				SmallChange = 5,
				LargeChange = 10,
				Width = this.LogicalToDeviceUnits(220),
				AutoSize = false,
				Height = this.LogicalToDeviceUnits(32),
				Margin = new Padding(0)
			};
			this.OpacityTrackBar.Value = Math.Min(Math.Max(state.OpacityPercent, ThumbnailLimits.OpacityMin), ThumbnailLimits.OpacityMax);
			this.OpacityValueLabel = new Label { Name = "OpacityValueLabel", AutoSize = true, Margin = new Padding(8, 6, 0, 0) };
			this.OpacityValueLabel.Text = this.OpacityTrackBar.Value + "%";
			// A drag reports once, when the button is let go (a save for every step of it would be a save per pixel)
			this.OpacityTrackBar.MouseDown += (sender, e) => this._opacityDragging = true;
			this.OpacityTrackBar.MouseUp += (sender, e) =>
			{
				this._opacityDragging = false;
				if (!this._suppress)
				{
					this.OpacityChosen?.Invoke(this.OpacityTrackBar.Value);
				}
			};
			this.OpacityTrackBar.ValueChanged += (sender, e) =>
			{
				this.OpacityValueLabel.Text = this.OpacityTrackBar.Value + "%";
				if (!this._suppress && !this._opacityDragging)
				{
					this.OpacityChosen?.Invoke(this.OpacityTrackBar.Value);
				}
			};
			FlowLayoutPanel opacityRow = this.NewRow("OpacityRow");
			opacityRow.Controls.Add(this._opacityLabel);
			opacityRow.Controls.Add(this.OpacityTrackBar);
			opacityRow.Controls.Add(this.OpacityValueLabel);

			this.SnapCheckBox = this.NewCheckBox("SnapCheckBox");
			this.SnapCheckBox.Checked = state.SnapToGrid;
			this.SnapCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.SnapChosen?.Invoke(this.SnapCheckBox.Checked);
				}
			};

			WizardForm.AddRow(screen, this._previewsIntroLabel);
			WizardForm.AddRow(screen, this.SizeSmallRadio);
			WizardForm.AddRow(screen, this.SizeMediumRadio);
			WizardForm.AddRow(screen, this.SizeLargeRadio);
			WizardForm.AddRow(screen, opacityRow);
			WizardForm.AddRow(screen, this.SnapCheckBox);
			WizardForm.AddRow(screen, new Panel { Name = "PreviewsFill", Margin = new Padding(0) }, true);
		}

		private void SizePicked(RadioButton radio, WizardPreviewSize size)
		{
			if (radio.Checked && !this._suppress)
			{
				this.PreviewSizeChosen?.Invoke(size);
			}
		}

		// Screen 5, Done: what is set, as a list, Show advanced options, and the way to the Characters page
		private void BuildScreen5(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(4, "DoneScreen");
			this._doneIntroLabel = this.NewWrappingLabel("DoneIntroLabel");
			this.SummaryList = new ListBox { Name = "SummaryList", Dock = DockStyle.Fill, IntegralHeight = false, Margin = new Padding(0, 0, 0, 8), HorizontalScrollbar = true };
			this.ShowAdvancedCheckBox = this.NewCheckBox("ShowAdvancedCheckBox");
			this.ShowAdvancedCheckBox.Checked = !state.ShowAdvancedOptions;
			this.ShowAdvancedCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.ShowAdvancedChosen?.Invoke(!this.ShowAdvancedCheckBox.Checked);
				}
			};
			this.OpenCharactersButton = new Button
			{
				Name = "OpenCharactersButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.LogicalToDeviceUnits(84), this.LogicalToDeviceUnits(26)),
				Margin = new Padding(0, 0, 0, 4),
				// Closes the wizard as Finish does
				DialogResult = DialogResult.OK
			};
			this.OpenCharactersButton.Click += (sender, e) =>
			{
				this.MarkFinished();
				this.OpenCharactersRequested?.Invoke();
			};

			WizardForm.AddRow(screen, this._doneIntroLabel);
			WizardForm.AddRow(screen, this.SummaryList, true);
			WizardForm.AddRow(screen, this.ShowAdvancedCheckBox);
			WizardForm.AddRow(screen, this.OpenCharactersButton);
		}

		private void FillThemeItems(int selected)
		{
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				this.ThemeCombo.Items.Clear();
				this.ThemeCombo.Items.Add(LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.Dark", "Dark"));
				this.ThemeCombo.Items.Add(LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.Light", "Light"));
				this.ThemeCombo.Items.Add(LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.FollowWindows", "Follow Windows"));
				this.ThemeCombo.SelectedIndex = Math.Min(Math.Max(selected, 0), this.ThemeCombo.Items.Count - 1);
			}
			finally
			{
				this._suppress = previous;
			}
		}

		// Screen 5's list, as the presenter reads it back from the settings
		private void ShowSummary()
		{
			this.SummaryList.BeginUpdate();
			this.SummaryList.Items.Clear();
			IReadOnlyList<string> lines = this.SummaryRequested?.Invoke();
			if (lines != null)
			{
				foreach (string line in lines)
				{
					this.SummaryList.Items.Add(line);
				}
			}

			this.SummaryList.EndUpdate();
		}

		// After the import panel's Bring in: the characters that came in, which screen 3 offers as one cycle group
		public void ShowImported(IReadOnlyList<string> titles)
		{
			this._importTitles = (titles != null) ? titles.ToList() : new List<string>();
			bool any = this._importTitles.Count > 0;
			this.GroupNoneLabel.Visible = !any;
			this._groupPanel.Visible = any;
			this.ImportedLabel.Visible = (this._screen == 1) && any;
			this.RefreshScreenTexts();
			this.ApplyWidths();
		}

		// The group's boxes as the presenter set them: ticked or not, and the keys of the group
		public void ShowCycleGroup(bool on, Keys forward, Keys backward)
		{
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				this.GroupCheckBox.Checked = on;
				this.ForwardKeyBox.SetHotkeySilently(forward);
				this.BackKeyBox.SetHotkeySilently(backward);
				this.ForwardKeyBox.Enabled = on;
				this.BackKeyBox.Enabled = on;
			}
			finally
			{
				this._suppress = previous;
			}
		}
	}
}
