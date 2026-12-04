using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The setup wizard's texts of the Login screens and Switching screens
	public sealed partial class WizardForm
	{
		private void RefreshLoginAndSwitchingTexts()
		{
			this._loginTitleLabel.Text = WizardForm.WizardText("LoginSection.Title", "Login Screen Support");
			this.LoginScreensCheckBox.Text = WizardForm.WizardText("LoginScreensCheckBox",
				"Enable recognizing characters and accounts even when they are on the log-in screen, giving full preview and hotkey support to any character on the log-in screen.");
			this.RefreshRoutingTexts();

			this._switchingIntroLabel.Text = WizardForm.WizardText("Screen3.Intro", "How should clients be handed when switching between them?");
			this._switchingDetailLabel.Text = WizardForm.WizardText("Screen3.IntroDetail", "What suits you best depends on your hardware and on how many accounts you run.");
			this.OutsideCheckBox.Text = WizardForm.WizardText("OutsideCheck", "Hotkeys should be disabled while I'm using other applications and there is no Eve client active in front.");
			this.SwitchMinimizeRadio.Text = WizardForm.WizardText("SwitchMinimize", "Minimize inactive clients");
			this._switchMinimizeHintLabel.Text = WizardForm.WizardText("SwitchMinimizeHint",
				"Helps performance: minimized clients use less of your graphics card, so it suits many clients on one PC. But the previews of minimized clients are not live.");
			this.SwitchPrewarmCheckBox.Text = WizardForm.WizardText("SwitchPrewarm", "Unminimize the next client in cycle to prewarm.");
			this._switchPrewarmHintLabel.Text = WizardForm.WizardText("SwitchPrewarmHint",
				"EVE-O gets the next client in your cycle ready behind the one in front, so switching to it stays quick. Experimental: new setups start with it off, and the box shows the setting as it is now.");
			this.SwitchKeepOpenRadio.Text = WizardForm.WizardText("SwitchKeepOpen", "Don't minimize inactive clients");
			this._switchKeepOpenHintLabel.Text = WizardForm.WizardText("SwitchKeepOpenHint",
				"Every client stays open and keeps drawing, so every preview stays live. It uses more of your graphics card and processor, so it suits a few clients on several monitors.");
		}

		// The Login screens page's intel and Dotlan sections: the words of 2026-11-24
		private void RefreshRoutingTexts()
		{
			this._intelTitleLabel.Text = WizardForm.WizardText("IntelSection.Title", "Intel Routing Support");
			this.IntelRoutingCheckBox.Text = WizardForm.WizardText("IntelRoutingCheckBox",
				"Enable Intel Routing Support, a button or hotkey which on user activation opens up default browser to look up the pasted intel.");
			// the hide boxes and the paste key, the words of 2026-11-24 too, the hide boxes in sentence case as the short texts are
			// (locale_lint); the key box is named by its label
			this.IntelHideCheckBox.Text = WizardForm.WizardText("IntelHideCheckBox", "Hide intel routing button");
			this._intelPasteKeyLabel.Text = WizardForm.WizardText("IntelPasteKey", "Paste intel by hotkey");
			this.IntelPasteKeyBox.AccessibleName = WizardForm.NameFromLabel(this._intelPasteKeyLabel.Text);
			this.DotlanHideCheckBox.Text = WizardForm.WizardText("DotlanHideCheckBox", "Hide Dotlan routing button");
			this._intelSingleLabel.Text = WizardForm.WizardText("IntelRouteSingle", "If a single line is pasted, it will open a zKillboard search for that player.");
			this._intelLocalLabel.Text = WizardForm.WizardText("IntelRouteLocal", "If local pasted, Localthreat.xyz will be opened for those players.");
			this._intelDscanLabel.Text = WizardForm.WizardText("IntelRouteDscan", "If multiple lines are pasted from dscan, dscan.info will be opened for that paste.");
			this._dotlanTitleLabel.Text = WizardForm.WizardText("DotlanSection.Title", "Dotlan Routing Support");
			this.DotlanRoutingCheckBox.Text = WizardForm.WizardText("DotlanRoutingCheckBox",
				"Enable Dotlan Routing Support, a button or hotkey which on user activation opens up default browser to look up the users current or pasted system.");
			this._dotlanSystemKeyLabel.Text = WizardForm.WizardText("DotlanSystemKey", "Current system to Dotlan");
			this._dotlanClipboardKeyLabel.Text = WizardForm.WizardText("DotlanClipboardKey", "Pasted system to Dotlan");
			this._dotlanPageLabel.Text = WizardForm.WizardText("DotlanPage", "Default Dotlan page to open:");
			// the size of both buttons, in the Intel page's words
			this._buttonScaleLabel.Text = WizardForm.WizardText("ButtonScale", "Button size (Intel and Dotlan)");
			this.ButtonScaleTrackBar.AccessibleName = WizardForm.NameFromLabel(this._buttonScaleLabel.Text);
			// The page names follow the language too
			this.FillDotlanPageChoices();
		}
	}
}
