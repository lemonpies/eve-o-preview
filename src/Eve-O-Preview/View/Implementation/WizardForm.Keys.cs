using System.Windows.Forms;

namespace EveOPreview.View
{
	// The wizard's command keys: Enter and Esc (ProcessCmdKey) and the helpers it uses to find and press the button that has the focus.
	// They are their own file so the key handling can change without touching the screens' code, moved out of WizardForm.cs unchanged
	public sealed partial class WizardForm
	{
		// The enabled button of the screen shown that has the focus, or null. The form's ActiveControl stops at a nested UserControl (the
		// character import panel), so the search goes down through each container's own ActiveControl. Footer buttons are not in the host
		internal Button FocusedScreenButton()
		{
			Control focused = this.ActiveControl;
			while ((focused is ContainerControl container) && (container.ActiveControl != null))
			{
				focused = container.ActiveControl;
			}

			return (focused is Button button) && button.Enabled && this._host.Contains(button) ? button : null;
		}

		// What a footer button does, as its click does (PerformClick does nothing on a window that is not shown, so Enter does not use it)
		private void PressFooterButton(Button button)
		{
			if (button == this.BackButton)
			{
				// The place before the screen shown, whether or not the screen shown is still in the steps
				this.RefreshFlow();
				this.ShowScreen(this._screen - 1);
			}
			else if (button == this.NextButton)
			{
				this.GoNext();
			}
			else if (button == this.FinishButton)
			{
				this.FlushStagedNames();
				this.MarkFinished();
				this.DialogResult = DialogResult.OK;
				this.Close();
			}
			else
			{
				// Skip setup: as its click does, without the question Esc asks
				this.DialogResult = DialogResult.Cancel;
				this.Close();
			}
		}

		// The footer button that has the focus (Back, Skip, Next or Finish) and can be pressed, or null
		internal Button FocusedFooterButton()
		{
			Button focused = this.ActiveControl as Button;
			bool inFooter = ReferenceEquals(focused, this.SkipButton) || ReferenceEquals(focused, this.BackButton)
				|| ReferenceEquals(focused, this.NextButton) || ReferenceEquals(focused, this.FinishButton);
			return (inFooter && focused.Enabled) ? focused : null;
		}

		// Reads the Value of a focused NumericUpDown so that the text typed in it is parsed and its ValueChanged runs (the walk of
		// MainForm.CommitActiveNumericUpDown, which sits in a file outside this task's paths)
		private void CommitActiveNumericUpDown()
		{
			Control active = this;
			while ((active is ContainerControl container) && (container.ActiveControl != null) && !ReferenceEquals(container.ActiveControl, active))
			{
				active = container.ActiveControl;
			}

			for (Control control = active; control != null; control = control.Parent)
			{
				if (control is NumericUpDown numeric)
				{
					_ = numeric.Value;
					break;
				}
			}
		}

		// The control of the lent Characters page that has the focus (WizardForm.CycleGroups.cs), when it is one that takes Enter and Esc
		// itself in the settings window: a text box (the label and name boxes, the grid's cell being typed in) and a key box take both, the
		// grid takes Enter. Without this, Enter there would be Next and Esc the question to leave the wizard
		private bool LentPageTakesKey(Keys keyData)
		{
			Keys keyCode = keyData & Keys.KeyCode;
			if (((keyCode != Keys.Enter) && (keyCode != Keys.Escape)) || (this.CurrentScreen != WizardScreenId.CycleGroups))
			{
				return false;
			}

			Control focused = this.ActiveControl;
			while ((focused is ContainerControl container) && (container.ActiveControl != null))
			{
				focused = container.ActiveControl;
			}

			if ((focused == null) || !this.GroupsPageHost.Contains(focused))
			{
				return false;
			}

			return (focused is TextBoxBase) || (focused is HotkeyInputControl) || ((keyCode == Keys.Enter) && (focused is DataGridView));
		}

		// Enter and Esc in a box of the lent page go to the box, as they do in the settings window (LentPageTakesKey): not to Next or Skip
		protected override bool ProcessDialogKey(Keys keyData)
		{
			return !this.LentPageTakesKey(keyData) && base.ProcessDialogKey(keyData);
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (this.LentPageTakesKey(keyData))
			{
				return base.ProcessCmdKey(ref msg, keyData);
			}

			Keys keyCode = keyData & Keys.KeyCode;
			if (keyCode == Keys.Enter)
			{
				// A number typed in a box is parsed only when the box validates or its Value is read; this runs before the control sees the key
				this.CommitActiveNumericUpDown();

				// With the name box empty Enter is not swallowed: it falls through to the accept button (Next, or Finish in standalone mode)
				if ((this.CurrentScreen == WizardScreenId.SetupByHand) && (this.ManualNameTextBox != null)
					&& (this.ManualNameTextBox.Focused || ReferenceEquals(this.ActiveControl, this.ManualNameTextBox))
					&&!string.IsNullOrWhiteSpace(this.ManualNameTextBox.Text))
				{
					this.AddManualName();
					return true;
				}

				// Enter on a focused choice of the Done screen's list is that choice, not Finish
				if (this.ActiveControl is Button focused && this.IsWhereNextChoice(focused))
				{
					focused.PerformClick();
					return true;
				}

				// Enter on any other focused button of the screen (a panel's button, "+ Add", a group's button) presses that button,
				// as it does in a standard dialog
					// A focused footer button is pressed too: Back goes back, Skip skips. Only with no button focused
					// is Enter the default button, Next (Finish on the last screen)
				Button footerButton = this.FocusedFooterButton();
					if (footerButton != null)
					{
						this.PressFooterButton(footerButton);
						return true;
					}

					Button screenButton = this.FocusedScreenButton();
				if (screenButton != null)
				{
					screenButton.PerformClick();
					return true;
				}

				if (this.AcceptButton is Button accept && accept.Enabled)
				{
					if (accept == this.NextButton)
					{
						this.GoNext();
						return true;
					}
					else if (accept == this.FinishButton)
					{
						this.FlushStagedNames();
						this.MarkFinished();
						this.DialogResult = DialogResult.OK;
						this.Close();
						return true;
					}
					else
					{
						accept.PerformClick();
						return true;
					}
				}
			}
			else if (keyCode == Keys.Escape)
			{
				if (this._standalone)
				{
					// Nothing is saved before the player confirms, so leaving needs no question
					this.DialogResult = DialogResult.Cancel;
					this.Close();
					return true;
				}

				if (this.IsPastFirstScreen())
				{
					string message = WizardForm.WizardText("ConfirmLeave", "Leave the setup? What you set stays.");
					string title = WizardForm.WizardText("ConfirmLeaveTitle", "Leave setup");
					if (this.AskConfirmation(message, title, defaultNo: false))
					{
						this.DialogResult = DialogResult.Cancel;
						this.Close();
					}

					return true;
				}
				else
				{
					this.DialogResult = DialogResult.Cancel;
					this.Close();
					return true;
				}
			}

			return base.ProcessCmdKey(ref msg, keyData);
		}
	}
}
