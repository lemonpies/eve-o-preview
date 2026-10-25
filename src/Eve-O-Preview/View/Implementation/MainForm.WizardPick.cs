using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The setup wizard's question after a file brought in several profiles: which one to use now
	public partial class MainForm
	{
		public string PromptWizardProfilePick(IReadOnlyList<string> names)
		{
			if ((names == null) || (names.Count == 0))
			{
				return null;
			}

			using (DialogBase dialog = this.BuildWizardPickDialog(names, out ListBox list))
			{
				dialog.Shown += (sender, e) => list.Focus();
				return (this.ShowModalDialog(dialog) == DialogResult.OK) ? list.SelectedItem as string : null;
			}
		}

		// The question over the wizard: the profiles in a list (the first is chosen), OK to use the chosen one, Cancel to use none of them now
		internal DialogBase BuildWizardPickDialog(IReadOnlyList<string> names, out ListBox list)
		{
			string prompt = WizardForm.WizardText("PickPrompt",
				"The file held several profiles, and all of them were brought in. Which one should EVE-O use now? The others stay in the Profiles list. Cancel uses none of them now.");
			const int width = 380;
			int textHeight = Math.Max(36, TextRenderer.MeasureText(prompt, MainForm.BodyFont, new Size(width - 24, int.MaxValue), TextFormatFlags.WordBreak).Height + 8);
			int listTop = 12 + textHeight + 8;
			const int listHeight = 130;
			int buttonTop = listTop + listHeight + 12;
			DialogBase dialog = this.CreateDialog(WizardForm.WizardText("PickTitle", "Which profile?"), new Size(width, buttonTop + 40));

			Label label = new Label { Name = "PickPromptLabel", Text = prompt, AutoSize = false };
			label.SetBounds(12, 12, width - 24, textHeight);
			ListBox choices = new ListBox { Name = "PickProfileList", IntegralHeight = false, HorizontalScrollbar = true };
			choices.SetBounds(12, listTop, width - 24, listHeight);
			foreach (string name in names)
			{
				choices.Items.Add(name);
			}

			choices.SelectedIndex = 0;
			choices.DoubleClick += (sender, e) =>
			{
				if (choices.SelectedIndex >= 0)
				{
					dialog.DialogResult = DialogResult.OK;
				}
			};
			dialog.Controls.Add(label);
			dialog.Controls.Add(choices);
			dialog.AddDialogButtons(buttonTop);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);
			list = choices;
			return dialog;
		}
	}
}
