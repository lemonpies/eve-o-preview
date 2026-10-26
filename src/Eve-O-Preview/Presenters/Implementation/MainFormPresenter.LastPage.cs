namespace EveOPreview.Presenters
{
	// The page the settings window opens on: General (ProfileGeneralTabPage) on every start.
	// LastPage is legacy, no longer written or restored.
	public partial class MainFormPresenter
	{
		private bool _lastPageRestored;

		// The window opens on General on every start; page selection is no longer recorded.
		private void OnPageSelected(string pageName)
		{
		}

		// LastPage is no longer written to app settings.
		private void SaveLastPage()
		{
		}

		// Called when the window is on screen: once, selects General (ProfileGeneralTabPage).
		// Nothing is built before then (plan 9.2 rule 1): a window started in the tray builds its page when it is first shown
		private void RestoreLastPage()
		{
			if (this._lastPageRestored || !(this.WizardWindowShowing?.Invoke() ?? this.IsSettingsWindowShowing))
			{
				return;
			}

			this._lastPageRestored = true;
			this.View.ShowPage("ProfileGeneralTabPage");
		}
	}
}
