using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The standalone "Bring characters in" screen (Setup design note step 3): the wizard's own first screen (its three ways, without
	// the language and the theme) and the character screen of the way ticked, on their own. The way's screen is the last one; the
	// login screens, switching, cycle keys, previews and done screens are the wizard's and are not part of it. It is the wizard's form
	// made from the same screens (WizardState.BringCharactersInOnly), not a copy of them.
	//
	// Nothing is saved before the player confirms on the way's screen: Find my characters ends in the panel's Bring in (or Continue
	// without the rest), Bring in my settings in the preview's Import, and Set up by hand in Finish, which adds the names on the list (the
	// wizard adds each name when it is typed). The presenter closes the screen as finished after the first two (CompleteStandalone), and
	// the window lands on the Characters page. Cancel, Esc and the close box save nothing
	public sealed partial class WizardForm
	{
		private readonly bool _standalone;
		// The names typed on the by hand screen, not yet added to the profile: Finish adds them
		private readonly List<string> _stagedNames = new List<string>();

		public bool IsStandalone => this._standalone;
		// The names typed and waiting for Finish
		public IReadOnlyList<string> StagedNames => this._stagedNames;

		// The first screen without what belongs to the whole wizard: its top (the language and the theme, the update check, what leaves the
		// PC and the older configs), the heading of the ways (the window's title says it) and the question (the welcome line asks it). Called when the
		// screens are built
		private void ConfigureStandalone()
		{
			this.StartTopPanel.Visible = false;
			this._waysHeadingLabel.Visible = false;
			this._chooseWayLabel.Visible = false;
		}

		// The buttons of the standalone screen: Next leads from the first screen to the way's screen, which is the last. Finish is only on
		// the by hand screen (the other two ways confirm with their own buttons and close the screen themselves). Cancel is the footer's
		// Skip button
		private void ApplyStandaloneButtons()
		{
			WizardScreenId id = this.CurrentScreen;
			bool first = id == WizardScreenId.Start;
			bool byHand = id == WizardScreenId.SetupByHand;
			this.NextButton.Visible = first;
			this.FinishButton.Visible = byHand;
			this.SkipButton.Visible = true;
			this.AcceptButton = first ? this.NextButton : (byHand ? this.FinishButton : null);
			this.CancelButton = this.SkipButton;
		}

		// Finish on the by hand screen: the name still in the box and every name on the list are added to the profile now
		private void FlushStagedNames()
		{
			if (!this._standalone || (this.CurrentScreen != WizardScreenId.SetupByHand))
			{
				return;
			}

			// A name typed and not added with + Add is meant too
			this.AddManualName();
			List<string> names = new List<string>(this._stagedNames);
			this._stagedNames.Clear();
			foreach (string name in names)
			{
				this.ManualCharacterAdded?.Invoke(name);
			}
		}

		// The characters came in (Bring in on the panel) or a profile was brought in and made active: nothing follows, so the screen ends
		// as Finish does
		public void CompleteStandalone()
		{
			this.MarkFinished();
			this.DialogResult = DialogResult.OK;
		}

		// The texts that differ from the wizard's: what the screen says about what it does and when something is saved
		private void RefreshStandaloneTexts()
		{
			this.Text = WizardForm.WizardText("StandaloneTitle", "Bring characters in");
			this.SkipButton.Text = LocalizationExtensions.GetString("MainForm.DialogCancelButton", "Cancel");
			this._welcomeLabel.Text = WizardForm.WizardText("StandaloneWelcome",
				"Pick how to bring your characters in. Nothing is changed until you confirm on the next screen, and Cancel leaves everything as it is. One exception: character names a lookup at CCP's ESI has already found are kept.");
			this._wayCharactersHintLabel.Text = WizardForm.WizardText("StandaloneWayCharactersHint",
				"EVE-O lists the characters EVE has played here and brings the ones you tick onto the Characters page. It uses what EVE-O learns from the EVE launcher's log and reads the file names (not the contents) of EVE's character files.");
			// Here the third way types the names now, not later as on the wizard's first screen: it keeps its own words
			this.WayStepRadio.Text = WizardForm.WizardText("WaySetupByHand", "Set up characters by hand");
			this._wayStepHintLabel.Text = WizardForm.WizardText("WaySetupByHandHint",
				"Start all your EVE clients now to recognise them by their window title, or type character names and window titles.");
			this._bringInNextLabel.Text = WizardForm.WizardText("StandaloneBringInNext",
				"A profile you bring in becomes the active one, and the Characters page opens.");
			this._manualHintLabel.Text = WizardForm.WizardText("StandaloneManualHint",
				"Click + Add or press Enter to put the name on the list. Finish puts the names on the Characters page for this session; set a key or group to keep them. Cancel adds none.");
		}
	}
}
