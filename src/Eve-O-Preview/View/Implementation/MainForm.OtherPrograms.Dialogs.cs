using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		public bool PromptOnlyWindowsWithEntry(string program)
		{
			return MessageBox.Show(this,
				string.Format(this.OtherProgramsText("EntryModePrompt", "Show only the windows of {0} that have an entry? Its other windows get no preview."), program),
				this.OtherProgramsText("EntryModeTitle", "Only windows with an entry"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
		}

		public bool PromptRemoveOtherProgram(string program, int entryCount)
		{
			string prompt = (entryCount == 1)
				? string.Format(this.OtherProgramsText("RemoveProgramPromptSingle", "Remove {0} and its 1 entry?"), program)
				: string.Format(this.OtherProgramsText("RemoveProgramPromptPlural", "Remove {0} and its {1} entries?"), program, entryCount);
			return MessageBox.Show(this, prompt,
				this.OtherProgramsText("RemoveProgramTitle", "Remove Program"),
				MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
		}

		public string PromptAddProgram(IReadOnlyList<string> runningPrograms)
		{
			using (Form dialog = this.CreateDialog(this.OtherProgramsText("AddProgramTitle", "Add Program"), new Size(360, 330)))
			{
				Label prompt = new Label { Text = this.OtherProgramsText("AddProgramPrompt", "Pick a running program, or type its name (without .exe):"), Location = new Point(9, 10), Size = new Size(340, 20) };
				ListBox list = new ListBox { Location = new Point(12, 34), Size = new Size(336, 200), IntegralHeight = false };
				foreach (string program in runningPrograms ?? new List<string>())
				{
					list.Items.Add(program);
				}
				TextBox name = new TextBox { Location = new Point(12, 242), Size = new Size(336, 23) };
				list.SelectedIndexChanged += (sender, e) => name.Text = list.SelectedItem?.ToString() ?? name.Text;
				list.DoubleClick += (sender, e) =>
				{
					if (list.SelectedItem != null)
					{
						dialog.DialogResult = DialogResult.OK;
					}
				};

				dialog.Controls.Add(prompt);
				dialog.Controls.Add(list);
				dialog.Controls.Add(name);
				this.AddDialogButtons(dialog, 290);
				dialog.Shown += (sender, e) => name.Focus();

				return (dialog.ShowDialog(this) == DialogResult.OK) ? name.Text.Trim() : null;
			}
		}

		public NewEntryChoice PromptNewEntryFromWindow(string program, IReadOnlyList<OtherProgramWindow> windows, Func<string, string> suggestName, Func<string, string> nameProblem)
		{
			using (Form dialog = this.CreateDialog(string.Format(this.OtherProgramsText("NewEntryTitle", "New entry from a window of {0}"), program), new Size(460, 440)))
			{
				Label windowLabel = new Label { Text = this.OtherProgramsText("NewEntryWindowLabel", "Window:"), Location = new Point(9, 10), AutoSize = true };
				ListBox list = new ListBox { Location = new Point(12, 30), Size = new Size(436, 150), IntegralHeight = false, HorizontalScrollbar = true };
				foreach (OtherProgramWindow window in windows)
				{
					list.Items.Add(window.Title);
				}

				Label nameLabel = new Label { Text = this.OtherProgramsText("NewEntryNameLabel", "Name:"), Location = new Point(9, 192), AutoSize = true };
				TextBox name = new TextBox { Location = new Point(130, 189), Size = new Size(318, 23), MaxLength = 256 };
				Label matchLabel = new Label { Text = this.OtherProgramsText("NewEntryMatchLabel", "Title contains:"), Location = new Point(9, 222), AutoSize = true };
				TextBox match = new TextBox { Location = new Point(130, 219), Size = new Size(318, 23) };
				CheckBox appWindow = new CheckBox { Location = new Point(12, 252), Size = new Size(436, 40), Enabled = false };
				CheckBox move = new CheckBox { Location = new Point(12, 296), Size = new Size(436, 40), Enabled = false,
					Text = this.OtherProgramsText("NewEntryMove", "Move the settings saved under this window's title to the new entry (cycle groups, hotkey, hidden preview, places, colours, alias)") };

				string noAppId = this.OtherProgramsText("NewEntryNoAppWindow", "Match by app window: this window has no app ID");
				appWindow.Text = noAppId;
				list.SelectedIndexChanged += (sender, e) =>
				{
					if (list.SelectedIndex < 0)
					{
						return;
					}

					OtherProgramWindow window = windows[list.SelectedIndex];
					name.Text = suggestName(window.Title);
					match.Text = EveOPreview.Services.WindowIdentity.SuggestMatch(window.Title);
					bool hasAppId = !string.IsNullOrEmpty(window.AppId);
					appWindow.Enabled = hasAppId;
					appWindow.Checked = false;
					appWindow.Text = hasAppId ? string.Format(this.OtherProgramsText("NewEntryAppWindow", "Match by app window (an installed web app): {0}"), window.AppId) : noAppId;
					move.Enabled = window.HasSettings;
					move.Checked = window.HasSettings;
				};

				dialog.Controls.Add(windowLabel);
				dialog.Controls.Add(list);
				dialog.Controls.Add(nameLabel);
				dialog.Controls.Add(name);
				dialog.Controls.Add(matchLabel);
				dialog.Controls.Add(match);
				dialog.Controls.Add(appWindow);
				dialog.Controls.Add(move);
				Button ok = this.AddDialogButtons(dialog, 400);

				// Refused while no window is picked or the name can't be used: the dialog stays open
				ok.Click += (sender, e) =>
				{
					string problem = (list.SelectedIndex < 0) ? this.OtherProgramsText("NewEntryPickWindow", "Pick a window.") : nameProblem(name.Text.Trim());
					if (problem != null)
					{
						MessageBox.Show(dialog, problem, dialog.Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
						dialog.DialogResult = DialogResult.None;
					}
				};

				if (list.Items.Count > 0)
				{
					list.SelectedIndex = 0;
				}

				if (dialog.ShowDialog(this) != DialogResult.OK)
				{
					return null;
				}

				OtherProgramWindow chosen = windows[list.SelectedIndex];
				return new NewEntryChoice
				{
					WindowTitle = chosen.Title,
					Name = name.Text.Trim(),
					TitleContains = match.Text.Trim(),
					AppWindow = appWindow.Checked ? chosen.AppId : null,
					MoveSettings = move.Enabled && move.Checked
				};
			}
		}

		// A modal dialog in the window's theme
		private Form CreateDialog(string title, Size clientSize)
		{
			Form dialog = new Form
			{
				Text = title,
				FormBorderStyle = FormBorderStyle.FixedDialog,
				StartPosition = FormStartPosition.CenterParent,
				ClientSize = clientSize,
				MinimizeBox = false,
				MaximizeBox = false,
				ShowInTaskbar = false
			};
			dialog.Shown += (sender, e) =>
			{
				dialog.TopMost = true;
				dialog.TopMost = false;
				dialog.Activate();
			};
			dialog.Load += (sender, e) =>
			{
				bool dark = this._darkModeCheckBox?.Checked ?? false;
				Color back = this.BackColor;
				Color fore = this.ForeColor;
				dialog.BackColor = back;
				dialog.ForeColor = fore;
				foreach (Control child in dialog.Controls)
				{
					this.ApplyThemeToControl(child, back, fore, dark ? Color.FromArgb(51, 51, 55) : SystemColors.Window, dark ? Color.Gainsboro : SystemColors.WindowText, dark);
				}
			};
			return dialog;
		}

		// OK and Cancel at the dialog's bottom right; returns OK
		private Button AddDialogButtons(Form dialog, int top)
		{
			Button okButton = new Button { Text = LocalizationExtensions.GetString($"{this.Name}.DialogOkButton", "OK"), DialogResult = DialogResult.OK };
			okButton.SetBounds(dialog.ClientSize.Width - 166, top, 75, 26);
			Button cancelButton = new Button { Text = LocalizationExtensions.GetString($"{this.Name}.DialogCancelButton", "Cancel"), DialogResult = DialogResult.Cancel };
			cancelButton.SetBounds(dialog.ClientSize.Width - 87, top, 75, 26);
			dialog.Controls.Add(okButton);
			dialog.Controls.Add(cancelButton);
			dialog.AcceptButton = okButton;
			dialog.CancelButton = cancelButton;
			return okButton;
		}
	}
}
