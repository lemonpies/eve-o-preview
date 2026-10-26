namespace EveOPreview.Presenters
{
	// The page the settings window opens on: General (ProfileGeneralTabPage) at every start, the first run
	// included, whatever page was used last. The one exception is the setup wizard's Finish, which lands once on Characters
	// (MainFormPresenter.Wizard.cs). AppSettings.LastPage is a legacy key: read so old files load, never written, nothing uses it
	public partial class MainFormPresenter
	{
		private bool _startPageShown;

		// Called when the window is on screen: once, selects General. Later showings of the window (from the tray) and a profile
		// switch leave the page the player is on. Nothing is built before then (plan 9.2 rule 1): a window started in the tray builds
		// General when it is first shown
		private void ShowStartPage()
		{
			if (this._startPageShown || !(this.WizardWindowShowing?.Invoke() ?? this.IsSettingsWindowShowing))
			{
				return;
			}

			this._startPageShown = true;
			this.View.ShowPage("ProfileGeneralTabPage");
		}
	}
}
