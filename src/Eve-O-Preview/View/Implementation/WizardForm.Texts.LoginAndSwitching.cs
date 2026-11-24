using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The setup wizard's texts of the Login screens and Switching screens
	public sealed partial class WizardForm
	{
		private void RefreshLoginAndSwitchingTexts()
		{
			this._loginIntroLabel.Text = WizardForm.WizardText("LoginIntro",
				"A login screen is an EVE client that has not logged in yet, or has logged off. These two settings let EVE-O give it its character's keys and place. Both are on to start with.");
			this.KeepCharacterCheckBox.Text = WizardForm.WizardText("KeepCheckBox", "Clients keep their character after logging off");
			this._keepHintLabel.Text = WizardForm.WizardText("KeepHint",
				"A client that logs off keeps its keys, groups and preview place until another character logs in on it or it closes. Turned off, it becomes a plain login screen at once.");
			this.TellLoginScreensCheckBox.Text = WizardForm.WizardText("TellCheckBox", "Tell login screens apart");
			this._tellHintLabel.Text = WizardForm.WizardText("TellHint",
				"For clients started by the EVE launcher. EVE-O reads the launcher's log file (read only) and each client's start time to see which account and character it was started for, so a login screen already has its character's keys and place. What it learns stays on this PC, except the character ids it sends to CCP's ESI if you turn on the name lookup. Start accounts at least 1 second apart. Needs the box above.");

			this._switchingIntroLabel.Text = WizardForm.WizardText("Screen3.Intro", "How should clients be handed when switching between them?");
			this._switchingDetailLabel.Text = WizardForm.WizardText("Screen3.IntroDetail", "What suits you best depends on your hardware and on how many accounts you run.");
			this.OutsideCheckBox.Text = WizardForm.WizardText("OutsideCheck", "Hotkeys should be disabled while I'm using other applications and there is no Eve client active in front.");
			this.SwitchMinimizeRadio.Text = WizardForm.WizardText("SwitchMinimize", "Minimize inactive clients");
			this._switchMinimizeHintLabel.Text = WizardForm.WizardText("SwitchMinimizeHint",
				"Helps performance: minimized clients use less of your graphics card, so it suits many clients on one PC. But the previews of minimized clients are not live.");
			this.SwitchPrewarmCheckBox.Text = WizardForm.WizardText("SwitchPrewarm", "Unminimize the next client in cycle to prewarm.");
			this._switchPrewarmHintLabel.Text = WizardForm.WizardText("SwitchPrewarmHint",
				"EVE-O gets the next client in your cycle ready behind the one in front, so switching to it stays quick. Off by default; experimental.");
			this.SwitchKeepOpenRadio.Text = WizardForm.WizardText("SwitchKeepOpen", "Don't minimize inactive clients");
			this._switchKeepOpenHintLabel.Text = WizardForm.WizardText("SwitchKeepOpenHint",
				"Every client stays open and keeps drawing, so every preview stays live. It uses more of your graphics card and processor, so it suits a few clients on several monitors.");
		}
	}
}
