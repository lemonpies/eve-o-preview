using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The wizard's yes/no question (AskConfirmation) and the small dialog it builds when no test seam answers. Moved out of
	// WizardForm.cs unchanged to leave that file room for the wizard's own screens and flow
	public sealed partial class WizardForm
	{
		// The player said yes to setting up later (ConfirmSetupLater): Back to the first screen and Next again do not ask a second time
		private bool _setupLaterConfirmed;

		// (the Decisions 16 and 22): Next on the first screen with the by-hand way ticked says what that way gives up and asks first. On
		// Next, not when the way is ticked, so arrow keys over the ways ask nothing. Not on the standalone "Bring characters in" screen,
		// where by hand means typing the names now. true: go on
		private bool ConfirmSetupLater()
		{
			if (this._standalone || (this.Way != WizardWay.SetupByHand) || this._setupLaterConfirmed)
			{
				return true;
			}

			string message = WizardForm.WizardText("SetupLaterConfirm",
				"Set up manually later? The wizard skips the character and cycle group steps: no cycle keys are set up and no cycle group is made. You can add characters later on the Characters page, or by launching them while EVE-O Preview is running.");
			this._setupLaterConfirmed = this.AskConfirmation(message, WizardForm.WizardText("SetupLaterConfirmTitle", "Set up manually later"), defaultNo: true);
			return this._setupLaterConfirmed;
		}

		// Next on the first screen with the character import's way ticked, while the first page's "Disable all game log related features" is
		// ticked (now, or saved before the wizard opened), asks before the character screen opens, in the words the settings window asks with
		// (MainForm.GameLogFeaturesBackPrompt). On the standalone "Bring characters in" screen too, whose hidden first page holds the same
		// box. Yes opts the player: the box is unticked and the lifted refusal saved (GameLogFeaturesDisabledChosen), and the Login screens
		// page stays as the refusal left it (_loginPrimed is kept). No stays on the first screen and changes nothing. true: go on
		private bool ConfirmGameLogImport()
		{
			if ((this.Way != WizardWay.FindCharacters) || !this.DisableGameLogFeaturesCheckBox.Checked)
			{
				return true;
			}

			if (!this.AskConfirmation(MainForm.GameLogFeaturesBackPrompt(GameLogFeatureDoor.ImportCharacters), MainForm.GameLogFeaturesBackTitle()))
			{
				return false;
			}

			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				this.DisableGameLogFeaturesCheckBox.Checked = false;
			}
			finally
			{
				this._suppress = previous;
			}

			this.GameLogFeaturesDisabledChosen?.Invoke(false);
			return true;
		}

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
