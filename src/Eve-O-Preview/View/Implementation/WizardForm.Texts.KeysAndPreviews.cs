namespace EveOPreview.View
{
	// The setup wizard's texts of the Previews screen (took out the Cycle keys screen whose texts were here too)
	public sealed partial class WizardForm
	{
		private void RefreshPreviewsTexts()
		{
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
