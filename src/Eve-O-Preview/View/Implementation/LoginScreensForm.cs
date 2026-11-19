using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The "Login screens…" window of the Characters page: everything the Login screens page held. Login
	// screen previews (exclude login screens together, no preview for a client at the login screen, and, Advanced, where those
	// previews start), the launcher (clients keep their character, tell login screens apart by the launcher's log, and the
	// button of the dialog that picks a character for each account) and the character names lookup. The window is made when
	// its button is clicked and disposed when it closes (plan 9.2 rule 1), so it holds no state: the main window keeps the values
	// (MainForm.LoginWindow.cs) and the window shows them when it is made and while it is open; an edit goes back through the
	// same actions the page had. The greyed-out chain of the first three is that of the Setup page and of the page before it:
	// the launcher-log setting needs the keep-character one, and the button needs the launcher-log one.
	internal sealed class LoginScreensForm : SettingsPopup
	{
		private const int CardContentLogicalWidth = 330;

		private readonly MainForm _owner;
		private readonly ToolTip _toolTip = new ToolTip { AutoPopDelay = FormToolTips.PopDelay };
		// Above zero while the controls are filled from the main window's values: their events then report nothing
		private int _filling;
		// True while OnLayout wraps the boxes again: that changes sizes, which is no reason to wrap again
		private bool _rewrapping;

		private CardControl _previewsCard;
		private FlowLayoutPanel _previewsContent;
		private CardControl _launcherCard;
		private FlowLayoutPanel _launcherContent;
		private CardControl _namesCard;
		private FlowLayoutPanel _namesContent;
		private FlowLayoutPanel _locationRow;

		public LoginScreensForm(MainForm owner)
		{
			// DialogBase's constructor suspended the layout
			this._owner = owner;
			this._filling = 1;
			this.Name = "LoginScreensForm";
			this.AutoSize = true;
			this.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			this.Padding = new Padding(this.U(12));

			FlowLayoutPanel root = new FlowLayoutPanel
			{
				Name = "LoginScreensRoot",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			root.Controls.Add(this.BuildPreviewsCard());
			root.Controls.Add(this.BuildLauncherCard());
			root.Controls.Add(this.BuildNamesCard());
			root.Controls.Add(this.BuildCloseRow());
			this.Controls.Add(root);

			this.ApplyTexts();
			// The V6 look of the settings window's pages, then the sizes that depend on its font
			this._owner.StyleSettingsPopup(this);
			this.WrapTexts();
			this.SizeCards();
			this.ResumeLayout(true);
			this.PerformLayout();
			this._filling = 0;
			this.Fill();
		}

		public CheckBox ExcludeLoginScreensTogetherCheckBox { get; private set; }
		public CheckBox HideLoginClientThumbnailCheckBox { get; private set; }
		public Label LoginThumbnailLocationXLabel { get; private set; }
		public NumericUpDown LoginThumbnailLocationXNumericEdit { get; private set; }
		public Label LoginThumbnailLocationYLabel { get; private set; }
		public NumericUpDown LoginThumbnailLocationYNumericEdit { get; private set; }
		public CheckBox KeepCharacterAfterLogOffCheckBox { get; private set; }
		public CheckBox TellLoginScreensApartCheckBox { get; private set; }
		public Label TellLoginScreensApartHintLabel { get; private set; }
		public Button LoginScreensButton { get; private set; }
		public CheckBox LookUpCharacterNamesCheckBox { get; private set; }
		public Label LookUpCharacterNamesHintLabel { get; private set; }
		public Button CloseButton { get; private set; }
		public CardControl PreviewsCard => this._previewsCard;
		public CardControl LauncherCard => this._launcherCard;
		public CardControl NamesCard => this._namesCard;
		public FlowLayoutPanel LocationRow => this._locationRow;

		private static FlowLayoutPanel NewColumn(string name)
		{
			return new FlowLayoutPanel
			{
				Name = name,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
		}

		private CheckBox NewCheckBox(string name, EventHandler changed)
		{
			CheckBox box = new CheckBox { Name = name, AutoSize = true, Margin = new Padding(0, this.U(2), 0, this.U(2)) };
			box.CheckedChanged += changed;
			return box;
		}

		private Label NewHint(string name, bool visible)
		{
			return new Label { Name = name, AutoSize = true, Visible = visible, ForeColor = SystemColors.GrayText, Margin = new Padding(this.U(16), 0, 0, this.U(2)) };
		}

		private CardControl NewCard(string name)
		{
			return new CardControl { Name = name, Margin = new Padding(0, 0, 0, this.U(8)) };
		}

		private Control BuildPreviewsCard()
		{
			this._previewsCard = this.NewCard("LoginPreviewsGroupBox");
			this._previewsContent = LoginScreensForm.NewColumn("LoginPreviewsContent");

			this.ExcludeLoginScreensTogetherCheckBox = this.NewCheckBox("ExcludeLoginScreensTogetherCheckBox", (sender, e) =>
			{
				if (this._filling == 0)
				{
					this._owner.ExcludeLoginScreensTogetherEdited(this.ExcludeLoginScreensTogetherCheckBox.Checked);
				}
			});
			this.HideLoginClientThumbnailCheckBox = this.NewCheckBox("HideLoginClientThumbnailCheckBox", (sender, e) =>
			{
				this.UpdateChain();
				if (this._filling == 0)
				{
					this._owner.HideLoginClientThumbnailEdited(this.HideLoginClientThumbnailCheckBox.Checked);
				}
			});

			ThumbnailConfiguration defaults = new ThumbnailConfiguration();
			this.LoginThumbnailLocationXLabel = new Label { Name = "LoginThumbnailLocationXLabel", AutoSize = true, Margin = new Padding(0, this.U(3), this.U(4), 0) };
			this.LoginThumbnailLocationXNumericEdit = this.NewLocationEdit("LoginThumbnailLocationXNumericEdit", defaults.LoginThumbnailLocation.X, true);
			this.LoginThumbnailLocationYLabel = new Label { Name = "LoginThumbnailLocationYLabel", AutoSize = true, Margin = new Padding(this.U(8), this.U(3), this.U(4), 0) };
			this.LoginThumbnailLocationYNumericEdit = this.NewLocationEdit("LoginThumbnailLocationYNumericEdit", defaults.LoginThumbnailLocation.Y, false);
			this._locationRow = new FlowLayoutPanel
			{
				Name = "LoginLocationRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = true,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = Padding.Empty,
				Margin = new Padding(0, this.U(2), 0, 0),
				Visible = this._owner.ShowAdvancedOptions
			};
			this._locationRow.Controls.Add(this.LoginThumbnailLocationXLabel);
			this._locationRow.Controls.Add(this.LoginThumbnailLocationXNumericEdit);
			this._locationRow.Controls.Add(this.LoginThumbnailLocationYLabel);
			this._locationRow.Controls.Add(this.LoginThumbnailLocationYNumericEdit);

			this._previewsContent.Controls.Add(this.ExcludeLoginScreensTogetherCheckBox);
			this._previewsContent.Controls.Add(this.HideLoginClientThumbnailCheckBox);
			this._previewsContent.Controls.Add(this._locationRow);
			this._previewsCard.Controls.Add(this._previewsContent);
			return this._previewsCard;
		}

		private NumericUpDown NewLocationEdit(string name, int value, bool horizontal)
		{
			NumericUpDown edit = new NumericUpDown
			{
				Name = name,
				Minimum = MainForm.LoginLocationMinimum,
				Maximum = MainForm.LoginLocationMaximum,
				Increment = 5,
				Value = value,
				Width = this.U(64),
				Margin = new Padding(0, 0, this.U(2), 0)
			};
			edit.ValueChanged += (sender, e) =>
			{
				if (this._filling == 0)
				{
					this._owner.LoginThumbnailCoordinateEdited(horizontal, (int)edit.Value);
				}
			};
			return edit;
		}

		private Control BuildLauncherCard()
		{
			this._launcherCard = this.NewCard("LoginLauncherGroupBox");
			this._launcherContent = LoginScreensForm.NewColumn("LoginLauncherContent");

			this.KeepCharacterAfterLogOffCheckBox = this.NewCheckBox("KeepCharacterAfterLogOffCheckBox", (sender, e) =>
			{
				this.UpdateChain();
				if (this._filling == 0)
				{
					this._owner.KeepCharacterAfterLogOffEdited(this.KeepCharacterAfterLogOffCheckBox.Checked);
				}
			});
			this.TellLoginScreensApartCheckBox = this.NewCheckBox("TellLoginScreensApartCheckBox", (sender, e) =>
			{
				this.UpdateChain();
				if (this._filling == 0)
				{
					this._owner.TellLoginScreensApartEdited(this.TellLoginScreensApartCheckBox.Checked);
				}
			});
			// Shown while the check box above is greyed out: a disabled control shows no tooltip
			this.TellLoginScreensApartHintLabel = this.NewHint("TellLoginScreensApartHintLabel", false);
			this.LoginScreensButton = new Button
			{
				Name = "LoginScreensButton",
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				MinimumSize = new Size(this.U(100), this.U(26)),
				MaximumSize = new Size(0, this.U(26)),
				Enabled = false,
				Margin = new Padding(0, this.U(4), 0, this.U(2))
			};
			this.LoginScreensButton.Click += (sender, e) => this._owner.RunAfterClick(() => this._owner.LoginScreensRequested?.Invoke());

			this._launcherContent.Controls.Add(this.KeepCharacterAfterLogOffCheckBox);
			this._launcherContent.Controls.Add(this.TellLoginScreensApartCheckBox);
			this._launcherContent.Controls.Add(this.TellLoginScreensApartHintLabel);
			this._launcherContent.Controls.Add(this.LoginScreensButton);
			this._launcherCard.Controls.Add(this._launcherContent);
			return this._launcherCard;
		}

		// The name lookup is out of the chain above (its own rule: always usable)
		private Control BuildNamesCard()
		{
			this._namesCard = this.NewCard("LoginNamesGroupBox");
			this._namesContent = LoginScreensForm.NewColumn("LoginNamesContent");
			this.LookUpCharacterNamesCheckBox = this.NewCheckBox("LookUpCharacterNamesCheckBox", (sender, e) =>
			{
				if (this._filling == 0)
				{
					this._owner.LookUpCharacterNamesEdited(this.LookUpCharacterNamesCheckBox.Checked);
				}
			});
			this.LookUpCharacterNamesHintLabel = this.NewHint("LookUpCharacterNamesHintLabel", true);
			this._namesContent.Controls.Add(this.LookUpCharacterNamesCheckBox);
			this._namesContent.Controls.Add(this.LookUpCharacterNamesHintLabel);
			this._namesCard.Controls.Add(this._namesContent);
			return this._namesCard;
		}

		private Control BuildCloseRow()
		{
			FlowLayoutPanel row = new FlowLayoutPanel
			{
				Name = "LoginScreensButtons",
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
				Name = "LoginScreensCloseButton",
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

		private string T(string key, string fallback)
		{
			return this._owner.CharactersText(key, fallback);
		}

		// The texts of the window in the language of the settings window, and the tooltips (each ends in "Default: ...")
		private void ApplyTexts()
		{
			this.Text = this.T("LoginScreensWindowTitle", "Login screens");
			this._previewsCard.Text = this.T("LoginPreviewsGroupBox", "Login screen previews");
			this._launcherCard.Text = this.T("LoginLauncherGroupBox", "Characters and the launcher");
			this._namesCard.Text = this.T("LoginNamesGroupBox", "Character names");
			this.ExcludeLoginScreensTogetherCheckBox.Text = this.T("ExcludeLoginScreensTogetherCheckBox", "Exclude login screens together");
			this.HideLoginClientThumbnailCheckBox.Text = this.T("HideLoginClientThumbnailCheckBox", "No preview for a client at the login screen");
			this.LoginThumbnailLocationXLabel.Text = this.T("LoginThumbnailLocationXLabel", "Login screen preview X:");
			this.LoginThumbnailLocationYLabel.Text = this.T("LoginThumbnailLocationYLabel", "Login screen preview Y:");
			this.LoginThumbnailLocationXNumericEdit.AccessibleName = this.LoginThumbnailLocationXLabel.Text.TrimEnd(':', ' ');
			this.LoginThumbnailLocationYNumericEdit.AccessibleName = this.LoginThumbnailLocationYLabel.Text.TrimEnd(':', ' ');
			this.KeepCharacterAfterLogOffCheckBox.Text = this.T("KeepCharacterAfterLogOffCheckBox", "Clients keep their character after logging off (until the client closes)");
			this.TellLoginScreensApartCheckBox.Text = this.T("TellLoginScreensApartCheckBox", "Tell login screens apart by the EVE launcher's log");
			this.TellLoginScreensApartHintLabel.Text = this.T("TellLoginScreensApartHintLabel", "Needs: Clients keep their character after logging off. Applies to every profile");
			this.LoginScreensButton.Text = this.T("LoginScreensButton", "Accounts and their characters…");
			this.LookUpCharacterNamesCheckBox.Text = this.T("LookUpCharacterNamesCheckBox", "Look up character names from CCP's public API");
			this.LookUpCharacterNamesHintLabel.Text = this.T("LookUpCharacterNamesHintLabel", "Sends only character ids to esi.evetech.net. Applies to every profile");
			this.CloseButton.Text = LocalizationExtensions.GetString("MainForm.DialogCloseButton", "Close");

			this._toolTip.SetToolTip(this.KeepCharacterAfterLogOffCheckBox, this.T(
				"KeepCharacterAfterLogOffCheckBox.ToolTip",
				"A client that logs off to character selection keeps its character's place in cycle groups, its own hotkey, priority, preview place and colours, and shows as \"EVE (Name)\", until another character logs in on it or the client closes. Login screens with no character go in the order they were opened. Default: On"));
			this._toolTip.SetToolTip(this.TellLoginScreensApartCheckBox, this.T(
				"TellLoginScreensApartCheckBox.ToolTip",
				"For clients started by the EVE launcher. EVE-O reads the launcher's log (read only) and each client's start time, to see which account, and which character, a client was started for. It learns which characters belong to which account as you log in, and keeps that on this PC. Start accounts one by one, or with at least 1 second between clients in the launcher's groups: clients started within a few hundredths of a second of each other are told apart only once they log in. Needs the setting above (clients keep their character) to be on. This setting applies to every profile, not just the active one. Default: Off"));
			this._toolTip.SetToolTip(this.LoginScreensButton, this.T(
				"LoginScreensButton.ToolTip",
				"Pick the character a login screen goes as for each account EVE-O knows, in the active profile (each profile is a preset), or forget an account. Without a pick, the login screen of an account with one known character goes by that character, and one with several stays plain EVE. Default: No character picked"));
			this._toolTip.SetToolTip(this.LookUpCharacterNamesCheckBox, this.T(
				"LookUpCharacterNamesCheckBox.ToolTip",
				"For characters EVE-O knows only by their id (from the launcher's log), so it can show their names without waiting for them to log in. EVE-O asks CCP's public ESI (esi.evetech.net, POST /universe/names/) for the names of those ids, over the internet. Only character ids are sent: no account, no name, no token, nothing from the logs. The character import (Find my characters) uses this setting too, with or without the two settings above. This setting applies to every profile, not just the active one. Default: Off"));
			this._toolTip.SetToolTip(this.ExcludeLoginScreensTogetherCheckBox, this.T(
				"ExcludeLoginScreensTogetherCheckBox.ToolTip",
				"Hold Shift while clicking a login screen preview to toggle excluding all login screens. Default: Off"));
			this._toolTip.SetToolTip(this.HideLoginClientThumbnailCheckBox, this.T(
				"HideLoginClientThumbnailCheckBox.ToolTip",
				"Clients that are still at the login screen get no preview. Default: Off"));
			string locationToolTip = this.T(
				"LoginThumbnailLocationXLabel.ToolTip",
				this.T(
					"LoginThumbnailLocationNumericEdit.ToolTip",
					"Where the previews of clients at the login screen start, in pixels from the top left corner of the screen. A place off the screen is moved onto it. Default: 5, 5"));
			this._toolTip.SetToolTip(this.LoginThumbnailLocationXNumericEdit, locationToolTip);
			this._toolTip.SetToolTip(this.LoginThumbnailLocationYNumericEdit, locationToolTip);
			this._toolTip.SetToolTip(this.LoginThumbnailLocationXLabel, locationToolTip);
			this._toolTip.SetToolTip(this.LoginThumbnailLocationYLabel, locationToolTip);
		}

		// The check boxes and hints wrap inside their card instead of widening it
		private void WrapTexts()
		{
			int contentWidth = this.U(CardContentLogicalWidth);
			foreach (CheckBox box in this.WrappingCheckBoxes())
			{
				this._owner.UpdateMultilineCheckBox(box, contentWidth);
				if (!box.AutoSize)
				{
					// A wrapped text has its size set by hand: a widest width with no height would make it 0 high when the window is scaled, so its
					// widest size is the size it was given
					box.MaximumSize = box.Size;
				}
			}

			this._owner.UpdateHintLabel(this.TellLoginScreensApartHintLabel, contentWidth - this.U(16));
			this._owner.UpdateHintLabel(this.LookUpCharacterNamesHintLabel, contentWidth - this.U(16));
		}

		private CheckBox[] WrappingCheckBoxes()
		{
			return new[]
			{
				this.ExcludeLoginScreensTogetherCheckBox, this.HideLoginClientThumbnailCheckBox, this.KeepCharacterAfterLogOffCheckBox,
				this.TellLoginScreensApartCheckBox, this.LookUpCharacterNamesCheckBox
			};
		}

		// A scaled window (another screen's scale) keeps a wrapped text's height as it was: a text that now fits on one line would leave a
		// gap under it. After a layout the wrapped boxes wrap again at the width they have now (nothing changes while that is the width
		// they were wrapped at)
		protected override void OnLayout(LayoutEventArgs levent)
		{
			base.OnLayout(levent);
			if (this._rewrapping || this._namesCard == null)
			{
				return;
			}

			this._rewrapping = true;
			try
			{
				bool changed = false;
				foreach (CheckBox box in this.WrappingCheckBoxes())
				{
					if (box.AutoSize || box.Width <= 0)
					{
						continue;
					}

					Size before = box.Size;
					this._owner.UpdateMultilineCheckBox(box, box.Width);
					if (!box.AutoSize)
					{
						box.MaximumSize = box.Size;
					}

					changed |= box.AutoSize || box.Size != before;
				}

				if (changed)
				{
					this.SizeCards();
				}
			}
			finally
			{
				this._rewrapping = false;
			}
		}

		// The cards as large as their content needs; again when the hint shows or goes, or the Advanced row
		private void SizeCards()
		{
			SettingsPopup.SizeCardAround(this._previewsCard, this._previewsContent);
			SettingsPopup.SizeCardAround(this._launcherCard, this._launcherContent);
			SettingsPopup.SizeCardAround(this._namesCard, this._namesContent);
			int width = Math.Max(this._previewsCard.Width, Math.Max(this._launcherCard.Width, this._namesCard.Width));
			this._previewsCard.Width = width;
			this._launcherCard.Width = width;
			this._namesCard.Width = width;
		}

		// The launcher-log setting needs the keep-character one: it is greyed out (and keeps its value) while that is off, and a small
		// hint says why. The Login screens button works while the launcher-log setting is on (and so usable). The name lookup is not part
		// of this chain
		private void UpdateChain()
		{
			bool locationEnabled = !this.HideLoginClientThumbnailCheckBox.Checked;
			this.LoginThumbnailLocationXLabel.Enabled = locationEnabled;
			this.LoginThumbnailLocationXNumericEdit.Enabled = locationEnabled;
			this.LoginThumbnailLocationYLabel.Enabled = locationEnabled;
			this.LoginThumbnailLocationYNumericEdit.Enabled = locationEnabled;

			this.TellLoginScreensApartCheckBox.Enabled = this.KeepCharacterAfterLogOffCheckBox.Checked;
			this.TellLoginScreensApartHintLabel.Visible = !this.KeepCharacterAfterLogOffCheckBox.Checked;
			this.LoginScreensButton.Enabled = this.TellLoginScreensApartCheckBox.Enabled && this.TellLoginScreensApartCheckBox.Checked;
			this.SizeCards();
		}

		// The main window's values into the controls; nothing is reported while it does. A control is set only when it differs
		private void Fill()
		{
			this._filling++;
			try
			{
				LoginScreensForm.Set(this.ExcludeLoginScreensTogetherCheckBox, this._owner.ExcludeLoginScreensTogether);
				LoginScreensForm.Set(this.HideLoginClientThumbnailCheckBox, this._owner.HideLoginClientThumbnail);
				LoginScreensForm.Set(this.KeepCharacterAfterLogOffCheckBox, this._owner.KeepCharacterAfterLogOff);
				LoginScreensForm.Set(this.TellLoginScreensApartCheckBox, this._owner.TellLoginScreensApart);
				LoginScreensForm.Set(this.LookUpCharacterNamesCheckBox, this._owner.LookUpCharacterNames);

				// The place as the profile has it; the boxes show it clamped to their range
				Point place = this._owner.LoginThumbnailLocation;
				this.LoginThumbnailLocationXNumericEdit.Value = Math.Clamp(place.X, MainForm.LoginLocationMinimum, MainForm.LoginLocationMaximum);
				this.LoginThumbnailLocationYNumericEdit.Value = Math.Clamp(place.Y, MainForm.LoginLocationMinimum, MainForm.LoginLocationMaximum);
				this._locationRow.Visible = this._owner.ShowAdvancedOptions;
				this.UpdateChain();
			}
			finally
			{
				this._filling--;
			}
		}

		private static void Set(CheckBox box, bool value)
		{
			if (box.Checked != value)
			{
				box.Checked = value;
			}
		}

		// The presenter pushed the profile's values (a profile was switched to, or the file was reloaded)
		internal void ShowValues()
		{
			this.Fill();
		}

		// Typed numbers are taken whichever way the window closes: Esc and the title bar's X skip the validation that Close causes, and a
		// typed text reaches ValueChanged (and the presenter) only when it is taken in, which reading Value does
		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			_ = this.LoginThumbnailLocationXNumericEdit.Value;
			_ = this.LoginThumbnailLocationYNumericEdit.Value;
			base.OnFormClosing(e);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._toolTip.Dispose();
			}

			base.Dispose(disposing);
		}
	}
}
