using EveOPreview.Mediator.Messages;

namespace EveOPreview.Presenters
{
	// The Intel page's shared bar under both cards (1263e). Its box draws the intel and Dotlan buttons only while an EVE client or EVE-O has
	// the focus, as the preview manager's refresh round sees the window in front (EveOrOwnFocusChanged); unticked, a button that is On is
	// drawn whatever has the focus. Its Reset positions is each card's reset (the view hands it on for every card that is On)
	public partial class MainFormPresenter
	{
		// An EVE client or EVE-O has the focus, as the last refresh round saw it; until its first look, the buttons are drawn as before
		private bool _eveOrOwnFocused = true;

		// Test seam: whether an EVE client or EVE-O has the focus, as the presenter was last told
		internal bool EveOrOwnFocused => this._eveOrOwnFocused;

		private void InitIntelFocus()
		{
			this.View.IntelButtonsOnlyWhenFocusedChanged = this.UserEdit<bool>(this.SaveIntelButtonsOnlyWhenFocused);
			using (this.PushingToView())
			{
				this.View.IntelButtonsOnlyWhenFocused = this._configuration.IntelButtonsOnlyWhenFocused;
			}
		}

		// Each load of a profile: its box (the buttons' windows follow in PushIntelButtonToView and PushDotlanButtonToView)
		private void PushIntelFocusToView()
		{
			this.View.IntelButtonsOnlyWhenFocused = this._configuration.IntelButtonsOnlyWhenFocused;
		}

		// Both buttons are kept off the screen for the focus: the box is ticked and neither an EVE client nor EVE-O has the focus
		private bool IntelButtonsHiddenForFocus => this._configuration.IntelButtonsOnlyWhenFocused && !this._eveOrOwnFocused;

		// The box: both buttons' windows shown or hidden at once, and saved
		private async void SaveIntelButtonsOnlyWhenFocused(bool on)
		{
			this._configuration.IntelButtonsOnlyWhenFocused = on;
			this.ShowIntelButton();
			this.ShowDotlanButton();
			await this._mediator.Send(new SaveConfiguration());
		}

		// The preview manager's refresh round saw the focus go to, or leave, an EVE client or EVE-O (EveOrOwnFocusChanged): both buttons'
		// windows follow at once while the box is ticked
		public void ShowEveOrOwnFocused(bool focused)
		{
			if (this._eveOrOwnFocused == focused)
			{
				return;
			}

			this._eveOrOwnFocused = focused;
			this.ShowIntelButton();
			this.ShowDotlanButton();
		}
	}
}
