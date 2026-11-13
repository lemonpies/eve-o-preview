using EveOPreview.Configuration.Implementation;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The dialogs and questions of other programs, whose windows are rows of the Characters page since GUI G7: Application… of
	// "+ Add…" and "Create a permanent entry for this window" pick a program and make an entry with them, and an application row's
	// "Other…" window asks with them before an entry or a program goes. They came from the Other programs page, which step 3 took out;
	// their texts keep that page's locale keys (OtherProgramsLocaleSection), translated in every language
	public partial class MainForm
	{
		// The locale keys of other programs' dialogs and messages: "MainForm.ContentTabControl.OtherProgramsTabPage.<name>". A key
		// prefix only: there is no such page any more
		internal const string OtherProgramsLocaleSection = "OtherProgramsTabPage";

		private string OtherProgramsText(string name, string english)
		{
			return this.TabText(MainForm.OtherProgramsLocaleSection, name, english);
		}

		public bool PromptOnlyWindowsWithEntry(string program)
		{
			return this.ShowConfirmDialog(
				LocalizationExtensions.Format(this.OtherProgramsText("EntryModePrompt", "Show only the windows of {0} that have an entry? Its other windows get no preview."), "Show only the windows of {0} that have an entry? Its other windows get no preview.", program),
				this.OtherProgramsText("EntryModeTitle", "Only windows with an entry"));
		}

		public bool PromptRemoveOtherProgram(string program, int entryCount)
		{
			string prompt = (entryCount == 1)
				? LocalizationExtensions.Format(this.OtherProgramsText("RemoveProgramPromptSingle", "Remove {0} and its 1 entry?"), "Remove {0} and its 1 entry?", program)
				: LocalizationExtensions.Format(this.OtherProgramsText("RemoveProgramPromptPlural", "Remove {0} and its {1} entries?"), "Remove {0} and its {1} entries?", program, entryCount);
			return this.ShowConfirmDialog(
				prompt,
				this.OtherProgramsText("RemoveProgramTitle", "Remove Program"),
				defaultNo: true);
		}

		// The Other programs page's question before one of its entries went, asked by the presenter now (so a profile loaded while it
		// is open cancels the removal)
		public bool PromptRemoveOtherProgramEntry(string entryName)
		{
			string prompt = string.IsNullOrWhiteSpace(entryName)
				? this.OtherProgramsText("RemoveEntryPromptNoTitle", "Remove this entry? Its settings stay in the profile.")
				: LocalizationExtensions.Format(this.OtherProgramsText("RemoveEntryPrompt", "Remove entry \"{0}\"? Its settings stay in the profile."), "Remove entry \"{0}\"? Its settings stay in the profile.", entryName);
			return this.ShowConfirmDialog(prompt, this.OtherProgramsText("RemoveEntryTitle", "Remove Entry"));
		}

		// "Remove this entry…" of the last entry of a program on "only windows with an entry": the program leaves the list with it, so
		// the question says so and has No as its default, as removing a program has
		public bool PromptRemoveLastOtherProgramEntry(string entryName, string program)
		{
			const string english = "Remove entry \"{0}\"? It is the last entry of {1}, which shows only its windows with an entry, so {1} leaves the list of programs too: without an entry none of its windows would get a preview, and it would have no row here. The settings stay in the profile.";
			return this.ShowConfirmDialog(
				LocalizationExtensions.Format(this.CharactersText("ApplicationRemoveLastEntryPrompt", english), english, entryName ?? string.Empty, program),
				this.OtherProgramsText("RemoveEntryTitle", "Remove Entry"),
				defaultNo: true);
		}

		// A Preview pick on the row of a program's windows without an entry takes the row away: asked first, No by default, with what
		// happens and where the setting is found again. The title is the setting's own label
		public bool PromptApplicationRowGoes(string program, bool noPreview)
		{
			const string noPreviewEnglish = "The windows of {0} without an entry would get no preview, so this row would no longer stand for them and this window would close. Settings saved under its name stay in the profile, and this setting stays in the Other… window of each entry of {0}. Change it?";
			const string renamedEnglish = "The windows of {0} without an entry would go by another name, so this row would no longer stand for them and this window would close. Settings saved under its name stay in the profile, and this setting is in the Other… window of each row of {0}: each entry's, and its windows' while it runs. Change it?";
			string prompt = noPreview
				? LocalizationExtensions.Format(this.CharactersText("ApplicationRowGoesNoPreviewPrompt", noPreviewEnglish), noPreviewEnglish, program)
				: LocalizationExtensions.Format(this.CharactersText("ApplicationRowGoesRenamedPrompt", renamedEnglish), renamedEnglish, program);
			string title = this.CharactersText("ApplicationPreviewLabel", "Windows of the program with a preview:").TrimEnd(':', ' ', '：');
			return this.ShowConfirmDialog(prompt, title, defaultNo: true);
		}

		// The program of Application… of "+ Add…" (BuildAddApplicationDialog): one of the running programs, or a name typed in
		internal DialogBase BuildAddProgramDialog(IReadOnlyList<string> runningPrograms, out TextBox nameBox, out ListBox listBox)
		{
			DialogBase dialog = this.CreateDialog(this.CharactersText("AddApplicationTitle", "Add Application"), new Size(360, 330));
			Label prompt = new Label { Text = this.OtherProgramsText("AddProgramPrompt", "Pick a running program, or type its name (without .exe):"), Location = new Point(9, 10), Size = new Size(340, 20) };
			// The boxes are named after the prompt: the name box follows the list, so no label stands just before it for a screen reader
			string promptName = MainForm.AccessibleNameOf(prompt);
			ListBox list = new ListBox { Location = new Point(12, 34), Size = new Size(336, 200), IntegralHeight = false, AccessibleName = promptName };
			foreach (string program in runningPrograms ?? new List<string>())
			{
				list.Items.Add(program);
			}
			TextBox name = new TextBox { Location = new Point(12, 242), Size = new Size(336, 23), AccessibleName = promptName };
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
			dialog.AddDialogButtons(290);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			dialog.Shown += (sender, e) => name.Focus();

			nameBox = name;
			listBox = list;
			return dialog;
		}

		// A label's text without its colon: the name a box gets for a screen reader
		private static string AccessibleNameOf(Label label)
		{
			return label.Text.TrimEnd(':', ' ', '：');
		}

		internal DialogBase BuildNewEntryFromWindowDialog(string program, IReadOnlyList<OtherProgramWindow> windows, Func<string, string> suggestName, Func<string, string> nameProblem, out ListBox listBox, out TextBox nameBox, out TextBox matchBox, out CheckBox appWindowBox, out CheckBox moveBox)
		{
			DialogBase dialog = this.CreateDialog(LocalizationExtensions.Format(this.OtherProgramsText("NewEntryTitle", "New entry from a window of {0}"), "New entry from a window of {0}", program), new Size(460, 440));
			Label windowLabel = new Label { Text = this.OtherProgramsText("NewEntryWindowLabel", "Window:"), Location = new Point(9, 10), AutoSize = true };
			ListBox list = new ListBox { Location = new Point(12, 30), Size = new Size(436, 150), IntegralHeight = false, HorizontalScrollbar = true, AccessibleName = MainForm.AccessibleNameOf(windowLabel) };
			foreach (OtherProgramWindow window in windows ?? new List<OtherProgramWindow>())
			{
				list.Items.Add(window.Title);
			}

			Label nameLabel = new Label { Text = this.OtherProgramsText("NewEntryNameLabel", "Name:"), Location = new Point(9, 192), AutoSize = true };
			TextBox name = new TextBox { Location = new Point(130, 189), Size = new Size(318, 23), MaxLength = 256, AccessibleName = MainForm.AccessibleNameOf(nameLabel) };
			Label matchLabel = new Label { Text = this.OtherProgramsText("NewEntryMatchLabel", "Title contains:"), Location = new Point(9, 222), AutoSize = true };
			TextBox match = new TextBox { Location = new Point(130, 219), Size = new Size(318, 23), AccessibleName = MainForm.AccessibleNameOf(matchLabel) };
			// Four wrapped lines each: the longer languages' "Move the settings…" and a long app ID need more than two. The buttons stay at 400
			CheckBox appWindow = new CheckBox { Location = new Point(12, 252), Size = new Size(436, 64), Enabled = false };
			CheckBox move = new CheckBox { Location = new Point(12, 320), Size = new Size(436, 64), Enabled = false,
				Text = this.OtherProgramsText("NewEntryMove", "Move the settings saved under this window's title to the new entry (cycle groups, hotkey, hidden preview, places, colours, name, label)") };

			string noAppId = this.OtherProgramsText("NewEntryNoAppWindow", "Match by app window: this window has no app ID");
			appWindow.Text = noAppId;
			list.SelectedIndexChanged += (sender, e) =>
			{
				if (list.SelectedIndex < 0 || windows == null || list.SelectedIndex >= windows.Count)
				{
					return;
				}

				OtherProgramWindow window = windows[list.SelectedIndex];
				name.Text = suggestName?.Invoke(window.Title) ?? window.Title;
				match.Text = EveOPreview.Services.WindowIdentity.SuggestMatch(window.Title);
				bool hasAppId = !string.IsNullOrEmpty(window.AppId);
				appWindow.Enabled = hasAppId;
				appWindow.Checked = false;
				appWindow.Text = hasAppId ? LocalizationExtensions.Format(this.OtherProgramsText("NewEntryAppWindow", "Match by app window (an installed web app): {0}"), "Match by app window (an installed web app): {0}", window.AppId) : noAppId;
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
			Button ok = dialog.AddDialogButtons(400);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			// Refused while no window is picked or the name can't be used: the dialog stays open
			ok.Click += (sender, e) =>
			{
				string problem = (list.SelectedIndex < 0) ? this.OtherProgramsText("NewEntryPickWindow", "Pick a window.") : nameProblem?.Invoke(name.Text.Trim());
				if (problem != null)
				{
					dialog.DialogResult = DialogResult.None;
					DialogBase notice = this.BuildMessageDialog(problem, dialog.Text);
					this.RunPopup(notice, null, null);
				}
			};

			if (list.Items.Count > 0)
			{
				list.SelectedIndex = 0;
			}

			listBox = list;
			nameBox = name;
			matchBox = match;
			appWindowBox = appWindow;
			moveBox = move;
			return dialog;
		}

		public NewEntryChoice PromptNewEntryFromWindow(string program, IReadOnlyList<OtherProgramWindow> windows, Func<string, string> suggestName, Func<string, string> nameProblem)
		{
			using (DialogBase dialog = this.BuildNewEntryFromWindowDialog(program, windows, suggestName, nameProblem, out ListBox list, out TextBox name, out TextBox match, out CheckBox appWindow, out CheckBox move))
			{
				if (this.ShowModalDialog(dialog) != DialogResult.OK)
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

		// A modal dialog based on DialogBase
		private DialogBase CreateDialog(string title, Size clientSize)
		{
			return new DialogBase
			{
				Text = title,
				ClientSize = clientSize
			};
		}
	}
}
