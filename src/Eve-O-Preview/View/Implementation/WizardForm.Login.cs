using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Login screens screen (on every way, after Cycle groups where the way has it): the two settings that let EVE-O give a login screen its
	// character's keys and place. They start ticked on every way, and Next takes what is shown
	public sealed partial class WizardForm
	{
		private Label _loginIntroLabel;
		private Label _keepHintLabel;
		private Label _tellHintLabel;
		private bool _loginPrimed;

		public CheckBox KeepCharacterCheckBox { get; private set; }
		public CheckBox TellLoginScreensCheckBox { get; private set; }

		private void BuildLoginScreen(WizardState state)
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.LoginScreens, "LoginScreensScreen");
			this._loginIntroLabel = this.NewWrappingLabel("LoginIntroLabel");
			this.KeepCharacterCheckBox = this.NewCheckBox("KeepCharacterCheckBox");
			this.KeepCharacterCheckBox.Checked = state.KeepCharacterAfterLogOff;
			this._keepHintLabel = this.NewHint("KeepHintLabel");
			this.TellLoginScreensCheckBox = this.NewCheckBox("TellLoginScreensCheckBox");
			this.TellLoginScreensCheckBox.Checked = state.TellLoginScreensApart;
			this.TellLoginScreensCheckBox.Enabled = state.KeepCharacterAfterLogOff;
			this._tellHintLabel = this.NewHint("TellHintLabel");
			this.KeepCharacterCheckBox.CheckedChanged += (sender, e) =>
			{
				// The second needs the first
				this.TellLoginScreensCheckBox.Enabled = this.KeepCharacterCheckBox.Checked;
				this.ReportLoginIfUserEdit();
			};
			this.TellLoginScreensCheckBox.CheckedChanged += (sender, e) => this.ReportLoginIfUserEdit();

			WizardForm.AddRow(screen, this._loginIntroLabel);
			WizardForm.AddRow(screen, this.KeepCharacterCheckBox);
			WizardForm.AddRow(screen, this._keepHintLabel);
			WizardForm.AddRow(screen, this.TellLoginScreensCheckBox);
			WizardForm.AddRow(screen, this._tellHintLabel);
			WizardForm.AddRow(screen, WizardForm.NewFill("LoginFill"), true);
		}

		// The first time the screen is shown both are ticked, whatever was set before (every way turns login screens on;
		// the player sees it here and can untick). Not written until Next or a click
		private void PrimeLoginScreen()
		{
			if (this._loginPrimed)
			{
				return;
			}

			this._loginPrimed = true;
			bool previous = this._suppress;
			this._suppress = true;
			try
			{
				this.KeepCharacterCheckBox.Checked = true;
				this.TellLoginScreensCheckBox.Checked = true;
				this.TellLoginScreensCheckBox.Enabled = true;
			}
			finally
			{
				this._suppress = previous;
			}
		}

		private void ReportLoginIfUserEdit()
		{
			if (!this._suppress)
			{
				this.ReportLogin();
			}
		}

		private void ReportLogin()
		{
			this.LoginChosen?.Invoke(this.KeepCharacterCheckBox.Checked, this.TellLoginScreensCheckBox.Checked);
		}
	}
}
