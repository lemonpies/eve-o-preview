using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The first screens of the setup wizard (wizard redesign, step 2): the offer of a config found at the first start, the start
	// screen (language, theme, the privacy notice, the two boxes that disable things and the three ways); the Bring in settings screen
	// is in WizardForm.BringIn.cs
	public sealed partial class WizardForm
	{
		private Label _foundIntroLabel;
		private Label _foundUseHintLabel;
		private Label _foundKeepHintLabel;
		private Label _foundDeleteHintLabel;
		private Label _welcomeLabel;
		private Label _languageLabel;
		private Label _themeLabel;
		private Label _waysHeadingLabel;
		private Label _wayStepHintLabel;
		private Label _wayBringInHintLabel;
		private Label _wayCharactersHintLabel;
		private Label _chooseWayLabel;

		// The found config screen: the offer of a config of EVE-O 9.x.x.x or newer found elsewhere at the first start
		public Button FoundUseButton { get; private set; }
		public Button FoundKeepButton { get; private set; }
		public Button FoundDeleteButton { get; private set; }
		// The start screen
		public ComboBox LanguageCombo { get; private set; }
		public ComboBox ThemeCombo { get; private set; }
		public RadioButton WayStepRadio { get; private set; }
		public RadioButton WaySetupByHandRadio => this.WayStepRadio;
		public RadioButton WayBringInRadio { get; private set; }
		public RadioButton WayCharactersRadio { get; private set; }
		// The second of the two boxes: ticked, the game log features are off and their boxes further on are left unticked
		public CheckBox DisableGameLogFeaturesCheckBox { get; private set; }
		public Action<bool> GameLogFeaturesDisabledChosen { get; set; }
		// Names the older configs found (FirstStartDecision.OlderConfigs); not shown when there are none
		public Label OlderConfigsLabel { get; private set; }
		// Under the language and the theme: the privacy notice, a heading and one paragraph
		public Label PrivacyNoticeHeadingLabel { get; private set; }
		public Label PrivacyNoticeLabel { get; private set; }
		// The top of the start screen, which belongs to the whole wizard: the language and the theme, the privacy notice, the two boxes
		// that disable things and the older configs
		public TableLayoutPanel StartTopPanel { get; private set; }

		private string _foundPath;
		private string _foundVersion;
		private IReadOnlyList<string> _olderConfigs = Array.Empty<string>();

		// The found config screen (shown first, and only, when a config was found at the first start): use it, keep it, or delete it
		private void BuildFoundScreen(WizardState state)
		{
			this._foundPath = state.FoundPath;
			this._foundVersion = state.FoundAppVersion;
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.Found, "FoundScreen");
			this._foundIntroLabel = this.NewWrappingLabel("FoundIntroLabel");
			this.FoundUseButton = this.NewButton("FoundUseButton");
			this._foundUseHintLabel = this.NewHint("FoundUseHintLabel");
			this.FoundKeepButton = this.NewButton("FoundKeepButton");
			this._foundKeepHintLabel = this.NewHint("FoundKeepHintLabel");
			this.FoundDeleteButton = this.NewButton("FoundDeleteButton");
			this._foundDeleteHintLabel = this.NewHint("FoundDeleteHintLabel");

			this.FoundUseButton.Click += (sender, e) =>
			{
				// Used: the window has brought the found settings in and the wizard is over. Not used: it said why, and the ways follow
				if (this.FoundUseRequested?.Invoke() ?? false)
				{
					this.DialogResult = DialogResult.OK;
				}
				else
				{
					this.LeaveFoundScreen();
				}
			};

			this.FoundKeepButton.Click += (sender, e) =>
			{
				// Not kept (the import failed): the presenter said so, and the player stays here to Use or Delete instead
				if (this.FoundKeepRequested?.Invoke() ?? false)
				{
					this.LeaveFoundScreen();
				}
			};

			this.FoundDeleteButton.Click += (sender, e) =>
			{
				string message = LocalizationExtensions.Format(
					WizardForm.WizardText("FoundDeleteConfirm", "Delete the settings found at {0}? The EVE-O profile files of version 9 or newer in that folder go to the Recycle Bin."),
					"Delete the settings found at {0}? The EVE-O profile files of version 9 or newer in that folder go to the Recycle Bin.",
					this._foundPath ?? string.Empty);
				string title = WizardForm.WizardText("ScreenFound.Title", "Found your settings");

				if (this.AskConfirmation(message, title, defaultNo: true))
				{
					// Not deleted (or not all): the presenter said so, and the player stays here to Skip or choose again
					if (this.FoundDeleteRequested?.Invoke() ?? false)
					{
						this.LeaveFoundScreen();
					}
				}
			};

			WizardForm.AddRow(screen, this._foundIntroLabel);
			WizardForm.AddRow(screen, this.FoundUseButton);
			WizardForm.AddRow(screen, this._foundUseHintLabel);
			WizardForm.AddRow(screen, this.FoundKeepButton);
			WizardForm.AddRow(screen, this._foundKeepHintLabel);
			WizardForm.AddRow(screen, this.FoundDeleteButton);
			WizardForm.AddRow(screen, this._foundDeleteHintLabel);
			WizardForm.AddRow(screen, WizardForm.NewFill("FoundFill"), true);
		}

		private void LeaveFoundScreen()
		{
			this._flow = WizardFlow.Screens(this.Way);
			this.ShowScreen(0);
		}

		// The start screen: the language (applied at once, so the rest is translated), the theme, the privacy notice, the two boxes that
		// disable things, and how to start. No way is ticked to start with, and Next waits for one
		private void BuildStartScreen(WizardState state)
		{
			this._olderConfigs = state.OlderConfigs ?? Array.Empty<string>();
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.Start, "StartScreen");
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

			this._themeLabel = new Label { Name = "ThemeLabel", AutoSize = true, Margin = new Padding(24, 6, 8, 0) };
			this.ThemeCombo = new ComboBox { Name = "ThemeCombo", DropDownStyle = ComboBoxStyle.DropDownList, Width = this.LogicalToDeviceUnits(150), Margin = new Padding(0, 2, 0, 0) };
			this.FillThemeItems((int)state.Theme);
			this.ThemeCombo.SelectedIndexChanged += (sender, e) =>
			{
				if (!this._suppress && (this.ThemeCombo.SelectedIndex >= 0))
				{
					this.ThemeChosen?.Invoke((AppTheme)this.ThemeCombo.SelectedIndex);
				}
			};

			// The language and the theme share a row, to leave the room to the ways
			FlowLayoutPanel languageRow = this.NewRow("LanguageRow");
			languageRow.Controls.Add(this._languageLabel);
			languageRow.Controls.Add(this.LanguageCombo);
			languageRow.Controls.Add(this._themeLabel);
			languageRow.Controls.Add(this.ThemeCombo);

			this.OlderConfigsLabel = this.MarkMuted(this.NewWrappingLabel("OlderConfigsLabel"));
			this.OlderConfigsLabel.Visible = this._olderConfigs.Count > 0;
			this.PrivacyNoticeHeadingLabel = this.NewWrappingLabel("PrivacyNoticeHeadingLabel");
			this.PrivacyNoticeHeadingLabel.Margin = new Padding(0, 8, 0, 0);
			this.PrivacyNoticeLabel = this.MarkMuted(this.NewWrappingLabel("PrivacyNoticeLabel"));

			// The top of the screen in one panel, so the standalone screen hides all of it at once (ConfigureStandalone)
			this.StartTopPanel = new TableLayoutPanel
			{
				Name = "StartTopPanel",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 1,
				Margin = new Padding(0),
				Padding = new Padding(0)
			};
			this.StartTopPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			WizardForm.AddRow(this.StartTopPanel, languageRow);
			WizardForm.AddRow(this.StartTopPanel, this.PrivacyNoticeHeadingLabel);
			WizardForm.AddRow(this.StartTopPanel, this.PrivacyNoticeLabel);
			// The two boxes, in their order: the update notices, then the game log features
			this.BuildUpdateCheckRow(this.StartTopPanel, state);
			this.BuildGameLogFeaturesRow(this.StartTopPanel, state);
			WizardForm.AddRow(this.StartTopPanel, this.OlderConfigsLabel);

			// A heading in the title's font, then the question, then the ways
			this._waysHeadingLabel = this.NewWrappingLabel("WaysHeadingLabel");
			this._waysHeadingLabel.Font = this._titleFont;
			this._waysHeadingLabel.Margin = new Padding(0, 8, 0, 4);
			this._chooseWayLabel = this.NewWrappingLabel("ChooseWayLabel");

			this.WayBringInRadio = this.NewRadio("WayBringInRadio", true);
			this._wayBringInHintLabel = this.NewHint("WayBringInHintLabel");
			this.WayCharactersRadio = this.NewRadio("WayCharactersRadio", true);
			this._wayCharactersHintLabel = this.NewHint("WayCharactersHintLabel");
			this.WayStepRadio = this.NewRadio("WayStepRadio", true);
			this._wayStepHintLabel = this.NewHint("WayStepHintLabel");
			// Nothing is chosen for the player: the three start unticked
			this.WayBringInRadio.CheckedChanged += (sender, e) => this.WayPicked(this.WayBringInRadio, WizardWay.BringIn);
			this.WayCharactersRadio.CheckedChanged += (sender, e) => this.WayPicked(this.WayCharactersRadio, WizardWay.FindCharacters);
			this.WayStepRadio.CheckedChanged += (sender, e) => this.WayPicked(this.WayStepRadio, WizardWay.SetupByHand);

			WizardForm.AddRow(screen, this._welcomeLabel);
			WizardForm.AddRow(screen, this.StartTopPanel);
			WizardForm.AddRow(screen, this._waysHeadingLabel);
			WizardForm.AddRow(screen, this._chooseWayLabel);
			WizardForm.AddRow(screen, this.WayBringInRadio);
			WizardForm.AddRow(screen, this._wayBringInHintLabel);
			WizardForm.AddRow(screen, this.WayCharactersRadio);
			WizardForm.AddRow(screen, this._wayCharactersHintLabel);
			WizardForm.AddRow(screen, this.WayStepRadio);
			WizardForm.AddRow(screen, this._wayStepHintLabel);
			// The fill's row takes the height left over; the empty panel in it shows nothing. This screen's rows fill the window it grows to
			// (GrowToScreen) exactly, leaving that row no height, where a shown panel would stick out past the bottom edge
			Panel fill = WizardForm.NewFill("StartFill");
			fill.Visible = false;
			WizardForm.AddRow(screen, fill, true);
		}

		// The "Disable all game log related features": unticked on a fresh profile, so the features are offered. A tick is saved at once
		// (GameLogFeaturesDisabledChosen), and the Login screens page further on is left unticked rather than ticked when it is first
		// shown; the Characters page's lookup follows the setting, which the presenter turns off
		private void BuildGameLogFeaturesRow(TableLayoutPanel screen, WizardState state)
		{
			this.DisableGameLogFeaturesCheckBox = this.NewCheckBox("DisableGameLogFeaturesCheckBox");
			// A saved refusal shows ticked, and the Login screens page then keeps what is set instead of ticking itself
			this.DisableGameLogFeaturesCheckBox.Checked = state.DisableGameLogFeatures;
			this._loginPrimed = state.DisableGameLogFeatures;
			this.DisableGameLogFeaturesCheckBox.CheckedChanged += (sender, e) =>
			{
				if (!this._suppress)
				{
					this.LeaveLoginScreenUnticked(this.DisableGameLogFeaturesCheckBox.Checked);
					this.GameLogFeaturesDisabledChosen?.Invoke(this.DisableGameLogFeaturesCheckBox.Checked);
				}
			};
			// Before the panel places its rows, the box takes the height its text needs at the width ApplyWidths gave it
			screen.Layout += (sender, e) => this.WrapLongBox(this.DisableGameLogFeaturesCheckBox);
			this.DisableGameLogFeaturesCheckBox.TextChanged += (sender, e) => this.WrapLongBox(this.DisableGameLogFeaturesCheckBox);

			WizardForm.AddRow(screen, this.DisableGameLogFeaturesCheckBox);
		}

		// The sentences (this box's, and the Login screens page's three boxes') are longer than the screen is wide in most languages, and a
		// check box that sizes itself keeps one line and cuts it. So where one does not fit on one line it wraps under its tick, at the
		// widest size ApplyWidths set, as the settings window wraps its long boxes (MainForm.UpdateMultilineCheckBox); where it fits, the box
		// sizes itself again
		private void WrapLongBox(CheckBox box)
		{
			int width = box.MaximumSize.Width;
			if (width <= 0)
			{
				return;
			}

			int glyph = this.LogicalToDeviceUnits(22);
			bool wraps = TextRenderer.MeasureText(box.Text, box.Font).Width + glyph > width;
			ContentAlignment align = wraps ? ContentAlignment.TopLeft : ContentAlignment.MiddleLeft;
			if (box.AutoSize == wraps)
			{
				box.AutoSize = !wraps;
			}

			if (box.CheckAlign != align)
			{
				box.CheckAlign = align;
			}

			if (box.TextAlign != align)
			{
				box.TextAlign = align;
			}

			if (!wraps)
			{
				return;
			}

			Size text = TextRenderer.MeasureText(box.Text, box.Font, new Size(Math.Max(10, width - glyph), int.MaxValue), TextFormatFlags.WordBreak);
			Size wanted = new Size(width, Math.Max(this.LogicalToDeviceUnits(22), text.Height + this.LogicalToDeviceUnits(8)));
			if (box.Size != wanted)
			{
				box.Size = wanted;
			}
		}

		// Disabled: the Login screens page's login and Dotlan boxes show unticked and are not ticked when it is first shown (PrimeLoginScreen),
		// so its Next does not turn on again what the refusal turned off. Enabled again: they are ticked when it is next shown, as for a
		// player who never ticked the box
		private void LeaveLoginScreenUnticked(bool disabled)
		{
			this._loginPrimed = disabled;
			if (!disabled || (this.LoginScreensCheckBox == null))
			{
				return;
			}

			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				this.LoginScreensCheckBox.Checked = false;
				this.DotlanRoutingCheckBox.Checked = false;
			}
			finally
			{
				this._suppress = previous;
			}
		}

		private void WayPicked(RadioButton radio, WizardWay way)
		{
			if (radio.Checked)
			{
				this.SelectWay(way);
			}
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
	}
}
