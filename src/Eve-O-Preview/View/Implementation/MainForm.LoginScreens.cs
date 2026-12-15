using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The Login screens dialog (opened from the General page's "Login screens…", with GeneralTabPage locale prefix kept): one row for each
	// account the launcher route knows, shown by its name if the player gave it one, else by its known characters; a
	// "Login screen goes as" list (not set, or one of its characters) and a Forget button. Plain WinForms, built in code. The
	// dialog changes nothing itself: it hands the answers back, and the presenter applies them (see EditLoginScreens).
	public partial class MainForm
	{
		private string LoginScreensText(string name, string english)
		{
			return this.TabText("GeneralTabPage", name, english);
		}

		// The width in logical pixels the Forget button has in English (FitForgetButtons widens it for longer words)
		private const int LoginScreensForgetButtonWidth = 70;

		// One account's row
		internal sealed class LoginScreenRow
		{
			public LoginScreenAccount Account;
			public Label NameLabel;
			public ComboBox GoesAs;
			public Button ForgetButton;
			public bool Forget;
		}

		internal DialogBase BuildLoginScreensDialog(string profileName, IReadOnlyList<LoginScreenAccount> accounts, out List<LoginScreenRow> rows)
		{
			string notSet = this.LoginScreensText("LoginScreensNotSet", "(not set)");
			string forgetText = this.LoginScreensText("LoginScreensForget", "Forget");
			string undoText = this.LoginScreensText("LoginScreensUndo", "Undo");
			List<LoginScreenRow> resultRows = new List<LoginScreenRow>();
			ToolTip toolTip = new ToolTip { AutoPopDelay = FormToolTips.PopDelay };

			DialogBase dialog = this.CreateDialog(LocalizationExtensions.Format(this.LoginScreensText("LoginScreensTitle", "Login screens in profile {0}"), "Login screens in profile {0}", profileName), new Size(560, 392));
			dialog.Disposed += (sender, e) => toolTip.Dispose();

			// One struck-out font for every forgotten row, freed once the dialog and its labels are
			Font strikeoutFont = new Font(MainForm.BodyFont, FontStyle.Strikeout);
			dialog.Disposed += (sender, e) => strikeoutFont.Dispose();

			Label note = new Label
			{
				Text = this.LoginScreensText("LoginScreensNote", "A login screen started by the EVE launcher goes as the character picked here for its account, in this profile. Each profile is a preset: switch profiles to switch presets. Without a pick it goes by the account's only known character, and stays plain EVE when the account has several."),
				Location = new Point(12, 10),
				Size = new Size(536, 56)
			};
			Label accountHeader = new Label { Text = this.LoginScreensText("LoginScreensAccount", "Account"), Location = new Point(12, 70), AutoSize = true };
			Label goesAsHeader = new Label { Text = this.LoginScreensText("LoginScreensGoesAs", "Login screen goes as"), Location = new Point(270, 70), AutoSize = true };
			Panel list = new Panel { Location = new Point(12, 90), Size = new Size(536, 250), AutoScroll = true, BorderStyle = BorderStyle.FixedSingle };

			const int rowHeight = 32;
			for (int index = 0; index < accounts.Count; index++)
			{
				LoginScreenAccount account = accounts[index];
				int top = index * rowHeight + 2;
				// The account by its name if the player gave one, else by its named characters (and how many were not seen yet),
				// else by how many characters it has; never by an id
				string notSeen = (account.UnnamedCharacters > 0) ? LocalizationExtensions.Format(this.LoginScreensText("LoginScreensNotSeen", " + {0} not seen yet"), " + {0} not seen yet", account.UnnamedCharacters) : "";
				string shown = !string.IsNullOrWhiteSpace(account.AccountName) ? account.AccountName
					: (account.Characters.Count > 0) ? string.Join(", ", account.Characters) + notSeen
					: (account.UnnamedCharacters > 0) ? LocalizationExtensions.Format(this.LoginScreensText("LoginScreensNoneNamed", "Account ({0} characters, none named yet)"), "Account ({0} characters, none named yet)", account.UnnamedCharacters)
					: this.LoginScreensText("LoginScreensNoCharacters", "(no characters known)");

				LoginScreenRow row = new LoginScreenRow { Account = account };
				row.NameLabel = new Label { Text = shown, Location = new Point(4, top + 5), Size = new Size(250, 20), AutoEllipsis = true };
				toolTip.SetToolTip(row.NameLabel, shown);
				row.GoesAs = new ComboBox { Location = new Point(258, top + 2), Size = new Size(176, 23), DropDownStyle = ComboBoxStyle.DropDownList };
				row.GoesAs.Items.Add(notSet);
				foreach (string character in account.Characters)
				{
					row.GoesAs.Items.Add(character);
				}

				int picked = string.IsNullOrEmpty(account.LoginScreenAs) ? -1 : account.Characters.ToList().FindIndex(character => string.Equals(character, account.LoginScreenAs, StringComparison.OrdinalIgnoreCase));
				row.GoesAs.SelectedIndex = picked + 1;
				row.ForgetButton = new Button { Text = forgetText, Location = new Point(442, top + 1), Size = new Size(MainForm.LoginScreensForgetButtonWidth, 26) };
				row.ForgetButton.Click += (sender, e) =>
				{
					row.Forget = !row.Forget;
					row.ForgetButton.Text = row.Forget ? undoText : forgetText;
					row.GoesAs.Enabled = !row.Forget;
					if (row.Forget)
					{
						row.NameLabel.Font = strikeoutFont;
					}
					else
					{
						row.NameLabel.ResetFont();
					}
				};

				list.Controls.Add(row.NameLabel);
				list.Controls.Add(row.GoesAs);
				list.Controls.Add(row.ForgetButton);
				resultRows.Add(row);
			}

			if (accounts.Count == 0)
			{
				list.Controls.Add(new Label
				{
					Text = this.LoginScreensText("LoginScreensNone", "No accounts known yet. EVE-O learns an account when a character logs in on a client the EVE launcher started."),
					Location = new Point(4, 6),
					Size = new Size(510, 40)
				});
			}

			dialog.Controls.Add(note);
			dialog.Controls.Add(accountHeader);
			dialog.Controls.Add(goesAsHeader);
			dialog.Controls.Add(list);
			dialog.AddDialogButtons(352);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			// The look of the other small dialogs (CH4): without it the dialog showed the system colours in the dark window's family
			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			MainForm.FitForgetButtons(dialog, resultRows, forgetText, undoText);

			rows = resultRows;
			return dialog;
		}

		// Each row's button is as wide as the longer of its two words (Forget, Undo) needs in the window's language, and never narrower than
		// the width it has in English. It grows to the left, so its right edge stays where it was, and the box beside it gives up the width.
		// The text is measured in the dialog's pixels, and the dialog may or may not have scaled its controls yet: the button's own width
		// against the 70 logical pixels it was made with says how many pixels one logical pixel is now
		private static void FitForgetButtons(Control dialog, IReadOnlyList<LoginScreenRow> rows, string forgetText, string undoText)
		{
			if (rows.Count == 0)
			{
				return;
			}

			Button sample = rows[0].ForgetButton;
			double pixelsPerLogical = sample.Width / (double)LoginScreensForgetButtonWidth;
			TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
			int textWidth = Math.Max(TextRenderer.MeasureText(forgetText, sample.Font, Size.Empty, flags).Width, TextRenderer.MeasureText(undoText, sample.Font, Size.Empty, flags).Width);
			int textInUnits = (int)Math.Ceiling(textWidth * pixelsPerLogical * 96.0 / Ui.Dpi(dialog));
			int width = Math.Max(sample.Width, textInUnits + (int)Math.Round(16 * pixelsPerLogical));
			if (width == sample.Width)
			{
				return;
			}

			int gap = (int)Math.Round(8 * pixelsPerLogical);
			foreach (LoginScreenRow row in rows)
			{
				int right = row.ForgetButton.Right;
				row.ForgetButton.Width = width;
				row.ForgetButton.Left = right - width;
				row.GoesAs.Width = row.ForgetButton.Left - gap - row.GoesAs.Left;
			}
		}

		public IReadOnlyList<LoginScreenChoice> PromptLoginScreens(string profileName, IReadOnlyList<LoginScreenAccount> accounts)
		{
			using (DialogBase dialog = this.BuildLoginScreensDialog(profileName, accounts, out List<LoginScreenRow> rows))
			{
				if (this.ShowModalDialog(dialog, (Form)this._loginScreensWindow?.Dialog ?? this) != DialogResult.OK)
				{
					return null;
				}

				return rows.Select(row => new LoginScreenChoice
				{
					Tenant = row.Account.Tenant,
					UserId = row.Account.UserId,
					LoginScreenAs = (row.GoesAs.SelectedIndex > 0) ? row.Account.Characters[row.GoesAs.SelectedIndex - 1] : null,
					Forget = row.Forget
				}).ToList();
			}
		}
	}
}
