using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The entry dialog of a program with no window open (GUI G7 step 1, design note 2.1), beside the other programs' dialogs
	// (MainForm.OtherPrograms.Dialogs.cs): "Create a permanent entry for this window" of an application row's Other… window asks for the
	// entry in the "New entry from window" dialog when the program has a window open, or in the one here, by a name and what its window's
	// title contains, when it has none. Application… of "+ Add…", which asked for the program first, went with
	public partial class MainForm
	{
		// An entry for a program with no window open: its name (suggested free) and "title contains" (a * alone: the first of its
		// windows). Refused while the name can't be an entry's: the dialog stays open
		internal DialogBase BuildApplicationEntryDialog(string program, string suggestedName, Func<string, string> nameProblem, out TextBox nameBox, out TextBox matchBox)
		{
			const string titleEnglish = "New entry for {0}";
			const string promptEnglish = "No window of {0} is open. Name its entry, and type what its window's title contains (* alone: any of its windows).";
			DialogBase dialog = this.CreateDialog(LocalizationExtensions.Format(this.CharactersText("AddApplicationEntryTitle", titleEnglish), titleEnglish, program), new Size(420, 170));
			Label prompt = new Label
			{
				Name = "ApplicationEntryPromptLabel",
				Text = LocalizationExtensions.Format(this.CharactersText("AddApplicationEntryPrompt", promptEnglish), promptEnglish, program),
				Location = new Point(9, 10),
				Size = new Size(400, 48)
			};
			Label nameLabel = new Label { Name = "ApplicationEntryNameLabel", Text = this.CharactersText("AddApplicationEntryName", "Entry name:"), Location = new Point(9, 70), AutoSize = true };
			TextBox name = new TextBox { Name = "ApplicationEntryNameBox", Location = new Point(130, 67), Size = new Size(278, 23), MaxLength = 256, Text = suggestedName ?? "" };
			Label matchLabel = new Label { Name = "ApplicationMatchLabel", Text = this.CharactersText("AddApplicationMatch", "Title contains:"), Location = new Point(9, 100), AutoSize = true };
			TextBox match = new TextBox { Name = "ApplicationMatchBox", Location = new Point(130, 97), Size = new Size(278, 23), Text = "*" };

			dialog.Controls.Add(prompt);
			dialog.Controls.Add(nameLabel);
			dialog.Controls.Add(name);
			dialog.Controls.Add(matchLabel);
			dialog.Controls.Add(match);
			Button ok = dialog.AddDialogButtons(132);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			ok.Click += (sender, e) =>
			{
				string problem = nameProblem?.Invoke(name.Text.Trim());
				if (problem != null)
				{
					dialog.DialogResult = DialogResult.None;
					DialogBase notice = this.BuildMessageDialog(problem, dialog.Text);
					this.RunPopup(notice, null, null);
				}
			};
			dialog.Shown += (sender, e) => name.Focus();

			nameBox = name;
			matchBox = match;
			return dialog;
		}

		public NewEntryChoice PromptApplicationEntry(string program, string suggestedName, Func<string, string> nameProblem)
		{
			using (DialogBase dialog = this.BuildApplicationEntryDialog(program, suggestedName, nameProblem, out TextBox name, out TextBox match))
			{
				if (this.ShowModalDialog(dialog) != DialogResult.OK)
				{
					return null;
				}

				return new NewEntryChoice
				{
					Name = name.Text.Trim(),
					TitleContains = match.Text.Trim()
				};
			}
		}
	}
}
