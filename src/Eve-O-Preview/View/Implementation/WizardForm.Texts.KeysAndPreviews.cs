namespace EveOPreview.View
{
	// The setup wizard's texts of the Cycle keys and Previews screens
	public sealed partial class WizardForm
	{
		private void RefreshKeysAndPreviewsTexts()
		{
			this._keysIntroLabel.Text = WizardForm.WizardText("KeysIntro", "Two keys take you from client to client: one goes forward, one goes back.");
			this.RefreshCycleKeysRowTexts();
			this.KeysHintLabel.Text = WizardForm.WizardText("KeysHint", "Click a box and press a key. Mouse buttons (not left or right) and the wheel work as keys too.");
			this._keysNoteLabel.Text = WizardForm.WizardText("KeysNote",
				"With both boxes left empty, Next gives a group the wizard makes the first free pair from F13 to F24 (F13 forward and Ctrl+F13 back, unless something else holds them). Most keyboards have no such keys: put them on mouse buttons in your mouse's own software, or press keys of your own. A group with no characters in it takes you through all open clients, in the order EVE-O found them.");
			this.OutsideCheckBox.Text = WizardForm.WizardText("OutsideCheck", "Keys act only while EVE or EVE-O is in front");
			this._outsideHintLabel.Text = WizardForm.WizardText("OutsideCheckHint",
				"Ticked: the keys do nothing while another program (a browser or chat, say) is in front, so you can type there. The desktop and taskbar don't count as another program. Unticked: the keys always cycle your clients, whatever is in front.");

			this._previewsIntroLabel.Text = WizardForm.WizardText("Screen4.Intro", "How big should the previews be?");
			this.SizeEditor.Note = WizardForm.WizardText("SizeHint", "Each character can have its own size later.");
			this.SizeEditor.ApplyTexts();
			this._opacityLabel.Text = WizardForm.WizardText("OpacityLabel", "Opacity:");
			this._opacityHintLabel.Text = WizardForm.WizardText("OpacityHint", "Lower is more see-through: a preview hides less of what is behind it.");
			this.OnTopCheckBox.Text = WizardForm.WizardText("OnTopCheckBox", "Previews stay on top");
			this._onTopHintLabel.Text = WizardForm.WizardText("OnTopHint", "Previews stay above all other windows, EVE included. Without it, other windows can cover them.");
			this.SnapCheckBox.Text = WizardForm.WizardText("SnapCheckBox", "Snap previews to a grid");
			this._snapHintLabel.Text = WizardForm.WizardText("SnapHint", "When you drag a preview it snaps to the grid, so it lines up with the others.");
			this.HideActiveCheckBox.Text = WizardForm.WizardText("HideActiveCheckBox", "Hide the preview of the client in front");
			this._hideActiveHintLabel.Text = WizardForm.WizardText("HideActiveHint", "You see that client already, so its preview would only repeat it. The other previews stay.");
			this.HighlightActiveCheckBox.Text = WizardForm.WizardText("HighlightActiveCheckBox", "Highlight active client");
			this._highlightActiveHintLabel.Text = WizardForm.WizardText("HighlightActiveHint", "A border marks the preview of the client in front. Its color, line and thickness are on the Overlay page.");
		}
	}
}
