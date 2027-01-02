namespace EveOPreview.Configuration
{
	// The pages' action buttons, which the search lists beside the settings: a hit shows the page, or the window, the button is on and focuses
	// it, and the player presses it. Each is named by a locale row of the record's texts (Windowless.t.<key>): the button's own, or the fuller
	// name its dialog or menu has where the button's own says less ("+ New", "Import…", "Reset Active…"). The Characters page's Add
	// application button and the Character Selection Screen window's button are found as the settings they hold (ExecutablesToPreview,
	// LoginScreenCharacters)
	public static partial class SettingControls
	{
		public const string ProfilesPageName = "ProfilesTabPage";

		private static void RegisterActionHelpEntries()
		{
			RegisterAction(SettingControls.ProfilesPageName, "btn.sm.pri:b53f9d0fe6", "ca36da256d");
			RegisterAction(SettingControls.ProfilesPageName, "btn.sm:4834caf8f5", "1af6f981ee");
			RegisterAction(SettingControls.ProfilesPageName, "btn.sm:972d57379d", "972d57379d");
			RegisterAction(SettingControls.ProfilesPageName, "btn.sm:d3f4cb898f", "d3f4cb898f");
			RegisterAction(SettingControls.ProfilesPageName, "btn.sm", "f6fdbe48dc");
			RegisterAction(SettingControls.ProfilesPageName, "btn:f6afdf0ff3", "f6afdf0ff3");
			RegisterAction(SettingControls.ProfilesPageName, "btn.danger:3e6a467ad3", "f69e07b56e");

			RegisterAction(SettingControls.PreviewsPageName, "tab-dummy", "c968685fa9");

			RegisterAction(SettingControls.CharactersPageName, "btn.pri:f36552d580", "f36552d580");

			RegisterAction(SettingControls.SetupPageName, "btn.pri:0f20c2ee0f", "0f20c2ee0f", searchWords: "SetupPage.SetupWizardButton");
			RegisterAction(SettingControls.SetupPageName, "btn:be5a73d3a7", "be5a73d3a7");
			// The files and logs window; its Open folder button opens the profiles folder, so the row's own name stands before it
			RegisterAction(SettingControls.SetupPageName, "btn:f963014162", "f963014162", SettingControlEntry.FilesAndLogsWindow, "9a893fe809", "SetupPage.OpenProfilesFolderButton");
			RegisterAction(SettingControls.SetupPageName, "btn:c849de5677", "c849de5677", SettingControlEntry.FilesAndLogsWindow, searchWords: "SetupPage.OpenLogFolderButton");
			RegisterAction(SettingControls.SetupPageName, "btn.pri:abc58d8205", "abc58d8205", SettingControlEntry.FilesAndLogsWindow);
			RegisterAction(SettingControls.SetupPageName, "btn.danger:ee43d9c6d0", "ee43d9c6d0", SettingControlEntry.FilesAndLogsWindow);
		}

		private static void RegisterAction(string pageName, string element, string labelRow, string windowName = null, string contextRow = null, string searchWords = null)
		{
			_helpEntries.Add(new SettingControlEntry(null, element, pageName, SettingLevel.Normal, null, c => null, windowName: windowName,
				labelLocaleKey: "Windowless.t." + labelRow, contextLabelLocaleKey: contextRow == null ? null : "Windowless.t." + contextRow,
				searchWordsKey: searchWords));
		}
	}
}
