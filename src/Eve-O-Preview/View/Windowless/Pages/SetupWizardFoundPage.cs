namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The setup wizard's Existing settings found screen's own rules (the hand half of page_code_gen.py's SetupWizardFoundPage, README 9.15):
	/// the version found in the card's meta and the intro, and the folder found, user data cut with "…" where it doesn't fit, whole in its
	/// tooltip (W6). Its buttons' acts are the settings window's (the presenter's found offer); its Delete them question the drawn one (W7)
	/// </summary>
	internal sealed partial class SetupWizardFoundPage
	{
		/// <summary>The drawn question Delete them asks first (W7): 07-setup-wizard-states' dialog-delete-existing-settings.</summary>
		internal const string DeleteQuestionView = "dialog-delete-existing-settings";

		/// <summary>Its row in window-sizes.tsv.</summary>
		internal const string DeleteQuestionWindow = DataName + "/" + DeleteQuestionView;

		private const string PathValue = "path-v";

		/// <summary>The settings found: the version that saved them and their folder.</summary>
		internal void ShowFound(string version, string folder)
		{
			this.SetVersion(version ?? string.Empty);
			this.SetIntroVersion(version ?? string.Empty);
			string shown = folder ?? string.Empty;
			this.Canvas.SetNodeText(PathValue, shown, shown);
		}

		private partial void Bound()
		{
			// The version and the folder are shown as the screen shows (ShowFound)
		}
	}
}
