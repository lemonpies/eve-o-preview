using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Preferences and look…" window of the Setup page (Setup design note 5.3, answer 1 B): Language, Theme and Minimize to system tray,
	// the settings that were on the Setup page itself, with their keys, their save paths and their texts. The window is made when the button
	// is clicked (the search chooses a setting in it) and disposed when it closes (plan 9.2 rule 1), so it holds no state: the main window
	// keeps the three values (MainForm.Preferences.cs) and the window shows them when it is made and while it is open; an edit goes back
	// through the same properties the pages and the presenter use.
	internal sealed class PreferencesForm : SettingsPopup
	{
		private readonly MainForm _owner;
		// Above zero while the controls are filled from the main window's values: their events then report nothing
		private int _filling;

		public PreferencesForm(MainForm owner)
		{
			// DialogBase's constructor suspended the layout
			this._owner = owner;
			this._filling = 1;
			this.Name = "PreferencesForm";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this.U(12));

			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "PreferencesRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			root.Controls.Add(this.BuildSettingsGrid());
			root.Controls.Add(this.BuildCloseRow());
			this.Controls.Add(root);

			this.ApplyTexts();
			// The V6 look of the settings window's pages, then the sizes that depend on its font
			this._owner.StyleSettingsPopup(this);
			this.ResumeLayout(true);
			this.PerformLayout();
			this._filling = 0;
			this.Fill();
		}

		public Label LanguageLabel { get; private set; }
		public ComboBox LanguageCombo { get; private set; }
		public Label ThemeLabel { get; private set; }
		public SegmentedChoiceControl ThemeChoiceControl { get; private set; }
		public CheckBox MinimizeToTrayCheckBox { get; private set; }
		// The update check at start, what it sends, and what the last check said with its links (the page, Check now)
		public CheckBox CheckForUpdatesCheckBox { get; private set; }
		public Label CheckForUpdatesHintLabel { get; private set; }
		public Label UpdateStatusLabel { get; private set; }
		public LinkLabel UpdateLinksLabel { get; private set; }
		public Button CloseButton { get; private set; }

		// Language and Theme as label and control in two columns, Minimize to system tray and the update check under them
		private Control BuildSettingsGrid()
		{
			TableLayoutPanel grid = new TableLayoutPanel
			{
				Name = "PreferencesGrid",
				ColumnCount = 2,
				RowCount = 7,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, 0, 0, this.U(12))
			};
			grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			for (int row = 0; row < 7; row++)
			{
				grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			}

			this.LanguageLabel = new Label { Name = "LanguageLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, this.U(12), this.U(8)) };
			this.LanguageCombo = new ComboBox
			{
				Name = "LanguageCombo",
				DropDownStyle = ComboBoxStyle.DropDownList,
				Width = this.U(180),
				Margin = new Padding(0, 0, 0, this.U(8))
			};
			LanguageNames.Show(this.LanguageCombo);
			// The items are the locale codes (the combo shows their names), so the code is the selected item, not the shown text
			foreach (string language in LocalizationExtensions.GetLanguages())
			{
				this.LanguageCombo.Items.Add(language);
			}

			this.LanguageCombo.SelectedIndexChanged += (sender, e) =>
			{
				if ((this._filling == 0) && (this.LanguageCombo.SelectedItem is string code))
				{
					this._owner.Language = code;
				}
			};

			this.ThemeLabel = new Label { Name = "ThemeLabel", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, this.U(12), this.U(8)) };
			// The options are the three themes in AppTheme order; their texts are set by ApplyTexts
			this.ThemeChoiceControl = new SegmentedChoiceControl(new[] { string.Empty, string.Empty, string.Empty })
			{
				Name = "ThemeSegmentedChoiceControl",
				Margin = new Padding(0, 0, 0, this.U(8))
			};
			this.ThemeChoiceControl.SelectedIndexChanged += (sender, e) =>
			{
				if ((this._filling == 0) && (this.ThemeChoiceControl.SelectedIndex >= 0))
				{
					this._owner.ThemeEdited((AppTheme)this.ThemeChoiceControl.SelectedIndex);
				}
			};

			this.MinimizeToTrayCheckBox = new CheckBox { Name = "MinimizeToTrayCheckBox", AutoSize = true, Margin = Padding.Empty };
			this.MinimizeToTrayCheckBox.CheckedChanged += (sender, e) =>
			{
				if (this._filling == 0)
				{
					this._owner.MinimizeToTray = this.MinimizeToTrayCheckBox.Checked;
				}
			};

			grid.Controls.Add(this.LanguageLabel, 0, 0);
			grid.Controls.Add(this.LanguageCombo, 1, 0);
			grid.Controls.Add(this.ThemeLabel, 0, 1);
			grid.Controls.Add(this.ThemeChoiceControl, 1, 1);
			grid.Controls.Add(this.MinimizeToTrayCheckBox, 0, 2);
			grid.SetColumnSpan(this.MinimizeToTrayCheckBox, 2);

			this.CheckForUpdatesCheckBox = new CheckBox { Name = "CheckForUpdatesCheckBox", AutoSize = true, Margin = new Padding(0, this.U(8), 0, 0) };
			this.CheckForUpdatesCheckBox.CheckedChanged += (sender, e) =>
			{
				if (this._filling == 0)
				{
					this._owner.CheckForUpdatesEdited(this.CheckForUpdatesCheckBox.Checked);
				}
			};
			this.CheckForUpdatesHintLabel = new Label { Name = "CheckForUpdatesHintLabel", AutoSize = true, MaximumSize = new Size(this.U(360), 0), Margin = new Padding(this.U(18), 0, 0, 0) };
			grid.Controls.Add(this.CheckForUpdatesCheckBox, 0, 3);
			grid.SetColumnSpan(this.CheckForUpdatesCheckBox, 2);
			grid.Controls.Add(this.CheckForUpdatesHintLabel, 0, 4);
			grid.SetColumnSpan(this.CheckForUpdatesHintLabel, 2);

			// The status wraps as the hint does; the links are a short line of their own (a LinkLabel that wraps keeps the height of one
			// line: the walker's text-fit, fr-FR)
			this.UpdateStatusLabel = new Label { Name = "UpdateStatusLabel", AutoSize = true, MaximumSize = new Size(this.U(360), 0), Margin = new Padding(this.U(18), this.U(4), 0, 0) };
			this.UpdateLinksLabel = new LinkLabel { Name = "UpdateLinksLabel", AutoSize = true, Margin = new Padding(this.U(18), 0, 0, 0) };
			this.UpdateLinksLabel.LinkClicked += (sender, e) => this._owner.UpdateStatusLinkClicked(e.Link);
			grid.Controls.Add(this.UpdateStatusLabel, 0, 5);
			grid.SetColumnSpan(this.UpdateStatusLabel, 2);
			grid.Controls.Add(this.UpdateLinksLabel, 0, 6);
			grid.SetColumnSpan(this.UpdateLinksLabel, 2);
			return grid;
		}

		private Control BuildCloseRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "PreferencesButtons",
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Anchor = AnchorStyles.Right,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			this.CloseButton = new Button
			{
				Name = "PreferencesCloseButton",
				DialogResult = DialogResult.Cancel,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(84), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Margin = Padding.Empty
			};
			row.Controls.Add(this.CloseButton);
			this.CancelButton = this.CloseButton;
			return row;
		}

		private static string T(string key, string fallback)
		{
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.GeneralTabPage.{key}", fallback);
		}

		// The texts of the window in the language of the settings window (the keys of the Setup page they were on)
		private void ApplyTexts()
		{
			this.Text = PreferencesForm.T("PreferencesWindowTitle", "Preferences and look");
			this.LanguageLabel.Text = PreferencesForm.T("LanguageLabel", "Language:");
			this.LanguageCombo.AccessibleName = this.LanguageLabel.Text.TrimEnd(':', ' ', '：');
			this.ThemeLabel.Text = PreferencesForm.T("ThemeLabel", "Theme:");
			this.MinimizeToTrayCheckBox.Text = PreferencesForm.T("MinimizeToTrayCheckBox", "Minimize to system tray");
			this.CheckForUpdatesCheckBox.Text = PreferencesForm.T("CheckForUpdatesCheckBox", "Check for a newer version when EVE-O starts");
			FormToolTips.For(this).SetToolTip(this.CheckForUpdatesCheckBox, PreferencesForm.T("CheckForUpdatesCheckBox.ToolTip", MainForm.CheckForUpdatesToolTip));
			this.CheckForUpdatesHintLabel.Text = PreferencesForm.T("CheckForUpdatesHintLabel", "Sends one request for a version number to raw.githubusercontent.com");
			this.CloseButton.Text = LocalizationExtensions.GetString("MainForm.DialogCloseButton", "Close");

			// The buttons stay (a reset menu is attached to the first), only their texts change
			string[] themes =
			{
				PreferencesForm.T("ThemeComboBox.Dark", "Dark"),
				PreferencesForm.T("ThemeComboBox.Light", "Light"),
				PreferencesForm.T("ThemeComboBox.FollowWindows", "Follow Windows")
			};
			for (int i = 0; i < themes.Length; i++)
			{
				this.ThemeChoiceControl.Buttons[i].Text = themes[i];
				this.ThemeChoiceControl.Buttons[i].AdjustSize();
			}
		}

		// The settings window's language or theme changed while this window is open: the texts and the look are applied again
		internal void ReapplyLook()
		{
			this.ApplyTexts();
			this._owner.StyleSettingsPopup(this);
			this._owner.ThemeSettingsPopup(this);
			this.ApplyCaptionTheme();
			this.PerformLayout();
			this.Fill();
		}

		// The main window's values into the controls; nothing is reported while it does. A control is set only when it differs
		private void Fill()
		{
			this._filling++;
			try
			{
				int language = this.LanguageCombo.Items.IndexOf(this._owner.Language);
				if (this.LanguageCombo.SelectedIndex != language)
				{
					this.LanguageCombo.SelectedIndex = language;
				}

				int theme = (int)this._owner.Theme;
				if (this.ThemeChoiceControl.SelectedIndex != theme)
				{
					this.ThemeChoiceControl.SelectedIndex = theme;
				}

				if (this.MinimizeToTrayCheckBox.Checked != this._owner.MinimizeToTray)
				{
					this.MinimizeToTrayCheckBox.Checked = this._owner.MinimizeToTray;
				}

				if (this.CheckForUpdatesCheckBox.Checked != this._owner.CheckForUpdates)
				{
					this.CheckForUpdatesCheckBox.Checked = this._owner.CheckForUpdates;
				}

				this._owner.FillUpdateStatus(this.UpdateStatusLabel, this.UpdateLinksLabel);
			}
			finally
			{
				this._filling--;
			}
		}

		// The presenter pushed the profile's values (a profile was switched to, or the file was reloaded)
		internal void ShowValues()
		{
			this.Fill();
		}
	}
}
