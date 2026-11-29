using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The wizard's yes/no question (AskConfirmation) and the small dialog it builds when no test seam answers. Moved out of WizardForm.cs
	// unchanged to leave that file room for the wizard's own screens and flow. took the first page's two questions (setting up later, and
	// the game log features before the character screen) away with the ways: the game log question is asked by the Characters page's
	// import buttons now, in the presenter (MainFormPresenter.ConfirmGameLogFeaturesBack)
	public sealed partial class WizardForm
	{
		internal bool AskConfirmation(string message, string title, bool defaultNo = false)
		{
			if (this.ConfirmDialogSeam != null)
			{
				bool? seamResult = this.ConfirmDialogSeam(message, title, defaultNo);
				if (seamResult.HasValue)
				{
					return seamResult.Value;
				}
			}

			using (DialogBase dialog = this.BuildConfirmDialog(message, title, defaultNo))
			{
				return dialog.ShowDialog(this) == DialogResult.Yes;
			}
		}

		private DialogBase BuildConfirmDialog(string message, string title, bool defaultNo)
		{
			string body = message ?? string.Empty;
			int textHeight = Math.Max(40, TextRenderer.MeasureText(body, this.Font, new Size(this.LogicalToDeviceUnits(356), int.MaxValue), TextFormatFlags.WordBreak).Height + 8);
			int buttonTop = this.LogicalToDeviceUnits(14) + textHeight + this.LogicalToDeviceUnits(12);
			int width = this.LogicalToDeviceUnits(380);
			int height = buttonTop + this.LogicalToDeviceUnits(40);

			DialogBase dialog = new DialogBase
			{
				Text = title,
				ClientSize = new Size(width, height),
				StartPosition = FormStartPosition.CenterParent
			};

			Label label = new Label
			{
				Name = "PromptMessageLabel",
				Text = body,
				Location = new Point(this.LogicalToDeviceUnits(12), this.LogicalToDeviceUnits(14)),
				Size = new Size(this.LogicalToDeviceUnits(356), textHeight),
				AutoSize = false
			};
			Button yesButton = new Button
			{
				Name = "YesButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogYesButton", "Yes"),
				DialogResult = DialogResult.Yes,
				Location = new Point(width - this.LogicalToDeviceUnits(166), buttonTop),
				Size = new Size(this.LogicalToDeviceUnits(75), this.LogicalToDeviceUnits(26))
			};
			Button noButton = new Button
			{
				Name = "NoButton",
				Text = LocalizationExtensions.GetString("MainForm.DialogNoButton", "No"),
				DialogResult = DialogResult.No,
				Location = new Point(width - this.LogicalToDeviceUnits(87), buttonTop),
				Size = new Size(this.LogicalToDeviceUnits(75), this.LogicalToDeviceUnits(26))
			};

			dialog.Controls.Add(label);
			dialog.Controls.Add(yesButton);
			dialog.Controls.Add(noButton);
			dialog.AcceptButton = defaultNo ? noButton : yesButton;
			dialog.CancelButton = noButton;
			if (defaultNo)
			{
				dialog.Shown += (s, e) => noButton.Focus();
			}

			dialog.ResumeLayout(false);
			dialog.PerformLayout();
			// The prompt is a form of its own, so it takes the fallback look as the window's other prompts do
			this.PopupTheming?.Invoke(dialog);
			return dialog;
		}
	}
}
