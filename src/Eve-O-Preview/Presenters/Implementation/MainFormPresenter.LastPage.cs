namespace EveOPreview.Presenters
{
	// The page the settings window opens on: Setup on the first run, else the page the player left it on.
	// The page is kept in the app settings, not in a profile: it is the window's, and a profile switch does not change it
	public partial class MainFormPresenter
	{
		private bool _lastPageRestored;
		private bool _lastPagePending;

		// The player moved to a page (its key): remembered at once, and written when the window goes away (SaveLastPage), not on
		// every click on the page list
		private void OnPageSelected(string pageName)
		{
			if (string.IsNullOrEmpty(pageName) || (this._configurationStorage.AppSettings.LastPage == pageName))
			{
				return;
			}

			this._configurationStorage.AppSettings.LastPage = pageName;
			this._lastPagePending = true;
		}

		// The window is hidden to the tray, minimized or closed: the page it was left on is written. A failed write is not told: the
		// window then opens on the page before, which costs nothing
		private void SaveLastPage()
		{
			if (!this._lastPagePending)
			{
				return;
			}

			this._lastPagePending = false;
			this._configurationStorage.SaveAppSettings();
		}

		// Called when the window is on screen: once, selects the page it was left on, except on the first run. Nothing is built before
		// then (plan 9.2 rule 1): a window started in the tray builds its page when it is first shown
		private void RestoreLastPage()
		{
			if (this._lastPageRestored || !(this.WizardWindowShowing?.Invoke() ?? this.IsSettingsWindowShowing))
			{
				return;
			}

			this._lastPageRestored = true;
			// The first run stays on Setup (the page the window starts on); afterwards the page it was left on, or General when none is known
			if (this._configurationStorage.ProfileCreatedFromDefaultsAtStart)
			{
				return;
			}

			string lastPage = this._configurationStorage.AppSettings.LastPage;
			if (lastPage == "HotkeysTabPage")
			{
				lastPage = "ProfileGeneralTabPage";
			}
			if (string.IsNullOrEmpty(lastPage) || !this.View.ShowPage(lastPage))
			{
				this.View.ShowPage("ProfileGeneralTabPage");
			}
		}
	}
}
