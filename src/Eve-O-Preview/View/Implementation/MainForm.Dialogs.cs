using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// the one question for a player who refused the game log features on the setup wizard's first page
	// (AppSettings.DisableGameLogFeatures) and now switches one of them on, starts a character import, or applies an imported
	// configuration that allows them. The same words at every door: the settings window asks with them (PromptGameLogFeaturesBack, modal
	// to the settings window, or to the wizard while it is open), and the wizard asks with them before its character screen opens
	// (WizardForm.ConfirmGameLogImport). Yes, No; nothing in red and no warning icon
	public partial class MainForm
	{
		private const string GameLogFeaturesBackEnglish = "You disabled the game log related features when you set up EVE-O Preview. Continuing with \"{0}\" enables them again. Continue?";

		public bool PromptGameLogFeaturesBack(GameLogFeatureDoor door)
		{
			return this.ShowConfirmDialog(MainForm.GameLogFeaturesBackPrompt(door), MainForm.GameLogFeaturesBackTitle());
		}

		internal static string GameLogFeaturesBackTitle()
		{
			return LocalizationExtensions.GetString("MainForm.GameLogFeaturesBack.Title", "Game log features");
		}

		internal static string GameLogFeaturesBackPrompt(GameLogFeatureDoor door)
		{
			return LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.GameLogFeaturesBack.Prompt", MainForm.GameLogFeaturesBackEnglish),
				MainForm.GameLogFeaturesBackEnglish, MainForm.GameLogFeatureDoorName(door));
		}

		// What the question names: the four features as the wizard's first page names them, and the profile import
		private static string GameLogFeatureDoorName(GameLogFeatureDoor door)
		{
			switch (door)
			{
				case GameLogFeatureDoor.StatusMarkers:
					return LocalizationExtensions.GetString("MainForm.GameLogFeaturesBack.StatusMarkers", "Status effect and event markers");
				case GameLogFeatureDoor.Dotlan:
					return LocalizationExtensions.GetString("MainForm.GameLogFeaturesBack.Dotlan", "Open Dotlan for current system");
				case GameLogFeatureDoor.LoginScreens:
					return LocalizationExtensions.GetString("MainForm.GameLogFeaturesBack.LoginScreens", "Login screen support");
				case GameLogFeatureDoor.ImportConfiguration:
					return LocalizationExtensions.GetString("MainForm.GameLogFeaturesBack.ImportConfiguration", "Import a configuration");
				default:
					return LocalizationExtensions.GetString("MainForm.GameLogFeaturesBack.ImportCharacters", "Import characters");
			}
		}
	}
}
